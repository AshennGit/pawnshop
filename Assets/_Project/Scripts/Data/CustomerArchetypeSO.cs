using System.Collections.Generic;
using Pawnshop.Core;
using UnityEngine;

namespace Pawnshop.Data
{
    /// <summary>顾客模板配置资源。</summary>
    [CreateAssetMenu(menuName = "Pawnshop/顾客模板", fileName = "Customer_New")]
    public sealed class CustomerArchetypeSO : ScriptableObject
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private Sprite portrait;

        [Header("出现")]
        [SerializeField, Min(0f)] private float spawnWeight = 1f;
        [Tooltip("来买东西的概率，否则是来卖东西")]
        [SerializeField, Range(0f, 1f)] private float buyChance = 0.5f;
        [SerializeField] private List<ItemCategory> preferredCategories = new List<ItemCategory>();

        [Header("性格（生成时在区间内随机）")]
        [SerializeField, Min(0)] private int budgetMin = 100;
        [SerializeField, Min(0)] private int budgetMax = 500;
        [SerializeField, Range(0f, 1f)] private float greedMin = 0.2f;
        [SerializeField, Range(0f, 1f)] private float greedMax = 0.5f;
        [SerializeField, Range(0.05f, 2f)] private float patienceMin = 0.5f;
        [SerializeField, Range(0.05f, 2f)] private float patienceMax = 1f;
        [Tooltip("眼力：越高估价越准、越不容易被赝品骗")]
        [SerializeField, Range(0f, 1f)] private float expertise = 0.5f;

        public string Id => id;
        public string DisplayName => displayName;
        public Sprite Portrait => portrait;

        public CustomerArchetype ToArchetype() => new CustomerArchetype
        {
            Id = id,
            DisplayName = string.IsNullOrEmpty(displayName) ? name : displayName,
            SpawnWeight = spawnWeight,
            BuyChance = buyChance,
            PreferredCategories = new List<ItemCategory>(preferredCategories),
            BudgetMin = budgetMin,
            BudgetMax = budgetMax,
            GreedMin = greedMin,
            GreedMax = greedMax,
            PatienceMin = patienceMin,
            PatienceMax = patienceMax,
            Expertise = expertise,
        };

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(id)) id = name;
        }
#endif
    }
}
