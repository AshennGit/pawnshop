using System;
using System.Collections.Generic;

namespace Pawnshop.Core
{
    /// <summary>
    /// 一局游戏的完整状态和规则入口。所有会改变状态的操作都走这里，
    /// UI、AI 策略和单元测试共用同一套 API，因此可以在没有场景的情况下跑完整局游戏。
    ///
    /// 一天的流程：Morning(进货) → OpenShop → Business(接待顾客) → 自动打烊 → Evening(结算) → StartNextDay
    /// </summary>
    public sealed class GameSession
    {
        private readonly IRandom _rng;
        private readonly ItemFactory _itemFactory = new ItemFactory();
        private readonly CustomerGenerator _customerGenerator;
        private readonly Queue<Customer> _customerQueue = new Queue<Customer>();
        private readonly List<DayReport> _history = new List<DayReport>();

        public GameSession(GameContent content, int seed)
        {
            Content = content ?? throw new ArgumentNullException(nameof(content));
            var errors = content.Validate();
            if (errors.Count > 0) throw new ArgumentException("配置有误：\n" + string.Join("\n", errors), nameof(content));

            Seed = seed;
            _rng = new SeededRandom(seed);
            _customerGenerator = new CustomerGenerator(content, _itemFactory);
            Market = new Market(content);
            Inventory = new Inventory(content.Rules.InventoryCapacity);

            Money = Rules.StartingMoney;
            Day = 1;
            Phase = DayPhase.Morning;
            Today = new DayReport(Day, Money);
        }

        public GameContent Content { get; }
        public GameRules Rules => Content.Rules;
        public int Seed { get; }
        public EventBus Events { get; } = new EventBus();

        public Market Market { get; }
        public Inventory Inventory { get; }
        public int Money { get; private set; }

        public int Day { get; private set; }
        public DayPhase Phase { get; private set; }
        public GameResult Result { get; private set; } = GameResult.None;
        public int MinutesLeft { get; private set; }
        public int MissedRentStreak { get; private set; }

        public Customer CurrentCustomer { get; private set; }
        public HaggleSession ActiveHaggle { get; private set; }
        public int CustomersWaiting => _customerQueue.Count;

        public DayReport Today { get; private set; }
        public IReadOnlyList<DayReport> History => _history;

        // ================= 早上：进货 =================

        public bool CanBuyWholesale(ItemDefinition item) =>
            Phase == DayPhase.Morning && item != null && !Inventory.IsFull
            && Market.GetWholesalePrice(item) <= Money;

        public bool BuyWholesale(ItemDefinition item)
        {
            if (!CanBuyWholesale(item)) return false;

            int price = Market.GetWholesalePrice(item);
            Inventory.Add(_itemFactory.CreateWholesale(item, _rng, price));
            ChangeMoney(-price);
            Today.Spent += price;
            Events.Publish(new InventoryChangedEvent(Inventory.Count));
            return true;
        }

        public void OpenShop()
        {
            if (Phase != DayPhase.Morning) return;

            SetMinutes(Rules.MinutesPerDay);
            _customerQueue.Clear();
            for (int i = 0; i < Rules.CustomersPerDay; i++)
            {
                _customerQueue.Enqueue(_customerGenerator.Generate(_rng));
            }

            SetPhase(DayPhase.Business);
            AdvanceToNextCustomer();
        }

        // ================= 白天：接待 =================

        /// <summary>鉴定一件物品（顾客的或自己仓库里的），消耗时间。</summary>
        public bool Appraise(ItemInstance item)
        {
            if (Phase != DayPhase.Business || item == null || item.IsAppraised) return false;
            if (MinutesLeft < Rules.AppraiseMinutes) return false;

            SetMinutes(MinutesLeft - Rules.AppraiseMinutes);
            item.IsAppraised = true;
            Events.Publish(new ItemAppraisedEvent(item));
            return true;
        }

        /// <summary>
        /// 开始和当前顾客砍价。
        /// 顾客来买：item 必须是仓库里、且属于顾客想要类别的物品；
        /// 顾客来卖：忽略 item，使用顾客带来的物品（仓库满时无法收购）。
        /// 失败返回 null。
        /// </summary>
        public HaggleSession BeginHaggle(ItemInstance item = null)
        {
            if (Phase != DayPhase.Business || CurrentCustomer == null || ActiveHaggle != null) return null;

            if (CurrentCustomer.Intent == CustomerIntent.Buy)
            {
                if (item == null || !Inventory.Contains(item) || item.Definition.Category != CurrentCustomer.WantedCategory)
                    return null;
            }
            else
            {
                if (Inventory.IsFull) return null;
                item = CurrentCustomer.OfferedItem;
            }

            ActiveHaggle = new HaggleSession(CurrentCustomer, item, Market, _rng);
            return ActiveHaggle;
        }

        /// <summary>向顾客报价（卖货时为要价，收货时为出价）。</summary>
        public HaggleResult Offer(int price)
        {
            if (ActiveHaggle == null) return HaggleResult.Invalid(0f);
            if (!CanAfford(price)) return HaggleResult.Invalid(ActiveHaggle.Mood);

            SetMinutes(MinutesLeft - Rules.HaggleRoundMinutes);
            return Resolve(ActiveHaggle.Offer(price));
        }

        /// <summary>接受顾客当前的报价。</summary>
        public HaggleResult AcceptCounter()
        {
            if (ActiveHaggle == null) return HaggleResult.Invalid(0f);
            if (!CanAfford(ActiveHaggle.CurrentCounter)) return HaggleResult.Invalid(ActiveHaggle.Mood);

            return Resolve(ActiveHaggle.AcceptCounter());
        }

        /// <summary>送走当前顾客（不成交）。</summary>
        public void DismissCustomer()
        {
            if (Phase != DayPhase.Business || CurrentCustomer == null) return;
            FinishCustomer(dealt: false);
        }

        private bool CanAfford(int price) =>
            ActiveHaggle.CustomerIsBuying || price <= Money;

        private HaggleResult Resolve(HaggleResult result)
        {
            var haggle = ActiveHaggle;
            Events.Publish(new HaggleRoundEvent(haggle, result));

            switch (result.Outcome)
            {
                case HaggleOutcome.Accepted:
                    ExecuteDeal(haggle, result.Price);
                    FinishCustomer(dealt: true);
                    break;
                case HaggleOutcome.Left:
                    FinishCustomer(dealt: false);
                    break;
            }
            return result;
        }

        private void ExecuteDeal(HaggleSession haggle, int price)
        {
            var item = haggle.Item;
            int profit = 0;

            if (haggle.CustomerIsBuying)
            {
                Inventory.Remove(item);
                ChangeMoney(price);
                profit = price - item.CostBasis;
                Today.Revenue += price;
                Today.GrossProfit += profit;
            }
            else
            {
                ChangeMoney(-price);
                item.CostBasis = price;
                Inventory.Add(item);
                Today.Spent += price;
            }

            Today.Deals++;
            Events.Publish(new InventoryChangedEvent(Inventory.Count));
            Events.Publish(new DealClosedEvent(haggle.Customer, item, price, profit));
        }

        private void FinishCustomer(bool dealt)
        {
            var customer = CurrentCustomer;
            ActiveHaggle = null;
            CurrentCustomer = null;
            SetMinutes(MinutesLeft - Rules.ServeBaseMinutes);
            Today.CustomersServed++;

            Events.Publish(new CustomerLeftEvent(customer, dealt));
            AdvanceToNextCustomer();
        }

        private void AdvanceToNextCustomer()
        {
            if (_customerQueue.Count == 0 || MinutesLeft <= 0)
            {
                CloseShop();
                return;
            }

            CurrentCustomer = _customerQueue.Dequeue();
            Events.Publish(new CustomerArrivedEvent(CurrentCustomer));
        }

        // ================= 晚上：结算 =================

        private void CloseShop()
        {
            Today.CustomersMissed = _customerQueue.Count;
            _customerQueue.Clear();

            if (Money >= Rules.DailyRent)
            {
                ChangeMoney(-Rules.DailyRent);
                Today.RentPaid = Rules.DailyRent;
                MissedRentStreak = 0;
            }
            else
            {
                Today.RentMissed = true;
                MissedRentStreak++;
            }

            Today.EndMoney = Money;
            _history.Add(Today);
            Events.Publish(new DayEndedEvent(Today));

            if (MissedRentStreak >= Rules.MaxMissedRentDays) EndGame(GameResult.Bankrupt);
            else if (Day >= Rules.TotalDays) EndGame(Money >= Rules.TargetMoney ? GameResult.Won : GameResult.TargetMissed);
            else SetPhase(DayPhase.Evening);
        }

        public void StartNextDay()
        {
            if (Phase != DayPhase.Evening) return;

            Day++;
            Market.AdvanceDay(_rng);
            // TODO: 在这里触发每日随机事件（行情冲击、特殊顾客等），由事件节点编辑器配置
            Today = new DayReport(Day, Money);
            SetPhase(DayPhase.Morning);
        }

        private void EndGame(GameResult result)
        {
            Result = result;
            SetPhase(DayPhase.GameOver);
            Events.Publish(new GameOverEvent(result, Money));
        }

        // ================= 工具方法 =================

        private void SetPhase(DayPhase phase)
        {
            Phase = phase;
            Events.Publish(new PhaseChangedEvent(Day, phase));
        }

        private void SetMinutes(int minutes)
        {
            minutes = Math.Max(0, minutes);
            if (minutes == MinutesLeft) return;
            MinutesLeft = minutes;
            Events.Publish(new TimeChangedEvent(MinutesLeft, Rules.MinutesPerDay));
        }

        private void ChangeMoney(int delta)
        {
            if (delta == 0) return;
            int old = Money;
            Money += delta;
            Events.Publish(new MoneyChangedEvent(old, Money));
        }
    }
}
