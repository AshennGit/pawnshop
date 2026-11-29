using System.Linq;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace Pawnshop.Editor.Performance
{
    /// <summary>
    /// 把 UI 素材和物品图标打进一张图集（Sprite Atlas V2，项目设置里的打包模式就是 V2）。
    /// 不打图集时每张图都是一张单独的贴图，UGUI 换一张贴图就得断开一个批次；打进同一张图集后，
    /// 同材质、不互相遮挡的元素就能合成一个 DrawCall。
    /// 注意：UI 用了 9 宫格，图集必须关掉「紧密打包」和「旋转」，否则切片会错乱。
    /// </summary>
    public static class UIAtlasBuilder
    {
        private const string AtlasPath = "Assets/_Project/Art/UI_Atlas.spriteatlasv2";
        private static readonly string[] Folders = { "Assets/_Project/Art/UI", "Assets/_Project/Art/Items" };

        [MenuItem("Pawnshop/性能/生成 UI 图集", priority = 41)]
        public static void Build()
        {
            var folders = Folders.Where(AssetDatabase.IsValidFolder).Select(AssetDatabase.LoadAssetAtPath<DefaultAsset>).ToArray();
            if (folders.Length == 0)
            {
                EditorUtility.DisplayDialog("生成图集", "找不到 UI 素材目录，先运行 Tools/ui_gen 里的脚本生成素材。", "好");
                return;
            }

            if (EditorSettings.spritePackerMode != SpritePackerMode.SpriteAtlasV2)
            {
                EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;
                Debug.Log("已把 Project Settings → Editor → Sprite Packer 设为 Sprite Atlas V2");
            }

            // 整张重建：文件夹作为打包对象，之后新加的图会自动进图集
            var atlas = new SpriteAtlasAsset();
            atlas.Add(folders.Cast<Object>().ToArray());
            SpriteAtlasAsset.Save(atlas, AtlasPath);
            AssetDatabase.ImportAsset(AtlasPath, ImportAssetOptions.ForceSynchronousImport);

            if (AssetImporter.GetAtPath(AtlasPath) is SpriteAtlasImporter importer)
            {
                importer.includeInBuild = true;
                importer.packingSettings = new SpriteAtlasPackingSettings
                {
                    blockOffset = 1,
                    padding = 4,
                    enableRotation = false,      // UI 不能旋转
                    enableTightPacking = false,  // 9 宫格不能紧密打包
                    enableAlphaDilation = true,  // 边缘像素外扩，避免缩放时出现杂边
                };
                importer.textureSettings = new SpriteAtlasTextureSettings
                {
                    readable = false,
                    generateMipMaps = false, // UI 不需要 Mipmap
                    sRGB = true,
                    filterMode = FilterMode.Bilinear,
                };
                importer.SaveAndReimport();
            }

            SpriteAtlasUtility.PackAllAtlases(EditorUserBuildSettings.activeBuildTarget);
            var packed = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasPath);
            Debug.Log($"UI 图集已生成：{AtlasPath}（{packed?.spriteCount ?? 0} 张图）。" +
                      "进 Play 后按 F1 看批次数，或打开 Frame Debugger 对比打图集前后的 DrawCall。", packed);
            EditorGUIUtility.PingObject(packed);
        }
    }
}
