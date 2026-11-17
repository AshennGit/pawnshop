using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pawnshop.Runtime.UI
{
    /// <summary>
    /// 按钮手感：
    /// - 悬停微微放大 + 轻「嘀」；按下压缩并下沉盖住阴影 + 「咚」；松开弹簧回弹（带过冲）+ 「嗒」。
    /// - 点了不可用的按钮：左右晃一下 + 「嗡嗡」，告诉玩家「这个现在点不了」，而不是毫无反应。
    ///
    /// 结构上把「点击区域」和「视觉」拆开：根节点是固定大小的透明点击区，动的只是子节点 Visual。
    /// 如果直接缩放根节点，按钮缩小时鼠标可能落到边缘外面，触发 Exit→Enter 来回抖动。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class ButtonFeedback : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [Tooltip("做动画的视觉节点；留空则用自身")]
        [SerializeField] private RectTransform visual;

        [Header("缩放")]
        [SerializeField] private float hoverScale = 1.04f;
        [SerializeField] private float pressScale = 0.94f;
        [SerializeField] private float scaleStiffness = 600f;
        [Range(0.1f, 1f)] [SerializeField] private float scaleDamping = 0.4f;

        [Header("下沉")]
        [Tooltip("按下时下沉的像素，与阴影偏移一致时正好「按进」阴影里")]
        [SerializeField] private float sinkDistance = 4f;
        [SerializeField] private float sinkStiffness = 1200f;
        [Range(0.1f, 1f)] [SerializeField] private float sinkDamping = 0.55f;

        [Header("不可用时的晃动")]
        [SerializeField] private float denyImpulse = 250f;
        [SerializeField] private float shakeStiffness = 900f;
        [Range(0.05f, 1f)] [SerializeField] private float shakeDamping = 0.15f;

        [Header("音效")]
        [SerializeField] private bool playSounds = true;

        private Selectable _selectable;
        private Vector2 _basePosition;
        private Spring _scale = new Spring(1f);
        private Spring _sink;
        private Spring _shake;
        private bool _hovered;
        private bool _pressed;
        private bool _settled = true;

        private bool Interactable => _selectable == null || _selectable.IsInteractable();

        private void Awake()
        {
            if (visual == null) visual = (RectTransform)transform;
            _selectable = GetComponent<Selectable>();
            _basePosition = visual.anchoredPosition;
        }

        private void OnDisable()
        {
            // 界面切换时可能正按着：复位，下次出现不会卡在压下的状态
            _hovered = _pressed = false;
            _scale.Reset(1f);
            _sink.Reset(0f);
            _shake.Reset(0f);
            _settled = true;
            if (visual != null) Apply();
        }

        public void OnPointerEnter(PointerEventData e)
        {
            _hovered = true;
            _settled = false;
            if (Interactable && !e.dragging) Sound(UISoundType.Hover);
        }

        public void OnPointerExit(PointerEventData e)
        {
            _hovered = false;
            _settled = false;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            _settled = false;
            if (!Interactable)
            {
                _shake.Velocity += Random.value < 0.5f ? denyImpulse : -denyImpulse;
                Sound(UISoundType.Deny);
                return;
            }
            _pressed = true;
            Sound(UISoundType.Press);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || !_pressed) return;
            _pressed = false;
            _settled = false;
            // 只有在按钮上松开才算一次点击，拖出去再松开不出声
            if (_hovered && Interactable) Sound(UISoundType.Release);
        }

        private void Update()
        {
            if (_pressed && !Interactable) _pressed = false; // 按住期间按钮被禁用（例如时间耗尽）

            bool down = _pressed && _hovered;
            float scaleGoal = !Interactable ? 1f : down ? pressScale : _hovered ? hoverScale : 1f;
            float sinkGoal = down ? sinkDistance : 0f;

            if (_settled && Mathf.Approximately(_scale.Value, scaleGoal) && Mathf.Approximately(_sink.Value, sinkGoal))
                return;

            float dt = Time.unscaledDeltaTime;
            _scale.Step(scaleGoal, scaleStiffness, scaleDamping, dt);
            _sink.Step(sinkGoal, sinkStiffness, sinkDamping, dt);
            _shake.Step(0f, shakeStiffness, shakeDamping, dt);

            _settled = _scale.IsSettled(scaleGoal, 0.0005f) && _sink.IsSettled(sinkGoal, 0.05f) && _shake.IsSettled(0f, 0.05f);
            if (_settled)
            {
                _scale.Reset(scaleGoal);
                _sink.Reset(sinkGoal);
                _shake.Reset(0f);
            }
            Apply();
        }

        private void Apply()
        {
            float s = _scale.Value;
            visual.localScale = new Vector3(s, s, 1f);
            if (visual != transform) // 根节点由 LayoutGroup 摆放，不能改它的位置
                visual.anchoredPosition = _basePosition + new Vector2(_shake.Value, -_sink.Value);
        }

        private void Sound(UISoundType type)
        {
            if (playSounds) UISound.Play(type);
        }

        /// <summary>代码触发一次「弹一下」，比如成交时让按钮跳一下。</summary>
        public void Punch(float impulse = 3f)
        {
            _scale.Velocity += impulse;
            _settled = false;
        }
    }
}
