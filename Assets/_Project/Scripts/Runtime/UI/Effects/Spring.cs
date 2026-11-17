using UnityEngine;

namespace Pawnshop.Runtime.UI
{
    /// <summary>
    /// 一维阻尼弹簧，UI 动效的基础件（按钮缩放、下沉、抖动、数字弹跳都用它）。
    /// 和固定曲线的 Tween 相比：目标随时可变，动画中途被打断也会带着当前速度自然过渡，不会跳变。
    /// </summary>
    public struct Spring
    {
        private const float MaxStep = 1f / 120f;
        private const float MaxDeltaTime = 0.05f;

        public float Value;
        public float Velocity;

        public Spring(float value)
        {
            Value = value;
            Velocity = 0f;
        }

        public void Reset(float value)
        {
            Value = value;
            Velocity = 0f;
        }

        public bool IsSettled(float goal, float epsilon) =>
            Mathf.Abs(Value - goal) < epsilon && Mathf.Abs(Velocity) < epsilon * 2f;

        /// <param name="stiffness">刚度：越大越快</param>
        /// <param name="dampingRatio">阻尼比：&lt;1 过冲回弹，越小弹得越多；1 为临界阻尼，刚好不过冲</param>
        public void Step(float goal, float stiffness, float dampingRatio, float deltaTime)
        {
            // 帧率很低时拆成小步积分，避免数值发散
            float dt = Mathf.Min(deltaTime, MaxDeltaTime);
            float damping = 2f * dampingRatio * Mathf.Sqrt(stiffness);
            while (dt > 0f)
            {
                float h = Mathf.Min(dt, MaxStep);
                // 半隐式欧拉：先更新速度，再用新速度更新位置，比显式欧拉稳定
                Velocity += ((goal - Value) * stiffness - Velocity * damping) * h;
                Value += Velocity * h;
                dt -= h;
            }
        }
    }
}
