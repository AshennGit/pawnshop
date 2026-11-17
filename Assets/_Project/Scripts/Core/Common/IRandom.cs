using System;
using System.Collections.Generic;

namespace Pawnshop.Core
{
    /// <summary>
    /// 随机数接口。Core 层所有随机都走这里，便于用种子复现一局游戏、做批量模拟和单元测试。
    /// </summary>
    public interface IRandom
    {
        /// <summary>[0, 1)</summary>
        float Value();

        /// <summary>[minInclusive, maxExclusive)</summary>
        int Range(int minInclusive, int maxExclusive);

        /// <summary>[min, max)</summary>
        float Range(float min, float max);

        /// <summary>正态分布随机数</summary>
        float Gaussian(float mean, float stdDev);
    }

    public sealed class SeededRandom : IRandom
    {
        private readonly Random _random;

        public SeededRandom(int seed)
        {
            _random = new Random(seed);
        }

        public float Value() => (float)_random.NextDouble();

        public int Range(int minInclusive, int maxExclusive) => _random.Next(minInclusive, maxExclusive);

        public float Range(float min, float max) => min + (max - min) * Value();

        public float Gaussian(float mean, float stdDev)
        {
            // Box-Muller 变换
            double u1 = 1.0 - _random.NextDouble();
            double u2 = _random.NextDouble();
            double z = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
            return mean + stdDev * (float)z;
        }
    }

    public static class RandomExtensions
    {
        public static bool Chance(this IRandom rng, float probability) => rng.Value() < probability;

        public static T Pick<T>(this IRandom rng, IReadOnlyList<T> list)
        {
            if (list == null || list.Count == 0) throw new ArgumentException("列表为空", nameof(list));
            return list[rng.Range(0, list.Count)];
        }

        /// <summary>按权重抽取，权重 &lt;= 0 的元素不会被抽到（全部为 0 时退化为均匀抽取）。</summary>
        public static T PickWeighted<T>(this IRandom rng, IReadOnlyList<T> list, Func<T, float> weightOf)
        {
            if (list == null || list.Count == 0) throw new ArgumentException("列表为空", nameof(list));

            float total = 0f;
            for (int i = 0; i < list.Count; i++) total += Math.Max(0f, weightOf(list[i]));
            if (total <= 0f) return rng.Pick(list);

            float roll = rng.Value() * total;
            for (int i = 0; i < list.Count; i++)
            {
                roll -= Math.Max(0f, weightOf(list[i]));
                if (roll < 0f) return list[i];
            }
            return list[list.Count - 1];
        }
    }
}
