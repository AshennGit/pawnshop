using System;

namespace Pawnshop.Core
{
    /// <summary>
    /// 一件具体的物品。品质和真伪是隐藏属性，玩家只有在鉴定后才能看到；
    /// 表现层应通过 <see cref="IsAppraised"/> 决定显示什么，而不是直接显示 <see cref="Quality"/> / <see cref="IsFake"/>。
    /// </summary>
    public sealed class ItemInstance
    {
        public int InstanceId { get; }
        public ItemDefinition Definition { get; }

        /// <summary>品质系数，约 0.6 ~ 1.25，1 为标准品。</summary>
        public float Quality { get; }

        public bool IsFake { get; }
        public bool IsAppraised { get; internal set; }

        /// <summary>鉴定失败的次数（珍品等难鉴定的物品可能失败，失败只消耗时间）。</summary>
        public int FailedAppraisals { get; internal set; }

        public bool IsTreasure => Definition.IsTreasure;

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

        public float ValueFactor => IsFake ? Definition.FakeValueFactor : Quality;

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

        /// <summary>下一件物品的编号（存档用，保证读档后新物品的编号不和旧的冲突）。</summary>
        public int NextId
        {
            get => _nextId;
            set => _nextId = Math.Max(1, value);
        }

        public ItemSnapshot ToSnapshot(ItemInstance item) => new ItemSnapshot
        {
            InstanceId = item.InstanceId,
            ItemId = item.Definition.Id,
            Quality = item.Quality,
            IsFake = item.IsFake,
            IsAppraised = item.IsAppraised,
            FailedAppraisals = item.FailedAppraisals,
            CostBasis = item.CostBasis,
        };

        public ItemInstance FromSnapshot(ItemSnapshot s, GameContent content)
        {
            var def = content.FindItem(s.ItemId)
                      ?? throw new SnapshotException($"存档里的物品「{s.ItemId}」在当前游戏数据里不存在（可能被删除或改了 Id）");
            return new ItemInstance(s.InstanceId, def, s.Quality, s.IsFake, s.IsAppraised, s.CostBasis)
            {
                FailedAppraisals = s.FailedAppraisals,
            };
        }

        /// <summary>批发货：保证是正品、品质稳定，进货时视为已鉴定。</summary>
        public ItemInstance CreateWholesale(ItemDefinition def, IRandom rng, int cost) =>
            new ItemInstance(_nextId++, def, rng.Range(0.9f, 1.1f), isFake: false, isAppraised: true, costBasis: cost);

        /// <summary>事件送的东西：appraised = 来路清楚的正品（已鉴定），否则和二手货一样真伪不明。</summary>
        public ItemInstance CreateGift(ItemDefinition def, IRandom rng, bool appraised, int cost)
        {
            if (appraised)
                return new ItemInstance(_nextId++, def, rng.Range(0.9f, 1.1f), isFake: false, isAppraised: true, costBasis: cost);
            var item = CreateSecondHand(def, rng);
            item.CostBasis = cost;
            return item;
        }

        /// <summary>顾客拿来卖的二手货：品质浮动大，可能是赝品，需要鉴定。fakeChanceFactor 由卖家决定（黑市的货更不干净）。</summary>
        public ItemInstance CreateSecondHand(ItemDefinition def, IRandom rng, float fakeChanceFactor = 1f) =>
            new ItemInstance(_nextId++, def, rng.Range(0.6f, 1.25f), rng.Chance(MathUtil.Clamp01(def.FakeChance * fakeChanceFactor)),
                isAppraised: false, costBasis: 0);
    }
}
