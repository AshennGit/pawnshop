using System;
using System.Collections.Generic;
using System.Linq;
using Pawnshop.Core;
using Pawnshop.Data;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pawnshop.Editor.Incidents
{
    /// <summary>
    /// 事件图的 GraphView：负责把资源里的节点 / 连线画出来，并把用户在图上的操作（连线、删除、拖动、右键新建）
    /// 写回资源。数据以资源为准，视图随时可以从资源整张重建（撤销 / 重做后就是这么做的）。
    /// </summary>
    internal sealed class IncidentGraphView : GraphView
    {
        private readonly IIncidentGraphEditor _editor;
        private readonly Dictionary<string, IncidentNodeView> _views = new Dictionary<string, IncidentNodeView>();
        private IncidentGraphSO _asset;
        private bool _loading;

        public IncidentGraphView(IIncidentGraphEditor editor)
        {
            _editor = editor;

            SetupZoom(ContentZoomer.DefaultMinScale, ContentZoomer.DefaultMaxScale);
            this.AddManipulator(new ContentDragger());
            this.AddManipulator(new SelectionDragger());
            this.AddManipulator(new RectangleSelector());

            var grid = new GridBackground();
            Insert(0, grid);
            grid.StretchToParentSize();

            var map = new MiniMap { anchored = true };
            map.SetPosition(new Rect(10, 10, 200, 140));
            Add(map);

            graphViewChanged = OnGraphViewChanged;
        }

        public IncidentNodeView FindView(string nodeId) =>
            nodeId != null && _views.TryGetValue(nodeId, out var v) ? v : null;

        // ---------------- 从资源加载 ----------------

        public void Load(IncidentGraphSO asset)
        {
            _asset = asset;
            _loading = true;
            try
            {
                // RemoveElement 不会触发 graphViewChanged（DeleteElements 会），清空视图时不能误删数据
                foreach (var e in graphElements.ToList()) RemoveElement(e);
                _views.Clear();
                if (asset == null) return;

                foreach (var node in asset.Nodes)
                {
                    if (node == null || string.IsNullOrEmpty(node.Id) || _views.ContainsKey(node.Id)) continue;
                    var view = new IncidentNodeView(node, _editor);
                    view.SetPosition(new Rect(asset.GetPosition(node.Id), Vector2.zero));
                    AddElement(view);
                    _views.Add(node.Id, view);
                }

                foreach (var view in _views.Values)
                {
                    for (int i = 0; i < view.Outputs.Count && i < view.Data.Outputs.Count; i++)
                    {
                        var target = FindView(view.Data.Outputs[i].Target);
                        if (target?.Input == null) continue;
                        AddElement(view.Outputs[i].ConnectTo(target.Input));
                    }
                }
            }
            finally
            {
                _loading = false;
            }
        }

        // ---------------- 视图操作 → 写回资源 ----------------

        private GraphViewChange OnGraphViewChanged(GraphViewChange change)
        {
            if (_loading || _asset == null) return change;

            if (change.elementsToRemove != null && change.elementsToRemove.Count > 0)
            {
                _editor.Record("删除");
                foreach (var element in change.elementsToRemove)
                {
                    if (element is Edge edge && edge.output?.node is IncidentNodeView from && edge.output.userData is int index)
                    {
                        if (index < from.Data.Outputs.Count) from.Data.Outputs[index].Target = null;
                    }
                    else if (element is IncidentNodeView view)
                    {
                        _asset.Nodes.Remove(view.Data);
                        _views.Remove(view.Data.Id);
                        foreach (var n in _asset.Nodes)
                        {
                            if (n == null) continue;
                            foreach (var p in n.Outputs)
                                if (p != null && p.Target == view.Data.Id) p.Target = null;
                        }
                    }
                }
                _asset.PruneLayout();
            }

            if (change.edgesToCreate != null && change.edgesToCreate.Count > 0)
            {
                _editor.Record("连线");
                foreach (var edge in change.edgesToCreate)
                {
                    if (edge.output?.node is IncidentNodeView from && edge.output.userData is int index &&
                        edge.input?.node is IncidentNodeView to && index < from.Data.Outputs.Count)
                        from.Data.Outputs[index].Target = to.Data.Id;
                }
            }

            if (change.movedElements != null && change.movedElements.Count > 0)
            {
                _editor.Record("移动节点");
                foreach (var element in change.movedElements)
                    if (element is IncidentNodeView view) _asset.SetPosition(view.Data.Id, view.GetPosition().position);
            }

            _editor.Changed();
            return change;
        }

        /// <summary>输出口只能连到别的节点的输入口。</summary>
        public override List<Port> GetCompatiblePorts(Port startPort, NodeAdapter nodeAdapter) =>
            ports.ToList().Where(p => p.direction != startPort.direction && p.node != startPort.node).ToList();

        public override void BuildContextualMenu(ContextualMenuPopulateEvent evt)
        {
            if (_asset != null && (evt.target is GraphView || evt.target is GridBackground))
            {
                Vector2 position = contentViewContainer.WorldToLocal(evt.mousePosition);
                foreach (IncidentNodeType type in Enum.GetValues(typeof(IncidentNodeType)))
                {
                    if (type == IncidentNodeType.Start) continue; // 每张图只有一个开始节点
                    evt.menu.AppendAction("新建节点/" + IncidentNodeView.TitleOf(type), _ => CreateNode(type, position));
                }
                evt.menu.AppendSeparator();
            }
            base.BuildContextualMenu(evt);
        }

        public void CreateNode(IncidentNodeType type, Vector2 position)
        {
            if (_asset == null) return;
            _editor.Record("新建节点");

            var node = new IncidentNode { Id = NewId(), Type = type };
            if (type == IncidentNodeType.Dialogue)
            {
                node.Text = "……";
                node.Outputs.Add(new IncidentPort { Label = "继续" });
            }
            if (type == IncidentNodeType.Condition)
            {
                node.Outputs.Add(new IncidentPort { Label = "是" });
                node.Outputs.Add(new IncidentPort { Label = "否" });
            }
            if (type == IncidentNodeType.Effect) node.Outputs.Add(new IncidentPort());

            _asset.Nodes.Add(node);
            _asset.SetPosition(node.Id, position);
            _editor.Changed();
            _editor.Reload();
        }

        private string NewId()
        {
            string id;
            do id = "n" + Guid.NewGuid().ToString("N").Substring(0, 6);
            while (_asset.Nodes.Any(n => n.Id == id));
            return id;
        }

        /// <summary>确保图里有开始节点（新建的空资源用）。</summary>
        public static void EnsureStartNode(IncidentGraphSO asset)
        {
            if (asset.Nodes.Any(n => n != null && n.Type == IncidentNodeType.Start)) return;
            Undo.RecordObject(asset, "添加开始节点");
            var start = new IncidentNode { Id = "start", Type = IncidentNodeType.Start };
            start.Outputs.Add(new IncidentPort());
            asset.Nodes.Insert(0, start);
            asset.SetPosition(start.Id, Vector2.zero);
            EditorUtility.SetDirty(asset);
        }
    }
}
