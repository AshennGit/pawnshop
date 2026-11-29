using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Pawnshop.Core;
using Pawnshop.Data;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pawnshop.Editor.Tools
{
    /// <summary>
    /// 商品数据库（菜单 Pawnshop/商品数据库）：所有商品一张表，可搜索、按类别筛选、点表头排序、直接在格子里改数值；
    /// 底部显示选中商品的完整 Inspector 和整库校验结果；支持导出 / 导入 CSV（在 Excel 里批量调数值）。
    /// 所有修改都走 SerializedObject，支持撤销。
    /// </summary>
    public sealed class ItemDatabaseWindow : EditorWindow
    {
        private const string ItemFolder = "Assets/_Project/Data/Items";
        private const float RowHeight = 22f;

        private static readonly string[] CategoryNames = { "补给", "武器", "科技", "医疗", "古物" };

        // 列：标题、宽度、对应的序列化字段、数值范围
        private static readonly (string title, float width, string field, float min, float max)[] ColumnDefs =
        {
            ("图标", 44, "icon", 0, 0),
            ("Id", 130, "id", 0, 0),
            ("名称", 150, "displayName", 0, 0),
            ("类别", 70, "category", 0, 0),
            ("基础价", 70, "basePrice", 1, 999999),
            ("波动", 60, "volatility", 0, 0.5f),
            ("赝品率", 60, "fakeChance", 0, 1),
            ("稀有", 50, "rarity", 1, 5),
            ("珍品", 44, "isTreasure", 0, 0),
            ("赝品价值", 70, "fakeValueFactor", 0.01f, 1),
            ("鉴定难度", 70, "appraiseDifficulty", 0, 0.9f),
        };

        [SerializeField] private MultiColumnHeaderState headerState;
        [SerializeField] private string search = "";
        [SerializeField] private int categoryFilter = -1;
        [SerializeField] private bool treasureOnly;

        private GameDatabaseSO _database;
        private MultiColumnHeader _header;
        private Vector2 _scroll, _inspectorScroll;
        private ItemDefinitionSO _selected;
        private UnityEditor.Editor _selectedEditor;
        private readonly Dictionary<ItemDefinitionSO, SerializedObject> _serialized = new Dictionary<ItemDefinitionSO, SerializedObject>();
        private List<string> _errors = new List<string>();

        [MenuItem("Pawnshop/商品数据库", priority = 20)]
        public static void Open()
        {
            var w = GetWindow<ItemDatabaseWindow>();
            w.titleContent = new GUIContent("商品数据库");
            w.minSize = new Vector2(900, 480);
        }

        private void OnEnable()
        {
            var columns = ColumnDefs.Select(c => new MultiColumnHeaderState.Column
            {
                headerContent = new GUIContent(c.title),
                width = c.width,
                minWidth = 36,
                canSort = c.field != "icon",
                autoResize = false,
                allowToggleVisibility = false,
            }).ToArray();
            var fresh = new MultiColumnHeaderState(columns);
            if (MultiColumnHeaderState.CanOverwriteSerializedFields(headerState, fresh))
                MultiColumnHeaderState.OverwriteSerializedFields(headerState, fresh);
            headerState = fresh;
            _header = new MultiColumnHeader(headerState) { height = 24 };
            _header.sortingChanged += _ => Repaint();

            Undo.undoRedoPerformed += OnUndoRedo;
            FindDatabase();
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            if (_selectedEditor != null) DestroyImmediate(_selectedEditor);
        }

        private void OnUndoRedo()
        {
            foreach (var so in _serialized.Values) so.Update();
            Revalidate();
            Repaint();
        }

        private void FindDatabase()
        {
            var guid = AssetDatabase.FindAssets("t:" + nameof(GameDatabaseSO)).FirstOrDefault();
            _database = guid != null ? AssetDatabase.LoadAssetAtPath<GameDatabaseSO>(AssetDatabase.GUIDToAssetPath(guid)) : null;
            Revalidate();
        }

        private void Revalidate() => _errors = _database != null ? _database.Validate() : new List<string>();

        // ---------------- 绘制 ----------------

        private void OnGUI()
        {
            if (_database == null)
            {
                EditorGUILayout.HelpBox("找不到游戏数据库，先运行「Pawnshop/生成示例数据」。", MessageType.Warning);
                if (GUILayout.Button("重新查找")) FindDatabase();
                return;
            }

            DrawToolbar();
            var items = FilteredItems();
            DrawTable(items);
            DrawInspector();
            DrawValidation();
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField, GUILayout.Width(220));
                var names = new[] { "全部类别" }.Concat(CategoryNames).ToArray();
                categoryFilter = EditorGUILayout.Popup(categoryFilter + 1, names, EditorStyles.toolbarPopup, GUILayout.Width(90)) - 1;
                treasureOnly = GUILayout.Toggle(treasureOnly, "只看珍品", EditorStyles.toolbarButton, GUILayout.Width(70));
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("新建商品", EditorStyles.toolbarButton)) CreateItem();
                if (GUILayout.Button("导出 CSV", EditorStyles.toolbarButton)) ExportCsv();
                if (GUILayout.Button("导入 CSV", EditorStyles.toolbarButton)) ImportCsv();
                if (GUILayout.Button("定位数据库", EditorStyles.toolbarButton)) EditorGUIUtility.PingObject(_database);
            }
        }

        private List<ItemDefinitionSO> FilteredItems()
        {
            IEnumerable<ItemDefinitionSO> items = _database.Items.Where(i => i != null);
            if (!string.IsNullOrWhiteSpace(search))
            {
                string s = search.Trim();
                items = items.Where(i => (i.Id ?? "").IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                         (i.DisplayName ?? "").IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0);
            }
            if (categoryFilter >= 0) items = items.Where(i => (int)i.Category == categoryFilter);
            if (treasureOnly) items = items.Where(i => i.IsTreasure);

            int sorted = _header.sortedColumnIndex;
            if (sorted > 0)
            {
                string field = ColumnDefs[sorted].field;
                bool ascending = _header.IsSortedAscending(sorted);
                var keyed = items.Select(i => (item: i, key: SortKey(Serialized(i).FindProperty(field))));
                items = (ascending ? keyed.OrderBy(k => k.key) : keyed.OrderByDescending(k => k.key)).Select(k => k.item);
            }
            return items.ToList();
        }

        private static IComparable SortKey(SerializedProperty p)
        {
            switch (p.propertyType)
            {
                case SerializedPropertyType.Integer: return p.intValue;
                case SerializedPropertyType.Float: return p.floatValue;
                case SerializedPropertyType.Boolean: return p.boolValue ? 1 : 0;
                case SerializedPropertyType.Enum: return p.enumValueIndex;
                default: return p.stringValue ?? "";
            }
        }

        private SerializedObject Serialized(ItemDefinitionSO item)
        {
            if (!_serialized.TryGetValue(item, out var so) || so.targetObject == null)
            {
                so = new SerializedObject(item);
                _serialized[item] = so;
            }
            return so;
        }

        private void DrawTable(List<ItemDefinitionSO> items)
        {
            float tableHeight = Mathf.Max(120f, position.height - 330f);
            var headerRect = GUILayoutUtility.GetRect(position.width, _header.height);
            _header.OnGUI(headerRect, _scroll.x);

            var viewRect = GUILayoutUtility.GetRect(position.width, tableHeight);
            float contentWidth = headerState.widthOfAllVisibleColumns;
            var contentRect = new Rect(0, 0, contentWidth, items.Count * RowHeight);
            _scroll = GUI.BeginScrollView(viewRect, _scroll, contentRect);

            // 只画可见的行（和游戏里的虚拟列表一个思路）
            int first = Mathf.Max(0, Mathf.FloorToInt(_scroll.y / RowHeight));
            int last = Mathf.Min(items.Count - 1, Mathf.CeilToInt((_scroll.y + viewRect.height) / RowHeight));
            bool changed = false;
            for (int r = first; r <= last; r++)
                changed |= DrawRow(items[r], new Rect(0, r * RowHeight, contentWidth, RowHeight), r);

            GUI.EndScrollView();
            if (changed) Revalidate();
            EditorGUILayout.LabelField($"共 {_database.Items.Count(i => i != null)} 个商品，显示 {items.Count} 个。右键行可以删除或在 Project 中定位。",
                EditorStyles.miniLabel);
        }

        private bool DrawRow(ItemDefinitionSO item, Rect rowRect, int index)
        {
            var so = Serialized(item);
            so.Update();

            if (Event.current.type == EventType.Repaint)
            {
                var bg = item == _selected ? new Color(0.24f, 0.37f, 0.59f, 0.6f)
                    : index % 2 == 0 ? new Color(0, 0, 0, 0.08f) : Color.clear;
                EditorGUI.DrawRect(rowRect, bg);
            }

            if (Event.current.type == EventType.MouseDown && rowRect.Contains(Event.current.mousePosition))
            {
                Select(item);
                if (Event.current.button == 1) ShowRowMenu(item);
            }

            EditorGUI.BeginChangeCheck();
            for (int c = 0; c < ColumnDefs.Length; c++)
            {
                var cell = _header.GetCellRect(c, rowRect);
                cell.y += 2;
                cell.height -= 4;
                cell.xMin += 2;
                cell.xMax -= 2;
                DrawCell(cell, so.FindProperty(ColumnDefs[c].field), ColumnDefs[c].min, ColumnDefs[c].max);
            }
            if (!EditorGUI.EndChangeCheck()) return false;
            so.ApplyModifiedProperties(); // 记录 Undo
            return true;
        }

        private static void DrawCell(Rect rect, SerializedProperty p, float min, float max)
        {
            if (p == null) return;
            switch (p.propertyType)
            {
                case SerializedPropertyType.ObjectReference:
                    p.objectReferenceValue = EditorGUI.ObjectField(rect, p.objectReferenceValue, typeof(Sprite), false);
                    break;
                case SerializedPropertyType.Integer:
                    p.intValue = Mathf.Clamp(EditorGUI.DelayedIntField(rect, p.intValue), (int)min, (int)max);
                    break;
                case SerializedPropertyType.Float:
                    p.floatValue = Mathf.Clamp(EditorGUI.DelayedFloatField(rect, p.floatValue), min, max);
                    break;
                case SerializedPropertyType.Boolean:
                    p.boolValue = EditorGUI.Toggle(rect, p.boolValue);
                    break;
                case SerializedPropertyType.Enum:
                    p.enumValueIndex = EditorGUI.Popup(rect, p.enumValueIndex, CategoryNames);
                    break;
                default:
                    p.stringValue = EditorGUI.DelayedTextField(rect, p.stringValue);
                    break;
            }
        }

        private void Select(ItemDefinitionSO item)
        {
            if (_selected == item) return;
            _selected = item;
            if (_selectedEditor != null) DestroyImmediate(_selectedEditor);
            _selectedEditor = item != null ? UnityEditor.Editor.CreateEditor(item) : null;
            GUI.FocusControl(null);
            Repaint();
        }

        private void DrawInspector()
        {
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField(_selected != null ? $"选中：{_selected.DisplayName}（{_selected.Id}）" : "点击一行查看完整属性",
                EditorStyles.boldLabel);
            if (_selectedEditor == null) return;
            _inspectorScroll = EditorGUILayout.BeginScrollView(_inspectorScroll, GUILayout.Height(170));
            EditorGUI.BeginChangeCheck();
            _selectedEditor.OnInspectorGUI();
            if (EditorGUI.EndChangeCheck())
            {
                Serialized(_selected).Update();
                Revalidate();
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawValidation()
        {
            if (_errors.Count == 0)
            {
                EditorGUILayout.HelpBox("整库校验通过。", MessageType.None);
                return;
            }
            EditorGUILayout.HelpBox($"发现 {_errors.Count} 个问题：\n" + string.Join("\n", _errors.Take(6)) +
                                    (_errors.Count > 6 ? "\n……" : ""), MessageType.Error);
        }

        // ---------------- 增删 ----------------

        private void ShowRowMenu(ItemDefinitionSO item)
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("在 Project 中定位"), false, () => EditorGUIUtility.PingObject(item));
            menu.AddSeparator("");
            menu.AddItem(new GUIContent("删除商品"), false, () => DeleteItem(item));
            menu.ShowAsContext();
            Event.current.Use();
        }

        private void CreateItem()
        {
            SampleDataGenerator.EnsureFolder(ItemFolder);
            string id = "new_item";
            for (int n = 2; _database.FindItemAsset(id) != null || File.Exists(AssetPath(id)); n++) id = "new_item_" + n;

            var asset = CreateItemAsset(id);
            var so = Serialized(asset);
            so.FindProperty("displayName").stringValue = "新商品";
            so.ApplyModifiedPropertiesWithoutUndo();
            AddToDatabase(new[] { asset });
            AssetDatabase.SaveAssets();
            Select(asset);
            Revalidate();
        }

        private void DeleteItem(ItemDefinitionSO item)
        {
            if (!EditorUtility.DisplayDialog("删除商品", $"从数据库移除并删除资源「{item.DisplayName}」？\n资源文件删除后不能撤销。", "删除", "取消"))
                return;
            var db = new SerializedObject(_database);
            var list = db.FindProperty("items");
            for (int i = list.arraySize - 1; i >= 0; i--)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue != item) continue;
                list.GetArrayElementAtIndex(i).objectReferenceValue = null; // 先清引用，否则 DeleteArrayElementAtIndex 只会置空
                list.DeleteArrayElementAtIndex(i);
            }
            db.ApplyModifiedPropertiesWithoutUndo();
            _serialized.Remove(item);
            if (_selected == item) Select(null);
            AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(item));
            AssetDatabase.SaveAssets();
            Revalidate();
        }

        private static string AssetPath(string id)
        {
            var invalid = Path.GetInvalidFileNameChars();
            string safe = new string(id.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray());
            return $"{ItemFolder}/Item_{safe}.asset";
        }

        /// <summary>新建商品资源；同名文件已经存在（但不在数据库里）时直接复用它。</summary>
        private static ItemDefinitionSO CreateItemAsset(string id)
        {
            string path = AssetPath(id);
            var asset = AssetDatabase.LoadAssetAtPath<ItemDefinitionSO>(path);
            if (asset == null)
            {
                asset = CreateInstance<ItemDefinitionSO>();
                AssetDatabase.CreateAsset(asset, path);
            }
            var so = new SerializedObject(asset);
            so.FindProperty("id").stringValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
            return asset;
        }

        private void AddToDatabase(IEnumerable<ItemDefinitionSO> assets)
        {
            var db = new SerializedObject(_database);
            var list = db.FindProperty("items");
            var existing = new HashSet<Object>();
            for (int i = 0; i < list.arraySize; i++) existing.Add(list.GetArrayElementAtIndex(i).objectReferenceValue);
            foreach (var a in assets)
            {
                if (existing.Contains(a)) continue;
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = a;
            }
            db.ApplyModifiedProperties();
        }

        // ---------------- CSV ----------------

        private void ExportCsv()
        {
            string path = EditorUtility.SaveFilePanel("导出商品表", "", "items.csv", "csv");
            if (string.IsNullOrEmpty(path)) return;
            var rows = _database.Items.Where(i => i != null).Select(i => (i.ToDefinition(), i.Description));
            // 带 BOM 的 UTF-8：Excel 直接双击打开不会乱码
            File.WriteAllText(path, ItemCsv.Export(rows), new UTF8Encoding(true));
            Debug.Log($"已导出 {_database.Items.Count(i => i != null)} 个商品 → {path}");
            EditorUtility.RevealInFinder(path);
        }

        private void ImportCsv()
        {
            string path = EditorUtility.OpenFilePanel("导入商品表", "", "csv");
            if (string.IsNullOrEmpty(path)) return;

            ItemCsvResult result;
            try
            {
                result = ItemCsv.Import(File.ReadAllText(path, Encoding.UTF8));
            }
            catch (IOException e)
            {
                EditorUtility.DisplayDialog("导入失败", "读不了文件（是不是还在 Excel 里开着？）\n" + e.Message, "好");
                return;
            }

            if (!result.Ok)
            {
                EditorUtility.DisplayDialog("导入失败，没有修改任何资源",
                    $"发现 {result.Errors.Count} 个问题：\n\n" + string.Join("\n", result.Errors.Take(15)) +
                    (result.Errors.Count > 15 ? "\n……（完整列表见 Console）" : ""), "好");
                Debug.LogError("商品表导入失败：\n" + string.Join("\n", result.Errors));
                return;
            }

            int updates = result.Rows.Count(r => _database.FindItemAsset(r.Definition.Id) != null);
            int adds = result.Rows.Count - updates;
            string warnings = result.Warnings.Count > 0 ? "\n\n" + string.Join("\n", result.Warnings) : "";
            if (!EditorUtility.DisplayDialog("导入商品表",
                    $"将更新 {updates} 个、新增 {adds} 个商品。\nCSV 里没有的商品保持不变（不会被删除）；没给的列保持原值。{warnings}",
                    "导入", "取消"))
                return;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            var created = new List<ItemDefinitionSO>();
            foreach (var row in result.Rows)
            {
                var asset = _database.FindItemAsset(row.Definition.Id);
                if (asset == null)
                {
                    SampleDataGenerator.EnsureFolder(ItemFolder);
                    asset = CreateItemAsset(row.Definition.Id);
                    created.Add(asset);
                }
                Apply(Serialized(asset), row);
            }
            if (created.Count > 0) AddToDatabase(created);
            Undo.CollapseUndoOperations(group);
            Undo.SetCurrentGroupName("导入商品表");

            AssetDatabase.SaveAssets();
            Revalidate();
            Debug.Log($"商品表导入完成：更新 {updates} 个，新增 {adds} 个（{path}）");
        }

        /// <summary>只写 CSV 里给了的列。</summary>
        private static void Apply(SerializedObject so, ItemCsvRow row)
        {
            so.Update();
            var d = row.Definition;
            if (row.Has(ItemCsv.Name)) so.FindProperty("displayName").stringValue = d.DisplayName;
            if (row.Has(ItemCsv.Description)) so.FindProperty("description").stringValue = row.Description;
            if (row.Has(ItemCsv.Category)) so.FindProperty("category").enumValueIndex = (int)d.Category;
            if (row.Has(ItemCsv.BasePrice)) so.FindProperty("basePrice").intValue = d.BasePrice;
            if (row.Has(ItemCsv.Volatility)) so.FindProperty("volatility").floatValue = d.Volatility;
            if (row.Has(ItemCsv.FakeChance)) so.FindProperty("fakeChance").floatValue = d.FakeChance;
            if (row.Has(ItemCsv.Rarity)) so.FindProperty("rarity").intValue = d.Rarity;
            if (row.Has(ItemCsv.IsTreasure)) so.FindProperty("isTreasure").boolValue = d.IsTreasure;
            if (row.Has(ItemCsv.FakeValueFactor)) so.FindProperty("fakeValueFactor").floatValue = d.FakeValueFactor;
            if (row.Has(ItemCsv.AppraiseDifficulty)) so.FindProperty("appraiseDifficulty").floatValue = d.AppraiseDifficulty;
            so.ApplyModifiedProperties();
        }
    }
}
