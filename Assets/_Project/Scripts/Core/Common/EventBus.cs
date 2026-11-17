using System;
using System.Collections.Generic;

namespace Pawnshop.Core
{
    /// <summary>
    /// 类型安全的事件总线。Core 发布事件，表现层（UI）和工具（模拟器统计）订阅，二者互不依赖。
    /// 事件约束为 struct，发布时不产生堆分配。
    /// </summary>
    public sealed class EventBus
    {
        private readonly Dictionary<Type, Delegate> _handlers = new Dictionary<Type, Delegate>();

        public void Subscribe<T>(Action<T> handler) where T : struct
        {
            if (handler == null) return;
            var type = typeof(T);
            _handlers[type] = _handlers.TryGetValue(type, out var existing)
                ? Delegate.Combine(existing, handler)
                : handler;
        }

        public void Unsubscribe<T>(Action<T> handler) where T : struct
        {
            if (handler == null) return;
            var type = typeof(T);
            if (!_handlers.TryGetValue(type, out var existing)) return;

            var remaining = Delegate.Remove(existing, handler);
            if (remaining == null) _handlers.Remove(type);
            else _handlers[type] = remaining;
        }

        public void Publish<T>(T evt) where T : struct
        {
            if (_handlers.TryGetValue(typeof(T), out var handler))
            {
                ((Action<T>)handler).Invoke(evt);
            }
        }

        public void Clear() => _handlers.Clear();
    }
}
