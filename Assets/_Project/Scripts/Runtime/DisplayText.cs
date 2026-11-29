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

        public static string Class(SocialClass socialClass)
        {
            switch (socialClass)
            {
                case SocialClass.Scavenger: return "底层拾荒者";
                case SocialClass.Merchant: return "商人";
                case SocialClass.Official: return "公务人员";
                case SocialClass.Tycoon: return "富豪";
                default: return socialClass.ToString();
            }
        }

        /// <summary>把珍品拿给不同阶级的顾客看时的第一反应。</summary>
        public static string TreasureReaction(SocialClass socialClass)
        {
            switch (socialClass)
            {
                case SocialClass.Scavenger: return "两眼放光，又摸了摸干瘪的钱袋";
                case SocialClass.Merchant: return "眯起眼睛，从怀里掏出了放大镜";
                case SocialClass.Official: return "戴上白手套：「成交前我得仔细验一验」";
                case SocialClass.Tycoon: return "身子往前一倾，眼睛一下子亮了";
                default: return "仔细打量着这件东西";
            }
        }

        /// <summary>赝品珍品败露时的场面描写。</summary>
        public static string Exposed(SocialClass socialClass, string customer, string item)
        {
            switch (socialClass)
            {
                case SocialClass.Merchant:
                    return $"{customer}把{item}翻过来看了两眼，冷笑一声：「拿假货糊弄同行？」转身就叫来了巡检队。";
                case SocialClass.Official:
                    return $"{customer}当场亮出证件：「伪造珍品，倒卖赃物——跟我们走一趟。」";
                case SocialClass.Tycoon:
                    return $"{customer}的护卫一把按住了你：「敢骗到老子头上？」你被扭送进了拘留所。";
                default:
                    return $"{customer}识破了{item}是赝品，叫来了巡检队。";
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
