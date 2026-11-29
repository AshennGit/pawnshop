using System.Collections.Generic;
using System.Linq;

namespace Pawnshop.Core
{
    internal sealed class CustomerGenerator
    {
        private readonly GameContent _content;
        private readonly ItemFactory _itemFactory;
        private readonly List<ItemDefinition> _treasures;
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
            _treasures = content.Items.Where(i => i.IsTreasure).ToList();
        }

        public Customer Generate(IRandom rng)
        {
            var archetype = rng.PickWeighted(_content.Archetypes, a => a.SpawnWeight);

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
                // 想买的类别里可以包含珍品所在的类别，玩家可以把手里的珍品拿给他看
                customer.WantedCategory = rng.Pick(ItemsInPreferredCategories(archetype, includeTreasures: true)).Category;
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

        private IReadOnlyList<ItemDefinition> ItemsInPreferredCategories(CustomerArchetype archetype, bool includeTreasures)
        {
            var list = _content.Items
                .Where(i => (includeTreasures || !i.IsTreasure) && archetype.PreferredCategories.Contains(i.Category))
                .ToList();
            if (list.Count > 0) return list;

            var fallback = _content.Items.Where(i => includeTreasures || !i.IsTreasure).ToList();
            return fallback.Count > 0 ? fallback : _content.Items;
        }
    }
}
