using System.Collections.Generic;
using System.Linq;
using Pawnshop.Core;
using UnityEngine;

namespace Pawnshop.Data
{
    /// <summary>
    /// 游戏数据库：汇总规则、全部商品和顾客模板，是 Unity 资源世界和 Core 纯逻辑之间的唯一桥梁。
    /// </summary>
    [CreateAssetMenu(menuName = "Pawnshop/游戏数据库", fileName = "GameDatabase")]
    public sealed class GameDatabaseSO : ScriptableObject
    {
        [SerializeField] private GameRules rules = new GameRules();
        [SerializeField] private List<ItemDefinitionSO> items = new List<ItemDefinitionSO>();
        [SerializeField] private List<CustomerArchetypeSO> archetypes = new List<CustomerArchetypeSO>();
        [SerializeField] private List<IncidentGraphSO> incidents = new List<IncidentGraphSO>();

        public GameRules Rules => rules;
        public IReadOnlyList<ItemDefinitionSO> Items => items;
        public IReadOnlyList<CustomerArchetypeSO> Archetypes => archetypes;
        public IReadOnlyList<IncidentGraphSO> Incidents => incidents;

        /// <summary>构建一份 Core 层可用的配置快照。规则会被复制，运行时修改资源不会影响进行中的对局。</summary>
        public GameContent BuildContent() => new GameContent(
            rules.Clone(),
            items.Where(i => i != null).Select(i => i.ToDefinition()),
            archetypes.Where(a => a != null).Select(a => a.ToArchetype()),
            incidents.Where(e => e != null).Select(e => e.ToDefinition()));

        public ItemDefinitionSO FindItemAsset(string id) => items.FirstOrDefault(i => i != null && i.Id == id);

        public CustomerArchetypeSO FindArchetypeAsset(string id) => archetypes.FirstOrDefault(a => a != null && a.Id == id);

        /// <summary>返回所有配置错误（空列表表示通过）。</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            if (items.Any(i => i == null)) errors.Add("商品列表中有丢失的引用（Missing）");
            if (archetypes.Any(a => a == null)) errors.Add("顾客模板列表中有丢失的引用（Missing）");
            if (incidents.Any(e => e == null)) errors.Add("事件列表中有丢失的引用（Missing）");
            errors.AddRange(BuildContent().Validate());
            return errors;
        }

        [ContextMenu("校验配置")]
        private void ValidateFromContextMenu()
        {
            var errors = Validate();
            if (errors.Count == 0) Debug.Log($"[{name}] 配置校验通过", this);
            else Debug.LogError($"[{name}] 发现 {errors.Count} 个问题：\n" + string.Join("\n", errors), this);
        }
    }
}
