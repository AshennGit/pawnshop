using System.Collections.Generic;

namespace Pawnshop.Core
{
    /// <summary>
    /// 顾客所属阶级。阶级是公开信息（看穿着就知道），决定了对珍品的反应：
    /// 能否识破赝品珍品、愿意为正品珍品多付多少钱，见 <see cref="GameRules.FakeDetectChance"/> / <see cref="GameRules.TreasureAppetite"/>。
    /// </summary>
    public enum SocialClass
    {
        Scavenger, // 底层拾荒者
        Merchant,  // 商人
        Official,  // 公务人员
        Tycoon,    // 富豪
    }

    /// <summary>顾客模板：同一模板生成的顾客在区间内随机取值。</summary>
    public sealed class CustomerArchetype
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }

        /// <summary>一句话人设，显示在柜台上。</summary>
        public string Description { get; set; } = "";

        public SocialClass Class { get; set; } = SocialClass.Scavenger;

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

        /// <summary>来卖东西时，拿出珍品的概率。目前只有商人阶级配置了大于 0 的值（珍品只能从商人手里收）。</summary>
        public float TreasureOfferChance { get; set; }

        /// <summary>来卖东西时，赝品概率 = 商品赝品率 × 该系数。黑市中间人之类的货更不干净。</summary>
        public float FakeChanceFactor { get; set; } = 1f;

        // ---------------- 剧情来客（彩蛋 NPC） ----------------

        /// <summary>
        /// 大于 0 = 剧情来客：不参与每天的随机抽取，从第 FixedDay 天起第一个开门营业的日子排在第一位上门，整局只来一次
        /// （那天在拘留所里就顺延到出来后的第一天）。0 = 普通顾客，按 SpawnWeight 随机出现。
        /// </summary>
        public int FixedDay { get; set; }

        /// <summary>到店时说的第一句话，显示在柜台和日志里；留空则显示「想买点××类的东西」。</summary>
        public string Greeting { get; set; } = "";

        /// <summary>只要食物：来买东西时只看 <see cref="ItemDefinition.IsFood"/> 的货。</summary>
        public bool WantsFoodOnly { get; set; }

        /// <summary>玩家以 0 元把食物卖给他时回赠的物品 Id，以及道谢的台词。留空 = 没有回礼。</summary>
        public string FreeFoodRewardItemId { get; set; } = "";
        public string FreeFoodThanks { get; set; } = "";

        public bool IsScripted => FixedDay > 0;
    }
}
