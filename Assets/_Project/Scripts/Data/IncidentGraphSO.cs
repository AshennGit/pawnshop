using System;
using System.Collections.Generic;
using Pawnshop.Core;
using UnityEngine;

namespace Pawnshop.Data
{
    /// <summary>
    /// 一个每日事件的配置资源：触发条件 + 节点图。用「事件节点编辑器」（双击资源打开）编辑，
    /// 运行时通过 <see cref="ToDefinition"/> 深拷贝成 Core 的 <see cref="IncidentDefinition"/>。
    /// 节点在编辑器里的坐标单独存放（<see cref="NodeLayout"/>），Core 的数据里不掺编辑器信息。
    /// </summary>
    [CreateAssetMenu(menuName = "Pawnshop/每日事件", fileName = "Incident_New")]
    public sealed class IncidentGraphSO : ScriptableObject
    {
        [Serializable]
        public struct NodeLayout
        {
            public string NodeId;
            public Vector2 Position;
        }

        [Tooltip("唯一 Id，存档里记录「出现过哪些事件」用。留空时自动使用资源名。")]
        [SerializeField] private string id;
        [SerializeField] private string title;

        [Header("触发")]
        [SerializeField, Min(0f)] private float weight = 1f;
        [SerializeField, Min(1)] private int minDay = 2;
        [Tooltip("0 = 不限")]
        [SerializeField, Min(0)] private int maxDay;
        [SerializeField] private bool oncePerRun;

        [Header("节点图（用事件节点编辑器编辑）")]
        [SerializeField] private List<IncidentNode> nodes = new List<IncidentNode>();
        [SerializeField] private List<NodeLayout> layout = new List<NodeLayout>();

        public string Id => string.IsNullOrWhiteSpace(id) ? name : id;
        public string Title => string.IsNullOrWhiteSpace(title) ? name : title;

        /// <summary>编辑器直接修改这个列表（修改前先 Undo.RecordObject）。</summary>
        public List<IncidentNode> Nodes => nodes;

        public IncidentDefinition ToDefinition()
        {
            var def = new IncidentDefinition
            {
                Id = Id, Title = Title, Weight = weight, MinDay = minDay, MaxDay = maxDay, OncePerRun = oncePerRun,
            };
            foreach (var n in nodes)
                if (n != null) def.Nodes.Add(n.Clone());
            return def;
        }

        /// <summary>用一份定义覆盖本资源（生成示例数据用），节点坐标按层级自动排布。</summary>
        public void CopyFrom(IncidentDefinition def)
        {
            id = def.Id;
            title = def.Title;
            weight = def.Weight;
            minDay = def.MinDay;
            maxDay = def.MaxDay;
            oncePerRun = def.OncePerRun;
            nodes = new List<IncidentNode>();
            foreach (var n in def.Nodes) nodes.Add(n.Clone());
            AutoLayout();
        }

        public Vector2 GetPosition(string nodeId)
        {
            foreach (var l in layout)
                if (l.NodeId == nodeId) return l.Position;
            return Vector2.zero;
        }

        public void SetPosition(string nodeId, Vector2 position)
        {
            for (int i = 0; i < layout.Count; i++)
            {
                if (layout[i].NodeId != nodeId) continue;
                layout[i] = new NodeLayout { NodeId = nodeId, Position = position };
                return;
            }
            layout.Add(new NodeLayout { NodeId = nodeId, Position = position });
        }

        /// <summary>删掉已经不存在的节点的坐标。</summary>
        public void PruneLayout()
        {
            var ids = new HashSet<string>();
            foreach (var n in nodes)
                if (n != null) ids.Add(n.Id);
            layout.RemoveAll(l => !ids.Contains(l.NodeId));
        }

        /// <summary>从开始节点做广度优先遍历，按深度从左到右分列、同一列从上到下排开。</summary>
        public void AutoLayout()
        {
            const float columnWidth = 340f, rowHeight = 240f;
            layout.Clear();

            var byId = new Dictionary<string, IncidentNode>();
            foreach (var n in nodes)
                if (n?.Id != null && !byId.ContainsKey(n.Id)) byId.Add(n.Id, n);

            var depth = new Dictionary<string, int>();
            var queue = new Queue<IncidentNode>();
            foreach (var n in nodes)
            {
                if (n == null || n.Type != IncidentNodeType.Start) continue;
                depth[n.Id] = 0;
                queue.Enqueue(n);
            }
            while (queue.Count > 0)
            {
                var n = queue.Dequeue();
                foreach (var p in n.Outputs)
                {
                    if (p?.Target == null || !byId.TryGetValue(p.Target, out var next) || depth.ContainsKey(next.Id)) continue;
                    depth[next.Id] = depth[n.Id] + 1;
                    queue.Enqueue(next);
                }
            }

            int maxDepth = 0;
            foreach (var d in depth.Values) maxDepth = Mathf.Max(maxDepth, d);
            var rows = new Dictionary<int, int>();
            foreach (var n in nodes)
            {
                if (n == null) continue;
                // 连不到的节点放在最右边一列；结束节点统一放最右
                int d = n.Type == IncidentNodeType.End || !depth.TryGetValue(n.Id, out var found) ? maxDepth + 1 : found;
                rows.TryGetValue(d, out int row);
                rows[d] = row + 1;
                layout.Add(new NodeLayout { NodeId = n.Id, Position = new Vector2(d * columnWidth, row * rowHeight) });
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(id)) id = name;
        }
#endif
    }
}
