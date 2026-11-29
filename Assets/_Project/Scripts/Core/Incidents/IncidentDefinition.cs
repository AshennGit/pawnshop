using System;
using System.Collections.Generic;

namespace Pawnshop.Core
{
    // 每日随机事件（Incident）：一张由节点和连线组成的有向图，在编辑器里用 GraphView 节点编辑器配置。
    // 叫 Incident 而不是 Event，是为了和 EventBus 的「程序事件」区分开。
    //
    // 运行规则：从 Start 出发沿连线自动执行，遇到 Dialogue（对话）节点停下来等玩家选择；
    // Condition / Effect 节点自动执行；走到 End 或者空连线时事件结束。

    public enum IncidentNodeType
    {
        Start,     // 入口，每张图有且只有一个
        Dialogue,  // 显示一段话，每个输出口是一个选项；没有输出口时只有一个「继续」
        Condition, // 判断条件：输出口 0 = 是，1 = 否
        Effect,    // 产生效果，然后走输出口 0
        End,
    }

    public enum IncidentCondition
    {
        MoneyAtLeast,     // 资金 ≥ Value
        DayAtLeast,       // 天数 ≥ Value
        HasCategory,      // 仓库里有 Category 类的物品
        InventoryAtLeast, // 仓库物品数 ≥ Value
        HasTreasure,      // 仓库里有珍品
        Chance,           // 随机，概率 = Value（0~1）
    }

    public enum IncidentEffect
    {
        Money,          // 资金 += Amount（为负时最多扣到 0）
        MarketShock,    // Category 类商品行情 × Value（1.3 = 涨 30%）
        GiveItem,       // 获得一件 ItemId；Appraised = 已鉴定的正品，否则真伪不明；入手成本记为 Amount
        LoseItem,       // 随机失去一件 Category 类的物品
        ExtraCustomers, // 今天多来 Amount 位顾客
    }

    /// <summary>节点的一个输出口。Target 为空 = 事件到此结束。</summary>
    [Serializable]
    public sealed class IncidentPort
    {
        public string Label;
        public string Target;

        public IncidentPort Clone() => new IncidentPort { Label = Label, Target = Target };
    }

    /// <summary>
    /// 事件图里的一个节点。不同类型共用一组字段（扁平结构），Unity 的序列化和 JsonUtility 都能直接处理，
    /// 不需要多态序列化（[SerializeReference]），Core 层也就不必依赖 UnityEngine。
    /// </summary>
    [Serializable]
    public sealed class IncidentNode
    {
        public string Id;
        public IncidentNodeType Type;

        // 对话
        public string Speaker;
        public string Text;

        // 条件 / 效果
        public IncidentCondition Condition;
        public IncidentEffect Effect;

        // 参数（含义见上面两个枚举的注释）
        public ItemCategory Category;
        public float Value;
        public int Amount;
        public string ItemId;
        public bool Appraised;

        public List<IncidentPort> Outputs = new List<IncidentPort>();

        public IncidentPort Output(int index) => index >= 0 && index < Outputs.Count ? Outputs[index] : null;

        public IncidentNode Clone()
        {
            var copy = (IncidentNode)MemberwiseClone();
            copy.Outputs = new List<IncidentPort>();
            foreach (var p in Outputs) copy.Outputs.Add(p?.Clone() ?? new IncidentPort());
            return copy;
        }
    }

    /// <summary>一个事件的配置：触发条件 + 节点图。</summary>
    public sealed class IncidentDefinition
    {
        private Dictionary<string, IncidentNode> _byId;

        public string Id;
        public string Title;

        /// <summary>当天满足条件的事件里按权重抽一个。</summary>
        public float Weight = 1f;

        /// <summary>第几天起才可能出现；MaxDay = 0 表示不限。</summary>
        public int MinDay = 2;
        public int MaxDay;

        /// <summary>一局只出现一次。</summary>
        public bool OncePerRun;

        public List<IncidentNode> Nodes = new List<IncidentNode>();

        public bool IsAvailableOn(int day) => day >= MinDay && (MaxDay <= 0 || day <= MaxDay) && Weight > 0f;

        public IncidentNode FindNode(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_byId == null)
            {
                _byId = new Dictionary<string, IncidentNode>();
                foreach (var n in Nodes)
                    if (n?.Id != null && !_byId.ContainsKey(n.Id)) _byId.Add(n.Id, n);
            }
            return _byId.TryGetValue(id, out var node) ? node : null;
        }

        public IncidentNode StartNode
        {
            get
            {
                foreach (var n in Nodes)
                    if (n != null && n.Type == IncidentNodeType.Start) return n;
                return null;
            }
        }

        /// <summary>检查图的结构，返回问题列表（空 = 通过）。编辑器的「校验」按钮和 GameContent.Validate 都用它。</summary>
        public List<string> Validate(Func<string, ItemDefinition> findItem)
        {
            var errors = new List<string>();
            string label = $"事件 [{Id}] {Title}";
            if (string.IsNullOrWhiteSpace(Id)) errors.Add($"{label}：Id 为空");
            if (Weight < 0f) errors.Add($"{label}：权重不能为负");
            if (MaxDay > 0 && MaxDay < MinDay) errors.Add($"{label}：最晚天数小于最早天数");

            int starts = 0;
            var ids = new HashSet<string>();
            foreach (var n in Nodes)
            {
                if (n == null) { errors.Add($"{label}：有空节点"); continue; }
                if (string.IsNullOrEmpty(n.Id) || !ids.Add(n.Id)) errors.Add($"{label}：节点 Id 为空或重复（{n.Id}）");
                if (n.Type == IncidentNodeType.Start) starts++;
            }
            if (starts != 1) errors.Add($"{label}：必须有且只有一个开始节点（现在有 {starts} 个）");

            foreach (var n in Nodes)
            {
                if (n == null) continue;
                string where = $"{label} 的节点 {n.Id}";
                foreach (var p in n.Outputs)
                    if (p != null && !string.IsNullOrEmpty(p.Target) && FindNode(p.Target) == null)
                        errors.Add($"{where}：连向不存在的节点 {p.Target}");

                switch (n.Type)
                {
                    case IncidentNodeType.Dialogue:
                        if (string.IsNullOrWhiteSpace(n.Text)) errors.Add($"{where}：对话内容为空");
                        break;
                    case IncidentNodeType.Condition:
                        if (n.Outputs.Count != 2) errors.Add($"{where}：条件节点需要「是 / 否」两个输出口");
                        if (n.Condition == IncidentCondition.Chance && (n.Value < 0f || n.Value > 1f))
                            errors.Add($"{where}：概率应在 0~1");
                        break;
                    case IncidentNodeType.Effect:
                        if (n.Effect == IncidentEffect.MarketShock && n.Value <= 0f) errors.Add($"{where}：行情系数必须大于 0");
                        if (n.Effect == IncidentEffect.GiveItem && findItem?.Invoke(n.ItemId) == null)
                            errors.Add($"{where}：获得的物品「{n.ItemId}」不存在");
                        if (n.Effect == IncidentEffect.ExtraCustomers && n.Amount < 0) errors.Add($"{where}：顾客数不能为负");
                        break;
                }
            }

            // 自动执行的节点（条件 / 效果）之间不能成环，否则会无限循环；经过对话节点的环是允许的（玩家可以反复选）
            foreach (var n in Nodes)
            {
                if (n == null || n.Type == IncidentNodeType.Dialogue) continue;
                if (HasAutoCycle(n, new HashSet<string>()))
                {
                    errors.Add($"{label}：节点 {n.Id} 处有不经过对话节点的循环，会卡死");
                    break;
                }
            }
            return errors;
        }

        private bool HasAutoCycle(IncidentNode node, HashSet<string> path)
        {
            if (node == null || node.Type == IncidentNodeType.Dialogue || node.Id == null) return false;
            if (!path.Add(node.Id)) return true;
            foreach (var p in node.Outputs)
                if (p != null && HasAutoCycle(FindNode(p.Target), path)) return true;
            path.Remove(node.Id);
            return false;
        }
    }
}
