using System;
using Pawnshop.Core;
using Pawnshop.Data;
using Pawnshop.Runtime.Save;
using UnityEngine;

namespace Pawnshop.Runtime
{
    /// <summary>
    /// 场景入口：管理对局的生命周期（开新局、读档、回主菜单）和自动存档。
    /// 表现层通过 <see cref="SessionStarted"/> / <see cref="SessionEnded"/> 得知对局的开始和结束。
    ///
    /// 存档规则：一局一个存档位；每天打烊（进入结算）和游戏结束时自动覆盖保存，不能手动存档。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        [SerializeField] private GameDatabaseSO database;

        [Tooltip("勾选后每局使用随机种子，否则使用下方固定种子（方便复现问题）")]
        [SerializeField] private bool useRandomSeed = true;
        [SerializeField] private int fixedSeed = 12345;

        [Tooltip("勾选后进入 Play 直接开一局，不经过主菜单（只有调试界面的场景用）")]
        [SerializeField] private bool startGameOnAwake;

        private string _slotId;
        private string _slotCreatedAt;

        public GameDatabaseSO Database => database;
        public GameSession Session { get; private set; }

        /// <summary>当前对局对应的存档位 Id。</summary>
        public string SlotId => _slotId;

        /// <summary>开新局或读档后触发。</summary>
        public event Action<GameSession> SessionStarted;

        /// <summary>回到主菜单（对局被丢弃）时触发。</summary>
        public event Action SessionEnded;

        /// <summary>自动存档成功 / 失败（参数为错误信息）。</summary>
        public event Action<SaveFile> AutoSaved;
        public event Action<string> AutoSaveFailed;

        private void Awake()
        {
            if (startGameOnAwake) StartNewGame();
        }

        // ================= 对局生命周期 =================

        public bool StartNewGame()
        {
            if (!TryBuildContent(out var content)) return false;

            int seed = useRandomSeed ? Environment.TickCount : fixedSeed;
            Begin(new GameSession(content, seed), SaveSystem.NewSlotId(), SaveFile.Now());
            Debug.Log($"新的一局开始，种子 = {seed}，存档位 {_slotId}");
            return true;
        }

        /// <summary>读档。失败时返回 false 并给出给玩家看的原因，当前状态不变。</summary>
        public bool LoadGame(SaveFile file, out string error)
        {
            error = null;
            if (file == null || file.Session == null) { error = "存档内容为空"; return false; }
            if (file.IsFinished) { error = "这局游戏已经结束了"; return false; }
            if (!TryBuildContent(out var content)) { error = "游戏数据有误，看 Console"; return false; }

            GameSession session;
            try
            {
                session = GameSession.Restore(content, file.Session);
            }
            catch (SnapshotException e)
            {
                error = e.Message;
                return false;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                error = "读取存档时出错：" + e.Message;
                return false;
            }

            Begin(session, file.SlotId, file.CreatedAt);
            Debug.Log($"读取存档 {file.SlotId}：第 {session.Day} 天，资金 {session.Money}");
            return true;
        }

        /// <summary>放弃当前对局回到主菜单。上次自动存档之后的进度会丢失。</summary>
        public void ReturnToMenu()
        {
            if (Session == null) return;
            DetachSession();
            SessionEnded?.Invoke();
        }

        private void Begin(GameSession session, string slotId, string createdAt)
        {
            DetachSession();
            Session = session;
            _slotId = slotId;
            _slotCreatedAt = createdAt;
            // 先于表现层订阅：每天结算界面出现之前，存档已经写好了
            Session.Events.Subscribe<PhaseChangedEvent>(OnPhaseChanged);
            Session.Events.Subscribe<ShopUpgradedEvent>(OnShopUpgraded);
            SessionStarted?.Invoke(Session);
        }

        private void DetachSession()
        {
            if (Session != null)
            {
                Session.Events.Unsubscribe<PhaseChangedEvent>(OnPhaseChanged);
                Session.Events.Unsubscribe<ShopUpgradedEvent>(OnShopUpgraded);
            }
            Session = null;
            _slotId = null;
            _slotCreatedAt = null;
        }

        private bool TryBuildContent(out GameContent content)
        {
            content = null;
            if (database == null)
            {
                Debug.LogError("GameBootstrap 没有指定 GameDatabase，请先运行菜单 Pawnshop/生成示例数据并搭建调试场景", this);
                return false;
            }

            var errors = database.Validate();
            if (errors.Count > 0)
            {
                Debug.LogError("配置校验失败：\n" + string.Join("\n", errors), database);
                return false;
            }

            content = database.BuildContent();
            return true;
        }

        // ================= 自动存档 =================

        private void OnPhaseChanged(PhaseChangedEvent e)
        {
            if (e.Phase == DayPhase.Evening || e.Phase == DayPhase.GameOver) AutoSave();
        }

        /// <summary>晚上升级店铺花了钱，重新存一次，免得退出后读档又回到没升级的时候。</summary>
        private void OnShopUpgraded(ShopUpgradedEvent e) => AutoSave();

        private void AutoSave()
        {
            if (Session == null || !Session.CanSnapshot || string.IsNullOrEmpty(_slotId)) return;
            try
            {
                var file = SaveSystem.Capture(Session, _slotId, _slotCreatedAt);
                SaveSystem.Write(file);
                AutoSaved?.Invoke(file);
            }
            catch (Exception e)
            {
                // 存档失败不能打断游戏，提示玩家即可
                Debug.LogException(e);
                AutoSaveFailed?.Invoke(e.Message);
            }
        }
    }
}
