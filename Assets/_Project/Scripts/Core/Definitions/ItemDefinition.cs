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
        /// <summary>普通商品赝品的价值只有正品的这个比例。</summary>
        public const float DefaultFakeValueFactor = 0.15f;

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

        /// <summary>
        /// 珍品：批发市场不卖，只能从商人手里收；卖家和买家都按正品开价（真伪是隐藏标签），
        /// 假货卖给能识破的阶级会败露并被拘留。
        /// </summary>
        public bool IsTreasure { get; set; }

        /// <summary>赝品价值 = 正品市价 × 该系数。珍品可以设得很低，让真假价差达到好几倍。</summary>
        public float FakeValueFactor { get; set; } = DefaultFakeValueFactor;

        /// <summary>鉴定难度 0~1：每次鉴定的成功率 = 1 − 难度。失败只消耗时间，可以再试。</summary>
        public float AppraiseDifficulty { get; set; }

        /// <summary>食物（饥饿的来客只要这类东西）。</summary>
        public bool IsFood { get; set; }

        /// <summary>独一份：批发市场不卖、也不会有顾客拿来卖，只能通过剧情拿到。</summary>
        public bool IsUnique { get; set; }

        /// <summary>提示框底部的一行小字；留空时显示默认的鉴定提示。</summary>
        public string Flavor { get; set; } = "";

        /// <summary>
        /// 指定买家（顾客模板 Id）：这位顾客不管今天想买什么类别都会看这件东西，并且固定出价 <see cref="SpecialBuyerPrice"/>，
        /// 不受预算限制。拿给他看时显示 <see cref="SpecialBuyerLine"/>。
        /// </summary>
        public string SpecialBuyerId { get; set; } = "";
        public int SpecialBuyerPrice { get; set; }
        public string SpecialBuyerLine { get; set; } = "";

        public bool IsSpecialBuyer(CustomerArchetype archetype) =>
            archetype != null && SpecialBuyerPrice > 0 && !string.IsNullOrEmpty(SpecialBuyerId) && archetype.Id == SpecialBuyerId;

        /// <summary>赝品的参考价（按标准品质）。</summary>
        public int FakeReferencePrice(Market market) =>
            System.Math.Max(1, MathUtil.RoundToInt(market.GetPrice(this) * FakeValueFactor));
    }
}
