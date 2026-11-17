namespace Pawnshop.Core
{
    // GameSession 通过 EventBus 发布的事件。表现层订阅它们刷新 UI，模拟器订阅它们做统计。

    public readonly struct PhaseChangedEvent
    {
        public readonly int Day;
        public readonly DayPhase Phase;
        public PhaseChangedEvent(int day, DayPhase phase) { Day = day; Phase = phase; }
    }

    public readonly struct MoneyChangedEvent
    {
        public readonly int OldValue;
        public readonly int NewValue;
        public MoneyChangedEvent(int oldValue, int newValue) { OldValue = oldValue; NewValue = newValue; }
    }

    public readonly struct TimeChangedEvent
    {
        public readonly int MinutesLeft;
        public readonly int MinutesPerDay;
        public TimeChangedEvent(int minutesLeft, int minutesPerDay) { MinutesLeft = minutesLeft; MinutesPerDay = minutesPerDay; }
    }

    public readonly struct InventoryChangedEvent
    {
        public readonly int Count;
        public InventoryChangedEvent(int count) { Count = count; }
    }

    public readonly struct CustomerArrivedEvent
    {
        public readonly Customer Customer;
        public CustomerArrivedEvent(Customer customer) { Customer = customer; }
    }

    public readonly struct CustomerLeftEvent
    {
        public readonly Customer Customer;
        public readonly bool Dealt;
        public CustomerLeftEvent(Customer customer, bool dealt) { Customer = customer; Dealt = dealt; }
    }

    public readonly struct ItemAppraisedEvent
    {
        public readonly ItemInstance Item;
        public ItemAppraisedEvent(ItemInstance item) { Item = item; }
    }

    public readonly struct HaggleRoundEvent
    {
        public readonly HaggleSession Haggle;
        public readonly HaggleResult Result;
        public HaggleRoundEvent(HaggleSession haggle, HaggleResult result) { Haggle = haggle; Result = result; }
    }

    public readonly struct DealClosedEvent
    {
        public readonly Customer Customer;
        public readonly ItemInstance Item;
        public readonly int Price;

        /// <summary>卖出时 = 成交价 − 成本；收购时为 0（利润在卖出时实现）。</summary>
        public readonly int Profit;

        public DealClosedEvent(Customer customer, ItemInstance item, int price, int profit)
        {
            Customer = customer; Item = item; Price = price; Profit = profit;
        }
    }

    public readonly struct DayEndedEvent
    {
        public readonly DayReport Report;
        public DayEndedEvent(DayReport report) { Report = report; }
    }

    public readonly struct GameOverEvent
    {
        public readonly GameResult Result;
        public readonly int FinalMoney;
        public GameOverEvent(GameResult result, int finalMoney) { Result = result; FinalMoney = finalMoney; }
    }
}
