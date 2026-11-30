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
        public int DailyRent = 40;
        public int TotalDays = 7;
        public int TargetMoney = 1300;

        /// <summary>连续这么多天交不起房租即破产。</summary>
        public int MaxMissedRentDays = 2;

        /// <summary>一天按客人数计算：每天随机来 [Min, Max] 位客人，接待完就打烊。</summary>
        public int CustomersPerDayMin = 4;
        public int CustomersPerDayMax = 6;

        public int InventoryCapacity = 20;

        /// <summary>批发价 = 市价 × 该系数。</summary>
        public float WholesalePriceFactor = 0.7f;

        // ---- 鉴定 ----

        /// <summary>每鉴定一次，柜台前的客人等得不耐烦，扣掉这么多耐心（客人耐心约 0.3~1.3）。</summary>
        public float AppraisePatienceCost = 0.2f;

        /// <summary>当着同一位客人的面鉴定失手这么多次，对方直接走人，店铺声誉下降。</summary>
        public int AppraiseFailuresBeforeLeaving = 2;

        /// <summary>声誉每下降一次，第二天少来的客人数。</summary>
        public int ReputationPenaltyCustomers = 1;

        // ---- 店铺升级（晚上结算后购买） ----

        /// <summary>鉴定工具分三档（普通 / 中级 / 高级），按顺序升级；DifficultyCut = 鉴定难度降低的比例。</summary>
        public int BasicToolPrice = 100;
        public float BasicToolDifficultyCut = 0.25f;
        public int AdvancedToolPrice = 220;
        public float AdvancedToolDifficultyCut = 0.5f;
        public int ExpertToolPrice = 400;
        public float ExpertToolDifficultyCut = 0.75f;

        /// <summary>店铺推广：第二天随机多来 [Min, Max] 位客人，每晚限买一次。</summary>
        public int PromotionPrice = 50;
        public int PromotionMinCustomers = 1;
        public int PromotionMaxCustomers = 2;

        public const int MaxToolLevel = 3;

        /// <summary>第 level 档鉴定工具（1~3）的价格。</summary>
        public int ToolPrice(int level)
        {
            switch (level)
            {
                case 1: return BasicToolPrice;
                case 2: return AdvancedToolPrice;
                case 3: return ExpertToolPrice;
                default: return 0;
            }
        }

        /// <summary>持有第 level 档工具时鉴定难度降低的比例（0 = 没有工具）。</summary>
        public float ToolDifficultyCut(int level)
        {
            switch (level)
            {
                case 1: return BasicToolDifficultyCut;
                case 2: return AdvancedToolDifficultyCut;
                case 3: return ExpertToolDifficultyCut;
                default: return 0f;
            }
        }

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
