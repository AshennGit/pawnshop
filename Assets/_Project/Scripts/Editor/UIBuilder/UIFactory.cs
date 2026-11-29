using System.Linq;
using Pawnshop.Runtime.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Pawnshop.Editor.UIBuilder
{
    public enum ButtonStyle
    {
        Primary, // 实心：主操作
        Outline, // 描边：次要操作
    }

    /// <summary>用代码创建 UGUI 控件的工具方法（统一使用项目的 UI 素材、配色和字体）。</summary>
    internal static class UIFactory
    {
        private const string UIArtFolder = "Assets/_Project/Art/UI/";
        private const string AudioFolder = "Assets/_Project/Art/Audio/";

        /// <summary>按钮阴影偏移 = 按下时的下沉距离。</summary>
        public const float ButtonSink = 4f;

        /// <summary>按名字取音频（不带扩展名，wav / ogg / mp3 都行）；找不到时警告并返回 null。</summary>
        public static AudioClip LoadClip(string name)
        {
            foreach (var ext in new[] { ".wav", ".ogg", ".mp3" })
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + name + ext);
                if (clip != null) return clip;
            }
            Debug.LogWarning($"找不到音频 {AudioFolder}{name}（.wav / .ogg / .mp3）");
            return null;
        }

        /// <summary>取一组变体，跳过找不到的。</summary>
        public static AudioClip[] LoadClips(params string[] names) =>
            names.Select(LoadClip).Where(c => c != null).ToArray();

        public static Sprite LoadSprite(string name)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(UIArtFolder + name + ".png");
            if (sprite == null) Debug.LogWarning($"找不到 UI 素材 {name}.png，先运行 Tools/ui_gen/gen_ui.py");
            return sprite;
        }

        private const string MaterialFolder = "Assets/_Project/Art/Materials";

        /// <summary>
        /// 取（没有就创建）一个用指定 Shader 的材质资源。材质存成资源并被 Prefab 引用，打包时 Shader 才会被带进去
        /// （运行时 Shader.Find 找不到没被引用的 Shader）。
        /// </summary>
        public static Material LoadMaterial(string name, string shaderName)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;

            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogWarning($"找不到 Shader {shaderName}，{name} 用默认 UI 材质");
                return null;
            }
            Pawnshop.Editor.Tools.SampleDataGenerator.EnsureFolder(MaterialFolder);
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        public static Material ItemIconMaterial => LoadMaterial("UI_ItemIcon", "Pawnshop/UI/ItemIcon");
        public static Material HologramMaterial => LoadMaterial("UI_Hologram", "Pawnshop/UI/Hologram");

        /// <summary>给物品图标挂上共用的特效材质和参数组件（流光、扫描显现）。</summary>
        public static ItemIconEffect AddItemIconEffect(Image icon)
        {
            icon.material = ItemIconMaterial;
            icon.gameObject.AddComponent<UIEffectCoords>();
            return icon.gameObject.AddComponent<ItemIconEffect>();
        }

        /// <summary>
        /// 按字体的实际行高（上沿线 − 下沿线）检查所有单行文字：LayoutElement 给的高度放不下一行时自动补够。
        /// 原因：TMP 的「省略号 / 截断」溢出模式在第一行就放不下时会把整段文字隐藏，而不是只截掉一部分；
        /// 思源黑体一行约占 1.45 倍字号，22 号字至少要 32 像素高。
        /// 字会不会被隐藏还取决于 TMP 缓存的文本框尺寸是否已经更新，所以「以前能显示」不代表高度够。
        /// </summary>
        public static int FitTextHeights(GameObject root)
        {
            int fixedCount = 0;
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.enableAutoSizing || t.font == null) continue;
                if (t.overflowMode != TextOverflowModes.Ellipsis && t.overflowMode != TextOverflowModes.Truncate) continue;
                var le = t.GetComponent<LayoutElement>();
                if (le == null || le.preferredHeight <= 0) continue;

                var face = t.font.faceInfo;
                float lineHeight = t.fontSize / face.pointSize * face.scale * (face.ascentLine - face.descentLine);
                float needed = Mathf.Ceil(lineHeight + t.margin.y + t.margin.w);
                if (le.preferredHeight >= needed) continue;

                le.preferredHeight = needed;
                if (le.minHeight < needed) le.minHeight = needed; // 父布局空间不够时也不要压扁到放不下一行
                fixedCount++;
            }
            return fixedCount;
        }

        public static RectOffset Pad(int left, int right, int top, int bottom) => new RectOffset(left, right, top, bottom);
        public static RectOffset Pad(int all) => new RectOffset(all, all, all, all);

        // ---------------- 基础节点 ----------------

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>铺满父节点，参数为四边留白。</summary>
        public static RectTransform Stretch(this RectTransform rt, float left = 0, float top = 0, float right = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static Image AddImage(this RectTransform rt, Sprite sprite, Color color, bool sliced = true, bool raycast = false)
        {
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.type = sliced && sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.raycastTarget = raycast;
            if (image.type == Image.Type.Simple && sprite != null) image.preserveAspect = true;
            return image;
        }

        /// <summary>带底图的面板。</summary>
        public static RectTransform Panel(string name, Transform parent, string sprite, Color color)
        {
            var rt = Rect(name, parent);
            rt.AddImage(LoadSprite(sprite), color);
            return rt;
        }

        // ---------------- 布局 ----------------

        public static RectTransform Layout(this RectTransform rt, float prefW = -1, float prefH = -1,
            float flexW = -1, float flexH = -1, float minW = -1, float minH = -1)
        {
            // 注意不能用 ??：编辑器下 GetComponent 找不到时返回的是 Unity 的「假 null」对象
            var le = rt.GetComponent<LayoutElement>();
            if (le == null) le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = prefW;
            le.preferredHeight = prefH;
            le.flexibleWidth = flexW;
            le.flexibleHeight = flexH;
            le.minWidth = minW;
            le.minHeight = minH;
            return rt;
        }

        public static RectTransform Layout(this Component c, float prefW = -1, float prefH = -1,
            float flexW = -1, float flexH = -1, float minW = -1, float minH = -1) =>
            ((RectTransform)c.transform).Layout(prefW, prefH, flexW, flexH, minW, minH);

        public static RectTransform VLayout(this RectTransform rt, float spacing, RectOffset padding,
            TextAnchor align = TextAnchor.UpperLeft)
        {
            var g = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            g.spacing = spacing;
            g.padding = padding;
            g.childAlignment = align;
            g.childControlWidth = true;
            g.childControlHeight = true;
            g.childForceExpandWidth = true;
            g.childForceExpandHeight = false;
            return rt;
        }

        public static RectTransform HLayout(this RectTransform rt, float spacing, RectOffset padding,
            TextAnchor align = TextAnchor.MiddleLeft, bool expandHeight = false)
        {
            var g = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            g.spacing = spacing;
            g.padding = padding;
            g.childAlignment = align;
            g.childControlWidth = true;
            g.childControlHeight = true;
            g.childForceExpandWidth = false;
            g.childForceExpandHeight = expandHeight;
            return rt;
        }

        public static RectTransform Spacer(Transform parent, bool horizontal) =>
            horizontal ? Rect("Spacer", parent).Layout(flexW: 1) : Rect("Spacer", parent).Layout(flexH: 1);

        // ---------------- 控件 ----------------

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, bool bold = false)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = TMP_Settings.defaultFontAsset;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.raycastTarget = false;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }

        public static Button MakeButton(Transform parent, string name, string label, ButtonStyle style, Color color,
            float width, float height, out TextMeshProUGUI labelText, float fontSize = 24)
        {
            // 结构：根节点 = 固定大小的透明点击区（由 LayoutGroup 摆放）
            //        ├─ Shadow（仅实心按钮）：向下偏移的暗色底，按下时 Visual 下沉盖住它，像按进去
            //        └─ Visual：底图 + 文字，ButtonFeedback 只动这一层
            var rt = Rect(name, parent);
            rt.AddImage(null, Color.clear, raycast: true);

            var sprite = LoadSprite(style == ButtonStyle.Primary ? "ui_button_primary" : "ui_button_outline");
            if (style == ButtonStyle.Primary)
                Rect("Shadow", rt).Stretch(0, ButtonSink, 0, -ButtonSink).AddImage(sprite, new Color(0f, 0f, 0f, 0.45f));

            var visual = Rect("Visual", rt).Stretch();
            var image = visual.AddImage(sprite, color);

            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.colors = new ColorBlock
            {
                normalColor = new Color(0.85f, 0.85f, 0.85f, 1f),
                highlightedColor = Color.white,
                pressedColor = new Color(0.65f, 0.65f, 0.65f, 1f),
                selectedColor = new Color(0.85f, 0.85f, 0.85f, 1f),
                disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.5f),
                colorMultiplier = 1f,
                fadeDuration = 0.08f,
            };
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var feedback = rt.gameObject.AddComponent<ButtonFeedback>();
            var fso = new SerializedObject(feedback);
            fso.FindProperty("visual").objectReferenceValue = visual;
            fso.FindProperty("sinkDistance").floatValue = ButtonSink;
            fso.ApplyModifiedPropertiesWithoutUndo();
            rt.Layout(prefW: width, prefH: height, minW: width);

            labelText = Text(visual, "Label", label, fontSize, style == ButtonStyle.Primary ? UIColors.DarkText : color,
                TextAlignmentOptions.Center, bold: style == ButtonStyle.Primary);
            labelText.rectTransform.Stretch(10, 0, 10, 0);
            return button;
        }

        public static TMP_InputField IntegerInput(Transform parent, string name, float width, float height, string placeholder, float fontSize)
        {
            var go = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources { inputField = LoadSprite("ui_input_field") });
            go.name = name;
            go.transform.SetParent(parent, false);

            var image = go.GetComponent<Image>();
            image.color = UIColors.Neutral;
            image.type = Image.Type.Sliced;

            var input = go.GetComponent<TMP_InputField>();
            input.contentType = TMP_InputField.ContentType.IntegerNumber;
            input.characterLimit = 9;
            input.pointSize = fontSize;
            input.textComponent.color = UIColors.Neutral;
            input.textComponent.font = TMP_Settings.defaultFontAsset;
            input.textComponent.alignment = TextAlignmentOptions.MidlineLeft;
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            if (input.placeholder is TMP_Text ph)
            {
                ph.text = placeholder;
                ph.color = UIColors.Dim;
                ph.font = TMP_Settings.defaultFontAsset;
                ph.alignment = TextAlignmentOptions.MidlineLeft;
            }

            ((RectTransform)go.transform).Layout(prefW: width, prefH: height, minW: width);
            return input;
        }

        /// <summary>纵向滚动列表，content 上带 VerticalLayoutGroup + ContentSizeFitter。</summary>
        public static RectTransform ScrollList(Transform parent, string name, out RectTransform content, float spacing = 8)
        {
            var root = Rect(name, parent);
            root.AddImage(null, Color.clear, raycast: true); // 让空白处也能拖动滚动

            var viewport = Rect("Viewport", root).Stretch();
            viewport.gameObject.AddComponent<RectMask2D>();

            content = Rect("Content", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            content.VLayout(spacing, Pad(0));
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            scroll.viewport = viewport;
            scroll.content = content;
            return root;
        }

        /// <summary>
        /// 虚拟列表用的滚动区域：content 上不加任何 LayoutGroup / ContentSizeFitter，行的位置和内容高度由 VirtualList 计算。
        /// </summary>
        public static ScrollRect VirtualScrollList(Transform parent, string name, out RectTransform content)
        {
            var root = Rect(name, parent);
            root.AddImage(null, Color.clear, raycast: true);

            var viewport = Rect("Viewport", root).Stretch();
            viewport.gameObject.AddComponent<RectMask2D>();

            content = Rect("Content", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;

            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            scroll.viewport = viewport;
            scroll.content = content;
            return scroll;
        }

        // ---------------- 序列化引用 ----------------

        /// <summary>给组件的 [SerializeField] 私有字段赋值；字段名写错会直接报错，而不是悄悄留空。</summary>
        public static void Wire(Object target, params (string field, Object value)[] pairs)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in pairs)
            {
                var prop = so.FindProperty(field);
                if (prop == null) throw new System.ArgumentException($"{target.GetType().Name} 没有序列化字段 {field}");
                prop.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursively(child.gameObject, layer);
        }
    }
}
