using System;
using System.Collections.Generic;
using Pawnshop.Core;
using Pawnshop.Data;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Pawnshop.Runtime.UI
{
    /// <summary>Presenter 共享的上下文：当前对局、资源查询和全局操作。</summary>
    public sealed class UIContext
    {
        private readonly GameDatabaseSO _database;
        private readonly Sprite[] _categoryIcons;
        private readonly Dictionary<string, Sprite> _iconCache = new Dictionary<string, Sprite>();

        public UIContext(GameSession session, GameDatabaseSO database, Sprite[] categoryIcons, Action<string> log, Action returnToMenu)
        {
            Session = session;
            _database = database;
            _categoryIcons = categoryIcons;
            Log = log;
            ReturnToMenu = returnToMenu;
        }

        public GameSession Session { get; }
        public Action<string> Log { get; }
        /// <summary>放弃当前对局回主菜单（进度保留到上次自动存档）。</summary>
        public Action ReturnToMenu { get; }

        public Sprite ItemIcon(ItemDefinition item)
        {
            if (_iconCache.TryGetValue(item.Id, out var cached)) return cached;

            Sprite sprite = null;
            if (_database != null)
            {
                var asset = _database.FindItemAsset(item.Id);
                if (asset != null) sprite = asset.Icon;
            }
            if (sprite == null) sprite = CategoryIcon(item.Category);
            _iconCache[item.Id] = sprite;
            return sprite;
        }

        public Sprite CategoryIcon(ItemCategory category)
        {
            int index = (int)category;
            return _categoryIcons != null && index < _categoryIcons.Length ? _categoryIcons[index] : null;
        }

        /// <summary>珍品用紫色，古物用琥珀色，其他用青色。</summary>
        public static Color ItemColor(ItemDefinition item) =>
            item.IsTreasure || item.IsUnique ? UIColors.Rare : (item.Category == ItemCategory.Relic ? UIColors.Accent : UIColors.Primary);
    }

    /// <summary>
    /// MVP 中的 Presenter：订阅 Core 事件和 View 的按钮，调用 GameSession 并刷新 View。
    /// 所有订阅都登记在案，Dispose 时统一解除，开新局时不会残留旧对局的回调。
    /// </summary>
    public abstract class Presenter : IDisposable
    {
        private readonly List<Action> _cleanup = new List<Action>();

        protected Presenter(UIContext context)
        {
            Ctx = context;
        }

        protected UIContext Ctx { get; }
        protected GameSession Session => Ctx.Session;

        protected void Listen<T>(Action<T> handler) where T : struct
        {
            Session.Events.Subscribe(handler);
            _cleanup.Add(() => Session.Events.Unsubscribe(handler));
        }

        protected void OnClick(Button button, UnityAction action)
        {
            button.onClick.AddListener(action);
            _cleanup.Add(() => button.onClick.RemoveListener(action));
        }

        /// <summary>两步确认按钮：确认后执行 action，Dispose 时解除。button 为 null（旧版界面）时忽略。</summary>
        protected void OnConfirm(ConfirmButton button, Action action)
        {
            if (button == null) return;
            button.SetOnConfirmed(action);
            _cleanup.Add(() => button.SetOnConfirmed(null));
        }

        public virtual void Dispose()
        {
            for (int i = _cleanup.Count - 1; i >= 0; i--) _cleanup[i]();
            _cleanup.Clear();
        }
    }
}
