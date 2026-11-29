using System;
using System.Globalization;
using Pawnshop.Core;
using Pawnshop.Runtime.Save;
using UnityEngine;

namespace Pawnshop.Runtime.UI
{
    /// <summary>
    /// 主菜单逻辑：开新局、列出 / 加载 / 删除存档、退出。不依赖进行中的对局，所以不继承 <see cref="Presenter"/>。
    /// </summary>
    public sealed class MainMenuPresenter : IDisposable
    {
        private readonly MainMenuView _view;
        private readonly GameBootstrap _bootstrap;

        public MainMenuPresenter(MainMenuView view, GameBootstrap bootstrap)
        {
            _view = view;
            _bootstrap = bootstrap;

            _view.NewGameButton.onClick.AddListener(NewGame);
            _view.LoadButton.onClick.AddListener(OpenLoadPanel);
            _view.QuitButton.onClick.AddListener(Quit);
            _view.BackButton.onClick.AddListener(CloseLoadPanel);
        }

        public void Dispose()
        {
            _view.NewGameButton.onClick.RemoveListener(NewGame);
            _view.LoadButton.onClick.RemoveListener(OpenLoadPanel);
            _view.QuitButton.onClick.RemoveListener(Quit);
            _view.BackButton.onClick.RemoveListener(CloseLoadPanel);
        }

        /// <summary>每次回到主菜单时调用：回到第一层菜单并刷新存档数量。</summary>
        public void OnShown(string message = null, Color? color = null)
        {
            _view.ShowLoadPanel(false);
            _view.SetMessage(message ?? "每天打烊后自动存档", color ?? UIColors.Dim);
            _view.SetLoadButton(SafeList().Count);
        }

        // ---------------- 主菜单 ----------------

        private void NewGame()
        {
            if (!_bootstrap.StartNewGame()) _view.SetMessage("无法开始游戏：游戏数据有误（详见 Console）", UIColors.Danger);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------------- 存档列表 ----------------

        private void OpenLoadPanel()
        {
            _view.ShowLoadPanel(true);
            _view.SetLoadMessage("", UIColors.Dim);
            RefreshList();
        }

        private void CloseLoadPanel() => OnShown();

        private void RefreshList()
        {
            var entries = SafeList();
            _view.SetEmpty(entries.Count == 0);
            _view.Rows.SetCount(entries.Count);

            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry.IsValid) FillValid(_view.Rows[i], entry);
                else FillBroken(_view.Rows[i], entry);
            }
        }

        private void FillValid(SaveRowView row, SaveEntry entry)
        {
            var f = entry.File;
            string title = $"第 {f.Day} / {f.TotalDays} 天　·　资金 {f.Money:N0}";
            string detail = $"开局于 {FormatShort(f.CreatedTime)}　·　目标 {f.TargetMoney:N0}";

            string status;
            Color statusColor;
            if (f.IsFinished)
            {
                status = f.Result == GameResult.Won ? "已通关" : (f.Result == GameResult.Bankrupt ? "已破产" : "已结束");
                statusColor = f.Result == GameResult.Won ? UIColors.Positive : UIColors.Dim;
            }
            else if (f.JailDaysRemaining > 0)
            {
                status = $"拘留中（{f.JailDaysRemaining} 天）";
                statusColor = UIColors.Danger;
            }
            else
            {
                status = "进行中";
                statusColor = UIColors.Primary;
            }

            row.Set(title, detail, FormatSaved(entry.SavedTime), status, statusColor, !f.IsFinished, () => Load(entry), () => Delete(entry));
        }

        private void FillBroken(SaveRowView row, SaveEntry entry)
        {
            row.Set($"存档 {entry.SlotId}", entry.Error, FormatSaved(entry.SavedTime), "无法读取", UIColors.Danger, false, null, () => Delete(entry));
        }

        private void Load(SaveEntry entry)
        {
            if (!_bootstrap.LoadGame(entry.File, out string error))
                _view.SetLoadMessage("读档失败：" + error, UIColors.Danger);
        }

        private void Delete(SaveEntry entry)
        {
            try
            {
                SaveSystem.Delete(entry.SlotId);
                _view.SetLoadMessage("存档已删除", UIColors.Dim);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                _view.SetLoadMessage("删除失败：" + e.Message, UIColors.Danger);
            }
            RefreshList();
        }

        private System.Collections.Generic.List<SaveEntry> SafeList()
        {
            try
            {
                return SaveSystem.List();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return new System.Collections.Generic.List<SaveEntry>();
            }
        }

        // 时间都已换算成本机本地时间（见 SaveFile.ParseLocalTime）
        private static string FormatSaved(DateTime t) =>
            t == DateTime.MinValue ? "保存时间未知" : t.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

        private static string FormatShort(DateTime t) =>
            t == DateTime.MinValue ? "—" : t.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture);
    }
}
