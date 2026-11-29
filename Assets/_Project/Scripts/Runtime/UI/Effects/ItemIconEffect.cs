using System.Collections;
using UnityEngine;

namespace Pawnshop.Runtime.UI
{
    /// <summary>
    /// 物品图标的特效开关（配合 Pawnshop/UI/ItemIcon 材质）：珍品流光、鉴定成功时的扫描显现。
    /// 参数通过 <see cref="UIEffectCoords"/> 写进顶点，不改材质。
    /// </summary>
    [RequireComponent(typeof(UIEffectCoords))]
    public sealed class ItemIconEffect : MonoBehaviour
    {
        [SerializeField, Min(0.05f)] private float revealDuration = 0.9f;

        private UIEffectCoords _coords;
        private Coroutine _reveal;
        private bool _shine;

        private UIEffectCoords Coords => _coords != null ? _coords : _coords = GetComponent<UIEffectCoords>();

        public void SetShine(bool shine)
        {
            _shine = shine;
            Coords.Parameters = new Vector2(Coords.Parameters.x, shine ? 1f : 0f);
        }

        /// <summary>从上到下扫描显现一次（显现进度 0 → 1）。</summary>
        public void PlayReveal()
        {
            if (!isActiveAndEnabled) return;
            if (_reveal != null) StopCoroutine(_reveal);
            _reveal = StartCoroutine(Reveal());
        }

        private IEnumerator Reveal()
        {
            for (float t = 0f; t < revealDuration; t += Time.unscaledDeltaTime)
            {
                // 先快后慢：扫描线一开始冲得快，快到底时放慢，像「锁定」到结果上
                float k = 1f - Mathf.Pow(1f - t / revealDuration, 2f);
                Coords.Parameters = new Vector2(k, _shine ? 1f : 0f);
                yield return null;
            }
            Finish();
        }

        private void Finish()
        {
            _reveal = null;
            Coords.Parameters = new Vector2(1f, _shine ? 1f : 0f);
        }

        private void OnDisable()
        {
            // 行被虚拟列表回收、或界面被隐藏时，直接显示完整图标
            if (_reveal != null) StopCoroutine(_reveal);
            Finish();
        }
    }
}
