using System;

namespace Pawnshop.Core
{
    /// <summary>Core 层不引用 UnityEngine，这里补几个常用数学函数。</summary>
    public static class MathUtil
    {
        public static float Clamp(float value, float min, float max) => value < min ? min : (value > max ? max : value);

        public static float Clamp01(float value) => Clamp(value, 0f, 1f);

        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);

        public static int RoundToInt(float value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
    }
}
