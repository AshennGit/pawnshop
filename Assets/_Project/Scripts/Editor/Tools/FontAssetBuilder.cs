using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Pawnshop.Editor.Tools
{
    /// <summary>
    /// 一键生成中文 TextMeshPro 字体资产：
    ///   1. 若项目还没有 TMP Essential Resources，先自动导入；
    ///   2. 用 charset_cn.txt（由 Tools/font/gen_charset.py 生成）预烘焙 Regular / Bold 两个 SDF 字体资产；
    ///   3. Bold 挂到 Regular 的字重表上（富文本 &lt;b&gt; 使用真粗体），并设为 TMP 默认字体。
    /// 字符集变化后重新执行即可（会覆盖旧的字体资产，GUID 保持不变，已有引用不会丢）。
    /// </summary>
    public static class FontAssetBuilder
    {
        private const string FontFolder = "Assets/_Project/Art/Fonts";
        private const string CharsetPath = FontFolder + "/charset_cn.txt";
        private const string RegularFontPath = FontFolder + "/SourceHanSansCN-Regular.otf";
        private const string BoldFontPath = FontFolder + "/SourceHanSansCN-Bold.otf";
        private const string RegularAssetPath = FontFolder + "/SourceHanSansCN-Regular SDF.asset";
        private const string BoldAssetPath = FontFolder + "/SourceHanSansCN-Bold SDF.asset";
        private const string EssentialsPackage = "Packages/com.unity.textmeshpro/Package Resources/TMP Essential Resources.unitypackage";

        private const int SamplingPointSize = 48;
        private const int Padding = 5;
        private const int AtlasSize = 4096;

        [MenuItem("Pawnshop/生成中文字体资产", priority = 41)]
        public static void Build()
        {
            if (!EnsureTmpEssentials()) return;

            if (!File.Exists(CharsetPath))
            {
                EditorUtility.DisplayDialog("缺少字符集", $"找不到 {CharsetPath}\n请先运行 Tools/font/gen_charset.py。", "好");
                return;
            }
            string charset = File.ReadAllText(CharsetPath);

            try
            {
                EditorUtility.DisplayProgressBar("生成中文字体", "烘焙 Regular……", 0.2f);
                var regular = BuildFontAsset(RegularFontPath, RegularAssetPath, charset);
                EditorUtility.DisplayProgressBar("生成中文字体", "烘焙 Bold……", 0.6f);
                var bold = BuildFontAsset(BoldFontPath, BoldAssetPath, charset);
                if (regular == null) return;

                if (bold != null)
                {
                    // 字重表下标 7 = 700（Bold）
                    regular.fontWeightTable[7].regularTypeface = bold;
                    EditorUtility.SetDirty(regular);
                }

                SetAsTmpDefault(regular);
                AssetDatabase.SaveAssets();
                EditorGUIUtility.PingObject(regular);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private static TMP_FontAsset BuildFontAsset(string fontPath, string assetPath, string charset)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            if (font == null)
            {
                Debug.LogError($"找不到字体文件 {fontPath}");
                return null;
            }

            var fontAsset = TMP_FontAsset.CreateFontAsset(font, SamplingPointSize, Padding,
                GlyphRenderMode.SDFAA, AtlasSize, AtlasSize, AtlasPopulationMode.Dynamic, enableMultiAtlasSupport: true);
            fontAsset.name = Path.GetFileNameWithoutExtension(assetPath);
            fontAsset.TryAddCharacters(charset, out string missing);

            // 预烘焙完成后改为静态：运行时不再依赖源字体，也不会再改动图集
            fontAsset.atlasPopulationMode = AtlasPopulationMode.Static;

            // 若已存在则把新数据覆盖到旧资源上，保持 GUID 不变（引用这个字体的文字不会丢字体）。
            // 旧的图集贴图 / 材质子资源会被替换，生成完后由 RebindLiveTexts 把场景里的文字指向新材质。
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null)
            {
                foreach (var sub in AssetDatabase.LoadAllAssetRepresentationsAtPath(assetPath))
                    if (sub != null) Object.DestroyImmediate(sub, true);
                EditorUtility.CopySerialized(fontAsset, existing);
                fontAsset = existing;
            }
            else
            {
                AssetDatabase.CreateAsset(fontAsset, assetPath);
            }

            // 图集贴图和材质要作为子资源保存，否则重启 Unity 后会丢失
            for (int i = 0; i < fontAsset.atlasTextures.Length; i++)
            {
                var tex = fontAsset.atlasTextures[i];
                if (tex == null || AssetDatabase.IsSubAsset(tex)) continue;
                tex.name = $"{fontAsset.name} Atlas {i}";
                AssetDatabase.AddObjectToAsset(tex, fontAsset);
            }
            if (fontAsset.material != null && !AssetDatabase.IsSubAsset(fontAsset.material))
            {
                fontAsset.material.name = fontAsset.name + " Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            EditorUtility.SetDirty(fontAsset);
            RebindLiveTexts(fontAsset);
            int missingCount = string.IsNullOrEmpty(missing) ? 0 : missing.Trim().Length;
            Debug.Log($"字体资产已生成：{assetPath}，字符 {charset.Length - missingCount} 个，图集 {fontAsset.atlasTextures.Length} 张"
                      + (missingCount > 0 ? $"，字体中缺失 {missingCount} 个：{missing}" : ""), fontAsset);
            return fontAsset;
        }

        /// <summary>
        /// 场景里已经存在的文字还缓存着旧材质（已被销毁），直接渲染会报 MissingReferenceException，
        /// 这里把它们重新指向字体的新材质并强制重排。
        /// </summary>
        private static void RebindLiveTexts(TMP_FontAsset fontAsset)
        {
            int count = 0;
            foreach (var text in Object.FindObjectsOfType<TMP_Text>(true))
            {
                if (text.font != fontAsset) continue;
                text.fontSharedMaterial = fontAsset.material;
                text.SetAllDirty();
                count++;
            }
            TMPro_EventManager.ON_FONT_PROPERTY_CHANGED(true, fontAsset);
            if (count > 0) Debug.Log($"已刷新场景中使用 {fontAsset.name} 的 {count} 个文字");
        }

        private static bool EnsureTmpEssentials()
        {
            if (AssetDatabase.FindAssets("t:TMP_Settings").Length > 0) return true;

            AssetDatabase.ImportPackage(EssentialsPackage, false);
            EditorUtility.DisplayDialog("导入 TMP 基础资源",
                "项目里还没有 TextMeshPro 基础资源（TMP Essential Resources），已开始自动导入。\n\n导入完成后请再点一次菜单「Pawnshop/生成中文字体资产」。", "好");
            return false;
        }

        private static void SetAsTmpDefault(TMP_FontAsset fontAsset)
        {
            string guid = AssetDatabase.FindAssets("t:TMP_Settings").FirstOrDefault();
            if (guid == null) return;

            var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(AssetDatabase.GUIDToAssetPath(guid));
            var so = new SerializedObject(settings);
            so.FindProperty("m_defaultFontAsset").objectReferenceValue = fontAsset;
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log("已设为 TextMeshPro 默认字体，新建的 TMP 文本会直接显示中文。", settings);
        }
    }
}
