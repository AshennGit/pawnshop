using System;
using System.Collections.Generic;

namespace Pawnshop.Core
{
    // 存档用的纯数据结构：只有公有字段 + [Serializable]，Unity 的 JsonUtility 可以直接读写，
    // Core 层仍然不依赖 UnityEngine。由 GameSession.CreateSnapshot / Restore 负责和运行时对象互转。
    //
    // 注意：JsonUtility 不保留 null（嵌套对象读回来总是一个默认实例），所以「可能没有」的字段一律配一个 Has 开关。

    /// <summary>一局游戏在「某天打烊后」的完整状态。只在没有顾客、没有砍价的时刻拍快照，所以不用存顾客队列。</summary>
    [Serializable]
    public sealed class SessionSnapshot
    {
        /// <summary>快照格式版本，结构变化时递增，读档时据此判断能否兼容。</summary>
        /// 2：加入每日事件（FiredIncidents、DayReport 的事件字段）；版本 1 的存档可以直接读，缺的字段取默认值。
        /// 3：加入剧情来客（MetVisitors）；旧存档读进来当作还没见过，到日子会照常上门。
        /// 4：一天按客人数计算、店铺升级（ToolLevel、推广和声誉对明天的影响，日报的 ReputationLost / UpgradeSpent）；旧存档这些都取 0。
        public const int CurrentVersion = 4;

        public int Version = CurrentVersion;

        public int Seed;
        public long RngState;

        public int Day;
        public DayPhase Phase;
        public GameResult Result;
        public int Money;
        public int MissedRentStreak;
        public int JailDaysRemaining;

        public int NextItemId;
        public int NextCustomerId;

        public int ToolLevel;
        public int PromotionCustomersTomorrow;
        public int ReputationPenaltyTomorrow;

        public List<ItemSnapshot> Inventory = new List<ItemSnapshot>();
        public List<MarketSnapshot> Market = new List<MarketSnapshot>();
        public List<DayReportSnapshot> History = new List<DayReportSnapshot>();

        /// <summary>本局出现过的事件 Id。</summary>
        public List<string> FiredIncidents = new List<string>();

        /// <summary>本局已经上过门的剧情来客（顾客模板 Id），保证整局只来一次。</summary>
        public List<string> MetVisitors = new List<string>();
    }

    [Serializable]
    public sealed class ItemSnapshot
    {
        public int InstanceId;
        public string ItemId;
        public float Quality;
        public bool IsFake;
        public bool IsAppraised;
        public int FailedAppraisals;
        public int CostBasis;
    }

    [Serializable]
    public sealed class MarketSnapshot
    {
        public string ItemId;
        public float Multiplier;
        public float Yesterday;
    }

    [Serializable]
    public sealed class DayReportSnapshot
    {
        public int Day;
        public int StartMoney;
        public int EndMoney;
        public int Revenue;
        public int Spent;
        public int GrossProfit;
        public int RentPaid;
        public bool RentMissed;
        public int Deals;
        public int CustomersServed;
        public int CustomersMissed;
        public bool Jailed;

        public bool HasExposed;
        public ItemSnapshot ExposedItem = new ItemSnapshot();
        public string ExposedByArchetypeId;

        public string IncidentTitle;
        public int IncidentMoney;

        public int ReputationLost;
        public int UpgradeSpent;
    }

    /// <summary>存档内容和当前配置对不上（商品被删、版本不兼容等）。</summary>
    public sealed class SnapshotException : Exception
    {
        public SnapshotException(string message) : base(message) { }
    }
}
