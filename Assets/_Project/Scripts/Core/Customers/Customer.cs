namespace Pawnshop.Core
{
    public enum CustomerIntent
    {
        Buy,  // 顾客来买：玩家从仓库挑货卖给他
        Sell, // 顾客来卖：玩家决定是否收购他的物品
    }

    /// <summary>窗口前的一位顾客。除外显信息外，Greed / Urgency / Expertise 都应对玩家隐藏，只通过台词和情绪暗示。</summary>
    public sealed class Customer
    {
        public int Id { get; internal set; }
        public CustomerArchetype Archetype { get; internal set; }
        public CustomerIntent Intent { get; internal set; }

        /// <summary>来买时想要的类别；来卖时为所卖物品的类别。</summary>
        public ItemCategory WantedCategory { get; internal set; }

        /// <summary>来卖时带来的物品；来买时为 null。</summary>
        public ItemInstance OfferedItem { get; internal set; }

        public int Budget { get; internal set; }
        public float Greed { get; internal set; }
        public float Urgency { get; internal set; }
        /// <summary>刚进门时的耐心。设置时同时把剩余耐心填满。</summary>
        public float Patience
        {
            get => _patience;
            internal set { _patience = value; PatienceLeft = value; }
        }
        private float _patience;

        /// <summary>剩余耐心：砍价出价离谱、当面鉴定都会消耗，耗光就走人。</summary>
        public float PatienceLeft { get; internal set; }

        /// <summary>这位客人在柜台前看着你鉴定失手的次数。</summary>
        public int FailedAppraisals { get; internal set; }

        public float Expertise { get; internal set; }

        public string DisplayName => Archetype.DisplayName;

        /// <summary>阶级是公开信息（看穿着就知道），玩家据此判断能不能把来路不明的珍品卖给他。</summary>
        public SocialClass Class => Archetype.Class;
    }
}
