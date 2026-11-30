using System;
using System.Collections.Generic;
using System.Linq;

namespace Pawnshop.Core
{
    /// <summary>一局游戏用到的全部配置数据。由 Data 层（ScriptableObject）构建，Core 层只读。</summary>
    public sealed class GameContent
    {
        private readonly Dictionary<string, ItemDefinition> _itemById = new Dictionary<string, ItemDefinition>();

        public GameRules Rules { get; }
        public IReadOnlyList<ItemDefinition> Items { get; }
        public IReadOnlyList<CustomerArchetype> Archetypes { get; }
        public IReadOnlyList<IncidentDefinition> Incidents { get; }

        public GameContent(GameRules rules, IEnumerable<ItemDefinition> items, IEnumerable<CustomerArchetype> archetypes,
            IEnumerable<IncidentDefinition> incidents = null)
        {
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            Items = (items ?? Enumerable.Empty<ItemDefinition>()).ToList();
            Archetypes = (archetypes ?? Enumerable.Empty<CustomerArchetype>()).ToList();
            Incidents = (incidents ?? Enumerable.Empty<IncidentDefinition>()).ToList();

            foreach (var item in Items)
            {
                if (item?.Id != null && !_itemById.ContainsKey(item.Id)) _itemById.Add(item.Id, item);
            }
        }

        public ItemDefinition FindItem(string id) =>
            id != null && _itemById.TryGetValue(id, out var item) ? item : null;

        /// <summary>检查配置错误，返回空列表表示通过。编辑器校验工具和 GameSession 构造时都会调用。</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();

            if (Rules.TotalDays <= 0) errors.Add("规则：总天数必须大于 0");
            if (Rules.CustomersPerDayMin < 1) errors.Add("规则：每日客人数下限至少为 1");
            if (Rules.CustomersPerDayMax < Rules.CustomersPerDayMin) errors.Add("规则：每日客人数上限小于下限");
            if (Rules.InventoryCapacity <= 0) errors.Add("规则：仓库容量必须大于 0");
            if (Rules.AppraisePatienceCost < 0f) errors.Add("规则：鉴定消耗的耐心不能为负");
            if (Rules.AppraiseFailuresBeforeLeaving < 1) errors.Add("规则：鉴定失手几次客人离开，至少为 1");
            if (Rules.ReputationPenaltyCustomers < 0) errors.Add("规则：声誉下降少来的客人数不能为负");
            for (int level = 1; level <= GameRules.MaxToolLevel; level++)
            {
                if (Rules.ToolPrice(level) < 0) errors.Add($"规则：第 {level} 档鉴定工具价格不能为负");
                float cut = Rules.ToolDifficultyCut(level);
                if (cut < 0f || cut > 1f) errors.Add($"规则：第 {level} 档鉴定工具的难度降低比例应在 [0, 1]");
            }
            if (Rules.PromotionPrice < 0) errors.Add("规则：店铺推广价格不能为负");
            if (Rules.PromotionMinCustomers < 0 || Rules.PromotionMaxCustomers < Rules.PromotionMinCustomers)
                errors.Add("规则：店铺推广增加的客人数范围不对");
            if (Rules.MaxMissedRentDays <= 0) errors.Add("规则：最大欠租天数必须大于 0");

            if (Items.Count == 0) errors.Add("没有任何商品");
            if (Archetypes.Count == 0) errors.Add("没有任何顾客模板");

            var seenIds = new HashSet<string>();
            foreach (var item in Items)
            {
                if (item == null) { errors.Add("商品列表中有空引用"); continue; }
                string label = $"商品 [{item.Id}] {item.DisplayName}";
                if (string.IsNullOrWhiteSpace(item.Id)) errors.Add($"{label}：Id 为空");
                else if (!seenIds.Add(item.Id)) errors.Add($"{label}：Id 重复");
                if (item.BasePrice <= 0) errors.Add($"{label}：基础价必须大于 0");
                if (item.Volatility < 0f) errors.Add($"{label}：波动率不能为负");
                if (item.FakeChance < 0f || item.FakeChance > 1f) errors.Add($"{label}：赝品概率应在 0~1");
                if (item.Rarity < 1) errors.Add($"{label}：稀有度至少为 1");
                if (item.FakeValueFactor <= 0f || item.FakeValueFactor > 1f) errors.Add($"{label}：赝品价值系数应在 (0, 1]");
                if (item.AppraiseDifficulty < 0f || item.AppraiseDifficulty >= 1f) errors.Add($"{label}：鉴定难度应在 [0, 1)");
                if (!string.IsNullOrEmpty(item.SpecialBuyerId))
                {
                    if (item.SpecialBuyerPrice <= 0) errors.Add($"{label}：指定了买家，但买家出价不大于 0");
                    if (!Archetypes.Any(a => a != null && a.Id == item.SpecialBuyerId))
                        errors.Add($"{label}：指定的买家 [{item.SpecialBuyerId}] 不存在");
                }
            }

            if (Rules.JailDays < 0) errors.Add("规则：拘留天数不能为负");

            foreach (var a in Archetypes)
            {
                if (a == null) { errors.Add("顾客模板列表中有空引用"); continue; }
                string label = $"顾客 [{a.Id}] {a.DisplayName}";
                if (a.BudgetMin > a.BudgetMax) errors.Add($"{label}：预算下限大于上限");
                if (a.GreedMin > a.GreedMax) errors.Add($"{label}：贪婪度下限大于上限");
                if (a.PatienceMin > a.PatienceMax) errors.Add($"{label}：耐心下限大于上限");
                if (a.PatienceMin <= 0f) errors.Add($"{label}：耐心必须大于 0");
                if (a.TreasureOfferChance < 0f || a.TreasureOfferChance > 1f) errors.Add($"{label}：拿出珍品的概率应在 0~1");
                if (a.FakeChanceFactor < 0f) errors.Add($"{label}：赝品率系数不能为负");
                if (a.TreasureOfferChance > 0f && !Items.Any(i => i != null && i.IsTreasure))
                    errors.Add($"{label}：会拿出珍品，但没有任何珍品");
                if (a.PreferredCategories == null || a.PreferredCategories.Count == 0)
                    errors.Add($"{label}：没有偏好类别");
                else if (!a.PreferredCategories.Any(c => Items.Any(i => i != null && i.Category == c)))
                    errors.Add($"{label}：偏好类别下没有任何商品");
                if (a.FixedDay < 0) errors.Add($"{label}：固定登场天数不能为负");
                if (a.WantsFoodOnly && !Items.Any(i => i != null && i.IsFood && !i.IsUnique))
                    errors.Add($"{label}：只要食物，但没有任何食物类商品");
                if (!string.IsNullOrEmpty(a.FreeFoodRewardItemId) && FindItem(a.FreeFoodRewardItemId) == null)
                    errors.Add($"{label}：回礼物品 [{a.FreeFoodRewardItemId}] 不存在");
            }
            if (!Archetypes.Any(a => a != null && !a.IsScripted)) errors.Add("没有可以随机出现的普通顾客（全是剧情来客）");

            if (Rules.IncidentChancePerDay < 0f || Rules.IncidentChancePerDay > 1f) errors.Add("规则：每日事件概率应在 0~1");
            var incidentIds = new HashSet<string>();
            foreach (var incident in Incidents)
            {
                if (incident == null) { errors.Add("事件列表中有空引用"); continue; }
                if (incident.Id != null && !incidentIds.Add(incident.Id)) errors.Add($"事件 [{incident.Id}]：Id 重复");
                errors.AddRange(incident.Validate(FindItem));
            }

            return errors;
        }
    }
}
