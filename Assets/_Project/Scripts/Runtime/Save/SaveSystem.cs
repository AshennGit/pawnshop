using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Pawnshop.Core;
using UnityEngine;

namespace Pawnshop.Runtime.Save
{
    /// <summary>
    /// 一个存档位 = 一局游戏。文件头是列表界面要显示的摘要（不用解析整个快照就能列出来），
    /// 正文是 Core 的 <see cref="SessionSnapshot"/>。每天打烊后覆盖写入同一个文件。
    /// </summary>
    [Serializable]
    public sealed class SaveFile
    {
        /// <summary>文件格式版本（文件头结构），和快照自己的版本分开。</summary>
        public const int CurrentFormat = 1;

        public int Format = CurrentFormat;
        public string SlotId;

        /// <summary>ISO 8601 时间字符串（JsonUtility 不支持 DateTime）。</summary>
        public string CreatedAt;
        public string SavedAt;

        // ---- 摘要 ----
        public int Day;
        public int TotalDays;
        public int Money;
        public int TargetMoney;
        public GameResult Result;
        public int JailDaysRemaining;
        public int Seed;

        public SessionSnapshot Session;

        public bool IsFinished => Result != GameResult.None;
        /// <summary>开局时间（本机本地时间）。</summary>
        public DateTime CreatedTime => ParseLocalTime(CreatedAt);
        /// <summary>保存时间（本机本地时间）。</summary>
        public DateTime SavedTime => ParseLocalTime(SavedAt);

        /// <summary>带时区偏移的 ISO 8601（如 2026-11-29T21:35:08.123+08:00），换时区读也能还原成同一时刻。</summary>
        public static string Now() => DateTimeOffset.Now.ToString("o", CultureInfo.InvariantCulture);

        /// <summary>解析成本机本地时间；字符串带偏移或 Z 时按偏移换算，不带时当作本地时间。失败返回 MinValue。</summary>
        public static DateTime ParseLocalTime(string s)
        {
            if (string.IsNullOrEmpty(s)) return DateTime.MinValue;
            return DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var t)
                ? t.LocalDateTime
                : DateTime.MinValue;
        }
    }

    /// <summary>列表里的一项：读取失败的存档也会列出来（带错误信息），方便玩家删掉。</summary>
    public sealed class SaveEntry
    {
        public string SlotId;
        public string Path;
        public SaveFile File;
        public string Error;

        public bool IsValid => File != null && Error == null;

        /// <summary>保存时间（本地）：正常存档取文件头，损坏的存档退回文件修改时间。</summary>
        public DateTime SavedTime
        {
            get
            {
                if (File != null && File.SavedTime != DateTime.MinValue) return File.SavedTime;
                try { return System.IO.File.Exists(Path) ? System.IO.File.GetLastWriteTime(Path) : DateTime.MinValue; }
                catch (Exception) { return DateTime.MinValue; }
            }
        }
    }

    /// <summary>存档文件的读写。存在 persistentDataPath/Saves/slot_&lt;id&gt;.json，一局一个文件。</summary>
    public static class SaveSystem
    {
        private const string FilePrefix = "slot_";
        private const string FileExtension = ".json";

        public static string Folder => System.IO.Path.Combine(Application.persistentDataPath, "Saves");

        /// <summary>新存档位的 Id：时间戳，天然有序且不会重复。</summary>
        public static string NewSlotId() => DateTime.Now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);

        private static string PathOf(string slotId) => System.IO.Path.Combine(Folder, FilePrefix + slotId + FileExtension);

        /// <summary>列出全部存档，最近保存的在前。</summary>
        public static List<SaveEntry> List()
        {
            var result = new List<SaveEntry>();
            if (!Directory.Exists(Folder)) return result;

            foreach (string path in Directory.GetFiles(Folder, FilePrefix + "*" + FileExtension))
            {
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                var entry = new SaveEntry { SlotId = name.Substring(FilePrefix.Length), Path = path };
                try
                {
                    entry.File = JsonUtility.FromJson<SaveFile>(File.ReadAllText(path));
                    if (entry.File == null || entry.File.Session == null) entry.Error = "存档内容为空";
                    else if (entry.File.Format > SaveFile.CurrentFormat) entry.Error = "存档来自更新的版本";
                }
                catch (Exception e)
                {
                    entry.Error = "存档损坏：" + e.Message;
                }
                result.Add(entry);
            }

            result.Sort((a, b) => SortKey(b).CompareTo(SortKey(a)));
            return result;
        }

        private static DateTime SortKey(SaveEntry e) => e.SavedTime;

        /// <summary>
        /// 写入存档。先写临时文件再替换，写到一半崩溃也不会把旧存档弄坏。
        /// </summary>
        public static void Write(SaveFile file)
        {
            if (file == null) throw new ArgumentNullException(nameof(file));
            if (string.IsNullOrEmpty(file.SlotId)) throw new ArgumentException("存档没有 SlotId", nameof(file));

            Directory.CreateDirectory(Folder);
            string path = PathOf(file.SlotId);
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(file, prettyPrint: true));

            if (File.Exists(path))
            {
                try
                {
                    File.Replace(temp, path, null);
                    return;
                }
                catch (PlatformNotSupportedException)
                {
                    File.Delete(path);
                }
            }
            File.Move(temp, path);
        }

        public static bool Delete(string slotId)
        {
            string path = PathOf(slotId);
            if (!File.Exists(path)) return false;
            File.Delete(path);
            return true;
        }

        /// <summary>从当前对局生成存档内容（只在打烊后 / 游戏结束时可用）。</summary>
        public static SaveFile Capture(GameSession session, string slotId, string createdAt)
        {
            return new SaveFile
            {
                SlotId = slotId,
                CreatedAt = createdAt ?? SaveFile.Now(),
                SavedAt = SaveFile.Now(),
                Day = session.Day,
                TotalDays = session.Rules.TotalDays,
                Money = session.Money,
                TargetMoney = session.Rules.TargetMoney,
                Result = session.Result,
                JailDaysRemaining = session.JailDaysRemaining,
                Seed = session.Seed,
                Session = session.CreateSnapshot(),
            };
        }
    }
}
