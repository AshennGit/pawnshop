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

    public enum WalkOutReason
    {
        LostPatience,      // 等鉴定等得不耐烦了
        AppraisalFailures, // 当面看你鉴定失手好几次，觉得这店不靠谱（店铺声誉下降）
    }

    /// <summary>客人不是因为砍价、而是因为鉴定自己走掉了。随后会照常发 CustomerLeftEvent。</summary>
    public readonly struct CustomerWalkedOutEvent
    {
        public readonly Customer Customer;
        public readonly WalkOutReason Reason;

        /// <summary>声誉下降导致明天少来的客人数（只有 AppraisalFailures 时大于 0）。</summary>
        public readonly int CustomersLostTomorrow;

        public CustomerWalkedOutEvent(Customer customer, WalkOutReason reason, int customersLostTomorrow)
        {
            Customer = customer;
            Reason = reason;
            CustomersLostTomorrow = customersLostTomorrow;
        }
    }

    public enum ShopUpgrade
    {
        AppraiseTool, // 鉴定工具升一档，Value = 升级后的档位
        Promotion,    // 店铺推广，Value = 明天多来的客人数
    }

    public readonly struct ShopUpgradedEvent
    {
        public readonly ShopUpgrade Upgrade;
        public readonly int Price;
        public readonly int Value;
        public ShopUpgradedEvent(ShopUpgrade upgrade, int price, int value) { Upgrade = upgrade; Price = price; Value = value; }
    }

    public readonly struct ItemAppraisedEvent
    {
        public readonly ItemInstance Item;

        /// <summary>false = 没看出门道（客人的耐心照样扣了），物品仍是未鉴定状态。</summary>
        public readonly bool Success;

        public ItemAppraisedEvent(ItemInstance item, bool success) { Item = item; Success = success; }
    }

    /// <summary>赝品珍品卖给能识破的阶级，验货时败露：货被没收，当天立即打烊，之后被拘留 JailDays 天。</summary>
    public readonly struct FakeExposedEvent
    {
        public readonly Customer Customer;
        public readonly ItemInstance Item;
        public readonly int JailDays;

        public FakeExposedEvent(Customer customer, ItemInstance item, int jailDays)
        {
            Customer = customer; Item = item; JailDays = jailDays;
        }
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

    /// <summary>0 元把食物送给剧情来客后，对方回赠了一件物品（已放进仓库）。</summary>
    public readonly struct GiftReceivedEvent
    {
        public readonly Customer Customer;
        public readonly ItemInstance Item;
        public GiftReceivedEvent(Customer customer, ItemInstance item) { Customer = customer; Item = item; }
    }

    public readonly struct DayEndedEvent
    {
        public readonly DayReport Report;
        public DayEndedEvent(DayReport report) { Report = report; }
    }

    /// <summary>行情被事件冲击（不是每天的正常波动），进货界面需要刷新价格。</summary>
    public readonly struct MarketChangedEvent { }

    /// <summary>早上触发了一个事件，界面弹出事件窗口。</summary>
    public readonly struct IncidentStartedEvent
    {
        public readonly IncidentRun Run;
        public IncidentStartedEvent(IncidentRun run) { Run = run; }
    }

    /// <summary>事件停在了一个新的对话节点（Run.Outcomes 是这一步产生的效果）。</summary>
    public readonly struct IncidentUpdatedEvent
    {
        public readonly IncidentRun Run;
        public IncidentUpdatedEvent(IncidentRun run) { Run = run; }
    }

    /// <summary>事件结束（Run.Outcomes 是最后一步产生的效果）。</summary>
    public readonly struct IncidentEndedEvent
    {
        public readonly IncidentRun Run;
        public IncidentEndedEvent(IncidentRun run) { Run = run; }
    }

    public readonly struct GameOverEvent
    {
        public readonly GameResult Result;
        public readonly int FinalMoney;
        public GameOverEvent(GameResult result, int finalMoney) { Result = result; FinalMoney = finalMoney; }
    }
}
