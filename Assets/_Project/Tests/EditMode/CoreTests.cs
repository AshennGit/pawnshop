using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pawnshop.Core;
using Pawnshop.Core.Simulation;

namespace Pawnshop.Tests
{
    public class MarketTests
    {
        [Test]
        public void Prices_StayWithinClamp_AfterManyDays()
        {
            var content = SampleContent.Create();
            var market = new Market(content);
            var rng = new SeededRandom(42);

            for (int day = 0; day < 365; day++) market.AdvanceDay(rng);

            foreach (var item in content.Items)
            {
                float m = market.GetMultiplier(item);
                Assert.That(m, Is.InRange(Market.MinMultiplier, Market.MaxMultiplier), item.Id);
            }
        }

        [Test]
        public void WholesalePrice_IsCheaperThanMarketPrice()
        {
            var content = SampleContent.Create();
            var market = new Market(content);
            foreach (var item in content.Items)
                Assert.That(market.GetWholesalePrice(item), Is.LessThanOrEqualTo(market.GetPrice(item)), item.Id);
        }
    }

    public class SessionTests
    {
        private static GameSession NewSession(int seed = 1) => new GameSession(SampleContent.Create(), seed);

        [Test]
        public void SampleContent_PassesValidation()
        {
            CollectionAssert.IsEmpty(SampleContent.Create().Validate());
        }

        [Test]
        public void BuyWholesale_DeductsMoney_AndAddsItem()
        {
            var s = NewSession();
            var item = s.Content.Items[0];
            int price = s.Market.GetWholesalePrice(item);

            Assert.IsTrue(s.BuyWholesale(item));
            Assert.AreEqual(s.Rules.StartingMoney - price, s.Money);
            Assert.AreEqual(1, s.Inventory.Count);
            Assert.AreEqual(price, s.Inventory.Items[0].CostBasis);
        }

        [Test]
        public void BuyWholesale_FailsOutsideMorning()
        {
            var s = NewSession();
            s.OpenShop();
            Assert.IsFalse(s.BuyWholesale(s.Content.Items[0]));
        }

        [Test]
        public void DismissingEveryone_EndsDay_AndPaysRent()
        {
            var s = NewSession();
            s.OpenShop();
            while (s.Phase == DayPhase.Business) s.DismissCustomer();

            Assert.AreEqual(DayPhase.Evening, s.Phase);
            Assert.AreEqual(s.Rules.StartingMoney - s.Rules.DailyRent, s.Money);
            Assert.AreEqual(1, s.History.Count);
        }

        [Test]
        public void SameSeed_ProducesSameCustomers()
        {
            var a = NewSession(7);
            var b = NewSession(7);
            a.OpenShop();
            b.OpenShop();
            Assert.AreEqual(a.CurrentCustomer.Archetype.Id, b.CurrentCustomer.Archetype.Id);
            Assert.AreEqual(a.CurrentCustomer.Intent, b.CurrentCustomer.Intent);
        }
    }

    public class HaggleTests
    {
        /// <summary>找到第一位来卖东西的顾客并开始谈价。</summary>
        private static (GameSession session, HaggleSession haggle) StartSellerHaggle()
        {
            for (int seed = 0; seed < 100; seed++)
            {
                var s = new GameSession(SampleContent.Create(), seed);
                s.OpenShop();
                while (s.Phase == DayPhase.Business && s.CurrentCustomer.Intent != CustomerIntent.Sell) s.DismissCustomer();
                if (s.Phase == DayPhase.Business) return (s, s.BeginHaggle());
            }
            Assert.Fail("没有找到来卖东西的顾客");
            return default;
        }

        [Test]
        public void OfferAtReservation_IsAccepted_AndItemEntersInventory()
        {
            var (s, h) = StartSellerHaggle();
            int moneyBefore = s.Money;
            int price = h.ReservationPrice;

            var result = s.Offer(price);

            Assert.AreEqual(HaggleOutcome.Accepted, result.Outcome);
            Assert.AreEqual(moneyBefore - price, s.Money);
            Assert.IsTrue(s.Inventory.Contains(h.Item));
            Assert.AreEqual(price, h.Item.CostBasis);
        }

        [Test]
        public void Lowball_DrainsPatience_UntilCustomerLeaves()
        {
            var (s, h) = StartSellerHaggle();
            HaggleResult result = default;
            for (int i = 0; i < 20 && !h.IsFinished; i++) result = s.Offer(1);

            Assert.AreEqual(HaggleOutcome.Left, result.Outcome);
            Assert.IsFalse(s.Inventory.Contains(h.Item));
        }

        [Test]
        public void CounterOffer_MovesTowardReservation()
        {
            var (s, h) = StartSellerHaggle();
            int opening = h.CurrentCounter;
            var result = s.Offer(System.Math.Max(1, h.ReservationPrice - 1));
            if (result.Outcome != HaggleOutcome.Countered) Assert.Inconclusive("顾客直接离开，换种子再测");

            // 卖方顾客：开口价高于心理价，还价应下降但不低于心理价
            Assert.That(h.CurrentCounter, Is.LessThanOrEqualTo(opening));
            Assert.That(h.CurrentCounter, Is.GreaterThanOrEqualTo(h.ReservationPrice));
        }

        [Test]
        public void CannotOfferMoreThanCash()
        {
            var (s, h) = StartSellerHaggle();
            var result = s.Offer(s.Money + 1);
            Assert.AreEqual(HaggleOutcome.Invalid, result.Outcome);
            Assert.IsFalse(h.IsFinished);
        }
    }

    public class SimulationTests
    {
        [Test]
        public void Simulation_RunsToCompletion_AndIsDeterministic()
        {
            var content = SampleContent.Create();
            var a = SimulationRunner.Run(content, () => new BaselineStrategy(), 50, 100);
            var b = SimulationRunner.Run(content, () => new BaselineStrategy(), 50, 100);

            Assert.AreEqual(50, a.FinalMoney.Count);
            Assert.AreEqual(50, a.Wins + a.TargetMissed + a.Bankruptcies);
            Assert.IsTrue(a.FinalMoney.SequenceEqual(b.FinalMoney));
        }
    }

    public class TreasureTests
    {
        private static ItemDefinition Medal() => new ItemDefinition
        {
            Id = "medal", DisplayName = "勋章", Category = ItemCategory.Relic, BasePrice = 1000,
            Volatility = 0f, FakeChance = 0.5f, Rarity = 4,
            IsTreasure = true, FakeValueFactor = 0.2f, AppraiseDifficulty = 0.5f,
        };

        /// <summary>只有一种顾客（指定阶级、必定来买古物）的对局，方便控制「把珍品卖给谁」。</summary>
        private static GameSession SessionWithBuyer(SocialClass socialClass, int seed = 1, GameRules rules = null)
        {
            var items = new List<ItemDefinition>
            {
                Medal(),
                new ItemDefinition { Id = "coin", DisplayName = "硬币", Category = ItemCategory.Relic, BasePrice = 100, Rarity = 1 },
            };
            var buyer = new CustomerArchetype
            {
                Id = "buyer", DisplayName = "买家", Class = socialClass, BuyChance = 1f,
                PreferredCategories = { ItemCategory.Relic },
                BudgetMin = 100000, BudgetMax = 100000, PatienceMin = 1f, PatienceMax = 1f, Expertise = 0.5f,
            };
            return new GameSession(new GameContent(rules ?? new GameRules(), items, new[] { buyer }), seed);
        }

        /// <summary>往仓库里塞一件珍品，开门营业，把它卖给第一位顾客（出价 1，必定谈拢）。</summary>
        private static (HaggleResult result, ItemInstance item) SellTreasure(GameSession s, bool fake)
        {
            var item = new ItemInstance(999, s.Content.FindItem("medal"), 1f, fake, isAppraised: false, costBasis: 300);
            s.Inventory.Add(item);
            s.OpenShop();
            Assert.IsNotNull(s.BeginHaggle(item));
            return (s.Offer(1), item);
        }

        [Test]
        public void Treasures_AreNotSoldWholesale()
        {
            var s = new GameSession(SampleContent.Create(), 1);
            foreach (var item in s.Content.Items.Where(i => i.IsTreasure))
            {
                Assert.IsFalse(s.CanBuyWholesale(item), item.Id);
                Assert.IsFalse(s.BuyWholesale(item), item.Id);
            }
        }

        [Test]
        public void OnlyMerchants_OfferTreasures()
        {
            int treasuresOffered = 0;
            for (int seed = 0; seed < 200; seed++)
            {
                var s = new GameSession(SampleContent.Create(), seed);
                s.OpenShop();
                while (s.Phase == DayPhase.Business)
                {
                    var c = s.CurrentCustomer;
                    if (c.Intent == CustomerIntent.Sell && c.OfferedItem.IsTreasure)
                    {
                        Assert.AreEqual(SocialClass.Merchant, c.Class, c.Archetype.Id);
                        treasuresOffered++;
                    }
                    s.DismissCustomer();
                }
            }
            Assert.Greater(treasuresOffered, 0, "200 天里一件珍品都没出现，检查商人的 TreasureOfferChance");
        }

        [Test]
        public void FakeTreasure_SoldToScavenger_GoesUnnoticed()
        {
            var s = SessionWithBuyer(SocialClass.Scavenger);
            int before = s.Money;
            var (result, item) = SellTreasure(s, fake: true);

            Assert.AreEqual(HaggleOutcome.Accepted, result.Outcome);
            Assert.AreEqual(before + 1, s.Money);
            Assert.IsFalse(s.Inventory.Contains(item));
            Assert.AreEqual(0, s.JailDaysRemaining);
        }

        [TestCase(SocialClass.Merchant)]
        [TestCase(SocialClass.Official)]
        [TestCase(SocialClass.Tycoon)]
        public void FakeTreasure_SoldToOtherClasses_IsExposed_AndPlayerIsJailed(SocialClass socialClass)
        {
            var s = SessionWithBuyer(socialClass);
            int before = s.Money;
            var (result, item) = SellTreasure(s, fake: true);

            Assert.AreEqual(HaggleOutcome.Exposed, result.Outcome);
            Assert.IsFalse(s.Inventory.Contains(item), "赝品应被没收");
            Assert.AreEqual(DayPhase.Evening, s.Phase, "败露后当天立即打烊");
            Assert.AreEqual(before - s.Rules.DailyRent, s.Money, "一分钱没拿到，只交了当天房租");
            Assert.AreSame(item, s.Today.ExposedItem);
            Assert.AreEqual(s.Rules.JailDays, s.JailDaysRemaining);
        }

        [Test]
        public void GenuineTreasure_SoldToOfficial_IsFine()
        {
            var s = SessionWithBuyer(SocialClass.Official);
            var (result, _) = SellTreasure(s, fake: false);
            Assert.AreEqual(HaggleOutcome.Accepted, result.Outcome);
            Assert.AreEqual(0, s.JailDaysRemaining);
        }

        [Test]
        public void Jail_FastForwardsDays_AndChargesRent()
        {
            var s = SessionWithBuyer(SocialClass.Official);
            SellTreasure(s, fake: true);
            int moneyAtNight = s.Money;

            s.StartNextDay();

            int jail = s.Rules.JailDays;
            Assert.AreEqual(DayPhase.Morning, s.Phase);
            Assert.AreEqual(2 + jail, s.Day, "第 1 天败露，拘留 3 天后应在第 5 天早上出来");
            Assert.AreEqual(1 + jail, s.History.Count);
            Assert.IsTrue(s.History.Skip(1).All(d => d.Jailed));
            Assert.AreEqual(moneyAtNight - jail * s.Rules.DailyRent, s.Money, "拘留期间房租照交");
            Assert.AreEqual(0, s.JailDaysRemaining);
        }

        [Test]
        public void Jail_PastLastDay_EndsTheGame()
        {
            var rules = new GameRules { TotalDays = 2 };
            var s = SessionWithBuyer(SocialClass.Tycoon, rules: rules);
            SellTreasure(s, fake: true);

            s.StartNextDay();

            Assert.AreEqual(DayPhase.GameOver, s.Phase);
            Assert.AreEqual(2, s.Day);
            Assert.AreNotEqual(GameResult.None, s.Result);
        }

        [Test]
        public void TreasureAppraisal_CanFail_AndStaysHidden()
        {
            int failures = 0, successes = 0;
            for (int seed = 0; seed < 50; seed++)
            {
                var s = SessionWithBuyer(SocialClass.Scavenger, seed);
                var item = new ItemInstance(999, s.Content.FindItem("medal"), 1f, true, isAppraised: false, costBasis: 0);
                s.Inventory.Add(item); // 只能鉴定仓库里的或柜台前客人带来的东西
                s.OpenShop();

                bool ok = s.Appraise(item);
                Assert.AreEqual(ok, item.IsAppraised);
                if (ok) successes++;
                else { failures++; Assert.AreEqual(1, item.FailedAppraisals); }
            }
            Assert.Greater(failures, 0);
            Assert.Greater(successes, 0);
        }

        [Test]
        public void SellerQuotes_FakeTreasure_LikeGenuine()
        {
            var s = SessionWithBuyer(SocialClass.Merchant);
            var def = s.Content.FindItem("medal");
            var seller = new Customer
            {
                Archetype = s.Content.Archetypes[0], Intent = CustomerIntent.Sell,
                Budget = 0, Greed = 0.5f, Urgency = 0.5f, Patience = 1f, Expertise = 1f,
            };
            var fake = new ItemInstance(1, def, 1f, true, false, 0);
            var real = new ItemInstance(2, def, 1f, false, false, 0);

            // 眼力满分、无噪声时，同品质的真货和假货心理价应该一样：价格不透露真伪
            var a = new HaggleSession(seller, fake, s.Market, s.Rules, new SeededRandom(3));
            var b = new HaggleSession(seller, real, s.Market, s.Rules, new SeededRandom(3));
            Assert.AreEqual(b.ReservationPrice, a.ReservationPrice);
        }

        [Test]
        public void Tycoon_PaysMoreThanMerchant_ForTreasure()
        {
            var s = SessionWithBuyer(SocialClass.Merchant);
            var def = s.Content.FindItem("medal");
            var item = new ItemInstance(1, def, 1f, false, true, 0);

            int Reservation(SocialClass c)
            {
                var archetype = new CustomerArchetype { Id = c.ToString(), Class = c };
                var buyer = new Customer
                {
                    Archetype = archetype, Intent = CustomerIntent.Buy,
                    Budget = 100000, Greed = 0.5f, Urgency = 0.5f, Patience = 1f, Expertise = 1f,
                };
                return new HaggleSession(buyer, item, s.Market, s.Rules, new SeededRandom(5)).ReservationPrice;
            }

            Assert.Greater(Reservation(SocialClass.Tycoon), Reservation(SocialClass.Official));
            Assert.Greater(Reservation(SocialClass.Official), Reservation(SocialClass.Merchant));
        }
    }

    public class SaveTests
    {
        /// <summary>用基线 AI 推进对局，直到满足条件（停在晚上结算 / 游戏结束时检查）。</summary>
        private static void PlayUntil(GameSession s, IPlayerStrategy strategy, System.Func<GameSession, bool> stop)
        {
            for (int step = 0; step < 100000; step++)
            {
                switch (s.Phase)
                {
                    case DayPhase.Morning:
                        strategy.PlayMorning(s);
                        s.OpenShop();
                        break;
                    case DayPhase.Business:
                        var before = s.CurrentCustomer;
                        strategy.PlayCustomer(s);
                        if (s.Phase == DayPhase.Business && s.CurrentCustomer == before) s.DismissCustomer();
                        break;
                    case DayPhase.Evening:
                        if (stop(s)) return;
                        s.StartNextDay();
                        break;
                    case DayPhase.GameOver:
                        return;
                }
            }
            Assert.Fail("对局没有在预期步数内结束");
        }

        private static void PlayToEnd(GameSession s) => PlayUntil(s, new BaselineStrategy(), _ => false);

        [Test]
        public void SeededRandom_StateRoundTrip_ReproducesSequence()
        {
            var a = new SeededRandom(99);
            for (int i = 0; i < 10; i++) a.Value();
            var b = new SeededRandom(0) { State = a.State };
            for (int i = 0; i < 100; i++) Assert.AreEqual(a.Range(0, 1000), b.Range(0, 1000));
        }

        [Test]
        public void SeededRandom_ValuesStayInRange()
        {
            var rng = new SeededRandom(7);
            for (int i = 0; i < 100000; i++)
            {
                Assert.That(rng.Value(), Is.GreaterThanOrEqualTo(0f).And.LessThan(1f));
                Assert.That(rng.Range(3, 8), Is.InRange(3, 7));
            }
        }

        [Test]
        public void CannotSnapshot_DuringBusiness()
        {
            var s = new GameSession(SampleContent.Create(), 1);
            s.OpenShop();
            Assert.IsFalse(s.CanSnapshot);
            Assert.Throws<System.InvalidOperationException>(() => s.CreateSnapshot());
        }

        [TestCase(1)]
        [TestCase(3)]
        [TestCase(6)]
        public void RestoredSession_PlaysOut_ExactlyLikeTheOriginal(int saveDay)
        {
            var content = SampleContent.Create();

            // 找一个能撑到存档那天的种子（有的种子会提前破产）
            GameSession original = null;
            for (int seed = 0; seed < 100 && original == null; seed++)
            {
                var s = new GameSession(content, seed);
                PlayUntil(s, new BaselineStrategy(), x => x.Day >= saveDay);
                if (s.Phase == DayPhase.Evening) original = s;
            }
            Assert.IsNotNull(original, $"100 个种子都没撑到第 {saveDay} 天");

            var snapshot = original.CreateSnapshot();
            var restored = GameSession.Restore(content, snapshot);

            Assert.AreEqual(original.Day, restored.Day);
            Assert.AreEqual(original.Money, restored.Money);
            Assert.AreEqual(original.Phase, restored.Phase);
            Assert.AreEqual(original.Inventory.Count, restored.Inventory.Count);
            Assert.AreEqual(original.History.Count, restored.History.Count);
            Assert.AreEqual(original.Today.EndMoney, restored.Today.EndMoney);

            // 关键：读档后继续玩，结果必须和不退出完全一样（随机数状态、行情、物品编号都恢复了）
            PlayToEnd(original);
            PlayToEnd(restored);
            Assert.AreEqual(original.Result, restored.Result);
            Assert.AreEqual(original.Money, restored.Money);
            CollectionAssert.AreEqual(original.History.Select(h => h.EndMoney), restored.History.Select(h => h.EndMoney));
        }

        [Test]
        public void Snapshot_IsADeepCopy()
        {
            var content = SampleContent.Create();
            var s = new GameSession(content, 3);
            PlayUntil(s, new BaselineStrategy(), x => x.Day >= 1);
            var snapshot = s.CreateSnapshot();
            int money = snapshot.Money, items = snapshot.Inventory.Count, days = snapshot.History.Count;

            PlayToEnd(s);

            Assert.AreEqual(money, snapshot.Money);
            Assert.AreEqual(items, snapshot.Inventory.Count);
            Assert.AreEqual(days, snapshot.History.Count);
        }

        [Test]
        public void Restore_KeepsJailPending_AndExposureReport()
        {
            var medal = new ItemDefinition
            {
                Id = "medal", DisplayName = "勋章", Category = ItemCategory.Relic, BasePrice = 1000, Rarity = 4,
                IsTreasure = true, FakeValueFactor = 0.2f,
            };
            var official = new CustomerArchetype
            {
                Id = "official", DisplayName = "巡检官", Class = SocialClass.Official, BuyChance = 1f,
                PreferredCategories = { ItemCategory.Relic }, BudgetMin = 100000, BudgetMax = 100000,
                PatienceMin = 1f, PatienceMax = 1f,
            };
            var content = new GameContent(new GameRules(), new[] { medal }, new[] { official });
            var s = new GameSession(content, 1);
            var fake = new ItemInstance(500, medal, 1f, true, false, 300);
            s.Inventory.Add(fake);
            s.OpenShop();
            s.BeginHaggle(fake);
            Assert.AreEqual(HaggleOutcome.Exposed, s.Offer(1).Outcome);

            var restored = GameSession.Restore(content, s.CreateSnapshot());

            Assert.AreEqual(s.Rules.JailDays, restored.JailDaysRemaining);
            Assert.IsNotNull(restored.Today.ExposedItem);
            Assert.AreEqual("medal", restored.Today.ExposedItem.Definition.Id);
            Assert.AreEqual(SocialClass.Official, restored.Today.ExposedBy.Class);

            restored.StartNextDay();
            s.StartNextDay();
            Assert.AreEqual(s.Day, restored.Day);
            Assert.AreEqual(s.Money, restored.Money);
        }

        [Test]
        public void Restore_WithUnknownItem_ThrowsSnapshotException()
        {
            var content = SampleContent.Create();
            var s = new GameSession(content, 1);
            PlayUntil(s, new BaselineStrategy(), x => x.Day >= 1);
            var snapshot = s.CreateSnapshot();
            snapshot.Inventory.Add(new ItemSnapshot { InstanceId = 9999, ItemId = "deleted_item", Quality = 1f });

            Assert.Throws<SnapshotException>(() => GameSession.Restore(content, snapshot));
        }

        [Test]
        public void Restore_FromNewerVersion_ThrowsSnapshotException()
        {
            var content = SampleContent.Create();
            var s = new GameSession(content, 1);
            PlayUntil(s, new BaselineStrategy(), x => x.Day >= 1);
            var snapshot = s.CreateSnapshot();
            snapshot.Version = SessionSnapshot.CurrentVersion + 1;

            Assert.Throws<SnapshotException>(() => GameSession.Restore(content, snapshot));
        }
    }

    /// <summary>彩蛋 NPC「白原一春」：第 2 天固定上门、整局只来一次；0 元送她食物得到信物，信物卖给收藏家固定 9999。</summary>
    public class ScriptedVisitorTests
    {
        private const string Shirahara = SampleContent.ShiraharaId;
        private const string Token = SampleContent.ShiraharaTokenId;

        /// <summary>示例商品和顾客，但不带每日事件（事件可能卡住开门、或者随机丢掉仓库里的补给）。</summary>
        private static GameSession NewSession(int seed = 1) =>
            new GameSession(new GameContent(new GameRules(), SampleContent.CreateItems(), SampleContent.CreateArchetypes()), seed);

        /// <summary>送走今天剩下的所有顾客，进入第二天早上。</summary>
        private static void FinishDay(GameSession s)
        {
            while (s.Phase == DayPhase.Business) s.DismissCustomer();
            if (s.Phase == DayPhase.Evening) s.StartNextDay();
        }

        /// <summary>第 1 天进一份口粮，第 2 天开门：此时柜台前应该就是白原一春。</summary>
        private static (GameSession s, ItemInstance ration) MeetShirahara(int seed = 1)
        {
            var s = NewSession(seed);
            Assert.IsTrue(s.BuyWholesale(s.Content.FindItem("ration")));
            var ration = s.Inventory.Items.Last();
            s.OpenShop();
            FinishDay(s);
            Assert.AreEqual(2, s.Day);
            s.OpenShop();
            Assert.AreEqual(Shirahara, s.CurrentCustomer.Archetype.Id, "第 2 天第一位顾客应该是白原一春");
            return (s, ration);
        }

        [Test]
        public void Shirahara_ComesOnDay2_AsFirstCustomer_OnlyOnce()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var s = NewSession(seed);
                var visits = new List<(int day, int order)>();
                int order = 0;
                s.Events.Subscribe<PhaseChangedEvent>(e => { if (e.Phase == DayPhase.Business) order = 0; });
                s.Events.Subscribe<CustomerArrivedEvent>(e =>
                {
                    order++;
                    if (e.Customer.Archetype.Id == Shirahara) visits.Add((s.Day, order));
                });

                for (int day = 1; day <= 6 && s.Phase == DayPhase.Morning; day++)
                {
                    s.OpenShop();
                    FinishDay(s);
                }

                Assert.AreEqual(1, visits.Count, $"seed {seed}：整局只来一次");
                Assert.AreEqual((2, 1), visits[0], $"seed {seed}：第 2 天第一个上门");
            }
        }

        [Test]
        public void Shirahara_ComesOnlyWithScriptedFlag_NotFromRandomPool()
        {
            var s = NewSession(3);
            s.OpenShop();
            Assert.AreNotEqual(Shirahara, s.CurrentCustomer.Archetype.Id);
            Assert.That(s.MetVisitors, Is.Empty, "第 1 天还没来");
        }

        [Test]
        public void FreeFood_GivesToken()
        {
            var (s, ration) = MeetShirahara();
            int money = s.Money;
            GiftReceivedEvent? gift = null;
            s.Events.Subscribe<GiftReceivedEvent>(e => gift = e);

            var haggle = s.BeginHaggle(ration);
            Assert.IsNotNull(haggle);
            Assert.IsTrue(haggle.AcceptsFreeOffer);

            var result = s.Offer(0);
            Assert.AreEqual(HaggleOutcome.Accepted, result.Outcome);
            Assert.AreEqual(money, s.Money, "白送，钱不变");
            Assert.IsFalse(s.Inventory.Contains(ration));

            var token = s.Inventory.Items.SingleOrDefault(i => i.Definition.Id == Token);
            Assert.IsNotNull(token, "得到了白原一春的信物");
            Assert.IsTrue(token.IsAppraised);
            Assert.IsFalse(token.IsFake);
            Assert.IsNotNull(gift);
            Assert.AreEqual(Token, gift.Value.Item.Definition.Id);
            Assert.AreEqual("一条...鱼？", token.Definition.Flavor);
        }

        [Test]
        public void AskingMoney_OnlyCostsPatience_AndAcceptingHerZeroCounterStillGivesToken()
        {
            var (s, ration) = MeetShirahara();
            s.BeginHaggle(ration);

            var result = s.Offer(40);
            Assert.AreEqual(HaggleOutcome.Countered, result.Outcome);
            Assert.AreEqual(0, result.Price, "身无分文，只能还价 0");
            Assert.Less(result.Mood, 1f);

            Assert.AreEqual(HaggleOutcome.Accepted, s.AcceptCounter().Outcome);
            Assert.IsTrue(s.Inventory.Items.Any(i => i.Definition.Id == Token));
        }

        [Test]
        public void Shirahara_OnlyLooksAtFood()
        {
            var s = NewSession();
            Assert.IsTrue(s.BuyWholesale(s.Content.FindItem("water_filter"))); // 同是补给类，但不是吃的
            var filter = s.Inventory.Items.Last();
            s.OpenShop();
            FinishDay(s);
            s.OpenShop();
            Assert.AreEqual(Shirahara, s.CurrentCustomer.Archetype.Id);
            Assert.IsNull(s.BeginHaggle(filter));
        }

        [Test]
        public void ZeroPrice_IsInvalid_ForNormalBuyers()
        {
            var s = NewSession();
            Assert.IsTrue(s.BuyWholesale(s.Content.FindItem("ration")));
            var ration = s.Inventory.Items.Last();
            s.OpenShop();
            // 找一位能看补给的普通买家
            for (int guard = 0; guard < 50 && s.Phase == DayPhase.Business; guard++)
            {
                var c = s.CurrentCustomer;
                if (GameSession.WouldLookAt(c, ration) && s.BeginHaggle(ration) != null)
                {
                    Assert.IsFalse(s.ActiveHaggle.AcceptsFreeOffer);
                    Assert.AreEqual(HaggleOutcome.Invalid, s.Offer(0).Outcome);
                    return;
                }
                s.DismissCustomer();
            }
            Assert.Inconclusive("这个种子第 1 天没有想买补给的顾客");
        }

        [Test]
        public void Token_IsNotSoldWholesale_AndNoCustomerOffersIt()
        {
            var s = NewSession();
            var token = s.Content.FindItem(Token);
            Assert.IsFalse(GameSession.IsSoldWholesale(token));
            Assert.IsFalse(s.BuyWholesale(token));

            for (int seed = 0; seed < 100; seed++)
            {
                var x = NewSession(seed);
                x.OpenShop();
                while (x.Phase == DayPhase.Business)
                {
                    Assert.AreNotEqual(Token, x.CurrentCustomer.OfferedItem?.Definition.Id);
                    x.DismissCustomer();
                }
            }
        }

        [Test]
        public void Collector_PaysExactly9999_ForToken_WhateverHeWants()
        {
            var items = new List<ItemDefinition>
            {
                SampleContent.CreateItems().Single(i => i.Id == Token),
                new ItemDefinition { Id = "blade", DisplayName = "刀", Category = ItemCategory.Weapon, BasePrice = 100, Rarity = 1 },
            };
            var collector = new CustomerArchetype
            {
                Id = "collector", DisplayName = "收藏家", Class = SocialClass.Tycoon, BuyChance = 1f,
                PreferredCategories = { ItemCategory.Weapon }, // 今天想买的是武器，不是古物
                BudgetMin = 100, BudgetMax = 100, PatienceMin = 1f, PatienceMax = 1f, Expertise = 0.9f,
            };
            var s = new GameSession(new GameContent(new GameRules(), items, new[] { collector }), 1);
            var token = new ItemInstance(999, s.Content.FindItem(Token), 1f, isFake: false, isAppraised: true, costBasis: 0);
            s.Inventory.Add(token);
            s.OpenShop();

            Assert.AreEqual(ItemCategory.Weapon, s.CurrentCustomer.WantedCategory);
            var haggle = s.BeginHaggle(token);
            Assert.IsNotNull(haggle, "收藏家不管想买什么都会看信物");
            Assert.IsTrue(haggle.IsSpecialDeal);
            Assert.AreEqual(9999, haggle.CurrentCounter, "开口就是 9999，不受 100 的预算限制");

            Assert.AreEqual(HaggleOutcome.Countered, s.Offer(20000).Outcome, "多要也不加价");
            Assert.AreEqual(9999, s.ActiveHaggle.CurrentCounter);

            int money = s.Money;
            var result = s.AcceptCounter();
            Assert.AreEqual(HaggleOutcome.Accepted, result.Outcome);
            Assert.AreEqual(9999, result.Price);
            Assert.AreEqual(money + 9999 - s.Today.RentPaid, s.Money);
        }

        [Test]
        public void OtherBuyers_DoNotGetSpecialPrice()
        {
            var token = SampleContent.CreateItems().Single(i => i.Id == Token);
            var other = new CustomerArchetype { Id = "mine_baron" };
            Assert.IsFalse(token.IsSpecialBuyer(other));
            Assert.IsTrue(token.IsSpecialBuyer(new CustomerArchetype { Id = "collector" }));
        }

        [Test]
        public void SaveLoad_RemembersShiraharaAlreadyCame()
        {
            var (s, _) = MeetShirahara();
            FinishDay(s); // 第 3 天早上
            // 存档只能在晚上拍：开门、送走所有人，停在第 3 天晚上
            s.OpenShop();
            while (s.Phase == DayPhase.Business) s.DismissCustomer();

            var snapshot = s.CreateSnapshot();
            CollectionAssert.Contains(snapshot.MetVisitors, Shirahara);

            var restored = GameSession.Restore(s.Content, snapshot);
            bool cameAgain = false;
            restored.Events.Subscribe<CustomerArrivedEvent>(e => cameAgain |= e.Customer.Archetype.Id == Shirahara);
            restored.StartNextDay();
            for (int day = 0; day < 3 && restored.Phase == DayPhase.Morning; day++)
            {
                restored.OpenShop();
                FinishDay(restored);
            }
            Assert.IsFalse(cameAgain);
        }

        [Test]
        public void OldSave_WithoutMetVisitors_SheStillComesLater()
        {
            var s = NewSession();
            s.OpenShop();
            while (s.Phase == DayPhase.Business) s.DismissCustomer();
            var snapshot = s.CreateSnapshot();
            snapshot.MetVisitors = null; // 模拟旧版本存档没有这个字段

            var restored = GameSession.Restore(s.Content, snapshot);
            restored.StartNextDay();
            restored.OpenShop();
            Assert.AreEqual(Shirahara, restored.CurrentCustomer.Archetype.Id);
        }
    }

    public class ShopRulesTests
    {
        /// <summary>只有一种来买古物的顾客（耐心固定为 1），每天固定来 perDay 位，方便算账。</summary>
        private static GameSession Session(int perDay = 5, float difficulty = 0.5f, int seed = 1, int money = 5000)
        {
            var rules = new GameRules
            {
                CustomersPerDayMin = perDay, CustomersPerDayMax = perDay, StartingMoney = money, IncidentChancePerDay = 0f,
            };
            var items = new List<ItemDefinition>
            {
                new ItemDefinition
                {
                    Id = "medal", DisplayName = "勋章", Category = ItemCategory.Relic, BasePrice = 1000, Rarity = 4,
                    IsTreasure = true, FakeValueFactor = 0.2f, AppraiseDifficulty = difficulty,
                },
                new ItemDefinition { Id = "coin", DisplayName = "硬币", Category = ItemCategory.Relic, BasePrice = 100, Rarity = 1 },
            };
            var buyer = new CustomerArchetype
            {
                Id = "buyer", DisplayName = "买家", Class = SocialClass.Merchant, BuyChance = 1f,
                PreferredCategories = { ItemCategory.Relic },
                BudgetMin = 100000, BudgetMax = 100000, PatienceMin = 1f, PatienceMax = 1f, Expertise = 0.5f,
            };
            return new GameSession(new GameContent(rules, items, new[] { buyer }), seed);
        }

        private static ItemInstance Stock(GameSession s, string id)
        {
            var item = new ItemInstance(900 + s.Inventory.Count, s.Content.FindItem(id), 1f, isFake: false, isAppraised: false, costBasis: 0);
            s.Inventory.Add(item);
            return item;
        }

        private static void CloseForTheDay(GameSession s)
        {
            if (s.Phase == DayPhase.Morning) s.OpenShop();
            while (s.Phase == DayPhase.Business) s.DismissCustomer();
            Assert.AreEqual(DayPhase.Evening, s.Phase);
        }

        [Test]
        public void Day_EndsAfterFourToSixCustomers()
        {
            var seen = new HashSet<int>();
            for (int seed = 0; seed < 60; seed++)
            {
                var content = SampleContent.Create();
                content.Rules.IncidentChancePerDay = 0f;
                var s = new GameSession(content, seed);
                s.OpenShop();
                int total = s.CustomersToday;
                Assert.That(total, Is.InRange(4, 6), "第 1 天没有剧情来客");
                seen.Add(total);

                int served = 0;
                while (s.Phase == DayPhase.Business) { s.DismissCustomer(); served++; }
                Assert.AreEqual(total, served, "接待完所有客人才打烊，没有营业时间的限制");
                Assert.AreEqual(total, s.Today.CustomersServed);
            }
            CollectionAssert.AreEquivalent(new[] { 4, 5, 6 }, seen);
        }

        [Test]
        public void Appraisal_CostsTheCustomersPatience()
        {
            var s = Session();
            var coin = Stock(s, "coin");
            s.OpenShop();
            var customer = s.CurrentCustomer;

            Assert.IsTrue(s.Appraise(coin), "普通商品必定鉴定成功");
            Assert.AreEqual(1f - s.Rules.AppraisePatienceCost, customer.PatienceLeft, 1e-4f);
            Assert.AreSame(customer, s.CurrentCustomer);

            var haggle = s.BeginHaggle(coin);
            Assert.Less(haggle.Mood, 1f, "谈价时的情绪接着鉴定扣过的耐心算");
        }

        [Test]
        public void AppraisingStrangersItems_IsNotAllowed()
        {
            var s = Session();
            s.OpenShop();
            var stranger = new ItemInstance(999, s.Content.FindItem("coin"), 1f, isFake: false, isAppraised: false, costBasis: 0);
            Assert.IsFalse(s.CanAppraise(stranger));
            Assert.IsFalse(s.Appraise(stranger));
        }

        [Test]
        public void PatienceRunsOut_FromAppraising_CustomerLeavesWithoutHurtingReputation()
        {
            var s = Session();
            s.Rules.AppraisePatienceCost = 0.6f;
            var a = Stock(s, "coin");
            var b = Stock(s, "coin");
            s.OpenShop();
            var first = s.CurrentCustomer;
            var reasons = new List<WalkOutReason>();
            s.Events.Subscribe<CustomerWalkedOutEvent>(e => reasons.Add(e.Reason));

            s.Appraise(a);
            Assert.AreSame(first, s.CurrentCustomer);
            s.Appraise(b);

            Assert.AreNotSame(first, s.CurrentCustomer, "耐心耗光，换下一位");
            CollectionAssert.AreEqual(new[] { WalkOutReason.LostPatience }, reasons);
            Assert.AreEqual(0, s.ReputationPenaltyTomorrow);
        }

        /// <summary>找一个种子，让当着第一位客人的面连续两次鉴定失手。</summary>
        private static GameSession SessionWithTwoFailures(out Customer first, out List<CustomerWalkedOutEvent> walkouts)
        {
            for (int seed = 0; seed < 500; seed++)
            {
                var s = Session(difficulty: 0.9f, seed: seed); // 成功率只有 10%
                var medal = Stock(s, "medal");
                s.OpenShop();
                var customer = s.CurrentCustomer;
                var events = new List<CustomerWalkedOutEvent>();
                s.Events.Subscribe<CustomerWalkedOutEvent>(e => events.Add(e));

                if (s.Appraise(medal)) continue;
                Assert.AreSame(customer, s.CurrentCustomer, "失手一次客人还在");
                if (s.Appraise(medal)) continue;

                first = customer;
                walkouts = events;
                return s;
            }
            Assert.Fail("500 个种子都没有连续两次失手");
            first = null;
            walkouts = null;
            return null;
        }

        [Test]
        public void TwoFailedAppraisals_CustomerLeaves_AndReputationDrops()
        {
            var s = SessionWithTwoFailures(out var first, out var walkouts);

            Assert.AreNotSame(first, s.CurrentCustomer);
            Assert.AreEqual(1, walkouts.Count);
            Assert.AreEqual(WalkOutReason.AppraisalFailures, walkouts[0].Reason);
            Assert.AreEqual(1, walkouts[0].CustomersLostTomorrow);
            Assert.AreEqual(1, s.ReputationPenaltyTomorrow);
            Assert.AreEqual(1, s.Today.ReputationLost);
        }

        [Test]
        public void ReputationDrop_MeansOneFewerCustomerTomorrow_ThenRecovers()
        {
            var s = SessionWithTwoFailures(out _, out _);
            CloseForTheDay(s);
            s.StartNextDay();
            s.OpenShop();
            Assert.AreEqual(4, s.CustomersToday, "每天固定 5 位，声誉下降后少 1 位");
            Assert.AreEqual(0, s.ReputationPenaltyTomorrow);

            CloseForTheDay(s);
            s.StartNextDay();
            s.OpenShop();
            Assert.AreEqual(5, s.CustomersToday, "只影响第二天");
        }

        [Test]
        public void Tools_AreBoughtInOrder_AndRaiseAppraiseChance()
        {
            var s = Session(difficulty: 0.4f);
            var medal = Stock(s, "medal");
            Assert.IsFalse(s.CanBuyTool, "白天不能升级店铺");
            CloseForTheDay(s);

            float[] expected = { 0.6f, 0.7f, 0.8f, 0.9f }; // 难度 0.4 依次降低 25% / 50% / 75%
            Assert.AreEqual(expected[0], s.GetAppraiseChance(medal), 1e-4f);
            for (int level = 1; level <= GameRules.MaxToolLevel; level++)
            {
                int money = s.Money, price = s.NextToolPrice;
                Assert.AreEqual(s.Rules.ToolPrice(level), price);
                Assert.IsTrue(s.BuyTool());
                Assert.AreEqual(level, s.ToolLevel);
                Assert.AreEqual(money - price, s.Money);
                Assert.AreEqual(expected[level], s.GetAppraiseChance(medal), 1e-4f);
            }
            Assert.IsFalse(s.CanBuyTool, "已经是高级工具");
            Assert.IsFalse(s.BuyTool());
            Assert.AreEqual(s.Money, s.Today.EndMoney, "升级花的钱记在当天账上");
            Assert.AreEqual(s.Rules.ToolPrice(1) + s.Rules.ToolPrice(2) + s.Rules.ToolPrice(3), s.Today.UpgradeSpent);
        }

        [Test]
        public void Tools_NeedEnoughMoney()
        {
            var s = Session();
            CloseForTheDay(s);
            s.Rules.BasicToolPrice = s.Money + 1; // 差一块钱买不起
            Assert.IsFalse(s.CanBuyTool);
            Assert.IsFalse(s.BuyTool());
            Assert.AreEqual(0, s.ToolLevel);
        }

        [Test]
        public void Promotion_BringsOneOrTwoMoreCustomersTomorrow_OncePerNight()
        {
            var extras = new HashSet<int>();
            for (int seed = 0; seed < 40; seed++)
            {
                var s = Session(seed: seed);
                CloseForTheDay(s);
                Assert.IsTrue(s.BuyPromotion());
                int extra = s.PromotionCustomersTomorrow;
                Assert.That(extra, Is.InRange(1, 2));
                extras.Add(extra);
                Assert.IsFalse(s.CanBuyPromotion, "每晚只能推广一次");

                s.StartNextDay();
                s.OpenShop();
                Assert.AreEqual(5 + extra, s.CustomersToday);
                CloseForTheDay(s);
                Assert.IsTrue(s.CanBuyPromotion, "第二天晚上又能买了");
            }
            CollectionAssert.AreEquivalent(new[] { 1, 2 }, extras);
        }

        [Test]
        public void Upgrades_SurviveSaveAndLoad()
        {
            var s = Session();
            CloseForTheDay(s);
            s.BuyTool();
            s.BuyPromotion();

            var restored = GameSession.Restore(s.Content, s.CreateSnapshot());
            Assert.AreEqual(1, restored.ToolLevel);
            Assert.AreEqual(s.PromotionCustomersTomorrow, restored.PromotionCustomersTomorrow);
            Assert.AreEqual(s.Money, restored.Money);
            Assert.AreEqual(s.Today.UpgradeSpent, restored.Today.UpgradeSpent);
            Assert.IsFalse(restored.CanBuyPromotion, "读档后也不能重复推广");

            restored.StartNextDay();
            restored.OpenShop();
            Assert.AreEqual(5 + s.PromotionCustomersTomorrow, restored.CustomersToday);
        }

        [Test]
        public void Version3Save_LoadsWithoutUpgrades()
        {
            var s = Session();
            CloseForTheDay(s);
            var snapshot = s.CreateSnapshot();
            snapshot.Version = 3; // 旧存档没有升级相关字段，JsonUtility 读出来就是 0
            var restored = GameSession.Restore(s.Content, snapshot);
            Assert.AreEqual(0, restored.ToolLevel);
            Assert.AreEqual(0, restored.PromotionCustomersTomorrow);
        }
    }
}
