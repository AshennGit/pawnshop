using UnityEngine;

namespace Pawnshop.Runtime.UI
{
    /// <summary>提示框要显示的内容。正文支持 TMP 富文本（颜色、&lt;pos&gt; 对齐等）。</summary>
    public sealed class TooltipContent
    {
        public Sprite Icon;
        public Color IconColor = Color.white;
        public string Title = "";
        public Color TitleColor = UIColors.Neutral;
        public string Subtitle = "";
        public string Body = "";
        /// <summary>底部的灰色提示语，为空时隐藏。</summary>
        public string Footer = "";
    }
}
