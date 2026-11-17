using UnityEngine;

namespace Pawnshop.Runtime.UI
{
    /// <summary>
    /// 给任意 UI 元素加「弹一下」：Punch 给缩放一个初速度，弹簧负责回弹到 1。
    /// 正冲量先胀大再回弹（进账），负冲量先缩小再回弹（出账）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SpringPunch : MonoBehaviour
    {
        [SerializeField] private float stiffness = 500f;
        [Range(0.1f, 1f)] [SerializeField] private float dampingRatio = 0.3f;

        private Spring _scale = new Spring(1f);

        /// <param name="impulse">缩放的初速度（每秒），2 左右是轻弹，5 是重弹</param>
        public void Punch(float impulse)
        {
            _scale.Velocity += impulse;
            enabled = true;
        }

        private void Update()
        {
            _scale.Step(1f, stiffness, dampingRatio, Time.unscaledDeltaTime);
            if (_scale.IsSettled(1f, 0.0005f))
            {
                _scale.Reset(1f);
                enabled = false; // 静止时不再每帧跑 Update
            }
            float s = _scale.Value;
            transform.localScale = new Vector3(s, s, 1f);
        }

        private void OnDisable()
        {
            _scale.Reset(1f);
            transform.localScale = Vector3.one;
        }

        /// <summary>按数额大小换算冲量：数额每大 10 倍弹得更重一点，并封顶。</summary>
        public static float ImpulseForAmount(int delta, float min = 2f, float max = 5f)
        {
            float magnitude = Mathf.Clamp(min + Mathf.Log10(Mathf.Max(1, Mathf.Abs(delta))) * 0.8f, min, max);
            return delta >= 0 ? magnitude : -magnitude;
        }
    }
}
