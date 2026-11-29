using System.Linq;
using NUnit.Framework;
using Pawnshop.Core;
using Pawnshop.Core.Simulation;
using UnityEngine;

namespace Pawnshop.Tests
{
    /// <summary>
    /// 用 Unity 的 JsonUtility 真正走一遍「写成 JSON → 读回」，确认快照结构能被它正确序列化
    /// （JsonUtility 有不少限制：只认字段、不支持 Dictionary、不保留 null）。只能在 Unity Test Runner 里跑。
    /// </summary>
    public class SaveJsonTests
    {
        private static void PlayDays(GameSession s, int days)
        {
            var ai = new BaselineStrategy();
            for (int step = 0; step < 100000 && s.Phase != DayPhase.GameOver; step++)
            {
                if (s.Phase == DayPhase.Morning) { ai.PlayMorning(s); s.OpenShop(); }
                else if (s.Phase == DayPhase.Business)
                {
                    var c = s.CurrentCustomer;
                    ai.PlayCustomer(s);
                    if (s.Phase == DayPhase.Business && s.CurrentCustomer == c) s.DismissCustomer();
                }
                else if (s.Phase == DayPhase.Evening)
                {
                    if (s.Day >= days) return;
                    s.StartNextDay();
                }
            }
        }

        [Test]
        public void Snapshot_SurvivesJsonUtility_AndPlaysOutIdentically()
        {
            var content = SampleContent.Create();
            GameSession original = null;
            for (int seed = 0; seed < 100 && original == null; seed++)
            {
                var s = new GameSession(content, seed);
                PlayDays(s, 3);
                if (s.Phase == DayPhase.Evening && s.Inventory.Count > 0) original = s;
            }
            Assert.IsNotNull(original, "没找到合适的种子");

            string json = JsonUtility.ToJson(original.CreateSnapshot());
            var restored = GameSession.Restore(content, JsonUtility.FromJson<SessionSnapshot>(json));

            Assert.AreEqual(original.Money, restored.Money);
            Assert.AreEqual(original.Inventory.Count, restored.Inventory.Count);

            PlayDays(original, 99);
            PlayDays(restored, 99);
            Assert.AreEqual(original.Result, restored.Result);
            CollectionAssert.AreEqual(original.History.Select(h => h.EndMoney), restored.History.Select(h => h.EndMoney));
        }

        [Test]
        public void ExposedItem_NotPresent_StaysNull_AfterJson()
        {
            var content = SampleContent.Create();
            var s = new GameSession(content, 1);
            PlayDays(s, 1);
            if (s.Phase != DayPhase.Evening) Assert.Inconclusive("第一天就结束了");

            // JsonUtility 会把 null 嵌套对象读成默认实例，靠 HasExposed 开关区分
            var restored = GameSession.Restore(content, JsonUtility.FromJson<SessionSnapshot>(JsonUtility.ToJson(s.CreateSnapshot())));
            Assert.IsNull(restored.Today.ExposedItem);
        }
    }
}
