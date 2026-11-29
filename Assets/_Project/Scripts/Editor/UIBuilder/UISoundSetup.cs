using Pawnshop.Runtime.UI;
using UnityEditor;
using UnityEngine;
using static Pawnshop.Editor.UIBuilder.UIFactory;

namespace Pawnshop.Editor.UIBuilder
{
    /// <summary>
    /// 给 UISound 配上默认音效：
    /// 按钮是木头敲击声（Kenney Impact Sounds，见 Art/Audio/Kenney/License_Kenney_Impact.txt），
    /// 金钱变化是硬币撒在桌上的「哗啦」声（OpenGameArt，见 Art/Audio/Coins/Credits.txt）；都是 CC0 素材。
    /// 合成的柔和电子音（sfx_ui_soft_*，Tools/sfx_gen/gen_sfx.py）保留在 Art/Audio，想换回去改这里即可。
    /// - 搭建游戏界面时调用；
    /// - 菜单「Pawnshop/应用默认音效」：不重建界面，只更新 GameUI Prefab 上的音效；
    /// - 编辑器加载（编译完成）后检查一次：Prefab 上的音效配置版本低于 <see cref="PresetVersion"/> 就自动换成新的，不用手动重建界面。
    /// </summary>
    [InitializeOnLoad]
    public static class UISoundSetup
    {
        public const string GameUIPrefabPath = "Assets/_Project/Prefabs/UI/GameUI.prefab";

        /// <summary>默认音效的版本：1 = 木头敲击，2 = Kenney 电子界面音（偏刺耳），3 = 合成的柔和电子音，4 = 换回木头敲击，5 = 硬币换成更清脆的撒落声。换默认音效时加一。</summary>
        public const int PresetVersion = 5;

        static UISoundSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                ApplyToPrefab(onlyIfOutdated: true);
            };
        }

        [MenuItem("Pawnshop/应用默认音效", priority = 2)]
        private static void ApplyMenu()
        {
            if (!ApplyToPrefab(onlyIfOutdated: false))
                EditorUtility.DisplayDialog("应用默认音效", $"找不到 {GameUIPrefabPath} 或上面没有 UISound，先运行「搭建游戏界面」。", "好");
        }

        /// <summary>更新 GameUI Prefab；onlyIfOutdated = 只在配置版本过旧时才写（自动迁移用；版本号设成 -1 就不会被自动覆盖）。</summary>
        private static bool ApplyToPrefab(bool onlyIfOutdated)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(GameUIPrefabPath) == null) return false;

            var root = PrefabUtility.LoadPrefabContents(GameUIPrefabPath);
            try
            {
                var sound = root.GetComponentInChildren<UISound>(true);
                if (sound == null) return false;
                if (onlyIfOutdated && !IsOutdated(sound)) return true;

                Apply(sound);
                PrefabUtility.SaveAsPrefabAsset(root, GameUIPrefabPath);
                Debug.Log("已给 GameUI 配上默认音效（按钮木头敲击 + 硬币撒落声，CC0 素材）。可以在 GameUI 的 UISound 组件上调音量和音高。");
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static bool IsOutdated(UISound sound)
        {
            int version = new SerializedObject(sound).FindProperty("presetVersion").intValue;
            return version >= 0 && version < PresetVersion;
        }

        public static void Apply(UISound sound)
        {
            var wood = LoadClips("Kenney/wood_light_0", "Kenney/wood_light_1", "Kenney/wood_light_2", "Kenney/wood_light_3", "Kenney/wood_light_4");
            var woodHeavy = LoadClips("Kenney/wood_medium_0", "Kenney/wood_medium_1", "Kenney/wood_medium_2");
            var coinsScatter = LoadClips("Coins/coins_splash", "Coins/coins_handful"); // 一把硬币撒在桌上
            var coinsFew = LoadClips("Coins/coins_handful", "Coins/coin_single");     // 少一点的硬币声

            var so = new SerializedObject(sound);
            Set(so, "hoverSound", wood, volume: 0.22f, pitch: 1.7f);     // 极轻、偏高的「嗒」
            Set(so, "pressSound", wood, volume: 0.9f, pitch: 1.1f);      // 按下：实一点的「嗒」
            Set(so, "releaseSound", wood, volume: 0.5f, pitch: 1.45f);   // 松开：轻一点、高一点，和按下连成「嗒嗒」
            Set(so, "denySound", woodHeavy, volume: 0.85f, pitch: 0.7f); // 不可用：低沉的木头闷响
            Set(so, "moneyUpSound", coinsScatter, volume: 0.85f, pitch: 1.05f); // 进账：清脆的「哗啦」
            Set(so, "moneyDownSound", coinsFew, volume: 0.7f, pitch: 0.92f);    // 出账：稍低、稍轻
            so.FindProperty("presetVersion").intValue = PresetVersion;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Set(SerializedObject so, string field, AudioClip[] clips, float volume, float pitch)
        {
            var clipsProp = so.FindProperty(field + ".clips");
            clipsProp.arraySize = clips.Length;
            for (int i = 0; i < clips.Length; i++) clipsProp.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
            so.FindProperty(field + ".volume").floatValue = volume;
            so.FindProperty(field + ".pitch").floatValue = pitch;
        }
    }
}
