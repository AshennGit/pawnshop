using System;

namespace Pawnshop.Core
{
    /// <summary>
    /// 一件具体的物品。品质和真伪是隐藏属性，玩家只有在鉴定后才能看到；
    /// 表现层应通过 <see cref="IsAppraised"/> 决定显示什么，而不是直接显示 <see cref="Quality"/> / <see cref="IsFake"/>。
    /// </summary>
    public sealed class ItemInstance
    {
        /// <summary>赝品的价值只有正品的这个比例。</summary>
        public const float FakeValueFactor = 0.15f;

        public int InstanceId { get; }
        public ItemDefinition Definition { get; }

        /// <summary>品质系数，约 0.6 ~ 1.25，1 为标准品。</summary>
        public float Quality { get; }

        public bool IsFake { get; }
        public bool IsAppraised { get; internal set; }

        /// <summary>入手成本，用于计算利润。</summary>
        public int CostBasis { get; internal set; }

        internal ItemInstance(int instanceId, ItemDefinition definition, float quality, bool isFake, bool isAppraised, int costBasis)
        {
            InstanceId = instanceId;
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            Quality = quality;
            IsFake = isFake;
            IsAppraised = isAppraised;
            CostBasis = costBasis;
        }

        public float ValueFactor => IsFake ? FakeValueFactor : Quality;

        /// <summary>真实价值（上帝视角，供顾客 AI、结算和测试使用）。</summary>
        public int GetTrueValue(Market market) =>
            Math.Max(1, MathUtil.RoundToInt(market.GetPrice(Definition) * ValueFactor));

        /// <summary>玩家视角的估值：未鉴定时只能按标准市价估计。</summary>
        public int GetKnownValue(Market market) =>
            IsAppraised ? GetTrueValue(market) : market.GetPrice(Definition);

        public override string ToString() => $"#{InstanceId} {Definition.DisplayName}";
    }

    internal sealed class ItemFactory
    {
        private int _nextId = 1;

        /// <summary>批发货：保证是正品、品质稳定，进货时视为已鉴定。</summary>
        public ItemInstance CreateWholesale(ItemDefinition def, IRandom rng, int cost) =>
            new ItemInstance(_nextId++, def, rng.Range(0.9f, 1.1f), isFake: false, isAppraised: true, costBasis: cost);

        /// <summary>顾客拿来卖的二手货：品质浮动大，可能是赝品，需要鉴定。</summary>
        public ItemInstance CreateSecondHand(ItemDefinition def, IRandom rng) =>
            new ItemInstance(_nextId++, def, rng.Range(0.6f, 1.25f), rng.Chance(def.FakeChance), isAppraised: false, costBasis: 0);
    }
}
