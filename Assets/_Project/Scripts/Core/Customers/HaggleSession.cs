using System;

namespace Pawnshop.Core
{
    public enum HaggleOutcome
    {
        Accepted,  // 成交
        Countered, // 顾客还价
        Left,      // 顾客没耐心走了
        Invalid,   // 出价无效（钱不够、谈判已结束等），不消耗回合
        Exposed,   // 谈拢了，但对方验货时识破了赝品珍品：货被没收，玩家被拘留
    }

    public readonly struct HaggleResult
    {
        public readonly HaggleOutcome Outcome;

        /// <summary>Accepted 时为成交价，Countered 时为顾客还价。</summary>
        public readonly int Price;

        /// <summary>顾客情绪 0~1，越低越接近离开，用于台词 / 表情提示。</summary>
        public readonly float Mood;

        public HaggleResult(HaggleOutcome outcome, int price, float mood)
        {
            Outcome = outcome;
            Price = price;
            Mood = mood;
        }

        public static HaggleResult Invalid(float mood) => new HaggleResult(HaggleOutcome.Invalid, 0, mood);
    }

    /// <summary>
    /// 一次砍价。顾客有一个对玩家隐藏的心理价（Reservation）：
    ///   顾客来买：出价 ≤ 心理价 即成交；心理价 = min(预算, 感知价值 × (1.15 + 0.4×急切 − 0.2×贪婪))
    ///   顾客来卖：出价 ≥ 心理价 即成交；心理价 = 感知价值 × (0.75 − 0.3×急切 + 0.2×贪婪)
    /// 未成交时按「出价离谱程度」扣耐心，并让还价从开口价（Anchor）逐步向心理价让步。
    ///
    /// 珍品例外：真伪是隐藏标签，谈价时双方都按正品估价（卖家不会自曝赝品，买家要到验货时才细看）；
    /// 买家心理价再乘上所属阶级的珍品倍数（<see cref="GameRules.TreasureAppetite"/>）。是否败露由 GameSession 在成交时判定。
    ///
    /// 两个剧情例外：
    ///   指定买家（<see cref="ItemDefinition.IsSpecialBuyer"/>）：心理价和开口价都固定为 SpecialBuyerPrice，不受预算限制；
    ///   身无分文的买家（预算为 0）：心理价是 0，玩家可以 0 元成交（白送），开价要钱只会消耗他的耐心。
    /// </summary>
    public sealed class HaggleSession
    {
        public const float BasePatienceCost = 0.08f;
        public const float OvershootPatienceCost = 0.5f;

        /// <summary>对身无分文的买家开价时，按这个「离谱程度」扣耐心（心理价为 0，没法按比例算）。</summary>
        public const float BrokeBuyerOvershoot = 0.3f;

        private readonly int _anchor;

        public Customer Customer { get; }
        public ItemInstance Item { get; }
        public bool CustomerIsBuying => Customer.Intent == CustomerIntent.Buy;

        /// <summary>顾客心理价，对玩家隐藏。</summary>
        internal int ReservationPrice { get; }

        /// <summary>顾客当前的报价（开局时为开口价）。</summary>
        public int CurrentCounter { get; private set; }

        public int Round { get; private set; }

        /// <summary>耐心记在客人身上（谈价前当面鉴定也会消耗），这里只是转述。</summary>
        public float Patience => Customer.PatienceLeft;
        public float Mood => MathUtil.Clamp01(Customer.PatienceLeft / Math.Max(0.01f, Customer.Patience));
        public bool IsFinished { get; private set; }

        /// <summary>这位买家身无分文：可以 0 元成交（白送给他）。</summary>
        public bool AcceptsFreeOffer => CustomerIsBuying && ReservationPrice == 0;

        /// <summary>这件东西正好是这位顾客点名要的（固定出价，见 <see cref="ItemDefinition.SpecialBuyerPrice"/>）。</summary>
        public bool IsSpecialDeal { get; }

        internal HaggleSession(Customer customer, ItemInstance item, Market market, GameRules rules, IRandom rng)
        {
            Customer = customer ?? throw new ArgumentNullException(nameof(customer));
            Item = item ?? throw new ArgumentNullException(nameof(item));

            float perceived = PerceiveValue(customer, item, market, rng);
            float reservation, anchor;
            int minPrice = 1;
            IsSpecialDeal = CustomerIsBuying && item.Definition.IsSpecialBuyer(customer.Archetype);
            if (IsSpecialDeal)
            {
                reservation = anchor = item.Definition.SpecialBuyerPrice;
            }
            else if (CustomerIsBuying && customer.Budget <= 0)
            {
                reservation = anchor = 0f;
                minPrice = 0;
            }
            else if (CustomerIsBuying)
            {
                if (item.IsTreasure && rules != null) perceived *= rules.TreasureAppetite(customer.Class);
                reservation = Math.Min(customer.Budget, perceived * (1.15f + 0.4f * customer.Urgency - 0.2f * customer.Greed));
                anchor = reservation * (0.65f - 0.15f * customer.Greed);
            }
            else
            {
                reservation = perceived * (0.75f - 0.3f * customer.Urgency + 0.2f * customer.Greed);
                anchor = reservation * (1.35f + 0.2f * customer.Greed);
            }

            ReservationPrice = Math.Max(minPrice, MathUtil.RoundToInt(reservation));
            _anchor = Math.Max(minPrice, MathUtil.RoundToInt(anchor));
            CurrentCounter = _anchor;
        }

        /// <summary>顾客对物品价值的判断：眼力越差误差越大，且可能把赝品当正品。</summary>
        private static float PerceiveValue(Customer customer, ItemInstance item, Market market, IRandom rng)
        {
            float valueFactor;
            if (item.IsTreasure)
            {
                // 珍品：赝品也按「同品质的正品」开价，价格本身不透露真伪
                valueFactor = item.Quality;
            }
            else
            {
                bool fooledByFake = item.IsFake && !rng.Chance(customer.Expertise);
                valueFactor = fooledByFake ? 1f : item.ValueFactor;
            }
            float noise = MathUtil.Clamp(1f + rng.Gaussian(0f, 0.2f * (1f - customer.Expertise)), 0.5f, 1.5f);
            return Math.Max(1f, market.GetPrice(item.Definition) * valueFactor * noise);
        }

        internal HaggleResult Offer(int price)
        {
            // 0 元只对身无分文的买家有效（白送），其他情况都是无效报价
            if (IsFinished || price < 0 || (price == 0 && !AcceptsFreeOffer)) return HaggleResult.Invalid(Mood);

            bool acceptable = CustomerIsBuying ? price <= ReservationPrice : price >= ReservationPrice;
            if (acceptable) return Finish(price);

            Round++;
            float overshoot;
            if (!CustomerIsBuying) overshoot = (float)ReservationPrice / price - 1f;
            else if (ReservationPrice == 0) overshoot = BrokeBuyerOvershoot;
            else overshoot = (float)price / ReservationPrice - 1f;
            Customer.PatienceLeft -= BasePatienceCost + overshoot * OvershootPatienceCost;

            if (Customer.PatienceLeft <= 0f)
            {
                Customer.PatienceLeft = 0f;
                IsFinished = true;
                return new HaggleResult(HaggleOutcome.Left, 0, 0f);
            }

            // 让步曲线：第 1 轮让 1/3，第 2 轮让 1/2，之后越来越接近心理价但不会超过
            float t = Round / (Round + 2f);
            CurrentCounter = MathUtil.RoundToInt(MathUtil.Lerp(_anchor, ReservationPrice, t));
            return new HaggleResult(HaggleOutcome.Countered, CurrentCounter, Mood);
        }

        /// <summary>直接接受顾客当前报价。外部请通过 GameSession 调用，以保证金钱和库存同步结算。</summary>
        internal HaggleResult AcceptCounter() =>
            IsFinished ? HaggleResult.Invalid(Mood) : Finish(CurrentCounter);

        private HaggleResult Finish(int price)
        {
            IsFinished = true;
            return new HaggleResult(HaggleOutcome.Accepted, price, Mood);
        }
    }
}
