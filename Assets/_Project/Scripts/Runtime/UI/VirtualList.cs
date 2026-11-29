using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace Pawnshop.Runtime.UI
{
    /// <summary>列表的统一接口：Presenter 只管「有多少条、第 i 条怎么显示」，不关心底下是普通列表还是虚拟列表。</summary>
    public interface IRowList<T> where T : Component
    {
        int Count { get; }

        /// <summary>设置条目数和绑定函数。虚拟列表只在条目滚进可视区域时才调用 bind。</summary>
        void SetData(int count, Action<T, int> bind);

        /// <summary>第 index 条数据当前对应的行；虚拟列表里没滚到可视区域的条目返回 false。</summary>
        bool TryGetRow(int index, out T row);
    }

    /// <summary>
    /// UGUI 虚拟滚动列表：不管有多少条数据，只为可视区域（外加上下各 <see cref="Buffer"/> 条）创建行，
    /// 滚动时把滚出去的行回收、换个位置重新绑定给新滚进来的数据。
    ///
    /// - 行高可以固定（仓库、市场），也可以每条不同（日志的长句会换行）：
    ///   每条的顶部位置存成前缀和数组，找第一条可见的行用二分查找，滚动时是 O(log n) + O(可见行数)。
    /// - 内容节点（ScrollRect.content）上不能有 LayoutGroup / ContentSizeFitter，行的位置和内容高度都由这里算。
    /// - 和 <see cref="UIList{T}"/> 的区别：UIList 每条数据一个 GameObject，加上 VerticalLayoutGroup 每次改动都要重排全部；
    ///   这里 GameObject 数量恒定，重排只发生在可见的几行上。
    /// </summary>
    public sealed class VirtualList<T> : IRowList<T> where T : Component
    {
        /// <summary>可视区域上下各多准备几行，快速滚动时不容易看到空白。</summary>
        public const int Buffer = 1;

        private static readonly ProfilerMarker UpdateMarker = new ProfilerMarker("VirtualList.UpdateVisible");
        private static readonly ProfilerMarker SetDataMarker = new ProfilerMarker("VirtualList.SetData");

        private readonly ScrollRect _scroll;
        private readonly RectTransform _content;
        private readonly T _template;
        private readonly float _spacing;
        private readonly float _fixedHeight;

        private readonly Dictionary<int, T> _active = new Dictionary<int, T>();
        private readonly Stack<T> _pool = new Stack<T>();
        private readonly List<int> _recycle = new List<int>();

        private Action<T, int> _bind;
        private Func<int, float> _heightOf;
        private float[] _tops = new float[16]; // _tops[i] = 第 i 行顶部到内容顶部的距离；_tops[Count] = 内容总高
        private int _first = -1, _last = -1;
        private Vector2 _lastViewSize;

        public VirtualList(ScrollRect scroll, T template, float spacing = 8f, float fixedHeight = -1f)
        {
            _scroll = scroll ? scroll : throw new ArgumentNullException(nameof(scroll));
            _content = scroll.content;
            _template = template;
            _spacing = spacing;
            _fixedHeight = fixedHeight > 0 ? fixedHeight : MeasureTemplate(template);
            _template.gameObject.SetActive(false);

            // 内容节点：顶端对齐、横向撑满，高度由数据决定
            _content.anchorMin = new Vector2(0, 1);
            _content.anchorMax = new Vector2(1, 1);
            _content.pivot = new Vector2(0.5f, 1);

            var driver = scroll.GetComponent<VirtualListDriver>();
            if (driver == null) driver = scroll.gameObject.AddComponent<VirtualListDriver>();
            driver.OnLateUpdate += Tick;
        }

        public int Count { get; private set; }

        /// <summary>视口宽度变化导致行高重算之后触发；参数 = 重算前是否停在底部（日志靠它保持「跟随最新」）。</summary>
        public event Action<bool> HeightsRebuilt;

        /// <summary>当前创建了多少行（激活的 + 池里的），用来和数据量对比。</summary>
        public int CreatedRows => _active.Count + _pool.Count;

        public int VisibleRows => _active.Count;

        /// <summary>每条的高度不同时设置（例如按文字测量）；为 null 时用模板的固定高度。</summary>
        public Func<int, float> HeightProvider
        {
            get => _heightOf;
            set { _heightOf = value; RebuildOffsets(); UpdateVisible(rebindAll: true); }
        }

        public float ContentHeight => Count > 0 ? _tops[Count] - _spacing : 0f;

        public float ViewportHeight => Viewport.rect.height;

        public float ViewportWidth => Viewport.rect.width;

        private RectTransform Viewport => _scroll.viewport != null ? _scroll.viewport : (RectTransform)_scroll.transform;

        public void SetData(int count, Action<T, int> bind)
        {
            using (SetDataMarker.Auto())
            {
                Count = Math.Max(0, count);
                _bind = bind;
                RebuildOffsets();
                UpdateVisible(rebindAll: true);
            }
        }

        public bool TryGetRow(int index, out T row) => _active.TryGetValue(index, out row);

        /// <summary>数据内容变了但条数没变：只重新绑定可见的行。</summary>
        public void RefreshVisible() => UpdateVisible(rebindAll: true);

        /// <summary>行高变了（例如列表宽度变化后文字换行不同）：重算位置。</summary>
        public void InvalidateHeights()
        {
            RebuildOffsets();
            UpdateVisible(rebindAll: true);
        }

        /// <summary>立即按当前滚动位置更新可见行（平时由 LateUpdate 自动调用；编辑器里的性能测试没有 LateUpdate，手动调）。</summary>
        public void ForceUpdate() => Tick();

        public bool IsScrolledToEnd(float tolerance = 4f) =>
            _content.anchoredPosition.y >= ContentHeight - ViewportHeight - tolerance;

        public void ScrollToEnd()
        {
            _scroll.StopMovement();
            float y = Mathf.Max(0f, ContentHeight - ViewportHeight);
            _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, y);
            UpdateVisible(rebindAll: false);
        }

        // ---------------- 内部 ----------------

        private static float MeasureTemplate(T template)
        {
            var le = template.GetComponent<LayoutElement>();
            if (le != null && le.preferredHeight > 0) return le.preferredHeight;
            float h = ((RectTransform)template.transform).rect.height;
            return h > 0 ? h : 40f;
        }

        private float HeightOf(int index) => _heightOf != null ? Mathf.Max(1f, _heightOf(index)) : _fixedHeight;

        private void RebuildOffsets()
        {
            if (_tops.Length < Count + 1) Array.Resize(ref _tops, Mathf.NextPowerOfTwo(Count + 1));
            float y = 0f;
            for (int i = 0; i < Count; i++)
            {
                _tops[i] = y;
                y += HeightOf(i) + _spacing;
            }
            _tops[Count] = y;
            _content.sizeDelta = new Vector2(_content.sizeDelta.x, ContentHeight);
        }

        /// <summary>最后一个顶部 ≤ y 的行（二分查找）。</summary>
        private int IndexAt(float y)
        {
            int lo = 0, hi = Count - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (_tops[mid] <= y) lo = mid;
                else hi = mid - 1;
            }
            return lo;
        }

        private void Tick()
        {
            // 每帧只比较两个数：滚动位置变了、或者视口大小变了（分辨率变化）才更新
            var size = Viewport.rect.size;
            if (size != _lastViewSize)
            {
                bool widthChanged = !Mathf.Approximately(size.x, _lastViewSize.x);
                bool wasAtEnd = IsScrolledToEnd();
                _lastViewSize = size;
                if (widthChanged && _heightOf != null) RebuildOffsets();
                UpdateVisible(rebindAll: widthChanged);
                if (widthChanged && _heightOf != null) HeightsRebuilt?.Invoke(wasAtEnd);
                return;
            }
            UpdateVisible(rebindAll: false);
        }

        private void UpdateVisible(bool rebindAll)
        {
            using (UpdateMarker.Auto())
            {
                int first = -1, last = -1;
                if (Count > 0)
                {
                    float top = Mathf.Max(0f, _content.anchoredPosition.y);
                    first = Mathf.Max(0, IndexAt(top) - Buffer);
                    last = Mathf.Min(Count - 1, IndexAt(top + ViewportHeight) + Buffer);
                }
                if (!rebindAll && first == _first && last == _last) return;
                _first = first;
                _last = last;

                // 回收可见范围外的行
                _recycle.Clear();
                foreach (var pair in _active)
                    if (pair.Key < first || pair.Key > last) _recycle.Add(pair.Key);
                foreach (int index in _recycle)
                {
                    var row = _active[index];
                    _active.Remove(index);
                    row.gameObject.SetActive(false);
                    _pool.Push(row);
                }

                if (first < 0) return;
                for (int i = first; i <= last; i++)
                {
                    bool isNew = !_active.TryGetValue(i, out var row);
                    if (isNew)
                    {
                        row = _pool.Count > 0 ? _pool.Pop() : CreateRow();
                        _active.Add(i, row);
                        row.gameObject.SetActive(true);
                    }
                    if (isNew || rebindAll)
                    {
                        Place(row, i);
                        _bind?.Invoke(row, i);
                    }
                }
            }
        }

        private T CreateRow()
        {
            var row = UnityEngine.Object.Instantiate(_template, _content);
            var rt = (RectTransform)row.transform;
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            return row;
        }

        private void Place(T row, int index)
        {
            var rt = (RectTransform)row.transform;
            rt.anchoredPosition = new Vector2(0f, -_tops[index]);
            rt.sizeDelta = new Vector2(0f, HeightOf(index));
        }
    }

    /// <summary>给虚拟列表提供 LateUpdate（列表本身是普通 C# 对象）。挂在 ScrollRect 上，运行时自动添加。</summary>
    [DisallowMultipleComponent]
    public sealed class VirtualListDriver : MonoBehaviour
    {
        public event Action OnLateUpdate;

        private void LateUpdate() => OnLateUpdate?.Invoke();
    }
}
