using System.Collections.Generic;

namespace Pawnshop.Core.Simulation
{
    /// <summary>
    /// 示例事件。用代码描述节点图，单元测试和「生成示例数据」菜单共用；
    /// 生成成 ScriptableObject 之后，就可以在事件节点编辑器里打开、修改。
    /// </summary>
    public static class SampleIncidents
    {
        internal const string End = "end";

        public static List<IncidentDefinition> Create() => new List<IncidentDefinition>
        {
            Sandstorm(), StrandedCaravan(), Inspection(), Rumor(), Regulars(), StreetKid(),
        };

        // 沙暴：补给涨价；花钱加固，或者赌一把仓库不进沙
        private static IncidentDefinition Sandstorm() => Incident("sandstorm", "沙暴将至", weight: 1f, minDay: 2,
            StartAt("shock"),
            Do("shock", IncidentEffect.MarketShock, "warn", category: ItemCategory.Supplies, value: 1.4f),
            Say("warn", "广播", "气象站预警：今晚有强沙暴过境，补给线可能中断几天。补给类的货今天全面涨价。",
                ("花 40 加固门窗", "fix"), ("不管它", "gamble")),
            Do("fix", IncidentEffect.Money, End, amount: -40),
            If("gamble", IncidentCondition.Chance, 0.5f, "unlucky", "lucky"),
            Say("unlucky", "", "沙暴过后，仓库的后窗被吹开了一道缝，地上全是沙子。", ("清点损失", "lose")),
            Do("lose", IncidentEffect.LoseItem, End, category: ItemCategory.Supplies),
            Say("lucky", "", "运气不错，沙暴从补给站边上绕了过去。"),
            EndNode());

        // 落难商队：便宜收一件货，但真伪不明
        private static IncidentDefinition StrandedCaravan() => Incident("stranded_caravan", "落难商队", weight: 1f, minDay: 2,
            StartAt("ask"),
            Say("ask", "商队领队", "我们的车陷在沙地里了，急需现金修车。这块导航芯片 200 卖你，比市价便宜一大截。",
                ("买下（200）", "check"), ("婉拒", End)),
            If("check", IncidentCondition.MoneyAtLeast, 200f, "pay", "broke"),
            Do("pay", IncidentEffect.Money, "give", amount: -200),
            Do("give", IncidentEffect.GiveItem, "thanks", itemId: "nav_chip", amount: 200),
            Say("thanks", "商队领队", "谢了老板！东西你收好，后会有期。"),
            Say("broke", "", "你翻了翻钱箱，钱不够。领队叹了口气，走了。"),
            EndNode());

        // 巡查：有珍品的话可能被罚款；也可以花钱了事
        private static IncidentDefinition Inspection() => Incident("inspection", "例行巡查", weight: 0.8f, minDay: 3,
            StartAt("ask"),
            Say("ask", "巡检队", "例行检查。最近黑市假货很多，你店里的东西都有来路吧？",
                ("配合检查", "has_treasure"), ("塞点好处（80）", "bribe")),
            If("has_treasure", IncidentCondition.HasTreasure, 0f, "luck", "clean"),
            If("luck", IncidentCondition.Chance, 0.5f, "fined_talk", "ok"),
            Say("fined_talk", "巡检队", "这件珍品的来路说不清楚，按规定要罚款。", ("认罚", "fine")),
            Do("fine", IncidentEffect.Money, End, amount: -150),
            Say("ok", "巡检队", "好，手续齐全。打扰了。"),
            Say("clean", "巡检队", "都是些普通货，没问题。打扰了。"),
            Do("bribe", IncidentEffect.Money, "bribe_talk", amount: -80),
            Say("bribe_talk", "巡检队", "我们什么也没看见。"),
            EndNode());

        // 黑市传闻：花钱买消息，可能是真的（科技件涨价），也可能被骗
        private static IncidentDefinition Rumor() => Incident("rumor", "黑市传闻", weight: 0.8f, minDay: 2, oncePerRun: true,
            StartAt("ask"),
            Say("ask", "神秘人", "想知道今天哪类货有人高价收吗？50 块，消息保真。",
                ("付钱听听（50）", "pay"), ("没兴趣", End)),
            Do("pay", IncidentEffect.Money, "roll", amount: -50),
            If("roll", IncidentCondition.Chance, 0.65f, "true_talk", "scam"),
            Say("true_talk", "神秘人", "科技件。北边的工程队今天要大批收货，价钱好说。", ("记下了", "shock")),
            Do("shock", IncidentEffect.MarketShock, End, category: ItemCategory.Tech, value: 1.35f),
            Say("scam", "神秘人", "嘿嘿，消息嘛……信不信由你。", ("这钱白花了", End)),
            EndNode());

        // 熟客：今天多来几位顾客
        private static IncidentDefinition Regulars() => Incident("regulars", "熟客引荐", weight: 0.8f, minDay: 3,
            StartAt("talk"),
            Say("talk", "老主顾", "老板，你这儿价格公道，我叫了几个朋友今天过来看看。", ("欢迎欢迎", "extra")),
            Do("extra", IncidentEffect.ExtraCustomers, End, amount: 3),
            EndNode());

        // 流浪儿：给口粮会带来回头客，给钱只是心安
        private static IncidentDefinition StreetKid() => Incident("street_kid", "门口的孩子", weight: 0.6f, minDay: 2,
            StartAt("ask"),
            Say("ask", "流浪儿", "老板，能给点吃的吗？我两天没吃东西了。",
                ("给一份补给", "has_food"), ("给 20 块钱", "coins"), ("赶走", End)),
            If("has_food", IncidentCondition.HasCategory, 0f, "give_food", "no_food", ItemCategory.Supplies),
            Do("give_food", IncidentEffect.LoseItem, "grateful", category: ItemCategory.Supplies),
            Say("grateful", "流浪儿", "谢谢老板！我会让大家都来你这儿买东西。", ("去吧", "extra")),
            Do("extra", IncidentEffect.ExtraCustomers, End, amount: 2),
            Say("no_food", "", "仓库里一点补给都没有了，你只好摸了摸孩子的头。"),
            Do("coins", IncidentEffect.Money, "coins_talk", amount: -20),
            Say("coins_talk", "流浪儿", "谢谢老板！"),
            EndNode());

        // ---------------- 构建工具 ----------------

        private static IncidentDefinition Incident(string id, string title, float weight, int minDay, params IncidentNode[] nodes) =>
            Incident(id, title, weight, minDay, false, nodes);

        private static IncidentDefinition Incident(string id, string title, float weight, int minDay, bool oncePerRun,
            params IncidentNode[] nodes) =>
            new IncidentDefinition
            {
                Id = id, Title = title, Weight = weight, MinDay = minDay, OncePerRun = oncePerRun,
                Nodes = new List<IncidentNode>(nodes),
            };

        internal static IncidentNode Node(string id, IncidentNodeType type, params string[] targets)
        {
            var n = new IncidentNode { Id = id, Type = type };
            foreach (var t in targets) n.Outputs.Add(new IncidentPort { Target = t });
            return n;
        }

        internal static IncidentNode StartAt(string next) => Node("start", IncidentNodeType.Start, next);

        internal static IncidentNode EndNode() => Node(End, IncidentNodeType.End);

        /// <summary>对话节点；不给选项时只有一个「继续」，然后事件结束。</summary>
        internal static IncidentNode Say(string id, string speaker, string text, params (string label, string target)[] choices)
        {
            var n = Node(id, IncidentNodeType.Dialogue);
            n.Speaker = speaker;
            n.Text = text;
            foreach (var (label, target) in choices) n.Outputs.Add(new IncidentPort { Label = label, Target = target });
            return n;
        }

        internal static IncidentNode If(string id, IncidentCondition condition, float value, string yes, string no,
            ItemCategory category = default)
        {
            var n = Node(id, IncidentNodeType.Condition, yes, no);
            n.Outputs[0].Label = "是";
            n.Outputs[1].Label = "否";
            n.Condition = condition;
            n.Value = value;
            n.Category = category;
            return n;
        }

        internal static IncidentNode Do(string id, IncidentEffect effect, string next, int amount = 0, float value = 0f,
            ItemCategory category = default, string itemId = null, bool appraised = false)
        {
            var n = Node(id, IncidentNodeType.Effect, next);
            n.Effect = effect;
            n.Amount = amount;
            n.Value = value;
            n.Category = category;
            n.ItemId = itemId;
            n.Appraised = appraised;
            return n;
        }
    }
}
