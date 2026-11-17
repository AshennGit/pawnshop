using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pawnshop.Runtime.UI
{
    /// <summary>
    /// 全局唯一的悬浮提示框，放在 Canvas 最上层。
    /// - 悬停一小段时间后才出现，避免鼠标划过列表时满屏闪烁；已经显示时切到另一项则立即切换。
    /// - 跟随鼠标，靠近屏幕右 / 下边缘时自动翻到鼠标另一侧，保证完整显示。
    /// - 出现时从鼠标那个角弹出（弹簧缩放 + 淡入）。
    /// </summary>
    public sealed class TooltipView : MonoBehaviour
    {
        public static TooltipView Instance { get; private set; }

        [SerializeField] private RectTransform panel;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text subtitleText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private TMP_Text footerText;

        [Tooltip("鼠标停留多久后出现（秒）")]
        [SerializeField] private float showDelay = 0.25f;
        [SerializeField] private float fadeDuration = 0.1f;
        [Tooltip("提示框左上角相对鼠标的偏移（像素，参考分辨率下）")]
        [SerializeField] private Vector2 cursorOffset = new Vector2(20f, -24f);
        [SerializeField] private float edgePadding = 12f;

        private RectTransform _canvasRect;
        private object _owner;
        private Func<TooltipContent> _provider;
        [Tooltip("鼠标移开后保持显示的缓冲时间（秒），期间移到另一项会直接切换")]
        [SerializeField] private float hideGrace = 0.15f;

        private float _hoverTime;
        private float _graceTimer = -1f;
        private bool _shown;
        private Spring _scale = new Spring(1f);

        private void Awake()
        {
            Instance = this;
            var canvas = GetComponentInParent<Canvas>();
            _canvasRect = (RectTransform)canvas.rootCanvas.transform;
            group.alpha = 0f;
            group.blocksRaycasts = false; // 提示框本身绝不能挡住鼠标，否则会和下面的元素来回触发进出
            group.interactable = false;
            panel.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static void Request(object owner, Func<TooltipContent> provider)
        {
            if (Instance != null) Instance.RequestInternal(owner, provider);
        }

        /// <param name="immediate">true：立即收起（点击、列表项被回收）；false：鼠标移开，先留一小段缓冲</param>
        public static void Release(object owner, bool immediate = false)
        {
            if (Instance == null || Instance._owner != owner) return;
            if (immediate) Instance.Hide();
            else Instance.BeginGrace();
        }

        private void RequestInternal(object owner, Func<TooltipContent> provider)
        {
            bool sameOwner = owner == _owner;
            _owner = owner;
            _provider = provider;
            _graceTimer = -1f;

            if (_shown)
            {
                // 已经在显示（包括刚移开、还在缓冲期）：直接换内容，不等待、不重新弹。
                // 鼠标在列表里上下滑时，行与行之间的空隙会触发「离开→进入」，靠这里保证无缝切换
                Fill();
                return;
            }
            if (!sameOwner) _hoverTime = 0f;
        }

        /// <summary>鼠标离开后先保持显示一小段时间，期间进入别的项就无缝切换，超时才真正隐藏。</summary>
        private void BeginGrace()
        {
            _owner = null;
            if (_shown) _graceTimer = hideGrace;
            else Hide(); // 还没显示出来就移开了，直接取消
        }

        private void Hide()
        {
            _owner = null;
            _provider = null;
            _shown = false;
            _graceTimer = -1f;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (_graceTimer >= 0f)
            {
                _graceTimer -= dt;
                if (_graceTimer < 0f) Hide();
            }

            if (_provider == null)
            {
                FadeTo(0f, dt);
                if (group.alpha <= 0f && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
                else if (panel.gameObject.activeSelf) FollowCursor(); // 淡出时也跟着鼠标，不会定在原地
                return;
            }

            if (!_shown)
            {
                _hoverTime += dt;
                if (_hoverTime < showDelay) return;

                _shown = true;
                panel.gameObject.SetActive(true);
                Fill();
                if (group.alpha < 0.5f) _scale.Reset(0.85f); // 从隐藏状态出现才弹
            }

            FadeTo(1f, dt);
            _scale.Step(1f, 700f, 0.55f, dt);
            float s = _scale.Value;
            panel.localScale = new Vector3(s, s, 1f);
            FollowCursor();
        }

        private void FadeTo(float target, float dt)
        {
            float speed = fadeDuration > 0f ? dt / fadeDuration : 1f;
            group.alpha = Mathf.MoveTowards(group.alpha, target, speed);
        }

        private void Fill()
        {
            var c = _provider();
            if (c == null)
            {
                Hide();
                return;
            }

            icon.sprite = c.Icon;
            icon.color = c.IconColor;
            icon.gameObject.SetActive(c.Icon != null);
            titleText.text = c.Title;
            titleText.color = c.TitleColor;
            subtitleText.text = c.Subtitle;
            subtitleText.gameObject.SetActive(!string.IsNullOrEmpty(c.Subtitle));
            bodyText.text = c.Body;
            footerText.text = c.Footer;
            footerText.gameObject.SetActive(!string.IsNullOrEmpty(c.Footer));

            // 内容变了，立刻重算尺寸，否则这一帧用旧尺寸算位置会贴边出错
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
        }

        private void FollowCursor()
        {
            // Overlay 画布不需要相机；得到的是相对画布中心的坐标，和 panel 的锚点（画布中心）一致
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, Input.mousePosition, null, out var mouse);
            Vector2 size = panel.rect.size;
            Rect bounds = _canvasRect.rect;

            // 提示框的轴心在左上角；右边放不下就翻到鼠标左边，下边放不下就翻到鼠标上方
            float x = mouse.x + cursorOffset.x;
            if (x + size.x > bounds.xMax - edgePadding) x = mouse.x - cursorOffset.x - size.x;
            float y = mouse.y + cursorOffset.y;
            if (y - size.y < bounds.yMin + edgePadding) y = mouse.y - cursorOffset.y + size.y;

            x = Mathf.Clamp(x, bounds.xMin + edgePadding, Mathf.Max(bounds.xMin + edgePadding, bounds.xMax - edgePadding - size.x));
            y = Mathf.Clamp(y, Mathf.Min(bounds.yMax - edgePadding, bounds.yMin + edgePadding + size.y), bounds.yMax - edgePadding);
            panel.anchoredPosition = new Vector2(x, y);
        }
    }
}
