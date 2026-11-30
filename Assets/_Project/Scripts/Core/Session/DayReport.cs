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

        /// <summary>打烊时还没接待的顾客数（只有败露提前打烊时才会有）。</summary>
        public int CustomersMissed { get; internal set; }

        /// <summary>当天因为当面鉴定失手、客人走掉导致声誉下降的次数。</summary>
        public int ReputationLost { get; internal set; }

        /// <summary>晚上升级店铺（鉴定工具、推广）花的钱。</summary>
        public int UpgradeSpent { get; internal set; }

        /// <summary>这一天在拘留所里度过（店没开，房租照交）。</summary>
        public bool Jailed { get; internal set; }

        /// <summary>当天卖赝品珍品败露时被没收的物品和识破它的顾客，否则为 null。</summary>
        public ItemInstance ExposedItem { get; internal set; }
        public Customer ExposedBy { get; internal set; }

        /// <summary>当天早上发生的事件标题（没有事件为 null），以及事件带来的资金变化。</summary>
        public string IncidentTitle { get; internal set; }
        public int IncidentMoney { get; internal set; }

        public int NetChange => EndMoney - StartMoney;
    }
}
