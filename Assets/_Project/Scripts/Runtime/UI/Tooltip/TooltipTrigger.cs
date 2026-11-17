using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pawnshop.Runtime.UI
{
    /// <summary>
    /// 挂在需要悬浮提示的元素上（该元素要有 raycastTarget 的 Graphic）。
    /// 内容用委托提供、显示时才求值，所以数据永远是最新的，也不会为每一行提前拼字符串。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TooltipTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler
    {
        private Func<TooltipContent> _provider;
        private bool _hovered;

        /// <summary>设置内容来源；传 null 关闭提示。正在显示时会立刻刷新（比如鼠标停着时物品被鉴定了）。</summary>
        public void SetContent(Func<TooltipContent> provider)
        {
            _provider = provider;
            if (!_hovered) return;
            if (provider == null) TooltipView.Release(this, immediate: true);
            else TooltipView.Request(this, provider);
        }

        public void OnPointerEnter(PointerEventData e)
        {
            _hovered = true;
            if (_provider != null && !e.dragging) TooltipView.Request(this, _provider);
        }

        public void OnPointerExit(PointerEventData e)
        {
            _hovered = false;
            TooltipView.Release(this);
        }

        // 点击时收起，避免挡住接下来要看的东西
        public void OnPointerDown(PointerEventData e) => TooltipView.Release(this, immediate: true);

        // 列表项被回收（隐藏）时鼠标可能正停在上面
        private void OnDisable()
        {
            _hovered = false;
            TooltipView.Release(this, immediate: true);
        }
    }
}
