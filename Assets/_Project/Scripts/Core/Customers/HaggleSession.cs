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
    /// </summary>
    public sealed class HaggleSession
    {
        public const float BasePatienceCost = 0.08f;
        public const float OvershootPatienceCost = 0.5f;

        private readonly float _initialPatience;
        private readonly int _anchor;

        public Customer Customer { get; }
        public ItemInstance Item { get; }
        public bool CustomerIsBuying => Customer.Intent == CustomerIntent.Buy;

        /// <summary>顾客心理价，对玩家隐藏。</summary>
        internal int ReservationPrice { get; }

        /// <summary>顾客当前的报价（开局时为开口价）。</summary>
        public int CurrentCounter { get; private set; }

        public int Round { get; private set; }
        public float Patience { get; private set; }
        public float Mood => MathUtil.Clamp01(Patience / _initialPatience);
        public bool IsFinished { get; private set; }

        internal HaggleSession(Customer customer, ItemInstance item, Market market, GameRules rules, IRandom rng)
        {
            Customer = customer ?? throw new ArgumentNullException(nameof(customer));
            Item = item ?? throw new ArgumentNullException(nameof(item));

            float perceived = PerceiveValue(customer, item, market, rng);
            float reservation, anchor;
            if (CustomerIsBuying)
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

            ReservationPrice = Math.Max(1, MathUtil.RoundToInt(reservation));
            _anchor = Math.Max(1, MathUtil.RoundToInt(anchor));
            CurrentCounter = _anchor;
            Patience = _initialPatience = Math.Max(0.01f, customer.Patience);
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
            if (IsFinished || price <= 0) return HaggleResult.Invalid(Mood);

            bool acceptable = CustomerIsBuying ? price <= ReservationPrice : price >= ReservationPrice;
            if (acceptable) return Finish(price);

            Round++;
            float overshoot = CustomerIsBuying
                ? (float)price / ReservationPrice - 1f
                : (float)ReservationPrice / price - 1f;
            Patience -= BasePatienceCost + overshoot * OvershootPatienceCost;

            if (Patience <= 0f)
            {
                Patience = 0f;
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
