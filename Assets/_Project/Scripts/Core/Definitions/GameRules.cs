using System;

namespace Pawnshop.Core
{
    /// <summary>
    /// 全局规则数值。使用公有字段 + [Serializable]，可以直接嵌在 ScriptableObject 里给 Inspector 编辑，
    /// 同时 Core 层仍然不依赖 UnityEngine。
    /// </summary>
    [Serializable]
    public sealed class GameRules
    {
        public int StartingMoney = 1000;
        public int DailyRent = 100;
        public int TotalDays = 7;
        public int TargetMoney = 2000;

        /// <summary>连续这么多天交不起房租即破产。</summary>
        public int MaxMissedRentDays = 2;

        public int CustomersPerDay = 12;
        public int InventoryCapacity = 20;

        /// <summary>批发价 = 市价 × 该系数。</summary>
        public float WholesalePriceFactor = 0.7f;

        // ---- 白天的时间预算（分钟） ----
        public int MinutesPerDay = 480;
        public int ServeBaseMinutes = 10;
        public int HaggleRoundMinutes = 10;
        public int AppraiseMinutes = 30;

        // ---- 每日事件 ----

        /// <summary>每天早上触发一个随机事件的概率（第一天和拘留期间不触发）。</summary>
        public float IncidentChancePerDay = 0.5f;

        // ---- 珍品与阶级 ----

        /// <summary>赝品珍品卖给能识破的阶级时败露，被拘留的天数（当天立即打烊，之后这些天都在拘留所里，房租照交）。</summary>
        public int JailDays = 3;

        /// <summary>各阶级识破赝品珍品的概率：拾荒者看不出来，其他阶级一验货就露馅。</summary>
        public float ScavengerFakeDetectChance = 0f;
        public float MerchantFakeDetectChance = 1f;
        public float OfficialFakeDetectChance = 1f;
        public float TycoonFakeDetectChance = 1f;

        /// <summary>各阶级买珍品时的心理价倍数：富豪舍得花钱，商人要留利润空间。</summary>
        public float ScavengerTreasureAppetite = 1f;
        public float MerchantTreasureAppetite = 0.85f;
        public float OfficialTreasureAppetite = 1f;
        public float TycoonTreasureAppetite = 1.3f;

        public float FakeDetectChance(SocialClass socialClass)
        {
            switch (socialClass)
            {
                case SocialClass.Scavenger: return ScavengerFakeDetectChance;
                case SocialClass.Merchant: return MerchantFakeDetectChance;
                case SocialClass.Official: return OfficialFakeDetectChance;
                case SocialClass.Tycoon: return TycoonFakeDetectChance;
                default: return 1f;
            }
        }

        public float TreasureAppetite(SocialClass socialClass)
        {
            switch (socialClass)
            {
                case SocialClass.Scavenger: return ScavengerTreasureAppetite;
                case SocialClass.Merchant: return MerchantTreasureAppetite;
                case SocialClass.Official: return OfficialTreasureAppetite;
                case SocialClass.Tycoon: return TycoonTreasureAppetite;
                default: return 1f;
            }
        }

        public GameRules Clone() => (GameRules)MemberwiseClone();
    }
}
