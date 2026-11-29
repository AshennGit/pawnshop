using System.Collections.Generic;
using Pawnshop.Core;
using Pawnshop.Runtime.Save;
using UnityEngine;

namespace Pawnshop.Runtime.UI
{
    /// <summary>
    /// UI 入口：
    /// - 没有对局时显示主菜单；开新局 / 读档后隐藏主菜单，创建一组 Presenter 把 View 和 GameSession 连起来；
    /// - 对局中按阶段切换界面；回主菜单时解除全部绑定。
    /// 本身不含任何游戏逻辑。
    /// </summary>
    public sealed class GameUIRoot : MonoBehaviour
    {
        [Tooltip("留空时自动在场景中查找")]
        [SerializeField] private GameBootstrap bootstrap;

        [Header("主菜单")]
        [Tooltip("留空 = 旧版界面，没有主菜单，进入 Play 直接开一局")]
        [SerializeField] private MainMenuView mainMenu;
        [Tooltip("对局界面的根节点（顶栏 + 主区域 + 侧栏），主菜单显示时隐藏")]
        [SerializeField] private GameObject gameRoot;

        [Header("View")]
        [SerializeField] private HudView hud;
        [SerializeField] private MarketView market;
        [SerializeField] private CounterView counter;
        [SerializeField] private ReportView report;
        [SerializeField] private InventoryView inventory;
        [SerializeField] private LogView log;
        [Tooltip("早上的事件弹窗；旧版界面没有时，事件只写进日志并自动选第一个选项")]
        [SerializeField] private IncidentView incident;

        [Tooltip("按 ItemCategory 枚举顺序：补给、武器、科技、医疗、古物")]
        [SerializeField] private Sprite[] categoryIcons = new Sprite[5];

        private readonly List<Presenter> _presenters = new List<Presenter>();
        private MainMenuPresenter _menuPresenter;
        private GameSession _session;

        private void Awake()
        {
            if (bootstrap == null) bootstrap = FindObjectOfType<GameBootstrap>();
            if (mainMenu != null && bootstrap != null) _menuPresenter = new MainMenuPresenter(mainMenu, bootstrap);
        }

        private void OnEnable()
        {
            if (bootstrap == null) return;
            bootstrap.SessionStarted += Bind;
            bootstrap.SessionEnded += OnSessionEnded;
            bootstrap.AutoSaved += OnAutoSaved;
            bootstrap.AutoSaveFailed += OnAutoSaveFailed;
        }

        private void Start()
        {
            if (bootstrap == null)
            {
                Debug.LogError("场景中没有 GameBootstrap，界面无法工作。", this);
                return;
            }

            if (bootstrap.Session != null) { if (bootstrap.Session != _session) Bind(bootstrap.Session); }
            else if (mainMenu != null) ShowMenu();
            else bootstrap.StartNewGame(); // 旧版界面没有主菜单
        }

        private void OnDisable()
        {
            if (bootstrap != null)
            {
                bootstrap.SessionStarted -= Bind;
                bootstrap.SessionEnded -= OnSessionEnded;
                bootstrap.AutoSaved -= OnAutoSaved;
                bootstrap.AutoSaveFailed -= OnAutoSaveFailed;
            }
            Unbind();
        }

        private void OnDestroy() => _menuPresenter?.Dispose();

        // ---------------- 主菜单 / 对局切换 ----------------

        private void ShowMenu(string message = null, Color? color = null)
        {
            if (gameRoot != null) gameRoot.SetActive(false);
            mainMenu.Show(true);
            if (MusicPlayer.Instance != null) MusicPlayer.Instance.Resume(); // 背景音乐只在主菜单播放
            _menuPresenter.OnShown(message, color);
        }

        private void OnSessionEnded()
        {
            Unbind();
            if (mainMenu != null) ShowMenu("已回到主菜单，进度保留到上次自动存档");
        }

        private void Bind(GameSession session)
        {
            Unbind();
            _session = session;

            // 先激活对局界面再绑定，保证各 View 的 Awake 已执行
            if (mainMenu != null) mainMenu.Show(false);
            if (MusicPlayer.Instance != null) MusicPlayer.Instance.Pause();
            if (gameRoot != null) gameRoot.SetActive(true);
            log.Clear();

            var context = new UIContext(session, bootstrap.Database, categoryIcons, log.Append, bootstrap.ReturnToMenu);
            _presenters.Add(new LogPresenter(context));
            _presenters.Add(new HudPresenter(context, hud));
            _presenters.Add(new MarketPresenter(context, market));
            _presenters.Add(new CounterPresenter(context, counter));
            _presenters.Add(new ReportPresenter(context, report));
            _presenters.Add(new InventoryPresenter(context, inventory));
            if (incident != null) _presenters.Add(new IncidentPresenter(context, incident));
            else _presenters.Add(new AutoIncidentPresenter(context));

            session.Events.Subscribe<PhaseChangedEvent>(OnPhaseChanged);
            ShowScreen(session.Phase);
        }

        private void Unbind()
        {
            foreach (var p in _presenters) p.Dispose();
            _presenters.Clear();
            if (_session != null) _session.Events.Unsubscribe<PhaseChangedEvent>(OnPhaseChanged);
            _session = null;
        }

        private void OnPhaseChanged(PhaseChangedEvent e) => ShowScreen(e.Phase);

        private void ShowScreen(DayPhase phase)
        {
            market.gameObject.SetActive(phase == DayPhase.Morning);
            counter.gameObject.SetActive(phase == DayPhase.Business);
            report.gameObject.SetActive(phase == DayPhase.Evening || phase == DayPhase.GameOver);
        }

        // ---------------- 自动存档提示 ----------------

        private void OnAutoSaved(SaveFile file)
        {
            if (_session == null) return;
            log.Append($"<color={UIColors.Tag(UIColors.Dim)}>已自动存档（第 {file.Day} 天）</color>");
        }

        private void OnAutoSaveFailed(string error)
        {
            if (_session == null) return;
            log.Append($"<color={UIColors.Tag(UIColors.Danger)}>自动存档失败：{error}</color>");
        }
    }
}
