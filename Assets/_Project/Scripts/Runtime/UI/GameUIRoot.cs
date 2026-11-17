using System.Collections.Generic;
using Pawnshop.Core;
using UnityEngine;

namespace Pawnshop.Runtime.UI
{
    /// <summary>
    /// UI 入口：每次开新局时创建一组 Presenter 把 View 和 GameSession 连起来，并按阶段切换界面。
    /// 本身不含任何游戏逻辑。
    /// </summary>
    public sealed class GameUIRoot : MonoBehaviour
    {
        [Tooltip("留空时自动在场景中查找")]
        [SerializeField] private GameBootstrap bootstrap;

        [Header("View")]
        [SerializeField] private HudView hud;
        [SerializeField] private MarketView market;
        [SerializeField] private CounterView counter;
        [SerializeField] private ReportView report;
        [SerializeField] private InventoryView inventory;
        [SerializeField] private LogView log;

        [Tooltip("按 ItemCategory 枚举顺序：补给、武器、科技、医疗、古物")]
        [SerializeField] private Sprite[] categoryIcons = new Sprite[5];

        private readonly List<Presenter> _presenters = new List<Presenter>();
        private GameSession _session;

        private void Awake()
        {
            if (bootstrap == null) bootstrap = FindObjectOfType<GameBootstrap>();
        }

        private void OnEnable()
        {
            if (bootstrap != null) bootstrap.SessionStarted += Bind;
        }

        private void Start()
        {
            if (bootstrap == null)
            {
                Debug.LogError("场景中没有 GameBootstrap，界面无法工作。", this);
                return;
            }
            if (bootstrap.Session != null && bootstrap.Session != _session) Bind(bootstrap.Session);
        }

        private void OnDisable()
        {
            if (bootstrap != null) bootstrap.SessionStarted -= Bind;
            Unbind();
        }

        private void Bind(GameSession session)
        {
            Unbind();
            _session = session;
            log.Clear();

            var context = new UIContext(session, bootstrap.Database, categoryIcons, log.Append, bootstrap.StartNewGame);
            _presenters.Add(new LogPresenter(context));
            _presenters.Add(new HudPresenter(context, hud));
            _presenters.Add(new MarketPresenter(context, market));
            _presenters.Add(new CounterPresenter(context, counter));
            _presenters.Add(new ReportPresenter(context, report));
            _presenters.Add(new InventoryPresenter(context, inventory));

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
    }
}
