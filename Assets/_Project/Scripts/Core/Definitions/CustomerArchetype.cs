using System.Collections.Generic;

namespace Pawnshop.Core
{
    /// <summary>顾客模板：同一模板生成的顾客在区间内随机取值。</summary>
    public sealed class CustomerArchetype
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }

        /// <summary>出现权重。</summary>
        public float SpawnWeight { get; set; } = 1f;

        /// <summary>来买东西的概率，否则是来卖东西。</summary>
        public float BuyChance { get; set; } = 0.5f;

        public List<ItemCategory> PreferredCategories { get; set; } = new List<ItemCategory>();

        public int BudgetMin { get; set; }
        public int BudgetMax { get; set; }

        /// <summary>贪婪度 0~1：越高砍价越狠。</summary>
        public float GreedMin { get; set; }
        public float GreedMax { get; set; }

        /// <summary>初始耐心，被离谱的出价消耗，耗尽就走人。</summary>
        public float PatienceMin { get; set; } = 0.5f;
        public float PatienceMax { get; set; } = 1f;

        /// <summary>眼力 0~1：越高对物品估值越准，越不容易被赝品骗。</summary>
        public float Expertise { get; set; } = 0.5f;
    }
}
