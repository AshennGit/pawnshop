using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pawnshop.Runtime.UI
{
    /// <summary>
    /// 两步确认按钮：第一次点击变成「确认？」（红色），几秒内再点一次才真正执行；超时或界面隐藏后恢复原样。
    /// 用于删除存档、放弃当前进度回主菜单这类不可撤销的操作，比弹窗轻，也不打断操作节奏。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class ConfirmButton : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;
        [SerializeField] private string confirmText = "确认？";
        [Tooltip("第一次点击后，多少秒内再点才算确认")]
        [SerializeField] private float timeout = 3f;

        private Button _button;
        private Action _onConfirmed;
        private string _normalText;
        private Color _normalColor;
        private float _armedUntil = -1f;

        public bool IsArmed => _armedUntil >= 0f;

        /// <summary>运行时给克隆出来的按钮补组件时用。</summary>
        public void Setup(TMP_Text labelText, string confirm)
        {
            label = labelText;
            confirmText = confirm;
            CacheNormal();
        }

        /// <summary>替换确认后要执行的操作（null = 不做任何事）。</summary>
        public void SetOnConfirmed(Action action) => _onConfirmed = action;

        public void SetLabel(string text)
        {
            _normalText = text;
            if (!IsArmed && label != null) label.text = text;
        }

        private void Awake()
        {
            _button = GetComponent<Button>();
            _button.onClick.AddListener(OnClick);
            CacheNormal();
        }

        private void OnDestroy()
        {
            if (_button != null) _button.onClick.RemoveListener(OnClick);
        }

        private void CacheNormal()
        {
            if (label == null) return;
            _normalText = label.text;
            _normalColor = label.color;
        }

        private void OnClick()
        {
            if (IsArmed)
            {
                Disarm();
                _onConfirmed?.Invoke();
                return;
            }

            _armedUntil = Time.unscaledTime + timeout;
            if (label != null)
            {
                label.text = confirmText;
                label.color = UIColors.Danger;
            }
        }

        private void Update()
        {
            if (IsArmed && Time.unscaledTime > _armedUntil) Disarm();
        }

        private void OnDisable() => Disarm();

        private void Disarm()
        {
            if (!IsArmed) return;
            _armedUntil = -1f;
            if (label == null) return;
            label.text = _normalText;
            label.color = _normalColor;
        }
    }
}
