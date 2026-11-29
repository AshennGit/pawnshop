using System;
using System.Collections.Generic;

namespace Pawnshop.Core
{
    /// <summary>
    /// 一局游戏的完整状态和规则入口。所有会改变状态的操作都走这里，
    /// UI、AI 策略和单元测试共用同一套 API，因此可以在没有场景的情况下跑完整局游戏。
    ///
    /// 一天的流程：Morning(进货) → OpenShop → Business(接待顾客) → 自动打烊 → Evening(结算) → StartNextDay
    /// </summary>
    public sealed class GameSession
    {
        private readonly SeededRandom _rng;
        private readonly ItemFactory _itemFactory = new ItemFactory();
        private readonly CustomerGenerator _customerGenerator;
        private readonly Queue<Customer> _customerQueue = new Queue<Customer>();
        private readonly List<DayReport> _history = new List<DayReport>();

        public GameSession(GameContent content, int seed)
        {
            Content = content ?? throw new ArgumentNullException(nameof(content));
            var errors = content.Validate();
            if (errors.Count > 0) throw new ArgumentException("配置有误：\n" + string.Join("\n", errors), nameof(content));

            Seed = seed;
            _rng = new SeededRandom(seed);
            _customerGenerator = new CustomerGenerator(content, _itemFactory);
            Market = new Market(content);
            Inventory = new Inventory(content.Rules.InventoryCapacity);

            Money = Rules.StartingMoney;
            Day = 1;
            Phase = DayPhase.Morning;
            Today = new DayReport(Day, Money);
        }

        public GameContent Content { get; }
        public GameRules Rules => Content.Rules;
        public int Seed { get; }
        public EventBus Events { get; } = new EventBus();

        public Market Market { get; }
        public Inventory Inventory { get; }
        public int Money { get; private set; }

        public int Day { get; private set; }
        public DayPhase Phase { get; private set; }
        public GameResult Result { get; private set; } = GameResult.None;
        public int MinutesLeft { get; private set; }
        public int MissedRentStreak { get; private set; }

        /// <summary>还要在拘留所里待的天数。大于 0 时，晚上点「下一天」会直接快进这些天。</summary>
        public int JailDaysRemaining { get; private set; }

        public Customer CurrentCustomer { get; private set; }
        public HaggleSession ActiveHaggle { get; private set; }
        public int CustomersWaiting => _customerQueue.Count;

        public DayReport Today { get; private set; }
        public IReadOnlyList<DayReport> History => _history;

        // ================= 早上：进货 =================

        /// <summary>批发市场有没有这种货：珍品不走批发，只能从商人手里收。</summary>
        public static bool IsSoldWholesale(ItemDefinition item) => item != null && !item.IsTreasure;

        public bool CanBuyWholesale(ItemDefinition item) =>
            Phase == DayPhase.Morning && IsSoldWholesale(item) && !Inventory.IsFull
            && Market.GetWholesalePrice(item) <= Money;

        public bool BuyWholesale(ItemDefinition item)
        {
            if (!CanBuyWholesale(item)) return false;

            int price = Market.GetWholesalePrice(item);
            Inventory.Add(_itemFactory.CreateWholesale(item, _rng, price));
            ChangeMoney(-price);
            Today.Spent += price;
            Events.Publish(new InventoryChangedEvent(Inventory.Count));
            return true;
        }

        public void OpenShop()
        {
            if (Phase != DayPhase.Morning) return;

            SetMinutes(Rules.MinutesPerDay);
            _customerQueue.Clear();
            for (int i = 0; i < Rules.CustomersPerDay; i++)
            {
                _customerQueue.Enqueue(_customerGenerator.Generate(_rng));
            }

            SetPhase(DayPhase.Business);
            AdvanceToNextCustomer();
        }

        // ================= 白天：接待 =================

        public bool CanAppraise(ItemInstance item) =>
            Phase == DayPhase.Business && item != null && !item.IsAppraised && MinutesLeft >= Rules.AppraiseMinutes;

        /// <summary>一次鉴定的成功率 = 1 − 鉴定难度（普通商品难度为 0，必定成功）。</summary>
        public static float GetAppraiseChance(ItemInstance item) =>
            item == null ? 0f : 1f - MathUtil.Clamp(item.Definition.AppraiseDifficulty, 0f, 0.95f);

        /// <summary>
        /// 鉴定一件物品（顾客的或自己仓库里的），消耗时间。
        /// 返回 true 表示鉴定成功、真伪和品质已揭晓；false 表示不能鉴定，或者花了时间但没看出门道（可以再试）。
        /// </summary>
        public bool Appraise(ItemInstance item)
        {
            if (!CanAppraise(item)) return false;

            SetMinutes(MinutesLeft - Rules.AppraiseMinutes);

            // 只有难鉴定的物品才抽随机数，普通商品不消耗随机数，保证同种子下原有流程不变
            float chance = GetAppraiseChance(item);
            bool success = chance >= 1f || _rng.Chance(chance);
            if (success) item.IsAppraised = true;
            else item.FailedAppraisals++;

            Events.Publish(new ItemAppraisedEvent(item, success));
            return success;
        }

        /// <summary>
        /// 开始和当前顾客砍价。
        /// 顾客来买：item 必须是仓库里、且属于顾客想要类别的物品；
        /// 顾客来卖：忽略 item，使用顾客带来的物品（仓库满时无法收购）。
        /// 失败返回 null。
        /// </summary>
        public HaggleSession BeginHaggle(ItemInstance item = null)
        {
            if (Phase != DayPhase.Business || CurrentCustomer == null || ActiveHaggle != null) return null;

            if (CurrentCustomer.Intent == CustomerIntent.Buy)
            {
                if (item == null || !Inventory.Contains(item) || item.Definition.Category != CurrentCustomer.WantedCategory)
                    return null;
            }
            else
            {
                if (Inventory.IsFull) return null;
                item = CurrentCustomer.OfferedItem;
            }

            ActiveHaggle = new HaggleSession(CurrentCustomer, item, Market, Rules, _rng);
            return ActiveHaggle;
        }

        /// <summary>向顾客报价（卖货时为要价，收货时为出价）。</summary>
        public HaggleResult Offer(int price)
        {
            if (ActiveHaggle == null) return HaggleResult.Invalid(0f);
            if (!CanAfford(price)) return HaggleResult.Invalid(ActiveHaggle.Mood);

            SetMinutes(MinutesLeft - Rules.HaggleRoundMinutes);
            return Resolve(ActiveHaggle.Offer(price));
        }

        /// <summary>接受顾客当前的报价。</summary>
        public HaggleResult AcceptCounter()
        {
            if (ActiveHaggle == null) return HaggleResult.Invalid(0f);
            if (!CanAfford(ActiveHaggle.CurrentCounter)) return HaggleResult.Invalid(ActiveHaggle.Mood);

            return Resolve(ActiveHaggle.AcceptCounter());
        }

        /// <summary>送走当前顾客（不成交）。</summary>
        public void DismissCustomer()
        {
            if (Phase != DayPhase.Business || CurrentCustomer == null) return;
            FinishCustomer(dealt: false);
        }

        private bool CanAfford(int price) =>
            ActiveHaggle.CustomerIsBuying || price <= Money;

        private HaggleResult Resolve(HaggleResult result)
        {
            var haggle = ActiveHaggle;
            if (result.Outcome == HaggleOutcome.Accepted && IsCaughtSellingFake(haggle))
                result = new HaggleResult(HaggleOutcome.Exposed, result.Price, 0f);

            Events.Publish(new HaggleRoundEvent(haggle, result));

            switch (result.Outcome)
            {
                case HaggleOutcome.Accepted:
                    ExecuteDeal(haggle, result.Price);
                    FinishCustomer(dealt: true);
                    break;
                case HaggleOutcome.Left:
                    FinishCustomer(dealt: false);
                    break;
                case HaggleOutcome.Exposed:
                    ExposeFake(haggle);
                    break;
            }
            return result;
        }

        /// <summary>把赝品珍品卖给顾客时，对方验货是否识破。识破概率由顾客阶级决定（拾荒者看不出来）。</summary>
        private bool IsCaughtSellingFake(HaggleSession haggle)
        {
            if (!haggle.CustomerIsBuying || !haggle.Item.IsTreasure || !haggle.Item.IsFake) return false;

            float chance = Rules.FakeDetectChance(haggle.Customer.Class);
            if (chance <= 0f) return false;
            return chance >= 1f || _rng.Chance(chance);
        }

        /// <summary>败露：货被没收、钱一分没拿到，当天立即打烊，之后拘留 JailDays 天。</summary>
        private void ExposeFake(HaggleSession haggle)
        {
            var customer = haggle.Customer;
            var item = haggle.Item;

            Inventory.Remove(item);
            Today.ExposedItem = item;
            Today.ExposedBy = customer;
            Today.CustomersServed++;
            JailDaysRemaining = Rules.JailDays;

            ActiveHaggle = null;
            CurrentCustomer = null;

            Events.Publish(new InventoryChangedEvent(Inventory.Count));
            Events.Publish(new FakeExposedEvent(customer, item, Rules.JailDays));
            Events.Publish(new CustomerLeftEvent(customer, dealt: false));
            CloseShop();
        }

        private void ExecuteDeal(HaggleSession haggle, int price)
        {
            var item = haggle.Item;
            int profit = 0;

            if (haggle.CustomerIsBuying)
            {
                Inventory.Remove(item);
                ChangeMoney(price);
                profit = price - item.CostBasis;
                Today.Revenue += price;
                Today.GrossProfit += profit;
            }
            else
            {
                ChangeMoney(-price);
                item.CostBasis = price;
                Inventory.Add(item);
                Today.Spent += price;
            }

            Today.Deals++;
            Events.Publish(new InventoryChangedEvent(Inventory.Count));
            Events.Publish(new DealClosedEvent(haggle.Customer, item, price, profit));
        }

        private void FinishCustomer(bool dealt)
        {
            var customer = CurrentCustomer;
            ActiveHaggle = null;
            CurrentCustomer = null;
            SetMinutes(MinutesLeft - Rules.ServeBaseMinutes);
            Today.CustomersServed++;

            Events.Publish(new CustomerLeftEvent(customer, dealt));
            AdvanceToNextCustomer();
        }

        private void AdvanceToNextCustomer()
        {
            if (_customerQueue.Count == 0 || MinutesLeft <= 0)
            {
                CloseShop();
                return;
            }

            CurrentCustomer = _customerQueue.Dequeue();
            Events.Publish(new CustomerArrivedEvent(CurrentCustomer));
        }

        // ================= 晚上：结算 =================

        private void CloseShop()
        {
            Today.CustomersMissed = _customerQueue.Count;
            _customerQueue.Clear();

            if (!SettleDay()) SetPhase(DayPhase.Evening);
        }

        /// <summary>交房租、记账、判定胜负。返回 true 表示游戏已结束。</summary>
        private bool SettleDay()
        {
            if (Money >= Rules.DailyRent)
            {
                ChangeMoney(-Rules.DailyRent);
                Today.RentPaid = Rules.DailyRent;
                MissedRentStreak = 0;
            }
            else
            {
                Today.RentMissed = true;
                MissedRentStreak++;
            }

            Today.EndMoney = Money;
            _history.Add(Today);
            Events.Publish(new DayEndedEvent(Today));

            if (MissedRentStreak >= Rules.MaxMissedRentDays) EndGame(GameResult.Bankrupt);
            else if (Day >= Rules.TotalDays) EndGame(Money >= Rules.TargetMoney ? GameResult.Won : GameResult.TargetMissed);
            else return false;
            return true;
        }

        /// <summary>
        /// 进入下一天的早上。如果正在拘留，先把拘留的天数一口气快进完：每天行情照常变化、房租照交，
        /// 每天都会发 DayEndedEvent（Report.Jailed = true）；期间破产或到期则直接结束游戏。
        /// </summary>
        public void StartNextDay()
        {
            if (Phase != DayPhase.Evening) return;

            while (JailDaysRemaining > 0)
            {
                JailDaysRemaining--;
                BeginNewDay();
                Today.Jailed = true;
                if (SettleDay())
                {
                    JailDaysRemaining = 0;
                    return;
                }
            }

            BeginNewDay();
            SetPhase(DayPhase.Morning);
        }

        private void BeginNewDay()
        {
            Day++;
            Market.AdvanceDay(_rng);
            // TODO: 在这里触发每日随机事件（行情冲击、特殊顾客等），由事件节点编辑器配置
            Today = new DayReport(Day, Money);
        }

        private void EndGame(GameResult result)
        {
            Result = result;
            SetPhase(DayPhase.GameOver);
            Events.Publish(new GameOverEvent(result, Money));
        }

        // ================= 存档 =================

        /// <summary>只有打烊后（结算界面）和游戏结束时才能存档：此时没有顾客、没有砍价，状态最简单。</summary>
        public bool CanSnapshot => Phase == DayPhase.Evening || Phase == DayPhase.GameOver;

        /// <summary>拍一张当前状态的快照（深拷贝，之后继续玩不会影响它）。</summary>
        public SessionSnapshot CreateSnapshot()
        {
            if (!CanSnapshot) throw new InvalidOperationException($"只能在打烊后或游戏结束时存档，当前阶段：{Phase}");

            var s = new SessionSnapshot
            {
                Seed = Seed,
                RngState = _rng.State,
                Day = Day,
                Phase = Phase,
                Result = Result,
                Money = Money,
                MissedRentStreak = MissedRentStreak,
                JailDaysRemaining = JailDaysRemaining,
                NextItemId = _itemFactory.NextId,
                NextCustomerId = _customerGenerator.NextId,
            };
            foreach (var item in Inventory.Items) s.Inventory.Add(_itemFactory.ToSnapshot(item));
            s.Market.AddRange(Market.CreateSnapshot());
            foreach (var r in _history) s.History.Add(ToSnapshot(r));
            return s;
        }

        /// <summary>
        /// 从快照恢复一局游戏。配置（content）取当前数据库，所以策划调过的规则会立即生效；
        /// 存档里的物品在配置中找不到、版本不兼容等情况抛 <see cref="SnapshotException"/>。
        /// </summary>
        public static GameSession Restore(GameContent content, SessionSnapshot s)
        {
            if (s == null) throw new SnapshotException("存档内容为空");
            if (s.Version > SessionSnapshot.CurrentVersion)
                throw new SnapshotException($"存档来自更新的版本（格式 {s.Version}），当前只支持到 {SessionSnapshot.CurrentVersion}");
            if (s.Phase != DayPhase.Evening && s.Phase != DayPhase.GameOver)
                throw new SnapshotException($"存档阶段异常：{s.Phase}");

            var session = new GameSession(content, s.Seed);
            session._rng.State = s.RngState;
            session.Day = Math.Max(1, s.Day);
            session.Result = s.Result;
            session.Money = s.Money;
            session.MissedRentStreak = Math.Max(0, s.MissedRentStreak);
            session.JailDaysRemaining = Math.Max(0, s.JailDaysRemaining);
            session._itemFactory.NextId = s.NextItemId;
            session._customerGenerator.NextId = s.NextCustomerId;
            session.Market.Restore(s.Market);

            foreach (var item in s.Inventory ?? new List<ItemSnapshot>())
            {
                if (!session.Inventory.Add(session._itemFactory.FromSnapshot(item, content)))
                    throw new SnapshotException($"存档里的物品数超过了当前仓库容量 {content.Rules.InventoryCapacity}");
            }

            foreach (var r in s.History ?? new List<DayReportSnapshot>()) session._history.Add(session.FromSnapshot(r));
            session.Today = session._history.Count > 0 ? session._history[session._history.Count - 1] : new DayReport(session.Day, session.Money);

            // 直接赋值，不发事件：调用方拿到会话后由表现层整体刷新
            session.Phase = s.Phase;
            return session;
        }

        private DayReportSnapshot ToSnapshot(DayReport r)
        {
            var s = new DayReportSnapshot
            {
                Day = r.Day, StartMoney = r.StartMoney, EndMoney = r.EndMoney, Revenue = r.Revenue, Spent = r.Spent,
                GrossProfit = r.GrossProfit, RentPaid = r.RentPaid, RentMissed = r.RentMissed, Deals = r.Deals,
                CustomersServed = r.CustomersServed, CustomersMissed = r.CustomersMissed, Jailed = r.Jailed,
                HasExposed = r.ExposedItem != null,
            };
            if (r.ExposedItem != null)
            {
                s.ExposedItem = _itemFactory.ToSnapshot(r.ExposedItem);
                s.ExposedByArchetypeId = r.ExposedBy?.Archetype?.Id;
            }
            return s;
        }

        private DayReport FromSnapshot(DayReportSnapshot s)
        {
            var r = new DayReport(s.Day, s.StartMoney)
            {
                EndMoney = s.EndMoney, Revenue = s.Revenue, Spent = s.Spent, GrossProfit = s.GrossProfit,
                RentPaid = s.RentPaid, RentMissed = s.RentMissed, Deals = s.Deals,
                CustomersServed = s.CustomersServed, CustomersMissed = s.CustomersMissed, Jailed = s.Jailed,
            };
            if (s.HasExposed && s.ExposedItem != null)
            {
                r.ExposedItem = _itemFactory.FromSnapshot(s.ExposedItem, Content);
                // 只需要阶级和名字用于显示；模板被删了就用一个占位顾客
                var archetype = FindArchetype(s.ExposedByArchetypeId)
                                ?? new CustomerArchetype { Id = s.ExposedByArchetypeId, DisplayName = "某位顾客", Class = SocialClass.Official };
                r.ExposedBy = new Customer { Archetype = archetype, Intent = CustomerIntent.Buy };
            }
            return r;
        }

        private CustomerArchetype FindArchetype(string id)
        {
            if (id == null) return null;
            foreach (var a in Content.Archetypes)
                if (a.Id == id) return a;
            return null;
        }

        // ================= 工具方法 =================

        private void SetPhase(DayPhase phase)
        {
            Phase = phase;
            Events.Publish(new PhaseChangedEvent(Day, phase));
        }

        private void SetMinutes(int minutes)
        {
            minutes = Math.Max(0, minutes);
            if (minutes == MinutesLeft) return;
            MinutesLeft = minutes;
            Events.Publish(new TimeChangedEvent(MinutesLeft, Rules.MinutesPerDay));
        }

        private void ChangeMoney(int delta)
        {
            if (delta == 0) return;
            int old = Money;
            Money += delta;
            Events.Publish(new MoneyChangedEvent(old, Money));
        }
    }
}
