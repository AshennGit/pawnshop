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
        [Tooltip("一句话人设，显示在柜台上")]
        [SerializeField, TextArea(1, 3)] private string description;
        [SerializeField] private Sprite portrait;

        [Tooltip("阶级决定对珍品的反应：拾荒者看不出赝品珍品，其他阶级会识破；富豪为正品珍品出价更高（倍数在游戏规则里调）")]
        [SerializeField] private SocialClass socialClass;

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

        [Header("来卖东西时")]
        [Tooltip("拿出珍品的概率。珍品目前只从商人手里流出")]
        [SerializeField, Range(0f, 1f)] private float treasureOfferChance;
        [Tooltip("赝品率 = 商品赝品率 × 该系数，黑市的货更不干净")]
        [SerializeField, Range(0f, 3f)] private float fakeChanceFactor = 1f;

        [Header("剧情来客（彩蛋 NPC）")]
        [Tooltip("大于 0：不参与随机抽取，从这一天起第一个营业日排第一个上门，整局只来一次。0 = 普通顾客")]
        [SerializeField, Min(0)] private int fixedDay;
        [Tooltip("到店时说的第一句话；留空则显示「想买点××类的东西」")]
        [SerializeField, TextArea(1, 2)] private string greeting;
        [Tooltip("只要食物（商品上勾了「食物」的才看）")]
        [SerializeField] private bool wantsFoodOnly;
        [Tooltip("玩家 0 元把食物卖给他时回赠的物品 Id；留空 = 没有回礼。想让他能 0 元成交，预算要设成 0")]
        [SerializeField] private string freeFoodRewardItemId;
        [SerializeField, TextArea(1, 3)] private string freeFoodThanks;

        public string Id => id;
        public SocialClass Class => socialClass;
        public string DisplayName => displayName;
        public Sprite Portrait => portrait;

        public CustomerArchetype ToArchetype() => new CustomerArchetype
        {
            Id = id,
            DisplayName = string.IsNullOrEmpty(displayName) ? name : displayName,
            Description = description ?? "",
            Class = socialClass,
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
            TreasureOfferChance = treasureOfferChance,
            FakeChanceFactor = fakeChanceFactor,
            FixedDay = fixedDay,
            Greeting = greeting ?? "",
            WantsFoodOnly = wantsFoodOnly,
            FreeFoodRewardItemId = freeFoodRewardItemId ?? "",
            FreeFoodThanks = freeFoodThanks ?? "",
        };

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(id)) id = name;
        }
#endif
    }
}
