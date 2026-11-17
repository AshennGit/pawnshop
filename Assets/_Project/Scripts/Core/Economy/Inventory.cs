using System.Collections.Generic;

namespace Pawnshop.Core
{
    public sealed class Inventory
    {
        private readonly List<ItemInstance> _items = new List<ItemInstance>();

        public Inventory(int capacity)
        {
            Capacity = capacity;
        }

        public int Capacity { get; }
        public int Count => _items.Count;
        public bool IsFull => _items.Count >= Capacity;
        public IReadOnlyList<ItemInstance> Items => _items;

        public bool Contains(ItemInstance item) => _items.Contains(item);

        // 只允许 GameSession 修改仓库，保证金钱和库存变动总是成对发生
        internal bool Add(ItemInstance item)
        {
            if (item == null || IsFull) return false;
            _items.Add(item);
            return true;
        }

        internal bool Remove(ItemInstance item) => _items.Remove(item);
    }
}
