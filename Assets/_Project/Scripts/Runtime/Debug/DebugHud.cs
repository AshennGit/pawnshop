using System.Collections.Generic;
using System.Linq;
using Pawnshop.Core;
using UnityEngine;

namespace Pawnshop.Runtime.Debugging
{
    /// <summary>
    /// 临时调试界面（IMGUI）：在正式 UGUI 界面做出来之前，用它在 Play 模式下把完整流程玩通。
    /// 它只调用 GameSession 的公开 API、只订阅事件，正式 UI 也将以同样方式接入。
    /// </summary>
    public sealed class DebugHud : MonoBehaviour
    {
        private const float DesignHeight = 720f;
        private const int MaxLogLines = 12;

        [SerializeField] private GameBootstrap bootstrap;

        [Tooltip("是否显示（运行时按 F1 切换）。正式 UI 搭好后默认关闭。")]
        [SerializeField] private bool visible = true;

        private GameSession _session;
        private readonly List<string> _log = new List<string>();
        private string _priceInput = "";
        private Vector2 _leftScroll, _rightScroll;

        // IMGUI 一帧内会多次调用 OnGUI（Layout / Repaint / 输入事件），按钮里直接改状态会导致
        // 本次事件后续绘制的控件与 Layout 阶段不一致而报错，所以把操作延迟到 OnGUI 末尾执行。
        private System.Action _pendingAction;

        private void Defer(System.Action action) => _pendingAction = action;

        private void Awake()
        {
            if (bootstrap == null) bootstrap = GetComponent<GameBootstrap>();
        }

        private void OnEnable()
        {
            if (bootstrap == null) return;
            bootstrap.SessionStarted += Bind;
            bootstrap.SessionEnded += Unbind;
        }

        private void Start()
        {
            if (bootstrap != null && bootstrap.Session != null && _session != bootstrap.Session) Bind(bootstrap.Session);
        }

        private void OnDisable()
        {
            if (bootstrap != null)
            {
                bootstrap.SessionStarted -= Bind;
                bootstrap.SessionEnded -= Unbind;
            }
            Unbind();
        }

        // ---------------- 事件订阅 ----------------

        private void Bind(GameSession session)
        {
            Unbind();
            _session = session;
            _log.Clear();
            _session.Events.Subscribe<CustomerArrivedEvent>(OnCustomerArrived);
            _session.Events.Subscribe<HaggleRoundEvent>(OnHaggleRound);
            _session.Events.Subscribe<DealClosedEvent>(OnDealClosed);
            _session.Events.Subscribe<DayEndedEvent>(OnDayEnded);
            Log($"种子 {session.Seed}：第 1 天开始，先去批发市场进点货吧。");
        }

        private void Unbind()
        {
            if (_session == null) return;
            _session.Events.Unsubscribe<CustomerArrivedEvent>(OnCustomerArrived);
            _session.Events.Unsubscribe<HaggleRoundEvent>(OnHaggleRound);
            _session.Events.Unsubscribe<DealClosedEvent>(OnDealClosed);
            _session.Events.Unsubscribe<DayEndedEvent>(OnDayEnded);
            _session = null;
        }

        private void OnCustomerArrived(CustomerArrivedEvent e)
        {
            var c = e.Customer;
            Log(c.Intent == CustomerIntent.Buy
                ? $"【{c.DisplayName}】想买点{DisplayText.Category(c.WantedCategory)}类的东西。"
                : $"【{c.DisplayName}】想卖掉一件{c.OfferedItem.Definition.DisplayName}。");
            _priceInput = "";
        }

        private void OnHaggleRound(HaggleRoundEvent e)
        {
            switch (e.Result.Outcome)
            {
                case HaggleOutcome.Countered:
                    Log($"  对方还价 {e.Result.Price}（{DisplayText.Mood(e.Result.Mood)}）");
                    _priceInput = e.Result.Price.ToString();
                    break;
                case HaggleOutcome.Left:
                    Log("  对方摇摇头走了。");
                    break;
            }
        }

        private void OnDealClosed(DealClosedEvent e)
        {
            Log(e.Customer.Intent == CustomerIntent.Buy
                ? $"  成交！卖出 {e.Item.Definition.DisplayName}，收入 {e.Price}，利润 {e.Profit:+0;-0;0}"
                : $"  成交！以 {e.Price} 收下 {e.Item.Definition.DisplayName}");
        }

        private void OnDayEnded(DayEndedEvent e)
        {
            var r = e.Report;
            Log($"第 {r.Day} 天打烊：收入 {r.Revenue}，支出 {r.Spent}，" +
                (r.RentMissed ? "没交上房租！" : $"房租 {r.RentPaid}") + $"，净变化 {r.NetChange:+0;-0;0}");
        }

        private void Log(string line)
        {
            _log.Add(line);
            if (_log.Count > MaxLogLines) _log.RemoveAt(0);
        }

        // ---------------- 绘制 ----------------

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1)) visible = !visible;
        }

        private void OnGUI()
        {
            if (!visible) return;

            float scale = Screen.height / DesignHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;

            if (_session == null)
            {
                GUI.Label(new Rect(20, 20, width - 40, 60), "没有进行中的对局（在主菜单，或 GameBootstrap 没有指定 GameDatabase，看 Console）。");
                if (bootstrap != null && GUI.Button(new Rect(20, 80, 240, 40), "开始新游戏")) bootstrap.StartNewGame();
                return;
            }

            GUILayout.BeginArea(new Rect(10, 10, width - 20, DesignHeight - 20));
            DrawHeader();
            GUILayout.BeginHorizontal();

            GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width((width - 40) * 0.58f));
            _leftScroll = GUILayout.BeginScrollView(_leftScroll);
            switch (_session.Phase)
            {
                case DayPhase.Morning: DrawMorning(); break;
                case DayPhase.Business: DrawBusiness(); break;
                case DayPhase.Evening: DrawEvening(); break;
                case DayPhase.GameOver: DrawGameOver(); break;
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.BeginVertical(GUI.skin.box);
            _rightScroll = GUILayout.BeginScrollView(_rightScroll);
            DrawInventory();
            GUILayout.Space(10);
            GUILayout.Label("—— 日志 ——");
            foreach (var line in _log) GUILayout.Label(line);
            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            if (_pendingAction != null)
            {
                var action = _pendingAction;
                _pendingAction = null;
                action();
            }
        }

        private void DrawHeader()
        {
            var s = _session;
            GUILayout.BeginHorizontal(GUI.skin.box);
            GUILayout.Label($"第 {s.Day}/{s.Rules.TotalDays} 天");
            GUILayout.Label(DisplayText.Phase(s.Phase));
            GUILayout.Label($"资金 {s.Money} / 目标 {s.Rules.TargetMoney}");
            GUILayout.Label($"每日房租 {s.Rules.DailyRent}");
            if (s.Phase == DayPhase.Business) GUILayout.Label($"今天 {s.CustomersToday} 位客人 · 排队 {s.CustomersWaiting} 人");
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            DrawRenderStats();
        }

        /// <summary>渲染统计（只在编辑器里有）：用来对比打图集、拆 Canvas 前后的批次数。</summary>
        private static void DrawRenderStats()
        {
#if UNITY_EDITOR
            GUILayout.Label($"渲染：Batches {UnityEditor.UnityStats.batches} · SetPass {UnityEditor.UnityStats.setPassCalls} · " +
                            $"三角形 {UnityEditor.UnityStats.triangles} · Canvas {FindObjectsOfType<Canvas>().Length} 个");
#endif
        }

        private void DrawMorning()
        {
            var incident = _session.ActiveIncident;
            if (incident != null && !incident.IsFinished)
            {
                GUILayout.Label($"【事件】{incident.Title}");
                var node = incident.Current;
                GUILayout.Label(string.IsNullOrEmpty(node.Speaker) ? node.Text : $"{node.Speaker}：{node.Text}");
                for (int i = 0; i < incident.Choices.Count; i++)
                {
                    int index = i;
                    if (GUILayout.Button(incident.Choices[i], GUILayout.Height(28))) Defer(() => _session.ChooseIncidentOption(index));
                }
                GUILayout.Space(10);
            }

            GUILayout.Label("批发市场（批发价 = 市价 × " + _session.Rules.WholesalePriceFactor.ToString("0.##") + "）");
            foreach (var item in _session.Content.Items)
            {
                var market = _session.Market;
                float change = market.GetDailyChange(item);
                GUILayout.BeginHorizontal();
                GUILayout.Label($"[{DisplayText.Category(item.Category)}] {item.DisplayName}", GUILayout.Width(220));
                GUILayout.Label($"市价 {market.GetPrice(item)}", GUILayout.Width(90));
                GUILayout.Label(change == 0f ? "—" : change.ToString("+0%;-0%"), GUILayout.Width(60));
                GUI.enabled = _session.CanBuyWholesale(item);
                if (GUILayout.Button($"进货 {market.GetWholesalePrice(item)}", GUILayout.Width(110))) Defer(() => _session.BuyWholesale(item));
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(10);
            GUI.enabled = _session.CanOpenShop;
            if (GUILayout.Button("开门营业", GUILayout.Height(36))) Defer(_session.OpenShop);
            GUI.enabled = true;
        }

        private void DrawBusiness()
        {
            var c = _session.CurrentCustomer;
            if (c == null) return;

            GUILayout.Label($"窗口前：【{c.DisplayName}】");
            var haggle = _session.ActiveHaggle;

            if (c.Intent == CustomerIntent.Buy) DrawBuyerCustomer(c, haggle);
            else DrawSellerCustomer(c, haggle);

            if (haggle != null) DrawHaggle(haggle);

            GUILayout.Space(10);
            if (GUILayout.Button("送客", GUILayout.Height(30))) Defer(_session.DismissCustomer);
        }

        private void DrawBuyerCustomer(Customer c, HaggleSession haggle)
        {
            GUILayout.Label($"想买：{DisplayText.Category(c.WantedCategory)} 类商品");
            if (haggle != null)
            {
                GUILayout.Label($"正在推销：{haggle.Item.Definition.DisplayName}（成本 {haggle.Item.CostBasis}，市价约 {haggle.Item.GetKnownValue(_session.Market)}）");
                return;
            }

            var matches = _session.Inventory.Items.Where(i => i.Definition.Category == c.WantedCategory).ToList();
            if (matches.Count == 0)
            {
                GUILayout.Label("仓库里没有对方想要的东西。");
                return;
            }

            GUILayout.Label("从仓库挑一件给他看：");
            foreach (var item in matches)
            {
                int value = item.GetKnownValue(_session.Market);
                if (GUILayout.Button($"{item.Definition.DisplayName}（成本 {item.CostBasis}，市价约 {value}）"))
                {
                    Defer(() =>
                    {
                        if (_session.BeginHaggle(item) != null) _priceInput = Mathf.RoundToInt(value * 1.3f).ToString();
                    });
                }
            }
        }

        private void DrawSellerCustomer(Customer c, HaggleSession haggle)
        {
            var item = c.OfferedItem;
            int marketPrice = _session.Market.GetPrice(item.Definition);
            GUILayout.Label($"带来：{item.Definition.DisplayName}（{DisplayText.Category(item.Definition.Category)}，标准市价 {marketPrice}）");

            if (item.IsAppraised)
            {
                GUILayout.Label(item.IsFake
                    ? "鉴定结果：赝品！几乎一文不值。"
                    : $"鉴定结果：正品，品质 {item.Quality:0.00}，估值 {item.GetTrueValue(_session.Market)}");
            }
            else
            {
                GUILayout.Label("尚未鉴定：真伪和品质未知。");
                GUI.enabled = _session.CanAppraise(item);
                if (GUILayout.Button($"鉴定（{_session.GetAppraiseChance(item):0%}）")) Defer(() => _session.Appraise(item));
                GUI.enabled = true;
            }

            if (haggle == null)
            {
                GUI.enabled = !_session.Inventory.IsFull;
                if (GUILayout.Button(_session.Inventory.IsFull ? "仓库已满，无法收购" : "开始谈价"))
                {
                    Defer(() =>
                    {
                        if (_session.BeginHaggle() != null) _priceInput = Mathf.RoundToInt(item.GetKnownValue(_session.Market) * 0.5f).ToString();
                    });
                }
                GUI.enabled = true;
            }
        }

        private void DrawHaggle(HaggleSession haggle)
        {
            GUILayout.Space(6);
            GUILayout.Label(haggle.CustomerIsBuying
                ? $"对方出价：{haggle.CurrentCounter}　（{DisplayText.Mood(haggle.Mood)}）"
                : $"对方要价：{haggle.CurrentCounter}　（{DisplayText.Mood(haggle.Mood)}）");

            GUILayout.BeginHorizontal();
            GUILayout.Label(haggle.CustomerIsBuying ? "你的要价：" : "你的出价：", GUILayout.Width(80));
            _priceInput = GUILayout.TextField(_priceInput, GUILayout.Width(100));
            if (GUILayout.Button("报价", GUILayout.Width(80)) && int.TryParse(_priceInput, out int price))
            {
                Defer(() =>
                {
                    if (_session.Offer(price).Outcome == HaggleOutcome.Invalid) Log("  报价无效（钱不够？）");
                });
            }
            if (GUILayout.Button($"接受 {haggle.CurrentCounter}", GUILayout.Width(110)))
            {
                Defer(() =>
                {
                    if (_session.AcceptCounter().Outcome == HaggleOutcome.Invalid) Log("  钱不够，无法接受。");
                });
            }
            GUILayout.EndHorizontal();
        }

        private void DrawEvening()
        {
            var r = _session.Today;
            GUILayout.Label($"第 {r.Day} 天结算");
            GUILayout.Label($"收入 {r.Revenue}　支出 {r.Spent}　毛利 {r.GrossProfit}");
            GUILayout.Label(r.RentMissed ? $"没交上房租！（连续 {_session.MissedRentStreak}/{_session.Rules.MaxMissedRentDays} 天就会破产）" : $"房租 {r.RentPaid}");
            GUILayout.Label($"成交 {r.Deals} 单，接待 {r.CustomersServed} 人，声誉下降 {r.ReputationLost} 次");
            GUILayout.Label($"资金 {r.StartMoney} → {r.EndMoney}（{r.NetChange:+0;-0;0}）");
            GUILayout.Space(10);
            GUI.enabled = _session.CanBuyTool;
            if (GUILayout.Button($"买鉴定工具（第 {_session.ToolLevel + 1} 档，{_session.NextToolPrice}）")) Defer(() => _session.BuyTool());
            GUI.enabled = _session.CanBuyPromotion;
            if (GUILayout.Button($"店铺推广（{_session.Rules.PromotionPrice}）")) Defer(() => _session.BuyPromotion());
            GUI.enabled = true;
            if (GUILayout.Button("进入下一天", GUILayout.Height(36))) Defer(_session.StartNextDay);
        }

        private void DrawGameOver()
        {
            GUILayout.Label(DisplayText.Result(_session.Result));
            GUILayout.Label($"最终资金 {_session.Money}（目标 {_session.Rules.TargetMoney}）");
            GUILayout.Space(10);
            if (GUILayout.Button("重新开始", GUILayout.Height(36))) Defer(() => bootstrap.StartNewGame());
        }

        private void DrawInventory()
        {
            var inv = _session.Inventory;
            GUILayout.Label($"—— 仓库 {inv.Count}/{inv.Capacity} ——");
            foreach (var item in inv.Items)
            {
                string tag = item.IsAppraised ? (item.IsFake ? "赝品" : $"品质 {item.Quality:0.00}") : "未鉴定";
                GUILayout.Label($"{item.Definition.DisplayName}　成本 {item.CostBasis}　市价约 {item.GetKnownValue(_session.Market)}　{tag}");
            }
        }
    }
}
