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

        public GameRules Clone() => (GameRules)MemberwiseClone();
    }
}
