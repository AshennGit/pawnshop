using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pawnshop.Core;
using Pawnshop.Core.Simulation;
using Pawnshop.Data;
using Pawnshop.Runtime;
using Pawnshop.Runtime.Debugging;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Pawnshop.Editor.Tools
{
    /// <summary>
    /// 一键生成示例配置资源（来自 <see cref="SampleContent"/>），并在当前场景搭好可直接 Play 的调试对象。
    /// 已存在的资源不会被覆盖，可以放心重复执行。
    /// </summary>
    public static class SampleDataGenerator
    {
        private const string DataRoot = "Assets/_Project/Data";
        private const string ItemFolder = DataRoot + "/Items";
        private const string CustomerFolder = DataRoot + "/Customers";
        private const string IncidentFolder = DataRoot + "/Incidents";
        private const string DatabasePath = DataRoot + "/GameDatabase.asset";
        private const string ItemIconFolder = "Assets/_Project/Art/Items";

        [MenuItem("Pawnshop/生成示例数据并搭建调试场景", priority = 0)]
        public static void GenerateAndSetupScene()
        {
            var database = GenerateSampleData();
            SetupDebugScene(database);
        }

        [MenuItem("Pawnshop/生成示例数据", priority = 1)]
        private static void GenerateSampleDataMenu() => GenerateSampleData();

        [MenuItem("Pawnshop/用示例数据覆盖现有资源", priority = 3)]
        private static void OverwriteSampleDataMenu()
        {
            if (!EditorUtility.DisplayDialog("覆盖示例数据",
                    "会把 Data/Items、Data/Customers、Data/Incidents 下同名资源的数值全部改回 SampleContent 里的值（图标、描述文本等不受影响；" +
                    "事件图整张重写，节点位置重新排布），并把缺失的条目加进游戏数据库。\n\n手动调过的数值会丢失，确定吗？", "覆盖", "取消"))
                return;
            GenerateSampleData(overwrite: true);
        }

        /// <summary>
        /// 生成示例数据。已存在的资源默认不改（保护策划调过的数值），overwrite = true 时用 SampleContent 的值覆盖；
        /// 两种情况下都会把数据库里缺失的示例商品 / 顾客补进去（不删除已有条目）。
        /// </summary>
        public static GameDatabaseSO GenerateSampleData(bool overwrite = false)
        {
            EnsureFolder(ItemFolder);
            EnsureFolder(CustomerFolder);
            EnsureFolder(IncidentFolder);

            var itemAssets = new List<ItemDefinitionSO>();
            foreach (var def in SampleContent.CreateItems())
            {
                itemAssets.Add(CreateOrUpdate<ItemDefinitionSO>($"{ItemFolder}/Item_{def.Id}.asset", overwrite, so =>
                {
                    so.FindProperty("id").stringValue = def.Id;
                    so.FindProperty("displayName").stringValue = def.DisplayName;
                    so.FindProperty("category").enumValueIndex = (int)def.Category;
                    so.FindProperty("basePrice").intValue = def.BasePrice;
                    so.FindProperty("volatility").floatValue = def.Volatility;
                    so.FindProperty("fakeChance").floatValue = def.FakeChance;
                    so.FindProperty("rarity").intValue = def.Rarity;
                    so.FindProperty("isTreasure").boolValue = def.IsTreasure;
                    so.FindProperty("fakeValueFactor").floatValue = def.FakeValueFactor;
                    so.FindProperty("appraiseDifficulty").floatValue = def.AppraiseDifficulty;
                    so.FindProperty("isFood").boolValue = def.IsFood;
                    so.FindProperty("isUnique").boolValue = def.IsUnique;
                    so.FindProperty("flavor").stringValue = def.Flavor;
                    so.FindProperty("specialBuyerId").stringValue = def.SpecialBuyerId;
                    so.FindProperty("specialBuyerPrice").intValue = def.SpecialBuyerPrice;
                    so.FindProperty("specialBuyerLine").stringValue = def.SpecialBuyerLine;
                }));
            }

            var customerAssets = new List<CustomerArchetypeSO>();
            foreach (var a in SampleContent.CreateArchetypes())
            {
                customerAssets.Add(CreateOrUpdate<CustomerArchetypeSO>($"{CustomerFolder}/Customer_{a.Id}.asset", overwrite, so =>
                {
                    so.FindProperty("id").stringValue = a.Id;
                    so.FindProperty("displayName").stringValue = a.DisplayName;
                    so.FindProperty("description").stringValue = a.Description;
                    so.FindProperty("socialClass").enumValueIndex = (int)a.Class;
                    so.FindProperty("treasureOfferChance").floatValue = a.TreasureOfferChance;
                    so.FindProperty("fakeChanceFactor").floatValue = a.FakeChanceFactor;
                    so.FindProperty("spawnWeight").floatValue = a.SpawnWeight;
                    so.FindProperty("buyChance").floatValue = a.BuyChance;
                    var categories = so.FindProperty("preferredCategories");
                    categories.arraySize = a.PreferredCategories.Count;
                    for (int i = 0; i < a.PreferredCategories.Count; i++)
                        categories.GetArrayElementAtIndex(i).enumValueIndex = (int)a.PreferredCategories[i];
                    so.FindProperty("budgetMin").intValue = a.BudgetMin;
                    so.FindProperty("budgetMax").intValue = a.BudgetMax;
                    so.FindProperty("greedMin").floatValue = a.GreedMin;
                    so.FindProperty("greedMax").floatValue = a.GreedMax;
                    so.FindProperty("patienceMin").floatValue = a.PatienceMin;
                    so.FindProperty("patienceMax").floatValue = a.PatienceMax;
                    so.FindProperty("expertise").floatValue = a.Expertise;
                    so.FindProperty("fixedDay").intValue = a.FixedDay;
                    so.FindProperty("greeting").stringValue = a.Greeting;
                    so.FindProperty("wantsFoodOnly").boolValue = a.WantsFoodOnly;
                    so.FindProperty("freeFoodRewardItemId").stringValue = a.FreeFoodRewardItemId;
                    so.FindProperty("freeFoodThanks").stringValue = a.FreeFoodThanks;
                }));
            }

            // 事件图结构复杂，不逐个字段写 SerializedProperty，直接调用资源自己的 CopyFrom
            var incidentAssets = new List<IncidentGraphSO>();
            foreach (var def in SampleIncidents.Create())
            {
                string path = $"{IncidentFolder}/Incident_{def.Id}.asset";
                var asset = AssetDatabase.LoadAssetAtPath<IncidentGraphSO>(path);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<IncidentGraphSO>();
                    asset.CopyFrom(def);
                    AssetDatabase.CreateAsset(asset, path);
                }
                else if (overwrite)
                {
                    Undo.RecordObject(asset, "覆盖示例事件");
                    asset.CopyFrom(def);
                    EditorUtility.SetDirty(asset);
                }
                incidentAssets.Add(asset);
            }

            int iconsAssigned = AssignMissingIcons(itemAssets);

            var database = CreateOrUpdate<GameDatabaseSO>(DatabasePath, false, so => { });
            var dbSo = new SerializedObject(database);
            int added = AppendMissing(dbSo.FindProperty("items"), itemAssets)
                        + AppendMissing(dbSo.FindProperty("archetypes"), customerAssets)
                        + AppendMissing(dbSo.FindProperty("incidents"), incidentAssets);
            dbSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(database);

            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(database);
            Debug.Log($"示例数据就绪{(overwrite ? "（已覆盖数值）" : "")}：{itemAssets.Count} 个商品（新挂图标 {iconsAssigned} 个）、" +
                      $"{customerAssets.Count} 个顾客模板、{incidentAssets.Count} 个事件，数据库新增 {added} 条 → {DatabasePath}", database);
            return database;
        }

        /// <summary>把列表里还没有的对象追加进去，返回追加的数量。</summary>
        private static int AppendMissing<T>(SerializedProperty list, IReadOnlyList<T> objects) where T : Object
        {
            var existing = new HashSet<Object>();
            for (int i = 0; i < list.arraySize; i++) existing.Add(list.GetArrayElementAtIndex(i).objectReferenceValue);

            int added = 0;
            foreach (var obj in objects)
            {
                if (existing.Contains(obj)) continue;
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = obj;
                added++;
            }
            return added;
        }

        /// <summary>按约定路径 Art/Items/item_&lt;Id&gt;.png 给还没有图标的商品挂上图标（不覆盖手动指定的）。</summary>
        [MenuItem("Pawnshop/按 Id 自动挂商品图标", priority = 2)]
        private static void AssignIconsMenu()
        {
            var items = AssetDatabase.FindAssets("t:" + nameof(ItemDefinitionSO))
                .Select(guid => AssetDatabase.LoadAssetAtPath<ItemDefinitionSO>(AssetDatabase.GUIDToAssetPath(guid)))
                .ToList();
            int count = AssignMissingIcons(items);
            AssetDatabase.SaveAssets();
            Debug.Log($"已为 {count} 个商品挂上图标（共 {items.Count} 个商品）");
        }

        private static int AssignMissingIcons(IEnumerable<ItemDefinitionSO> items)
        {
            int count = 0;
            foreach (var item in items)
            {
                if (item == null || item.Icon != null || string.IsNullOrEmpty(item.Id)) continue;

                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ItemIconFolder}/item_{item.Id}.png");
                if (sprite == null) continue;

                var so = new SerializedObject(item);
                so.FindProperty("icon").objectReferenceValue = sprite;
                so.ApplyModifiedProperties();
                count++;
            }
            return count;
        }

        private static void SetupDebugScene(GameDatabaseSO database)
        {
            var bootstrap = Object.FindObjectOfType<GameBootstrap>();
            if (bootstrap == null)
            {
                var go = new GameObject("Game");
                Undo.RegisterCreatedObjectUndo(go, "创建调试对象");
                bootstrap = go.AddComponent<GameBootstrap>();
            }

            if (bootstrap.GetComponent<DebugHud>() == null) Undo.AddComponent<DebugHud>(bootstrap.gameObject);

            var so = new SerializedObject(bootstrap);
            so.FindProperty("database").objectReferenceValue = database;
            so.ApplyModifiedProperties();

            EditorSceneManager.MarkSceneDirty(bootstrap.gameObject.scene);
            Selection.activeGameObject = bootstrap.gameObject;
            Debug.Log("调试场景已搭好：保存场景后点 Play 即可试玩。", bootstrap);
        }

        /// <summary>
        /// 资源不存在则创建并用 init 初始化；已存在时默认直接加载（不覆盖策划改过的数值），
        /// overwrite = true 时在原资源上重新执行 init（GUID 不变，其他资源对它的引用不会断）。
        /// </summary>
        private static T CreateOrUpdate<T>(string path, bool overwrite, System.Action<SerializedObject> init) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null && !overwrite) return asset;

            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }

            var so = new SerializedObject(asset);
            init(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
