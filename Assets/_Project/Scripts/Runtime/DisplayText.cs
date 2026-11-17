using Pawnshop.Core;

namespace Pawnshop.Runtime
{
    /// <summary>Core 枚举到界面文字的映射（之后可替换为本地化表）。</summary>
    public static class DisplayText
    {
        public static string Category(ItemCategory category)
        {
            switch (category)
            {
                case ItemCategory.Supplies: return "补给";
                case ItemCategory.Weapon: return "武器";
                case ItemCategory.Tech: return "科技";
                case ItemCategory.Medical: return "医疗";
                case ItemCategory.Relic: return "古物";
                default: return category.ToString();
            }
        }

        public static string Phase(DayPhase phase)
        {
            switch (phase)
            {
                case DayPhase.Morning: return "早上 · 进货";
                case DayPhase.Business: return "白天 · 营业";
                case DayPhase.Evening: return "晚上 · 结算";
                case DayPhase.GameOver: return "游戏结束";
                default: return phase.ToString();
            }
        }

        public static string Result(GameResult result)
        {
            switch (result)
            {
                case GameResult.Won: return "达成目标，补给站站稳了脚跟！";
                case GameResult.TargetMissed: return "撑到了最后，但没有达成目标资金";
                case GameResult.Bankrupt: return "连续交不起房租，补给站倒闭了";
                default: return "";
            }
        }

        /// <summary>根据顾客情绪给出暗示，而不是直接暴露数值。</summary>
        public static string Mood(float mood)
        {
            if (mood > 0.75f) return "神色平静";
            if (mood > 0.5f) return "微微皱眉";
            if (mood > 0.25f) return "有些不耐烦了";
            return "看起来随时要走";
        }
    }
}
