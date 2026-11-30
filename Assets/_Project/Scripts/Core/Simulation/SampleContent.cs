using System.Collections.Generic;

namespace Pawnshop.Core.Simulation
{
    /// <summary>
    /// 示例数据：单元测试、命令行模拟和编辑器的「生成示例数据」菜单共用这一份。
    /// 正式内容以 ScriptableObject 资源为准。
    /// </summary>
    public static class SampleContent
    {
        public static GameContent Create() =>
            new GameContent(new GameRules(), CreateItems(), CreateArchetypes(), SampleIncidents.Create());

        public static List<ItemDefinition> CreateItems() => new List<ItemDefinition>
        {
            Food("ration",      "压缩口粮",       ItemCategory.Supplies, 40,  0.05f, 0f,    1),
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

            // ---- 珍品：只能从商人手里收；真伪是隐藏标签，鉴定成功才揭晓；真假价差 4~10 倍 ----
            //         id                 名称             类别                  基础价 波动   赝品率 稀有 赝品价值 鉴定难度
            Treasure("pioneer_medal",   "先驱者勋章",     ItemCategory.Relic,    900,  0.20f, 0.40f, 4, 0.20f, 0.25f),
            Treasure("council_seal",    "旧议会印章",     ItemCategory.Relic,    1300, 0.25f, 0.45f, 4, 0.15f, 0.35f),
            Treasure("tide_painting",   "油画《潮汐》",   ItemCategory.Relic,    2000, 0.30f, 0.50f, 5, 0.10f, 0.40f),
            Treasure("colony_blackbox", "殖民舰黑匣子",   ItemCategory.Tech,     1500, 0.25f, 0.35f, 5, 0.20f, 0.30f),
            Treasure("armor_core",      "初代动力甲核心", ItemCategory.Weapon,   1200, 0.20f, 0.30f, 4, 0.25f, 0.25f),
            Treasure("seed_sample",     "种子库原种样本", ItemCategory.Supplies, 800,  0.15f, 0.35f, 4, 0.20f, 0.20f),

            // ---- 彩蛋：0 元把食物送给「白原一春」得到的回礼；只有收藏家识货，固定出价 9999 ----
            new ItemDefinition
            {
                Id = ShiraharaTokenId, DisplayName = "白原一春的信物", Category = ItemCategory.Relic,
                BasePrice = 10, Volatility = 0f, FakeChance = 0f, Rarity = 5, IsUnique = true,
                Flavor = "一条...鱼？",
                SpecialBuyerId = "collector", SpecialBuyerPrice = 9999,
                SpecialBuyerLine = "收藏家的手微微发抖：“这是……她的东西？9999，一分不少，卖给我吧。”",
            },
        };

        public const string ShiraharaId = "shirahara_ichiharu";
        public const string ShiraharaTokenId = "shirahara_token";

        public static List<CustomerArchetype> CreateArchetypes() => new List<CustomerArchetype>
        {
            // ================= 剧情来客（彩蛋）：第 2 天固定上门，整局只来一次 =================
            new CustomerArchetype
            {
                Id = ShiraharaId, DisplayName = "白原一春", Class = SocialClass.Scavenger,
                Description = "瘦瘦小小的女孩，眼睛直勾勾地盯着你的货架",
                Greeting = "我好饿我好饿我好饿我好饿",
                FixedDay = 2, SpawnWeight = 0f, BuyChance = 1f, WantsFoodOnly = true,
                PreferredCategories = { ItemCategory.Supplies },
                BudgetMin = 0, BudgetMax = 0, GreedMin = 0f, GreedMax = 0f,
                PatienceMin = 1f, PatienceMax = 1f, Expertise = 0f,
                FreeFoodRewardItemId = ShiraharaTokenId,
                FreeFoodThanks = "谢谢你！谢谢你！这个……这个给你，是我最宝贝的东西！",
            },

            // ================= 底层拾荒者：穷、眼力差，看不出珍品真假 =================
            new CustomerArchetype
            {
                Id = "scavenger", DisplayName = "拾荒者", Class = SocialClass.Scavenger,
                Description = "背着鼓鼓囊囊的帆布包，指甲缝里全是锈",
                SpawnWeight = 1.1f, BuyChance = 0.2f,
                PreferredCategories = { ItemCategory.Relic, ItemCategory.Tech, ItemCategory.Supplies },
                BudgetMin = 50, BudgetMax = 300, GreedMin = 0.2f, GreedMax = 0.5f,
                PatienceMin = 0.5f, PatienceMax = 0.9f, Expertise = 0.2f,
            },
            new CustomerArchetype
            {
                Id = "wanderer", DisplayName = "流浪者", Class = SocialClass.Scavenger,
                Description = "裹着防辐射斗篷，说话时一直盯着门口",
                SpawnWeight = 0.9f, BuyChance = 0.5f,
                PreferredCategories = { ItemCategory.Supplies, ItemCategory.Medical },
                BudgetMin = 30, BudgetMax = 200, GreedMin = 0.1f, GreedMax = 0.3f,
                PatienceMin = 0.3f, PatienceMax = 0.6f, Expertise = 0.3f,
            },
            new CustomerArchetype
            {
                Id = "mercenary", DisplayName = "佣兵", Class = SocialClass.Scavenger,
                Description = "刚从前线撤下来，护甲上的弹痕还冒着焦味",
                SpawnWeight = 1.1f, BuyChance = 0.7f,
                PreferredCategories = { ItemCategory.Weapon, ItemCategory.Medical },
                BudgetMin = 200, BudgetMax = 900, GreedMin = 0.3f, GreedMax = 0.6f,
                PatienceMin = 0.6f, PatienceMax = 1f, Expertise = 0.5f,
            },
            new CustomerArchetype
            {
                Id = "old_miner", DisplayName = "退休矿工", Class = SocialClass.Scavenger,
                Description = "咳嗽里带着矿尘，有时想买件「像样的东西」，有时又不得不变卖老物件",
                SpawnWeight = 0.7f, BuyChance = 0.35f,
                PreferredCategories = { ItemCategory.Relic, ItemCategory.Supplies, ItemCategory.Medical },
                BudgetMin = 150, BudgetMax = 700, GreedMin = 0.1f, GreedMax = 0.3f,
                PatienceMin = 0.7f, PatienceMax = 1.2f, Expertise = 0.15f,
            },

            // ================= 商人：珍品的唯一来源，自己也会收珍品转手 =================
            new CustomerArchetype
            {
                Id = "caravan", DisplayName = "商队管事", Class = SocialClass.Merchant,
                Description = "账本不离手，每句话都在算利润",
                SpawnWeight = 0.8f, BuyChance = 0.5f,
                PreferredCategories = { ItemCategory.Supplies, ItemCategory.Tech },
                BudgetMin = 400, BudgetMax = 1500, GreedMin = 0.6f, GreedMax = 0.9f,
                PatienceMin = 0.7f, PatienceMax = 1.2f, Expertise = 0.8f,
                TreasureOfferChance = 0.2f,
            },
            new CustomerArchetype
            {
                Id = "antique_dealer", DisplayName = "古董贩子", Class = SocialClass.Merchant,
                Description = "戴着单片放大镜，袖口里总能变出点「好东西」",
                SpawnWeight = 0.7f, BuyChance = 0.15f,
                PreferredCategories = { ItemCategory.Relic, ItemCategory.Tech },
                BudgetMin = 500, BudgetMax = 2500, GreedMin = 0.5f, GreedMax = 0.8f,
                PatienceMin = 0.6f, PatienceMax = 1.1f, Expertise = 0.85f,
                TreasureOfferChance = 0.75f,
            },
            new CustomerArchetype
            {
                Id = "fence", DisplayName = "黑市中间人", Class = SocialClass.Merchant,
                Description = "帽子压得很低，货从不说来路，价钱倒是很好商量",
                SpawnWeight = 0.5f, BuyChance = 0.3f,
                PreferredCategories = { ItemCategory.Weapon, ItemCategory.Tech, ItemCategory.Relic },
                BudgetMin = 300, BudgetMax = 1800, GreedMin = 0.4f, GreedMax = 0.7f,
                PatienceMin = 0.4f, PatienceMax = 0.8f, Expertise = 0.7f,
                TreasureOfferChance = 0.6f, FakeChanceFactor = 1.6f,
            },

            // ================= 公务人员：眼尖、按章办事，赝品珍品一验就露馅 =================
            new CustomerArchetype
            {
                Id = "researcher", DisplayName = "研究员", Class = SocialClass.Official,
                Description = "边境研究所的人，报销单上要写清每一分钱",
                SpawnWeight = 0.6f, BuyChance = 0.6f,
                PreferredCategories = { ItemCategory.Tech, ItemCategory.Relic },
                BudgetMin = 300, BudgetMax = 1200, GreedMin = 0.1f, GreedMax = 0.4f,
                PatienceMin = 0.6f, PatienceMax = 1f, Expertise = 0.9f,
            },
            new CustomerArchetype
            {
                Id = "inspector", DisplayName = "巡检官", Class = SocialClass.Official,
                Description = "肩章擦得发亮，进门先扫了一眼你的营业执照；顺手也处理些罚没物资",
                SpawnWeight = 0.5f, BuyChance = 0.35f,
                PreferredCategories = { ItemCategory.Weapon, ItemCategory.Medical },
                BudgetMin = 300, BudgetMax = 1500, GreedMin = 0.2f, GreedMax = 0.5f,
                PatienceMin = 0.3f, PatienceMax = 0.6f, Expertise = 0.85f,
            },
            new CustomerArchetype
            {
                Id = "quartermaster", DisplayName = "驻站军需官", Class = SocialClass.Official,
                Description = "拿着公家的预算采购，偶尔也倒卖点军需余货",
                SpawnWeight = 0.5f, BuyChance = 0.35f,
                PreferredCategories = { ItemCategory.Supplies, ItemCategory.Medical, ItemCategory.Weapon },
                BudgetMin = 400, BudgetMax = 2000, GreedMin = 0.4f, GreedMax = 0.7f,
                PatienceMin = 0.6f, PatienceMax = 1f, Expertise = 0.7f,
            },

            // ================= 富豪：钱多、舍得为正品珍品出高价，但同样识得破赝品 =================
            new CustomerArchetype
            {
                Id = "collector", DisplayName = "收藏家", Class = SocialClass.Tycoon,
                Description = "白手套、银手杖，对真正的好东西从不还价太狠",
                SpawnWeight = 0.2f, BuyChance = 0.8f,
                PreferredCategories = { ItemCategory.Relic },
                BudgetMin = 2000, BudgetMax = 6000, GreedMin = 0.1f, GreedMax = 0.3f,
                PatienceMin = 0.8f, PatienceMax = 1.3f, Expertise = 0.95f,
            },
            new CustomerArchetype
            {
                Id = "mine_baron", DisplayName = "矿业大亨", Class = SocialClass.Tycoon,
                Description = "金牙、雪茄、两个护卫，花钱如流水但脾气很急",
                SpawnWeight = 0.2f, BuyChance = 0.8f,
                PreferredCategories = { ItemCategory.Relic, ItemCategory.Weapon },
                BudgetMin = 1500, BudgetMax = 5000, GreedMin = 0.2f, GreedMax = 0.5f,
                PatienceMin = 0.3f, PatienceMax = 0.6f, Expertise = 0.5f,
            },
        };

        private static ItemDefinition Item(string id, string name, ItemCategory category, int basePrice,
            float volatility, float fakeChance, int rarity) => new ItemDefinition
        {
            Id = id, DisplayName = name, Category = category, BasePrice = basePrice,
            Volatility = volatility, FakeChance = fakeChance, Rarity = rarity,
        };

        private static ItemDefinition Food(string id, string name, ItemCategory category, int basePrice,
            float volatility, float fakeChance, int rarity)
        {
            var item = Item(id, name, category, basePrice, volatility, fakeChance, rarity);
            item.IsFood = true;
            return item;
        }

        private static ItemDefinition Treasure(string id, string name, ItemCategory category, int basePrice,
            float volatility, float fakeChance, int rarity, float fakeValueFactor, float appraiseDifficulty)
        {
            var item = Item(id, name, category, basePrice, volatility, fakeChance, rarity);
            item.IsTreasure = true;
            item.FakeValueFactor = fakeValueFactor;
            item.AppraiseDifficulty = appraiseDifficulty;
            return item;
        }
    }
}
