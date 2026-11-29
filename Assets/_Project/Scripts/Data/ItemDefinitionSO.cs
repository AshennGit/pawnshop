using Pawnshop.Core;
using UnityEngine;

namespace Pawnshop.Data
{
    /// <summary>商品配置资源。运行时通过 <see cref="ToDefinition"/> 转成 Core 层的纯数据。</summary>
    [CreateAssetMenu(menuName = "Pawnshop/商品定义", fileName = "Item_New")]
    public sealed class ItemDefinitionSO : ScriptableObject
    {
        [Tooltip("唯一 Id，存档和配置表引用用。留空时自动使用资源名。")]
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField, TextArea(2, 4)] private string description;
        [SerializeField] private Sprite icon;

        [Header("经济")]
        [SerializeField] private ItemCategory category;
        [SerializeField, Min(1)] private int basePrice = 100;
        [Tooltip("每日价格波动的标准差（相对值）")]
        [SerializeField, Range(0f, 0.5f)] private float volatility = 0.1f;
        [Tooltip("顾客拿来卖的这类物品中赝品的概率")]
        [SerializeField, Range(0f, 1f)] private float fakeChance;
        [SerializeField, Range(1, 5)] private int rarity = 1;

        [Header("珍品与鉴定")]
        [Tooltip("珍品：批发市场不卖，只能从商人手里收；真伪是隐藏标签，假货卖给拾荒者以外的阶级会败露并被拘留")]
        [SerializeField] private bool isTreasure;
        [Tooltip("赝品价值 = 正品市价 × 该系数。珍品可以设低一些，让真假价差达到好几倍")]
        [SerializeField, Range(0.01f, 1f)] private float fakeValueFactor = ItemDefinition.DefaultFakeValueFactor;
        [Tooltip("鉴定难度：每次鉴定的成功率 = 1 − 难度。失败只消耗时间，可以再试")]
        [SerializeField, Range(0f, 0.9f)] private float appraiseDifficulty;

        public string Id => id;
        public string DisplayName => displayName;
        public string Description => description;
        public Sprite Icon => icon;
        public ItemCategory Category => category;
        public int BasePrice => basePrice;
        public bool IsTreasure => isTreasure;

        public ItemDefinition ToDefinition() => new ItemDefinition
        {
            Id = id,
            DisplayName = string.IsNullOrEmpty(displayName) ? name : displayName,
            Category = category,
            BasePrice = basePrice,
            Volatility = volatility,
            FakeChance = fakeChance,
            Rarity = rarity,
            IsTreasure = isTreasure,
            FakeValueFactor = fakeValueFactor,
            AppraiseDifficulty = appraiseDifficulty,
        };

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(id)) id = name;
        }
#endif
    }
}
