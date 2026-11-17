using System.Collections.Generic;
using System.Linq;

namespace Pawnshop.Core
{
    internal sealed class CustomerGenerator
    {
        private readonly GameContent _content;
        private readonly ItemFactory _itemFactory;
        private int _nextId = 1;

        public CustomerGenerator(GameContent content, ItemFactory itemFactory)
        {
            _content = content;
            _itemFactory = itemFactory;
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

            var candidates = ItemsInPreferredCategories(archetype);
            if (customer.Intent == CustomerIntent.Buy)
            {
                customer.WantedCategory = rng.Pick(candidates).Category;
            }
            else
            {
                // 越稀有的东西越少有人拿来卖
                var def = rng.PickWeighted(candidates, i => 1f / i.Rarity);
                customer.OfferedItem = _itemFactory.CreateSecondHand(def, rng);
                customer.WantedCategory = def.Category;
            }

            return customer;
        }

        private IReadOnlyList<ItemDefinition> ItemsInPreferredCategories(CustomerArchetype archetype)
        {
            var list = _content.Items.Where(i => archetype.PreferredCategories.Contains(i.Category)).ToList();
            return list.Count > 0 ? list : _content.Items;
        }
    }
}
