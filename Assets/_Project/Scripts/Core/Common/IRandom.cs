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

    /// <summary>
    /// 可存档的伪随机数生成器（xorshift64*，种子用 SplitMix64 打散）。
    /// 不用 System.Random 是因为它的内部状态无法读出 / 写回，存档后就没法让「读档后的随机序列」和不退出时一模一样。
    /// 整个状态只有一个 64 位整数，见 <see cref="State"/>。
    /// </summary>
    public sealed class SeededRandom : IRandom
    {
        private ulong _state;

        public SeededRandom(int seed)
        {
            ulong z = unchecked((ulong)(uint)seed + 0x9E3779B97F4A7C15UL);
            z = unchecked((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL);
            z = unchecked((z ^ (z >> 27)) * 0x94D049BB133111EBUL);
            z ^= z >> 31;
            _state = z != 0 ? z : 0x9E3779B97F4A7C15UL;
        }

        /// <summary>完整的内部状态，存档时读出，读档时写回。</summary>
        public long State
        {
            get => unchecked((long)_state);
            set => _state = value != 0 ? unchecked((ulong)value) : 0x9E3779B97F4A7C15UL; // 全 0 是 xorshift 的死状态
        }

        private ulong NextULong()
        {
            ulong x = _state;
            x ^= x >> 12;
            x ^= x << 25;
            x ^= x >> 27;
            _state = x;
            return unchecked(x * 0x2545F4914F6CDD1DUL);
        }

        /// <summary>[0, 1)，53 位精度。</summary>
        private double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));

        public float Value()
        {
            float v = (float)NextDouble();
            return v < 1f ? v : 0.99999994f; // double 很接近 1 时转 float 会舍入成 1
        }

        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            return minInclusive + (int)(NextDouble() * ((long)maxExclusive - minInclusive));
        }

        public float Range(float min, float max) => min + (max - min) * Value();

        public float Gaussian(float mean, float stdDev)
        {
            // Box-Muller 变换
            double u1 = 1.0 - NextDouble();
            double u2 = NextDouble();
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
