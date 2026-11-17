namespace Pawnshop.Core
{
    public enum ItemCategory
    {
        Supplies, // 补给
        Weapon,   // 武器
        Tech,     // 科技
        Medical,  // 医疗
        Relic,    // 古物
    }

    /// <summary>商品的静态定义（配置数据），运行时的具体物品见 <see cref="ItemInstance"/>。</summary>
    public sealed class ItemDefinition
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public ItemCategory Category { get; set; }

        /// <summary>基础市价，每日行情在此基础上波动。</summary>
        public int BasePrice { get; set; }

        /// <summary>每日价格波动的标准差（相对值，0.1 = ±10% 左右）。</summary>
        public float Volatility { get; set; }

        /// <summary>顾客拿来卖的同类物品中赝品的概率。</summary>
        public float FakeChance { get; set; }

        /// <summary>稀有度 1~5，越稀有顾客越少拿来卖。</summary>
        public int Rarity { get; set; } = 1;
    }
}
