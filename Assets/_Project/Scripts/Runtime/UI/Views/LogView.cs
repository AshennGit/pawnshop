using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pawnshop.Runtime.UI
{
    /// <summary>
    /// 右下角的事件日志。
    /// 新版界面：完整保留最近 <see cref="maxHistory"/> 行，可以往回翻；用变高的虚拟列表显示，
    /// 每行的高度用 TMP 按当前宽度测量后缓存（宽度变了才重测），新消息到来时如果原本就停在底部，自动滚到底。
    /// 旧版界面（没有配置 scroll）：只保留最近几行拼成一段文字。
    /// </summary>
    public sealed class LogView : MonoBehaviour
    {
        [Header("旧版：一段文字")]
        [SerializeField] private TMP_Text text;
        [SerializeField, Min(1)] private int maxLines = 9;

        [Header("新版：可滚动的虚拟列表")]
        [SerializeField] private ScrollRect scroll;
        [SerializeField] private TMP_Text lineTemplate;
        [SerializeField, Min(10)] private int maxHistory = 300;
        [SerializeField] private float lineSpacing = 4f;

        private sealed class Line
        {
            public string Text;
            public float Height = -1f;
            public float MeasuredWidth = -1f;
        }

        private readonly Queue<string> _recent = new Queue<string>();
        private readonly List<Line> _lines = new List<Line>();
        private VirtualList<TMP_Text> _list;
        private TMP_Text _measure;

        private bool IsVirtual => scroll != null && lineTemplate != null;

        private VirtualList<TMP_Text> List
        {
            get
            {
                if (_list != null) return _list;

                // 测量用的文字：和行模板同样的字体、字号、换行设置；激活一次让它完成初始化，然后关掉渲染
                _measure = Instantiate(lineTemplate, scroll.viewport != null ? scroll.viewport : scroll.transform);
                _measure.name = "Measure";
                _measure.gameObject.SetActive(true);
                _measure.enabled = false;

                _list = new VirtualList<TMP_Text>(scroll, lineTemplate, lineSpacing);
                _list.HeightProvider = HeightOf;
                _list.HeightsRebuilt += wasAtEnd => { if (wasAtEnd) _list.ScrollToEnd(); };
                return _list;
            }
        }

        /// <summary>当前保存的行数（调试和性能对比用）。</summary>
        public int LineCount => IsVirtual ? _lines.Count : _recent.Count;

        public void Append(string line)
        {
            if (!IsVirtual)
            {
                _recent.Enqueue(line);
                while (_recent.Count > maxLines) _recent.Dequeue();
                text.text = string.Join("\n", _recent);
                return;
            }

            var list = List;
            bool stickToEnd = _lines.Count == 0 || list.IsScrolledToEnd();
            _lines.Add(new Line { Text = line });
            if (_lines.Count > maxHistory) _lines.RemoveRange(0, _lines.Count - maxHistory);

            list.SetData(_lines.Count, Bind);
            if (stickToEnd) list.ScrollToEnd();
        }

        public void Clear()
        {
            _recent.Clear();
            if (text != null) text.text = "";
            _lines.Clear();
            if (IsVirtual) List.SetData(0, Bind);
        }

        private void Bind(TMP_Text row, int index) => row.text = _lines[index].Text;

        private float HeightOf(int index)
        {
            var line = _lines[index];
            float width = List.ViewportWidth;
            if (width <= 0f) return lineTemplate.fontSize * 1.3f; // 第一次布局前还不知道宽度
            if (!Mathf.Approximately(line.MeasuredWidth, width))
            {
                line.Height = Mathf.Ceil(_measure.GetPreferredValues(line.Text, width, 0f).y);
                line.MeasuredWidth = width;
            }
            return line.Height;
        }
    }
}
