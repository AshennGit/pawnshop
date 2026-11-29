using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pawnshop.Runtime.UI
{
    /// <summary>
    /// 简单的列表项复用：以场景里一个隐藏的模板为原型，按需克隆，多余的隐藏而不销毁。
    /// 每条数据一个 GameObject，数量不大时足够用；条目多的列表用 <see cref="VirtualList{T}"/>（只为可见区域创建条目）。
    /// </summary>
    public sealed class UIList<T> : IRowList<T> where T : Component
    {
        private readonly T _template;
        private readonly List<T> _items = new List<T>();

        public UIList(T template)
        {
            _template = template;
            _template.gameObject.SetActive(false);
        }

        public int Count { get; private set; }
        public T this[int index] => _items[index];

        public void SetCount(int count)
        {
            while (_items.Count < count)
            {
                _items.Add(Object.Instantiate(_template, _template.transform.parent));
            }
            for (int i = 0; i < _items.Count; i++)
            {
                bool active = i < count;
                if (_items[i].gameObject.activeSelf != active) _items[i].gameObject.SetActive(active);
            }
            Count = count;
        }

        public bool TryGetRow(int index, out T row)
        {
            row = index >= 0 && index < Count ? _items[index] : null;
            return row != null;
        }

        public void SetData(int count, Action<T, int> bind)
        {
            SetCount(count);
            for (int i = 0; i < count; i++) bind?.Invoke(_items[i], i);
        }
    }
}
