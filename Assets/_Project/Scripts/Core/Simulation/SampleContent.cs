using System.Collections.Generic;

namespace Pawnshop.Core.Simulation
{
    /// <summary>
    /// 示例数据：单元测试、命令行模拟和编辑器的「生成示例数据」菜单共用这一份。
    /// 正式内容以 ScriptableObject 资源为准。
    /// </summary>
    public static class SampleContent
    {
        public static GameContent Create() => new GameContent(new GameRules(), CreateItems(), CreateArchetypes());

        public static List<ItemDefinition> CreateItems() => new List<ItemDefinition>
        {
            Item("ration",      "压缩口粮",       ItemCategory.Supplies, 40,  0.05f, 0f,    1),
            Item("water_filter","净水滤芯",       ItemCategory.Supplies, 60,  0.08f, 0f,    1),
            Item("fuel_cell",   "燃料电池",       ItemCategory.Supplies, 120, 0.12f, 0.05f, 2),
            Item("pulse_pistol","旧式脉冲手枪",   ItemCategory.Weapon,   300, 0.15f, 0.10f, 2),
            Item("alloy_blade", "合金战刀",       ItemCategory.Weapon,   220, 0.10f, 0.05f, 2),
            Item("nav_chip",    "导航芯片",       ItemCategory.Tech,     450, 0.20f, 0.20f, 3),
            Item("drone_core",  "损坏的无人机核心", ItemCategory.Tech,     180, 0.25f, 0.10f, 2),
            Item("med_gel",     "急救凝胶",       ItemCategory.Medical,  90,  0.10f, 0.05f, 1),
            Item("rad_shot",    "抗辐射针剂",     ItemCategory.Medical,  200, 0.18f, 0.15f, 2),
            Item("pocket_watch","旧纪元怀表",     ItemCategory.Relic,    600, 0.30f, 0.35f, 4),
            Item("star_chart",  "星图残片",       ItemCategory.Relic,    900, 0.35f, 0.40f, 5),
            Item("old_coin",    "古代硬币",       ItemCategory.Relic,    150, 0.20f, 0.30f, 3),
        };

        public static List<CustomerArchetype> CreateArchetypes() => new List<CustomerArchetype>
        {
            new CustomerArchetype
            {
                Id = "mercenary", DisplayName = "佣兵", SpawnWeight = 1.2f, BuyChance = 0.7f,
                PreferredCategories = { ItemCategory.Weapon, ItemCategory.Medical },
                BudgetMin = 200, BudgetMax = 900, GreedMin = 0.3f, GreedMax = 0.6f,
                PatienceMin = 0.6f, PatienceMax = 1f, Expertise = 0.5f,
            },
            new CustomerArchetype
            {
                Id = "scavenger", DisplayName = "拾荒者", SpawnWeight = 1.2f, BuyChance = 0.2f,
                PreferredCategories = { ItemCategory.Relic, ItemCategory.Tech, ItemCategory.Supplies },
                BudgetMin = 50, BudgetMax = 300, GreedMin = 0.2f, GreedMax = 0.5f,
                PatienceMin = 0.5f, PatienceMax = 0.9f, Expertise = 0.2f,
            },
            new CustomerArchetype
            {
                Id = "caravan", DisplayName = "商队管事", SpawnWeight = 0.8f, BuyChance = 0.5f,
                PreferredCategories = { ItemCategory.Supplies, ItemCategory.Tech },
                BudgetMin = 400, BudgetMax = 1500, GreedMin = 0.6f, GreedMax = 0.9f,
                PatienceMin = 0.7f, PatienceMax = 1.2f, Expertise = 0.8f,
            },
            new CustomerArchetype
            {
                Id = "researcher", DisplayName = "研究员", SpawnWeight = 0.6f, BuyChance = 0.6f,
                PreferredCategories = { ItemCategory.Tech, ItemCategory.Relic },
                BudgetMin = 300, BudgetMax = 1200, GreedMin = 0.1f, GreedMax = 0.4f,
                PatienceMin = 0.6f, PatienceMax = 1f, Expertise = 0.9f,
            },
            new CustomerArchetype
            {
                Id = "wanderer", DisplayName = "流浪者", SpawnWeight = 1f, BuyChance = 0.5f,
                PreferredCategories = { ItemCategory.Supplies, ItemCategory.Medical },
                BudgetMin = 30, BudgetMax = 200, GreedMin = 0.1f, GreedMax = 0.3f,
                PatienceMin = 0.3f, PatienceMax = 0.6f, Expertise = 0.3f,
            },
        };

        private static ItemDefinition Item(string id, string name, ItemCategory category, int basePrice,
            float volatility, float fakeChance, int rarity) => new ItemDefinition
        {
            Id = id, DisplayName = name, Category = category, BasePrice = basePrice,
            Volatility = volatility, FakeChance = fakeChance, Rarity = rarity,
        };
    }
}
