using System;
using System.Collections.Generic;

namespace Pawnshop.Core
{
    /// <summary>
    /// 行情。每种商品维护一个价格乘数，每天做一次「均值回归 + 随机游走」：
    ///   m' = m + MeanReversion × (1 - m) + N(0, volatility)
    /// 事件可以对某个类别施加冲击（乘以系数）。
    /// </summary>
    public sealed class Market
    {
        public const float MinMultiplier = 0.3f;
        public const float MaxMultiplier = 3f;
        public const float MeanReversion = 0.15f;

        private readonly GameContent _content;
        private readonly Dictionary<string, float> _multipliers = new Dictionary<string, float>();
        private readonly Dictionary<string, float> _yesterday = new Dictionary<string, float>();

        public Market(GameContent content)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            foreach (var item in content.Items)
            {
                _multipliers[item.Id] = 1f;
                _yesterday[item.Id] = 1f;
            }
        }

        public float GetMultiplier(ItemDefinition item) =>
            _multipliers.TryGetValue(item.Id, out var m) ? m : 1f;

        /// <summary>相对昨天的涨跌幅，例如 0.1 = 涨 10%。</summary>
        public float GetDailyChange(ItemDefinition item)
        {
            float before = _yesterday.TryGetValue(item.Id, out var y) ? y : 1f;
            return GetMultiplier(item) / before - 1f;
        }

        /// <summary>当前市价（顾客心目中的公允价格基准）。</summary>
        public int GetPrice(ItemDefinition item) =>
            Math.Max(1, MathUtil.RoundToInt(item.BasePrice * GetMultiplier(item)));

        /// <summary>早上从批发市场进货的价格。</summary>
        public int GetWholesalePrice(ItemDefinition item) =>
            Math.Max(1, MathUtil.RoundToInt(GetPrice(item) * _content.Rules.WholesalePriceFactor));

        public void AdvanceDay(IRandom rng)
        {
            foreach (var item in _content.Items)
            {
                float m = GetMultiplier(item);
                _yesterday[item.Id] = m;
                m += MeanReversion * (1f - m) + rng.Gaussian(0f, item.Volatility);
                _multipliers[item.Id] = MathUtil.Clamp(m, MinMultiplier, MaxMultiplier);
            }
        }

        // ---- 存档 ----

        internal IEnumerable<MarketSnapshot> CreateSnapshot()
        {
            foreach (var item in _content.Items)
            {
                yield return new MarketSnapshot
                {
                    ItemId = item.Id,
                    Multiplier = GetMultiplier(item),
                    Yesterday = _yesterday.TryGetValue(item.Id, out var y) ? y : 1f,
                };
            }
        }

        /// <summary>写回行情。存档里没有的商品（新加的）保持 1，存档里多出来的（已删除的）忽略。</summary>
        internal void Restore(IEnumerable<MarketSnapshot> entries)
        {
            if (entries == null) return;
            foreach (var e in entries)
            {
                if (e == null || e.ItemId == null || !_multipliers.ContainsKey(e.ItemId)) continue;
                _multipliers[e.ItemId] = MathUtil.Clamp(e.Multiplier, MinMultiplier, MaxMultiplier);
                _yesterday[e.ItemId] = MathUtil.Clamp(e.Yesterday, MinMultiplier, MaxMultiplier);
            }
        }

        /// <summary>对某类商品施加行情冲击，factor = 1.3 表示涨 30%。</summary>
        public void ApplyShock(ItemCategory category, float factor)
        {
            foreach (var item in _content.Items)
            {
                if (item.Category != category) continue;
                _multipliers[item.Id] = MathUtil.Clamp(GetMultiplier(item) * factor, MinMultiplier, MaxMultiplier);
            }
        }
    }
}
