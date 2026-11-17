namespace Pawnshop.Core
{
    public enum DayPhase
    {
        Morning,  // 看行情、进货
        Business, // 营业：接待顾客
        Evening,  // 结算
        GameOver,
    }

    public enum GameResult
    {
        None,
        Won,          // 期限内达成目标资金
        TargetMissed, // 撑到最后但没达标
        Bankrupt,     // 连续交不起房租
    }

    /// <summary>一天的经营报表。</summary>
    public sealed class DayReport
    {
        public DayReport(int day, int startMoney)
        {
            Day = day;
            StartMoney = startMoney;
            EndMoney = startMoney;
        }

        public int Day { get; }
        public int StartMoney { get; }
        public int EndMoney { get; internal set; }

        /// <summary>卖货收入。</summary>
        public int Revenue { get; internal set; }

        /// <summary>进货 + 收购支出。</summary>
        public int Spent { get; internal set; }

        /// <summary>卖出商品实现的毛利（售价 − 成本）。</summary>
        public int GrossProfit { get; internal set; }

        public int RentPaid { get; internal set; }
        public bool RentMissed { get; internal set; }
        public int Deals { get; internal set; }
        public int CustomersServed { get; internal set; }

        /// <summary>打烊时还没接待的顾客数。</summary>
        public int CustomersMissed { get; internal set; }

        public int NetChange => EndMoney - StartMoney;
    }
}
