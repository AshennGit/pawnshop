using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using Pawnshop.Runtime.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Pawnshop.Editor.Performance
{
    /// <summary>
    /// 列表性能对比（菜单 Pawnshop/性能/列表性能对比）：用游戏里真实的仓库行模板，在同样大小的滚动区域里分别用
    /// 普通列表（UIList + VerticalLayoutGroup + ContentSizeFitter）和虚拟列表（VirtualList）放 N 条数据，
    /// 比较创建、滚动、刷新一次数据的耗时，以及 GameObject / Graphic 的数量。不需要进 Play 模式。
    /// 耗时包含 Canvas.ForceUpdateCanvases（布局 + 网格重建），也就是 UGUI 真正的开销。
    /// </summary>
    public sealed class ListBenchmarkWindow : EditorWindow
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/UI/GameUI.prefab";
        private static readonly Vector2 ViewportSize = new Vector2(540, 600); // 和仓库面板差不多大

        [SerializeField] private int rowCount = 1000;
        [SerializeField] private int scrollSteps = 60;

        private readonly List<Result> _results = new List<Result>();
        private string _error;

        private sealed class Result
        {
            public string Mode;
            public int Rows;
            public double CreateMs;
            public double ScrollMsPerStep;
            public double RefreshMs;
            public int GameObjects;
            public int ActiveGraphics;
            public long ManagedBytes;
        }

        [MenuItem("Pawnshop/性能/列表性能对比", priority = 40)]
        public static void Open()
        {
            var w = GetWindow<ListBenchmarkWindow>();
            w.titleContent = new GUIContent("列表性能对比");
            w.minSize = new Vector2(640, 320);
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("用仓库行模板分别跑普通列表和虚拟列表。先运行「Pawnshop/搭建游戏界面」生成 GameUI.prefab。\n" +
                                    "耗时含 Canvas.ForceUpdateCanvases（布局 + 网格重建）。编辑器里的绝对数值偏大，主要看两者的比例。",
                MessageType.Info);
            rowCount = Mathf.Clamp(EditorGUILayout.IntField("数据条数", rowCount), 1, 20000);
            scrollSteps = Mathf.Clamp(EditorGUILayout.IntField("滚动采样步数", scrollSteps), 1, 600);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("运行对比", GUILayout.Height(28))) RunAll();
                using (new EditorGUI.DisabledScope(_results.Count == 0))
                {
                    if (GUILayout.Button("复制为 Markdown 表格", GUILayout.Height(28)))
                    {
                        EditorGUIUtility.systemCopyBuffer = ToMarkdown();
                        ShowNotification(new GUIContent("已复制"));
                    }
                    if (GUILayout.Button("清空", GUILayout.Height(28))) _results.Clear();
                }
            }

            if (!string.IsNullOrEmpty(_error)) EditorGUILayout.HelpBox(_error, MessageType.Error);
            if (_results.Count == 0) return;

            EditorGUILayout.Space(6);
            DrawRow(true, "方式", "条数", "创建 ms", "滚动 ms/帧", "刷新 ms", "GameObject", "活动 Graphic", "托管内存 KB");
            foreach (var r in _results)
                DrawRow(false, r.Mode, r.Rows.ToString(), r.CreateMs.ToString("0.0"), r.ScrollMsPerStep.ToString("0.00"),
                    r.RefreshMs.ToString("0.0"), r.GameObjects.ToString(), r.ActiveGraphics.ToString(), (r.ManagedBytes / 1024).ToString());
        }

        private static void DrawRow(bool header, params string[] cells)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                var style = header ? EditorStyles.boldLabel : EditorStyles.label;
                for (int i = 0; i < cells.Length; i++)
                    GUILayout.Label(cells[i], style, GUILayout.Width(i == 0 ? 90 : 78));
            }
        }

        private string ToMarkdown()
        {
            var sb = new StringBuilder();
            sb.AppendLine("| 方式 | 条数 | 创建 ms | 滚动 ms/帧 | 刷新 ms | GameObject | 活动 Graphic | 托管内存 KB |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (var r in _results)
                sb.AppendLine($"| {r.Mode} | {r.Rows} | {r.CreateMs:0.0} | {r.ScrollMsPerStep:0.00} | {r.RefreshMs:0.0} | " +
                              $"{r.GameObjects} | {r.ActiveGraphics} | {r.ManagedBytes / 1024} |");
            return sb.ToString();
        }

        // ---------------- 测试 ----------------

        private void RunAll()
        {
            _error = null;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var template = prefab == null ? null
                : prefab.GetComponentsInChildren<InventoryRowView>(true)
                    .FirstOrDefault(r => r.GetComponentInParent<InventoryView>(true) != null);
            if (template == null)
            {
                _error = "找不到仓库行模板，请先运行「Pawnshop/搭建游戏界面」。";
                return;
            }

            try
            {
                _results.Add(Run("普通列表", template, virtualized: false));
                _results.Add(Run("虚拟列表", template, virtualized: true));
            }
            catch (Exception e)
            {
                _error = e.Message;
                Debug.LogException(e);
            }
        }

        private Result Run(string mode, InventoryRowView templateAsset, bool virtualized)
        {
            var root = new GameObject("ListBenchmark", typeof(RectTransform), typeof(Canvas)) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                BuildScroll((RectTransform)root.transform, virtualized, out var scroll, out var content);

                var template = Object.Instantiate(templateAsset, content);
                template.gameObject.SetActive(true);

                var result = new Result { Mode = mode, Rows = rowCount };
                int version = 0;
                void Bind(InventoryRowView row, int i)
                {
                    row.Set(null, UIColors.Primary, $"测试物品 {i}", $"成本 {i * 3}　·　市价约 {i * 4 + version}", "+" + i, UIColors.Positive);
                    row.SetSelectable(null, null);
                }

                GC.Collect();
                long memBefore = GC.GetTotalMemory(true);
                var watch = Stopwatch.StartNew();

                IRowList<InventoryRowView> list = virtualized
                    ? new VirtualList<InventoryRowView>(scroll, template, 6f)
                    : (IRowList<InventoryRowView>)new UIList<InventoryRowView>(template);
                list.SetData(rowCount, Bind);
                Canvas.ForceUpdateCanvases();
                (list as VirtualList<InventoryRowView>)?.ForceUpdate();
                Canvas.ForceUpdateCanvases();

                result.CreateMs = watch.Elapsed.TotalMilliseconds;
                result.ManagedBytes = Math.Max(0, GC.GetTotalMemory(false) - memBefore);
                result.GameObjects = content.GetComponentsInChildren<Transform>(true).Length;
                result.ActiveGraphics = content.GetComponentsInChildren<Graphic>(false).Length;

                // 从顶滚到底
                watch.Restart();
                for (int step = 1; step <= scrollSteps; step++)
                {
                    scroll.verticalNormalizedPosition = 1f - (float)step / scrollSteps;
                    (list as VirtualList<InventoryRowView>)?.ForceUpdate();
                    Canvas.ForceUpdateCanvases();
                }
                result.ScrollMsPerStep = watch.Elapsed.TotalMilliseconds / scrollSteps;

                // 数据变了（例如进货后估值变化），整表刷新一次
                version++;
                watch.Restart();
                list.SetData(rowCount, Bind);
                Canvas.ForceUpdateCanvases();
                result.RefreshMs = watch.Elapsed.TotalMilliseconds;
                return result;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void BuildScroll(RectTransform parent, bool virtualized, out ScrollRect scroll, out RectTransform content)
        {
            var go = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = ViewportSize;

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            viewport.SetParent(rt, false);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = viewport.offsetMax = Vector2.zero;

            content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(viewport, false);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = Vector2.zero;

            if (!virtualized)
            {
                var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
                layout.spacing = 6f;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;
                content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

            scroll = go.GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.viewport = viewport;
            scroll.content = content;
        }
    }
}
