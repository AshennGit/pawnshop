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

        public string Id => id;
        public string DisplayName => displayName;
        public string Description => description;
        public Sprite Icon => icon;
        public ItemCategory Category => category;
        public int BasePrice => basePrice;

        public ItemDefinition ToDefinition() => new ItemDefinition
        {
            Id = id,
            DisplayName = string.IsNullOrEmpty(displayName) ? name : displayName,
            Category = category,
            BasePrice = basePrice,
            Volatility = volatility,
            FakeChance = fakeChance,
            Rarity = rarity,
        };

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(id)) id = name;
        }
#endif
    }
}
