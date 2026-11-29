using System.Collections.Generic;

namespace Pawnshop.Core
{
    /// <summary>
    /// 一次正在进行的事件：停在某个对话节点等玩家选择。由 <see cref="GameSession"/> 推进，表现层只读。
    /// </summary>
    public sealed class IncidentRun
    {
        /// <summary>对话节点没有输出口时，给玩家的唯一选项。</summary>
        public const string ContinueLabel = "继续";

        private readonly List<IncidentOutcome> _outcomes = new List<IncidentOutcome>();
        private readonly List<string> _choices = new List<string>();

        internal IncidentRun(IncidentDefinition definition)
        {
            Definition = definition;
        }

        public IncidentDefinition Definition { get; }
        public string Title => Definition.Title;

        /// <summary>当前停留的对话节点；为 null 表示事件已经结束。</summary>
        public IncidentNode Current { get; private set; }

        public bool IsFinished => Current == null;

        /// <summary>当前可选的选项文字。</summary>
        public IReadOnlyList<string> Choices => _choices;

        /// <summary>上一次选择之后产生的效果（资金变化、获得的物品……），由表现层翻译成文字。</summary>
        public IReadOnlyList<IncidentOutcome> Outcomes => _outcomes;

        /// <summary>已经走过的对话节点数，防止配置错误导致无限对话（玩家视角下也不会有这么长的事件）。</summary>
        internal int DialogueSteps { get; private set; }

        internal void ClearOutcomes() => _outcomes.Clear();
        internal void AddOutcome(IncidentOutcome outcome) => _outcomes.Add(outcome);

        internal void StopAt(IncidentNode dialogue)
        {
            Current = dialogue;
            DialogueSteps++;
            _choices.Clear();
            if (dialogue.Outputs.Count == 0) _choices.Add(ContinueLabel);
            else
                foreach (var p in dialogue.Outputs)
                    _choices.Add(string.IsNullOrWhiteSpace(p?.Label) ? ContinueLabel : p.Label);
        }

        internal void Finish()
        {
            Current = null;
            _choices.Clear();
        }
    }

    /// <summary>事件效果节点执行后的结果。Core 只给数据，文字由表现层组织（和 DayReport 一样）。</summary>
    public readonly struct IncidentOutcome
    {
        public readonly IncidentEffect Effect;
        public readonly int Amount;
        public readonly float Value;
        public readonly ItemCategory Category;

        /// <summary>获得 / 失去的物品。</summary>
        public readonly ItemInstance Item;

        /// <summary>没能生效：仓库满了拿不下、没有可以失去的物品等。</summary>
        public readonly bool Failed;

        public IncidentOutcome(IncidentEffect effect, int amount = 0, float value = 0f, ItemCategory category = default,
            ItemInstance item = null, bool failed = false)
        {
            Effect = effect; Amount = amount; Value = value; Category = category; Item = item; Failed = failed;
        }
    }
}
