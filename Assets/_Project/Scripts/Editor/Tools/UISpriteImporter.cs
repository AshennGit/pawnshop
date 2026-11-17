using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Pawnshop.Editor.Tools
{
    /// <summary>
    /// UI 素材自动导入设置：放进 Art/UI 目录的图片自动设为 Sprite、关闭 Mipmap、不压缩，
    /// 并按 ui_slices.json（由 Tools/ui_gen/gen_ui.py 生成）设置 9-slice 边距。
    /// 重新生成素材后无需手动调整导入设置。
    /// </summary>
    public sealed class UISpriteImporter : AssetPostprocessor
    {
        private const string UIFolder = "Assets/_Project/Art/UI/";
        private const string ItemFolder = "Assets/_Project/Art/Items/";
        private const string SliceFile = UIFolder + "ui_slices.json";

        [Serializable]
        private sealed class SliceEntry
        {
            public string name;
            public float[] border; // [left, bottom, right, top]
        }

        [Serializable]
        private sealed class SliceTable
        {
            public List<SliceEntry> slices = new List<SliceEntry>();
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(UIFolder, StringComparison.Ordinal)
                && !assetPath.StartsWith(ItemFolder, StringComparison.Ordinal)) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            var border = FindBorder(Path.GetFileNameWithoutExtension(assetPath));
            if (border.HasValue) importer.spriteBorder = border.Value;
        }

        private static Vector4? FindBorder(string spriteName)
        {
            if (!File.Exists(SliceFile)) return null;

            var table = JsonUtility.FromJson<SliceTable>(File.ReadAllText(SliceFile));
            foreach (var entry in table.slices)
            {
                if (entry.name == spriteName && entry.border != null && entry.border.Length == 4)
                    return new Vector4(entry.border[0], entry.border[1], entry.border[2], entry.border[3]);
            }
            return null;
        }

        /// <summary>修改了 ui_slices.json 后，重新导入整个 UI 目录以应用新边距。</summary>
        [MenuItem("Pawnshop/重新导入 UI 素材", priority = 40)]
        private static void ReimportAll()
        {
            AssetDatabase.ImportAsset(UIFolder.TrimEnd('/'), ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            if (AssetDatabase.IsValidFolder(ItemFolder.TrimEnd('/')))
                AssetDatabase.ImportAsset(ItemFolder.TrimEnd('/'), ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            Debug.Log("UI 素材已按 ui_slices.json 重新导入");
        }
    }
}
