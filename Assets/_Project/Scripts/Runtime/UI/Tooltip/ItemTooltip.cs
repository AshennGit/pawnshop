using System.Text;
using Pawnshop.Core;
using UnityEngine;

namespace Pawnshop.Runtime.UI
{
    /// <summary>
    /// 把一件物品整理成提示框内容。只展示玩家「应该知道」的信息：
    /// 未鉴定的物品不泄露品质和真伪，只给模糊的风险提示。
    /// </summary>
    public static class ItemTooltip
    {
        private const string ValueColumn = "<pos=34%>";

        public static TooltipContent Build(UIContext ctx, ItemInstance item)
        {
            var def = item.Definition;
            var market = ctx.Session.Market;
            int price = market.GetPrice(def);
            var sb = new StringBuilder();

            Line(sb, "今日市价", $"{price}　{Change(market.GetDailyChange(def))}");
            Line(sb, "入手成本", item.CostBasis > 0 ? item.CostBasis.ToString() : "—");

            string footer;
            if (item.IsAppraised)
            {
                int value = item.GetTrueValue(market);
                if (item.IsFake)
                {
                    Line(sb, "真伪", Colored("赝品", UIColors.Danger));
                    footer = item.IsTreasure
                        ? "赝品珍品：拾荒者看不出来，卖给商人、公务人员或富豪会当场败露，被拘留。"
                        : $"赝品只值正品的 {def.FakeValueFactor:0%}，能出手就尽快出手吧。";
                }
                else
                {
                    Line(sb, "真伪", Colored("正品", UIColors.Positive));
                    Line(sb, "品质", $"{QualityName(item.Quality)}（{item.Quality:0%}）");
                    footer = "";
                }
                Line(sb, "估值", value.ToString());
                int margin = value - item.CostBasis;
                Line(sb, "预计盈亏", Colored(margin >= 0 ? $"+{margin}" : margin.ToString(),
                    margin >= 0 ? UIColors.Positive : UIColors.Danger));
            }
            else
            {
                Line(sb, "真伪", Colored("未知", UIColors.Dim));
                Line(sb, "品质", Colored("未知", UIColors.Dim));
                Line(sb, "估值", $"约 {price}" + Colored("（按标准品估算）", UIColors.Dim));
                if (item.IsTreasure)
                {
                    Line(sb, "赝品约", Colored(def.FakeReferencePrice(market).ToString(), UIColors.Danger));
                    footer = "珍品的真伪是隐藏标签，鉴定成功才会揭晓，鉴定也可能失手。卖给拾荒者以外的人前最好先验明正身。";
                }
                else
                {
                    footer = "未鉴定：实际价值可能和估值相差很大。";
                    if (def.FakeChance >= 0.2f) footer += "这类货赝品不少，小心。";
                }
            }

            Line(sb, "行情", Volatility(def.Volatility), last: true);

            // 剧情物品的一行小字盖掉默认提示
            if (!string.IsNullOrEmpty(def.Flavor)) footer = def.Flavor;

            return new TooltipContent
            {
                Icon = ctx.ItemIcon(def),
                IconColor = UIContext.ItemColor(def),
                Title = def.DisplayName,
                TitleColor = UIContext.ItemColor(def),
                Subtitle = $"{DisplayText.Category(def.Category)}类　{Stars(def.Rarity)}" +
                           (def.IsTreasure ? $"　{Colored("珍品", UIColors.Rare)}" : "") +
                           (def.IsUnique ? $"　{Colored("独一无二", UIColors.Rare)}" : ""),
                Body = sb.ToString(),
                Footer = footer,
            };
        }

        private static void Line(StringBuilder sb, string label, string value, bool last = false)
        {
            sb.Append(Colored(label, UIColors.Dim)).Append(ValueColumn).Append(value);
            if (!last) sb.Append('\n');
        }

        private static string Colored(string text, Color color) => $"<color={UIColors.Tag(color)}>{text}</color>";

        /// <summary>涨红跌绿（中文习惯）。</summary>
        private static string Change(float change)
        {
            if (Mathf.Abs(change) < 0.005f) return Colored("持平", UIColors.Dim);
            return change > 0
                ? Colored($"▲{change:0%}", UIColors.PriceUp)
                : Colored($"▼{-change:0%}", UIColors.PriceDown);
        }

        private static string QualityName(float quality)
        {
            if (quality < 0.8f) return "磨损";
            if (quality < 0.95f) return "一般";
            if (quality < 1.05f) return "标准";
            if (quality < 1.15f) return "精良";
            return "完美";
        }

        private static string Volatility(float volatility)
        {
            if (volatility < 0.1f) return "平稳";
            if (volatility < 0.2f) return "有起伏";
            return Colored("波动剧烈", UIColors.Accent);
        }

        private static string Stars(int rarity)
        {
            rarity = Mathf.Clamp(rarity, 1, 5);
            return Colored(new string('★', rarity), UIColors.Accent) + Colored(new string('☆', 5 - rarity), UIColors.Dim);
        }
    }
}
