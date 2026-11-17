using System;
using Pawnshop.Core;
using Pawnshop.Data;
using UnityEngine;

namespace Pawnshop.Runtime
{
    /// <summary>
    /// 场景入口：从数据库构建配置并创建一局 GameSession。表现层组件通过 <see cref="SessionStarted"/> 获取会话。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        [SerializeField] private GameDatabaseSO database;

        [Tooltip("勾选后每局使用随机种子，否则使用下方固定种子（方便复现问题）")]
        [SerializeField] private bool useRandomSeed = true;
        [SerializeField] private int fixedSeed = 12345;

        public GameDatabaseSO Database => database;
        public GameSession Session { get; private set; }

        /// <summary>每次开新局时触发（包括重新开始）。</summary>
        public event Action<GameSession> SessionStarted;

        private void Awake()
        {
            StartNewGame();
        }

        public void StartNewGame()
        {
            if (database == null)
            {
                Debug.LogError("GameBootstrap 没有指定 GameDatabase，请先运行菜单 Pawnshop/生成示例数据并搭建调试场景", this);
                return;
            }

            var errors = database.Validate();
            if (errors.Count > 0)
            {
                Debug.LogError("配置校验失败：\n" + string.Join("\n", errors), database);
                return;
            }

            int seed = useRandomSeed ? Environment.TickCount : fixedSeed;
            Session = new GameSession(database.BuildContent(), seed);
            Debug.Log($"新的一局开始，种子 = {seed}");
            SessionStarted?.Invoke(Session);
        }
    }
}
