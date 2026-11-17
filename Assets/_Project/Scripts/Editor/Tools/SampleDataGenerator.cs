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

        public static GameDatabaseSO GenerateSampleData()
        {
            EnsureFolder(ItemFolder);
            EnsureFolder(CustomerFolder);

            var itemAssets = new List<ItemDefinitionSO>();
            foreach (var def in SampleContent.CreateItems())
            {
                itemAssets.Add(LoadOrCreate<ItemDefinitionSO>($"{ItemFolder}/Item_{def.Id}.asset", so =>
                {
                    so.FindProperty("id").stringValue = def.Id;
                    so.FindProperty("displayName").stringValue = def.DisplayName;
                    so.FindProperty("category").enumValueIndex = (int)def.Category;
                    so.FindProperty("basePrice").intValue = def.BasePrice;
                    so.FindProperty("volatility").floatValue = def.Volatility;
                    so.FindProperty("fakeChance").floatValue = def.FakeChance;
                    so.FindProperty("rarity").intValue = def.Rarity;
                }));
            }

            var customerAssets = new List<CustomerArchetypeSO>();
            foreach (var a in SampleContent.CreateArchetypes())
            {
                customerAssets.Add(LoadOrCreate<CustomerArchetypeSO>($"{CustomerFolder}/Customer_{a.Id}.asset", so =>
                {
                    so.FindProperty("id").stringValue = a.Id;
                    so.FindProperty("displayName").stringValue = a.DisplayName;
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
                }));
            }

            int iconsAssigned = AssignMissingIcons(itemAssets);

            var database = LoadOrCreate<GameDatabaseSO>(DatabasePath, so =>
            {
                FillObjectList(so.FindProperty("items"), itemAssets);
                FillObjectList(so.FindProperty("archetypes"), customerAssets);
            });

            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(database);
            Debug.Log($"示例数据就绪：{itemAssets.Count} 个商品（新挂图标 {iconsAssigned} 个）、{customerAssets.Count} 个顾客模板 → {DatabasePath}", database);
            return database;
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

        /// <summary>资源已存在则直接加载（不覆盖策划改过的数值），否则创建并用 init 初始化。</summary>
        private static T LoadOrCreate<T>(string path, System.Action<SerializedObject> init) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;

            var asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);

            var so = new SerializedObject(asset);
            init(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            return asset;
        }

        private static void FillObjectList<T>(SerializedProperty list, IReadOnlyList<T> objects) where T : Object
        {
            list.arraySize = objects.Count;
            for (int i = 0; i < objects.Count; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = objects[i];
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
