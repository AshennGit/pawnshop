using System.Collections.Generic;
using System.Linq;
using Pawnshop.Core;
using Pawnshop.Core.Simulation;
using Pawnshop.Data;
using Pawnshop.Runtime;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pawnshop.Editor.Incidents
{
    /// <summary>
    /// 事件节点编辑器（菜单 Pawnshop/事件节点编辑器，或双击事件资源打开）。
    /// 左侧：事件属性、校验结果、试运行面板；右侧：GraphView 节点图（右键新建节点，拖动输出口连线，Delete 删除）。
    /// 所有修改都记录 Undo；试运行直接用 Core 的 GameSession 跑这张图，和游戏里的结果完全一致。
    /// </summary>
    public sealed class IncidentGraphWindow : EditorWindow, IIncidentGraphEditor
    {
        private const float PanelWidth = 320f;

        [SerializeField] private IncidentGraphSO asset;
        [SerializeField] private int previewSeed = 1;

        private IncidentGraphView _graph;
        private SerializedObject _serialized;
        private List<string> _errors = new List<string>();
        private List<string> _itemIds;
        private Vector2 _scroll;

        // ---- 试运行 ----
        private GameSession _preview;
        private string _previewError;
        private readonly List<string> _previewLog = new List<string>();

        [MenuItem("Pawnshop/事件节点编辑器", priority = 21)]
        public static void Open() => Open(Selection.activeObject as IncidentGraphSO);

        public static void Open(IncidentGraphSO graph)
        {
            var window = GetWindow<IncidentGraphWindow>();
            window.titleContent = new GUIContent("事件节点编辑器");
            window.minSize = new Vector2(900, 500);
            if (graph != null) window.SetAsset(graph);
        }

        /// <summary>在 Project 窗口双击事件资源时打开编辑器。</summary>
        [OnOpenAsset(1)]
        public static bool OnOpenAsset(int instanceId, int line)
        {
            if (!(EditorUtility.InstanceIDToObject(instanceId) is IncidentGraphSO graph)) return false;
            Open(graph);
            return true;
        }

        private void OnEnable()
        {
            var root = rootVisualElement;
            root.style.flexDirection = FlexDirection.Row;

            var panel = new IMGUIContainer(DrawPanel);
            panel.style.width = PanelWidth;
            panel.style.flexShrink = 0;
            root.Add(panel);

            _graph = new IncidentGraphView(this);
            _graph.style.flexGrow = 1;
            var guid = AssetDatabase.FindAssets("IncidentGraph t:StyleSheet").FirstOrDefault();
            if (guid != null) _graph.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(AssetDatabase.GUIDToAssetPath(guid)));
            root.Add(_graph);

            Undo.undoRedoPerformed += OnUndoRedo;
            if (asset != null) SetAsset(asset);
        }

        private void OnDisable() => Undo.undoRedoPerformed -= OnUndoRedo;

        private void SetAsset(IncidentGraphSO graph)
        {
            asset = graph;
            _itemIds = null; // 数据库可能改过，重新读物品列表
            _serialized = graph != null ? new SerializedObject(graph) : null;
            StopPreview();
            if (graph != null) IncidentGraphView.EnsureStartNode(graph);
            _graph?.Load(graph);
            Revalidate();
            if (graph != null) EditorApplication.delayCall += () => _graph?.FrameAll();
        }

        private void OnUndoRedo()
        {
            if (asset == null) return;
            _serialized?.Update();
            _graph.Load(asset);
            Revalidate();
            Repaint();
        }

        // ---------------- IIncidentGraphEditor ----------------

        public void Record(string undoName)
        {
            if (asset != null) Undo.RecordObject(asset, undoName);
        }

        public void Changed()
        {
            if (asset == null) return;
            EditorUtility.SetDirty(asset);
            Revalidate();
            Repaint();
        }

        public void Reload() => EditorApplication.delayCall += () => { if (asset != null) _graph.Load(asset); };

        public IReadOnlyList<string> ItemIds => _itemIds ??= LoadContent(out _)?.Items.Select(i => i.Id).ToList() ?? new List<string>();

        // ---------------- 数据 ----------------

        /// <summary>优先用项目里的游戏数据库（和游戏里一致），没有时用示例数据。</summary>
        private static GameContent LoadContent(out string source)
        {
            var guid = AssetDatabase.FindAssets("t:" + nameof(GameDatabaseSO)).FirstOrDefault();
            var database = guid != null ? AssetDatabase.LoadAssetAtPath<GameDatabaseSO>(AssetDatabase.GUIDToAssetPath(guid)) : null;
            if (database != null)
            {
                source = "游戏数据库";
                return database.BuildContent();
            }
            source = "示例数据";
            return SampleContent.Create();
        }

        private void Revalidate()
        {
            _errors = asset == null ? new List<string>() : asset.ToDefinition().Validate(LoadContent(out _).FindItem);
        }

        // ---------------- 左侧面板 ----------------

        private void DrawPanel()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.Space(6);

            var picked = (IncidentGraphSO)EditorGUILayout.ObjectField("事件资源", asset, typeof(IncidentGraphSO), false);
            if (picked != asset) SetAsset(picked);

            if (asset == null)
            {
                EditorGUILayout.HelpBox("选择一个事件资源，或在 Project 窗口里双击它。\n新建：Create → Pawnshop → 每日事件。", MessageType.Info);
                EditorGUILayout.EndScrollView();
                return;
            }

            DrawProperties();
            EditorGUILayout.Space(8);
            DrawTools();
            EditorGUILayout.Space(8);
            DrawValidation();
            EditorGUILayout.Space(8);
            DrawPreview();
            EditorGUILayout.EndScrollView();
        }

        private void DrawProperties()
        {
            _serialized.Update();
            EditorGUILayout.LabelField("事件属性", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_serialized.FindProperty("id"), new GUIContent("Id"));
            EditorGUILayout.PropertyField(_serialized.FindProperty("title"), new GUIContent("标题"));
            EditorGUILayout.PropertyField(_serialized.FindProperty("weight"), new GUIContent("权重"));
            EditorGUILayout.PropertyField(_serialized.FindProperty("minDay"), new GUIContent("最早天数"));
            EditorGUILayout.PropertyField(_serialized.FindProperty("maxDay"), new GUIContent("最晚天数（0 不限）"));
            EditorGUILayout.PropertyField(_serialized.FindProperty("oncePerRun"), new GUIContent("一局只出现一次"));
            if (_serialized.ApplyModifiedProperties()) Revalidate();
        }

        private void DrawTools()
        {
            EditorGUILayout.LabelField("右键空白处新建节点；拖动输出口连线；选中后按 Delete 删除。", EditorStyles.wordWrappedMiniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("自动排布"))
                {
                    Undo.RecordObject(asset, "自动排布");
                    asset.AutoLayout();
                    Changed();
                    _graph.Load(asset);
                    EditorApplication.delayCall += () => _graph.FrameAll();
                }
                if (GUILayout.Button("适应窗口")) _graph.FrameAll();
                if (GUILayout.Button("保存")) AssetDatabase.SaveAssets();
            }
        }

        private void DrawValidation()
        {
            EditorGUILayout.LabelField("校验", EditorStyles.boldLabel);
            if (_errors.Count == 0)
            {
                EditorGUILayout.HelpBox("没有发现问题。", MessageType.None);
                return;
            }
            foreach (var e in _errors) EditorGUILayout.HelpBox(e, MessageType.Error);
        }

        // ---------------- 试运行 ----------------

        private void DrawPreview()
        {
            EditorGUILayout.LabelField("试运行", EditorStyles.boldLabel);

            if (_preview == null)
            {
                previewSeed = EditorGUILayout.IntField("随机种子", previewSeed);
                using (new EditorGUI.DisabledScope(_errors.Count > 0))
                    if (GUILayout.Button(_errors.Count > 0 ? "先修好上面的问题" : "开始试运行")) StartPreview();
                if (!string.IsNullOrEmpty(_previewError)) EditorGUILayout.HelpBox(_previewError, MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField($"第 {_preview.Day} 天早上　资金 {_preview.Money}　仓库 {_preview.Inventory.Count}/{_preview.Inventory.Capacity}");
            foreach (var line in _previewLog) EditorGUILayout.LabelField(line, EditorStyles.wordWrappedLabel);

            var run = _preview.ActiveIncident;
            if (run != null && !run.IsFinished)
            {
                EditorGUILayout.Space(4);
                for (int i = 0; i < run.Choices.Count; i++)
                {
                    if (!GUILayout.Button(run.Choices[i])) continue;
                    _previewLog.Add("> " + run.Choices[i]);
                    _preview.ChooseIncidentOption(i);
                    HighlightCurrent();
                    GUIUtility.ExitGUI(); // 选项列表已经变了，结束这一帧的绘制
                }
            }
            else EditorGUILayout.HelpBox("事件结束。", MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("重新开始")) StartPreview();
                if (GUILayout.Button("停止")) StopPreview();
            }
        }

        private void StartPreview()
        {
            StopPreview();
            try
            {
                var content = LoadContent(out string source);
                content.Rules.IncidentChancePerDay = 0f; // 只跑当前这张图
                var session = new GameSession(content, previewSeed);
                session.OpenShop();
                while (session.Phase == DayPhase.Business) session.DismissCustomer();
                if (session.Phase != DayPhase.Evening) throw new System.InvalidOperationException("第一天就结束了，换个种子试试");
                session.StartNextDay();

                session.Events.Subscribe<IncidentUpdatedEvent>(e => OnPreviewStep(e.Run));
                session.Events.Subscribe<IncidentEndedEvent>(e => OnPreviewStep(e.Run));
                _preview = session;
                _previewLog.Add($"（{source}，第 1 天什么都没做，直接进入第 2 天早上）");
                if (!session.StartIncident(asset.ToDefinition())) throw new System.InvalidOperationException("事件没能开始，检查开始节点");
                HighlightCurrent();
            }
            catch (System.Exception e)
            {
                _preview = null;
                _previewError = "无法试运行：" + e.Message;
            }
        }

        private void OnPreviewStep(IncidentRun run)
        {
            foreach (var o in run.Outcomes) _previewLog.Add("  · " + DisplayText.IncidentOutcome(o));
            if (!run.IsFinished)
                _previewLog.Add(string.IsNullOrEmpty(run.Current.Speaker) ? run.Current.Text : $"【{run.Current.Speaker}】{run.Current.Text}");
            Repaint();
        }

        private void HighlightCurrent()
        {
            if (asset == null) return;
            foreach (var n in asset.Nodes) _graph.FindView(n?.Id)?.SetRunning(false);
            var current = _preview?.ActiveIncident?.Current;
            if (current != null) _graph.FindView(current.Id)?.SetRunning(true);
        }

        private void StopPreview()
        {
            _preview = null;
            _previewError = null;
            _previewLog.Clear();
            HighlightCurrent();
        }
    }
}
