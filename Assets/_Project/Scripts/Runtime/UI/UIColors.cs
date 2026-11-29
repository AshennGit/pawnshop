using UnityEngine;

namespace Pawnshop.Runtime.UI
{
    /// <summary>界面配色。UI 素材都是白 / 灰度图，靠这些颜色着色。</summary>
    public static class UIColors
    {
        public static readonly Color Background = Hex(0x0B1015);
        public static readonly Color Primary = Hex(0x4FD1E8);   // 青
        public static readonly Color Accent = Hex(0xF2A541);    // 琥珀
        public static readonly Color Neutral = Hex(0xBEC8D2);
        public static readonly Color Dim = Hex(0x788290);
        public static readonly Color Danger = Hex(0xE85A4F);
        public static readonly Color Positive = Hex(0x6EDC8C);
        public static readonly Color DarkText = Hex(0x0F191E);
        public static readonly Color Rare = Hex(0xC792EA);      // 紫：珍品、富豪

        /// <summary>阶级配色：拾荒者灰、商人琥珀、公务人员青、富豪紫。</summary>
        public static Color ForClass(Pawnshop.Core.SocialClass socialClass)
        {
            switch (socialClass)
            {
                case Pawnshop.Core.SocialClass.Merchant: return Accent;
                case Pawnshop.Core.SocialClass.Official: return Primary;
                case Pawnshop.Core.SocialClass.Tycoon: return Rare;
                default: return Neutral;
            }
        }

        // 中文习惯：涨红跌绿
        public static Color PriceUp => Danger;
        public static Color PriceDown => Positive;

        public static Color WithAlpha(this Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>用于 TMP 富文本 &lt;color=#xxxxxx&gt;。</summary>
        public static string Tag(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        private static Color Hex(int rgb) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }
}
