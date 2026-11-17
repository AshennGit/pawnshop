using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Pawnshop.Runtime.UI
{
    /// <summary>右下角的事件日志，只保留最近若干行，新消息在最下面。</summary>
    public sealed class LogView : MonoBehaviour
    {
        [SerializeField] private TMP_Text text;
        [SerializeField, Min(1)] private int maxLines = 9;

        private readonly Queue<string> _lines = new Queue<string>();

        public void Append(string line)
        {
            _lines.Enqueue(line);
            while (_lines.Count > maxLines) _lines.Dequeue();
            text.text = string.Join("\n", _lines);
        }

        public void Clear()
        {
            _lines.Clear();
            text.text = "";
        }
    }
}
