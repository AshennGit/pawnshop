using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pawnshop.Core;
using Pawnshop.Core.Simulation;
using static Pawnshop.Core.Simulation.SampleIncidents;

namespace Pawnshop.Tests
{
    public class IncidentTests
    {
        private static IncidentDefinition Def(string id, params IncidentNode[] nodes) =>
            new IncidentDefinition { Id = id, Title = id, MinDay = 1, Nodes = new List<IncidentNode>(nodes) };

        /// <summary>关掉随机事件，推进到第 2 天早上，方便手动触发指定事件。</summary>
        private static GameSession SessionOnDay2(int startingMoney = 1000, int seed = 1)
        {
            var content = SampleContent.Create();
            content.Rules.IncidentChancePerDay = 0f;
            content.Rules.StartingMoney = startingMoney;
            content.Rules.DailyRent = 100; // 下面的用例按房租 100 算账，不跟着默认数值变
            var s = new GameSession(content, seed);
            s.OpenShop();
            while (s.Phase == DayPhase.Business) s.DismissCustomer();
            s.StartNextDay();
            Assert.AreEqual(DayPhase.Morning, s.Phase);
            Assert.IsNull(s.ActiveIncident);
            return s;
        }

        private static IncidentDefinition Sample(string id) => SampleIncidents.Create().First(d => d.Id == id);

        [Test]
        public void SampleIncidents_AllValid()
        {
            var content = SampleContent.Create();
            foreach (var def in content.Incidents)
                CollectionAssert.IsEmpty(def.Validate(content.FindItem), def.Id);
        }

        [Test]
        public void Dialogue_WaitsForChoice_AndBlocksMorning()
        {
            var s = SessionOnDay2();
            Assert.IsTrue(s.StartIncident(Sample("regulars")));

            Assert.IsNotNull(s.ActiveIncident);
            Assert.AreEqual("talk", s.ActiveIncident.Current.Id);
            Assert.IsFalse(s.CanOpenShop);
            Assert.IsFalse(s.BuyWholesale(s.Content.Items[0]));
            s.OpenShop();
            Assert.AreEqual(DayPhase.Morning, s.Phase, "事件没处理完不能开门");
        }

        [Test]
        public void ExtraCustomers_AddToTodaysQueue()
        {
            var s = SessionOnDay2();
            s.StartIncident(Sample("regulars"));
            Assert.IsTrue(s.ChooseIncidentOption(0));
            Assert.IsNull(s.ActiveIncident);

            s.OpenShop();
            int visitors = s.Content.Archetypes.Count(a => a.FixedDay == 2); // 第 2 天固定上门的剧情来客（白原一春）额外算
            Assert.AreEqual(s.CustomersToday, s.CustomersWaiting + 1); // +1 = 已经在柜台前的那位
            Assert.That(s.CustomersToday, Is.InRange(s.Rules.CustomersPerDayMin + 3 + visitors, s.Rules.CustomersPerDayMax + 3 + visitors));
        }

        [Test]
        public void Condition_TakesYesBranch_WhenAffordable()
        {
            var s = SessionOnDay2();
            int before = s.Money;
            var outcomes = new List<IncidentOutcome>();
            s.Events.Subscribe<IncidentUpdatedEvent>(e => outcomes.AddRange(e.Run.Outcomes));

            s.StartIncident(Sample("stranded_caravan"));
            s.ChooseIncidentOption(0); // 买下
            Assert.AreEqual("thanks", s.ActiveIncident.Current.Id);
            Assert.AreEqual(before - 200, s.Money);

            var chip = s.Inventory.Items.Single(i => i.Definition.Id == "nav_chip");
            Assert.AreEqual(200, chip.CostBasis);
            Assert.IsFalse(chip.IsAppraised, "事件送的货默认真伪不明");
            Assert.That(outcomes.Select(o => o.Effect), Is.EqualTo(new[] { IncidentEffect.Money, IncidentEffect.GiveItem }));
        }

        [Test]
        public void Condition_TakesNoBranch_WhenBroke()
        {
            var s = SessionOnDay2(startingMoney: 250); // 交完房租剩 150，不够 200
            s.StartIncident(Sample("stranded_caravan"));
            s.ChooseIncidentOption(0);
            Assert.AreEqual("broke", s.ActiveIncident.Current.Id);
            Assert.AreEqual(0, s.Inventory.Count);
        }

        [Test]
        public void MoneyEffect_NeverGoesBelowZero()
        {
            var s = SessionOnDay2(startingMoney: 130); // 剩 30
            var def = Def("fine", StartAt("pay"), Do("pay", IncidentEffect.Money, End, amount: -500), EndNode());
            s.StartIncident(def);
            Assert.IsNull(s.ActiveIncident, "没有对话节点的事件立即结束");
            Assert.AreEqual(0, s.Money);
            Assert.AreEqual(-30, s.Today.IncidentMoney);
        }

        [Test]
        public void MarketShock_ChangesPrices_OfThatCategory()
        {
            var s = SessionOnDay2();
            var supply = s.Content.Items.First(i => i.Category == ItemCategory.Supplies);
            var tech = s.Content.Items.First(i => i.Category == ItemCategory.Tech);
            float supplyBefore = s.Market.GetMultiplier(supply), techBefore = s.Market.GetMultiplier(tech);
            int changed = 0;
            s.Events.Subscribe<MarketChangedEvent>(_ => changed++);

            s.StartIncident(Def("boom", StartAt("x"),
                Do("x", IncidentEffect.MarketShock, End, category: ItemCategory.Supplies, value: 1.5f), EndNode()));

            Assert.AreEqual(supplyBefore * 1.5f, s.Market.GetMultiplier(supply), 1e-4f);
            Assert.AreEqual(techBefore, s.Market.GetMultiplier(tech));
            Assert.AreEqual(1, changed);
        }

        [Test]
        public void GiveItem_FailsGracefully_WhenInventoryFull()
        {
            var s = SessionOnDay2(startingMoney: 100000);
            var cheap = s.Content.Items.First(GameSession.IsSoldWholesale);
            while (!s.Inventory.IsFull) Assert.IsTrue(s.BuyWholesale(cheap));

            IncidentOutcome? last = null;
            s.Events.Subscribe<IncidentEndedEvent>(e => last = e.Run.Outcomes.Last());
            s.StartIncident(Def("gift", StartAt("g"), Do("g", IncidentEffect.GiveItem, End, itemId: "ration"), EndNode()));

            Assert.IsTrue(last.HasValue && last.Value.Failed);
            Assert.AreEqual(s.Rules.InventoryCapacity, s.Inventory.Count);
        }

        [Test]
        public void Validate_FindsBrokenGraphs()
        {
            var content = SampleContent.Create();
            var noStart = Def("a", Say("s", "", "hi"));
            var dangling = Def("b", StartAt("nowhere"));
            var loop = Def("c", StartAt("x"), Do("x", IncidentEffect.Money, "y"), Do("y", IncidentEffect.Money, "x"));
            var badItem = Def("d", StartAt("g"), Do("g", IncidentEffect.GiveItem, End, itemId: "no_such"), EndNode());

            Assert.That(noStart.Validate(content.FindItem), Has.Some.Contains("开始节点"));
            Assert.That(dangling.Validate(content.FindItem), Has.Some.Contains("不存在的节点"));
            Assert.That(loop.Validate(content.FindItem), Has.Some.Contains("循环"));
            Assert.That(badItem.Validate(content.FindItem), Has.Some.Contains("no_such"));
        }

        [Test]
        public void DialogueLoop_IsAllowed_ButCannotRunForever()
        {
            // 两个对话节点互相连：合法（玩家可以来回选），但运行时有上限，不会卡死
            var def = Def("talk", StartAt("a"), Say("a", "", "A", ("去 B", "b")), Say("b", "", "B", ("回 A", "a")));
            CollectionAssert.IsEmpty(def.Validate(_ => null));

            var s = SessionOnDay2();
            s.StartIncident(def);
            int choices = 0;
            while (s.ActiveIncident != null && choices < 1000) { s.ChooseIncidentOption(0); choices++; }
            Assert.IsNull(s.ActiveIncident);
            Assert.Less(choices, 1000);
        }

        [Test]
        public void DailyRoll_TriggersIncidents_AndOncePerRunIsRespected()
        {
            var content = SampleContent.Create();
            content.Rules.IncidentChancePerDay = 1f;
            content.Rules.TotalDays = 30;
            content.Rules.MaxMissedRentDays = 99;

            var s = new GameSession(content, 3);
            var started = new List<string>();
            s.Events.Subscribe<IncidentStartedEvent>(e => started.Add(e.Run.Definition.Id));
            var ai = new BaselineStrategy();
            for (int step = 0; step < 100000 && s.Phase != DayPhase.GameOver; step++)
            {
                if (s.Phase == DayPhase.Morning)
                {
                    if (s.Day > 1) Assert.IsNotNull(s.ActiveIncident, $"第 {s.Day} 天应该有事件");
                    ai.PlayMorning(s);
                    s.OpenShop();
                }
                else if (s.Phase == DayPhase.Business) s.DismissCustomer();
                else if (s.Phase == DayPhase.Evening) s.StartNextDay();
            }

            Assert.Greater(started.Count, 10);
            Assert.LessOrEqual(started.Count(id => id == "rumor"), 1, "黑市传闻一局只出现一次");
        }

        [Test]
        public void FiredIncidents_SurviveSnapshot()
        {
            var s = SessionOnDay2();
            s.StartIncident(Sample("rumor"));
            while (s.ActiveIncident != null) s.ChooseIncidentOption(s.ActiveIncident.Choices.Count - 1);
            s.OpenShop();
            while (s.Phase == DayPhase.Business) s.DismissCustomer();

            var restored = GameSession.Restore(s.Content, s.CreateSnapshot());
            CollectionAssert.AreEqual(new[] { "rumor" }, restored.FiredIncidents);
            Assert.AreEqual("黑市传闻", restored.Today.IncidentTitle);
        }

        [Test]
        public void Version1Save_StillLoads()
        {
            var s = SessionOnDay2();
            s.OpenShop();
            while (s.Phase == DayPhase.Business) s.DismissCustomer();
            var snapshot = s.CreateSnapshot();
            snapshot.Version = 1;
            snapshot.FiredIncidents = null; // 旧存档没有这个字段

            var restored = GameSession.Restore(s.Content, snapshot);
            CollectionAssert.IsEmpty(restored.FiredIncidents);
        }
    }
}
