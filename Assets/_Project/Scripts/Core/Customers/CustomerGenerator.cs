using System.Collections.Generic;
using System.Linq;

namespace Pawnshop.Core
{
    internal sealed class CustomerGenerator
    {
        private readonly GameContent _content;
        private readonly ItemFactory _itemFactory;
        private readonly List<ItemDefinition> _treasures;
        private readonly List<CustomerArchetype> _randomArchetypes;
        private int _nextId = 1;

        /// <summary>下一位顾客的编号（存档用）。</summary>
        public int NextId
        {
            get => _nextId;
            set => _nextId = System.Math.Max(1, value);
        }

        public CustomerGenerator(GameContent content, ItemFactory itemFactory)
        {
            _content = content;
            _itemFactory = itemFactory;
            _treasures = content.Items.Where(i => i.IsTreasure && !i.IsUnique).ToList();
            // 剧情来客由 GameSession 按天数安排，不参与随机抽取
            _randomArchetypes = content.Archetypes.Where(a => !a.IsScripted).ToList();
        }

        /// <summary>按权重随机抽一位普通顾客。</summary>
        public Customer Generate(IRandom rng) => Generate(rng.PickWeighted(_randomArchetypes, a => a.SpawnWeight), rng);

        /// <summary>按指定模板生成一位顾客（剧情来客用）。</summary>
        public Customer Generate(CustomerArchetype archetype, IRandom rng)
        {
            var customer = new Customer
            {
                Id = _nextId++,
                Archetype = archetype,
                Intent = rng.Chance(archetype.BuyChance) ? CustomerIntent.Buy : CustomerIntent.Sell,
                Budget = rng.Range(archetype.BudgetMin, archetype.BudgetMax + 1),
                Greed = rng.Range(archetype.GreedMin, archetype.GreedMax),
                Patience = rng.Range(archetype.PatienceMin, archetype.PatienceMax),
                Urgency = rng.Value(),
                Expertise = archetype.Expertise,
            };

            if (customer.Intent == CustomerIntent.Buy)
            {
                if (archetype.WantsFoodOnly)
                {
                    // 只要吃的：想买的类别取食物所在的类别（只用于显示，能不能拿给他看见 GameSession.WouldLookAt）
                    var food = _content.Items.FirstOrDefault(i => i.IsFood && !i.IsUnique);
                    customer.WantedCategory = food?.Category ?? ItemCategory.Supplies;
                }
                else
                {
                    // 想买的类别里可以包含珍品所在的类别，玩家可以把手里的珍品拿给他看
                    customer.WantedCategory = rng.Pick(ItemsInPreferredCategories(archetype, includeTreasures: true)).Category;
                }
            }
            else
            {
                // 珍品只会从配置了 TreasureOfferChance 的顾客（目前只有商人）手里流出，批发市场不卖
                bool offerTreasure = archetype.TreasureOfferChance > 0f && _treasures.Count > 0
                                     && rng.Chance(archetype.TreasureOfferChance);
                var pool = offerTreasure ? _treasures : ItemsInPreferredCategories(archetype, includeTreasures: false);

                // 越稀有的东西越少有人拿来卖
                var def = rng.PickWeighted(pool, i => 1f / i.Rarity);
                customer.OfferedItem = _itemFactory.CreateSecondHand(def, rng, archetype.FakeChanceFactor);
                customer.WantedCategory = def.Category;
            }

            return customer;
        }

        /// <summary>偏好类别下的商品（独一份的剧情物品不算：没人会拿来卖，也不该决定顾客想买什么）。</summary>
        private IReadOnlyList<ItemDefinition> ItemsInPreferredCategories(CustomerArchetype archetype, bool includeTreasures)
        {
            var list = _content.Items
                .Where(i => !i.IsUnique && (includeTreasures || !i.IsTreasure) && archetype.PreferredCategories.Contains(i.Category))
                .ToList();
            if (list.Count > 0) return list;

            var fallback = _content.Items.Where(i => !i.IsUnique && (includeTreasures || !i.IsTreasure)).ToList();
            return fallback.Count > 0 ? fallback : _content.Items;
        }
    }
}
