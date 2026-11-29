using System.Linq;
using Pawnshop.Core.Simulation;
using Pawnshop.Data;
using UnityEditor;
using UnityEngine;

namespace Pawnshop.Editor.Simulation
{
    /// <summary>
    /// 经济模拟器：用 AI 策略批量跑完整对局，输出通关率 / 破产率、资金曲线和商品利润排行，用来调数值。
    /// 直接调用 Core 层的 SimulationRunner，不进入 Play 模式。
    /// </summary>
    public sealed class EconomySimulatorWindow : EditorWindow
    {
        private static readonly Color ChartBackground = new Color(0.16f, 0.16f, 0.16f);
        private static readonly Color AverageColor = new Color(0.35f, 0.75f, 1f);
        private static readonly Color BandColor = new Color(0.35f, 0.75f, 1f, 0.35f);
        private static readonly Color TargetColor = new Color(1f, 0.75f, 0.3f);
        private static readonly Color RentColor = new Color(1f, 0.4f, 0.4f, 0.7f);

        [SerializeField] private GameDatabaseSO database;
        [SerializeField] private int runs = 500;
        [SerializeField] private int baseSeed = 1;
        [SerializeField] private BaselineStrategy strategy = new BaselineStrategy();

        private SimulationReport _report;
        private string _error;
        private Vector2 _scroll;
        private SerializedObject _serializedWindow;

        [MenuItem("Pawnshop/经济模拟器", priority = 20)]
        public static void Open()
        {
            var window = GetWindow<EconomySimulatorWindow>("经济模拟器");
            window.minSize = new Vector2(520, 480);
        }

        private void OnEnable()
        {
            _serializedWindow = new SerializedObject(this);
            if (database == null)
            {
                string guid = AssetDatabase.FindAssets("t:" + nameof(GameDatabaseSO)).FirstOrDefault();
                if (guid != null) database = AssetDatabase.LoadAssetAtPath<GameDatabaseSO>(AssetDatabase.GUIDToAssetPath(guid));
            }
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawSettings();

            if (!string.IsNullOrEmpty(_error)) EditorGUILayout.HelpBox(_error, MessageType.Error);

            if (_report != null)
            {
                EditorGUILayout.Space();
                DrawSummary(_report);
                DrawMoneyChart(_report);
                DrawItemTable(_report);
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawSettings()
        {
            _serializedWindow.Update();
            EditorGUILayout.LabelField("配置", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_serializedWindow.FindProperty(nameof(database)), new GUIContent("游戏数据库"));
            EditorGUILayout.PropertyField(_serializedWindow.FindProperty(nameof(runs)), new GUIContent("模拟局数"));
            EditorGUILayout.PropertyField(_serializedWindow.FindProperty(nameof(baseSeed)), new GUIContent("起始种子"));
            EditorGUILayout.PropertyField(_serializedWindow.FindProperty(nameof(strategy)), new GUIContent("AI 策略参数（基线策略）"), true);
            _serializedWindow.ApplyModifiedProperties();
            runs = Mathf.Clamp(runs, 1, 20000);

            using (new EditorGUI.DisabledScope(database == null))
            {
                if (GUILayout.Button("运行模拟", GUILayout.Height(30))) Run();
            }
            if (database == null) EditorGUILayout.HelpBox("请先指定 GameDatabase（或运行菜单 Pawnshop/生成示例数据）。", MessageType.Info);
        }

        private void Run()
        {
            _error = null;
            _report = null;

            var errors = database.Validate();
            if (errors.Count > 0)
            {
                _error = "配置校验失败：\n" + string.Join("\n", errors);
                return;
            }

            // 复制一份策略参数，保证每局用到的是同一组独立实例
            string json = JsonUtility.ToJson(strategy);
            var content = database.BuildContent();
            try
            {
                EditorUtility.DisplayProgressBar("经济模拟器", $"正在模拟 {runs} 局……", 0.5f);
                _report = SimulationRunner.Run(content, () => JsonUtility.FromJson<BaselineStrategy>(json), runs, baseSeed);
            }
            catch (System.Exception e)
            {
                _error = e.Message;
                Debug.LogException(e);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private void DrawSummary(SimulationReport r)
        {
            var rules = database != null ? database.Rules : null;
            EditorGUILayout.LabelField($"结果（{r.StrategyName} × {r.Runs} 局，耗时 {r.ElapsedMilliseconds:0} ms）", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                StatBox("通关率", r.WinRate.ToString("P1"));
                StatBox("破产率", r.BankruptRate.ToString("P1"));
                StatBox("平均最终现金", r.AverageFinalMoney.ToString("0"));
                StatBox("平均净资产", r.AverageFinalNetWorth.ToString("0"));
            }

            float perRun = Mathf.Max(1, r.Runs);
            EditorGUILayout.LabelField(
                $"每局平均：接待 {r.CustomersServed / perRun:0.0} 人，卖出 {r.SalesClosed / perRun:0.0} 单，" +
                $"收购 {r.PurchasesClosed / perRun:0.0} 单，砍跑 {r.Walkouts / perRun:0.0} 人");
            EditorGUILayout.LabelField(
                $"珍品：每局收 {r.TreasuresBought / perRun:0.00} 件、卖 {r.TreasuresSold / perRun:0.00} 件，" +
                $"珍品利润 {r.TreasureProfit / perRun:0}，败露拘留 {r.Exposures / perRun:0.00} 次");

            if (rules != null && r.WinRate > 0.8f)
                EditorGUILayout.HelpBox("基线 AI 通关率过高，游戏可能太简单。", MessageType.Warning);
            if (r.BankruptRate > 0.3f)
                EditorGUILayout.HelpBox("基线 AI 破产率过高，游戏可能太难或房租太高。", MessageType.Warning);
        }

        private static void StatBox(string label, string value)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(label, EditorStyles.miniLabel);
                EditorGUILayout.LabelField(value, EditorStyles.boldLabel);
            }
        }

        /// <summary>绘制每日资金曲线：平均值 + P10~P90 区间 + 目标线 + 房租线。</summary>
        private void DrawMoneyChart(SimulationReport r)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("每日结束时现金（蓝线 = 平均，浅蓝 = P10 / P90，橙线 = 目标，红线 = 房租）", EditorStyles.boldLabel);
            var rect = GUILayoutUtility.GetRect(10, 220, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;

            EditorGUI.DrawRect(rect, ChartBackground);
            var plot = new Rect(rect.x + 45, rect.y + 10, rect.width - 55, rect.height - 30);

            float target = database != null ? database.Rules.TargetMoney : 0f;
            float rent = database != null ? database.Rules.DailyRent : 0f;
            float maxY = Mathf.Max(target, r.P90MoneyByDay.Max()) * 1.1f;
            if (maxY <= 0f) maxY = 1f;

            Vector3 Point(int day, float money) => new Vector3(
                plot.x + plot.width * day / Mathf.Max(1, r.Days),
                plot.yMax - plot.height * Mathf.Clamp01(money / maxY));

            Vector3[] Line(float[] values) => values.Select((v, d) => Point(d, v)).ToArray();

            Handles.color = TargetColor;
            Handles.DrawDottedLine(Point(0, target), Point(r.Days, target), 4f);
            Handles.color = RentColor;
            Handles.DrawDottedLine(Point(0, rent), Point(r.Days, rent), 4f);

            Handles.color = BandColor;
            Handles.DrawAAPolyLine(2f, Line(r.P10MoneyByDay));
            Handles.DrawAAPolyLine(2f, Line(r.P90MoneyByDay));
            Handles.color = AverageColor;
            Handles.DrawAAPolyLine(3f, Line(r.AverageMoneyByDay));

            // 坐标轴文字
            var style = EditorStyles.miniLabel;
            GUI.Label(new Rect(rect.x + 2, plot.y - 6, 45, 14), maxY.ToString("0"), style);
            GUI.Label(new Rect(rect.x + 2, plot.yMax - 8, 45, 14), "0", style);
            for (int d = 0; d <= r.Days; d++)
            {
                var p = Point(d, 0);
                GUI.Label(new Rect(p.x - 10, plot.yMax + 2, 40, 14), d == 0 ? "开局" : $"D{d}", style);
            }
        }

        private void DrawItemTable(SimulationReport r)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("商品统计（按总利润排序，全部局累计）", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("商品", GUILayout.Width(140));
                GUILayout.Label("卖出", GUILayout.Width(60));
                GUILayout.Label("总利润", GUILayout.Width(80));
                GUILayout.Label("单件利润", GUILayout.Width(70));
                GUILayout.Label("收购", GUILayout.Width(60));
                GUILayout.Label("收到赝品", GUILayout.Width(70));
            }

            foreach (var s in r.Items.Values.OrderByDescending(s => s.TotalProfit))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(s.DisplayName, GUILayout.Width(140));
                    GUILayout.Label(s.SoldCount.ToString(), GUILayout.Width(60));
                    GUILayout.Label(s.TotalProfit.ToString(), GUILayout.Width(80));
                    GUILayout.Label(s.AverageProfit.ToString("0"), GUILayout.Width(70));
                    GUILayout.Label(s.BoughtFromCustomers.ToString(), GUILayout.Width(60));
                    GUILayout.Label(s.FakesBought.ToString(), GUILayout.Width(70));
                }
            }
        }
    }
}
