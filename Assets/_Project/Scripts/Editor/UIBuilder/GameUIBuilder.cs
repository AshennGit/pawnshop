using Pawnshop.Editor.Tools;
using Pawnshop.Runtime;
using Pawnshop.Runtime.Debugging;
using Pawnshop.Runtime.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Pawnshop.Editor.UIBuilder.UIFactory;

namespace Pawnshop.Editor.UIBuilder
{
    /// <summary>
    /// 一键搭建游戏主界面（1920×1080 参考分辨率）：顶栏 + 左侧三个阶段界面（进货 / 柜台 / 结算）+ 右侧仓库和日志。
    /// 生成后保存为 Prefab 并放进当前场景，所有 View 引用自动连好。
    /// 可重复执行；重新生成会覆盖 Prefab，手动调整过的布局需要重新调。
    /// </summary>
    public static class GameUIBuilder
    {
        private const string PrefabFolder = "Assets/_Project/Prefabs/UI";
        private const string PrefabPath = PrefabFolder + "/GameUI.prefab";

        private const float TopBarHeight = 80f;
        private const float Margin = 24f;
        private const float SideWidth = 600f;

        [MenuItem("Pawnshop/搭建游戏界面", priority = 10)]
        public static void Build()
        {
            if (TMP_Settings.defaultFontAsset == null)
            {
                EditorUtility.DisplayDialog("缺少字体", "请先运行菜单「Pawnshop/生成中文字体资产」。", "好");
                return;
            }

            var existing = Object.FindObjectOfType<GameUIRoot>(true);
            if (existing != null && !EditorUtility.DisplayDialog("重新搭建界面",
                    "场景里已经有 GameUI，将删除并重新生成（Prefab 也会被覆盖，手动改过的布局会丢失）。继续吗？", "继续", "取消"))
                return;

            // 保证有示例数据、GameBootstrap；正式 UI 接管后隐藏 IMGUI 调试界面（F1 仍可呼出）
            SampleDataGenerator.GenerateAndSetupScene();
            var debugHud = Object.FindObjectOfType<DebugHud>(true);
            if (debugHud != null)
            {
                var so = new SerializedObject(debugHud);
                so.FindProperty("visible").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            if (existing != null) Object.DestroyImmediate(existing.gameObject);
            EnsureEventSystem();

            var root = BuildCanvas();
            SetLayerRecursively(root, LayerMask.NameToLayer("UI"));

            SampleDataGenerator.EnsureFolder(PrefabFolder);
            PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.AutomatedAction);

            var scene = root.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            if (!string.IsNullOrEmpty(scene.path)) EditorSceneManager.SaveScene(scene);

            Selection.activeGameObject = root;
            Debug.Log($"游戏界面已生成：{PrefabPath}，场景已保存。点 Play 试玩（F1 切换旧的调试界面）。", root);
        }

        private static void EnsureEventSystem()
        {
            if (Object.FindObjectOfType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            Undo.RegisterCreatedObjectUndo(go, "创建 EventSystem");
        }

        // ================================================================ 画布

        private static GameObject BuildCanvas()
        {
            var go = new GameObject("GameUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(go, "创建 GameUI");

            var rootCanvas = go.GetComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // 特效 Shader 从 UV1 读每个图形自己的参数（见 UIEffectCoords）
            rootCanvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var canvas = (RectTransform)go.transform;
            Rect("Background", canvas).Stretch().AddImage(null, UIColors.Background);

            // 对局界面统一放在 Game 下，主菜单显示时整个隐藏
            var game = Rect("Game", canvas).Stretch();
            var hud = BuildTopBar(game);

            float top = Margin * 2 + TopBarHeight;
            var main = Rect("Main", game).Stretch(Margin, top, SideWidth + Margin * 2, Margin);
            var market = BuildMarket(main);
            var counter = BuildCounter(main);
            var report = BuildReport(main);
            counter.gameObject.SetActive(false);
            report.gameObject.SetActive(false);

            var side = Rect("Side", game);
            side.anchorMin = new Vector2(1, 0);
            side.anchorMax = new Vector2(1, 1);
            side.pivot = new Vector2(1, 0.5f);
            side.offsetMin = new Vector2(-SideWidth - Margin, Margin);
            side.offsetMax = new Vector2(-Margin, -top);
            side.VLayout(Margin, Pad(0));
            var inventory = BuildInventory(side);
            var log = BuildLog(side);
            var incident = BuildIncident(game); // 对局界面最上层：早上的事件弹窗
            var menu = BuildMainMenu(canvas); // 盖在对局界面之上
            var tooltip = BuildTooltip(canvas); // 最后创建 = 渲染在最上层

            // 动静分离：经常变化的部分各自一个子 Canvas，它们重建网格时不会把整个界面的批次一起重算
            SplitCanvas(hud.transform, interactive: true);       // 资金、时间每个操作都变
            SplitCanvas(inventory.transform, interactive: true); // 进货、成交都会变
            SplitCanvas(log.transform, interactive: true);       // 不停追加
            SplitCanvas(incident.transform, interactive: true);
            SplitCanvas(tooltip.transform, interactive: false);  // 跟着鼠标每帧移动

            var uiRoot = go.AddComponent<GameUIRoot>();
            Wire(uiRoot, ("mainMenu", menu), ("gameRoot", game.gameObject),
                ("hud", hud), ("market", market), ("counter", counter), ("report", report),
                ("inventory", inventory), ("log", log), ("incident", incident));

            var so = new SerializedObject(uiRoot);
            var icons = so.FindProperty("categoryIcons");
            string[] names = { "icon_cat_supplies", "icon_cat_weapon", "icon_cat_tech", "icon_cat_medical", "icon_cat_relic" };
            icons.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++) icons.GetArrayElementAtIndex(i).objectReferenceValue = LoadSprite(names[i]);
            so.ApplyModifiedPropertiesWithoutUndo();

            var sound = go.AddComponent<UISound>();
            UISoundSetup.Apply(sound); // 按钮木头敲击 + 硬币撒落声（CC0 素材）

            // 背景音乐：主菜单里可以切换，选择记在 PlayerPrefs
            var musicPlayer = go.AddComponent<MusicPlayer>();
            var musicSo = new SerializedObject(musicPlayer);
            var tracks = musicSo.FindProperty("tracks");
            (string title, string file)[] songs = { ("Sanctuary", "Music/bgm_sanctuary"), ("Fragile Blue", "Music/bgm_fragile_blue") };
            tracks.arraySize = 0;
            foreach (var (title, file) in songs)
            {
                var clip = LoadClip(file);
                if (clip == null) continue;
                tracks.arraySize++;
                var t = tracks.GetArrayElementAtIndex(tracks.arraySize - 1);
                t.FindPropertyRelative("title").stringValue = title;
                t.FindPropertyRelative("clip").objectReferenceValue = clip;
                t.FindPropertyRelative("volume").floatValue = 1f;
            }
            musicSo.ApplyModifiedPropertiesWithoutUndo();

            int fitted = FitTextHeights(go);
            if (fitted > 0) Debug.Log($"有 {fitted} 个文字的高度放不下一行，已按字体行高自动加高");

            return go;
        }

        // ================================================================ 顶栏

        private static HudView BuildTopBar(RectTransform canvas)
        {
            var bar = Panel("TopBar", canvas, "ui_panel_sub", UIColors.Neutral);
            bar.anchorMin = new Vector2(0, 1);
            bar.anchorMax = new Vector2(1, 1);
            bar.pivot = new Vector2(0.5f, 1);
            bar.offsetMin = new Vector2(Margin, -Margin - TopBarHeight);
            bar.offsetMax = new Vector2(-Margin, -Margin);
            bar.HLayout(28, Pad(0, 32, 0, 0));

            var tag = Panel("PhaseTag", bar, "ui_tag", UIColors.Accent).Layout(prefW: 230, prefH: TopBarHeight);
            var phase = Text(tag, "Text", "早上 · 进货", 28, UIColors.DarkText, TextAlignmentOptions.Center, bold: true);
            phase.rectTransform.Stretch(8, 0, 0, 0);

            var day = Text(bar, "Day", "第 1 / 7 天", 28, UIColors.Neutral);
            day.Layout(prefW: 190);

            var time = Rect("Time", bar).Layout(prefW: 420, prefH: 40);
            time.HLayout(12, Pad(0));
            // 今天还剩几位客人：图标用顾客窗口里的人形剪影（字段名沿用以前的营业时间条）
            Rect("Icon", time).Layout(prefW: 36, prefH: 36).AddImage(LoadSprite("ui_silhouette"), UIColors.Neutral, sliced: false).preserveAspect = true;
            var barBg = Panel("Bar", time, "ui_progress_bg", UIColors.Neutral).Layout(prefW: 200, prefH: 22);
            var fill = Rect("Fill", barBg).Stretch();
            fill.AddImage(LoadSprite("ui_progress_fill"), UIColors.Primary);
            var timeText = Text(time, "Text", "还剩 5/5 位客人", 22, UIColors.Neutral);
            timeText.Layout(prefW: 160);

            Spacer(bar, horizontal: true);

            Rect("MoneyIcon", bar).Layout(prefW: 46, prefH: 46).AddImage(LoadSprite("icon_money"), UIColors.Accent, sliced: false);
            var money = Text(bar, "Money", "1,000", 40, UIColors.Accent, bold: true);
            money.Layout(prefW: 150);
            var goal = Text(bar, "Goal", "目标 1300", 22, UIColors.Dim);
            goal.Layout(prefW: 120);
            var rent = Text(bar, "Rent", "房租 40/天", 22, UIColors.Dim);
            rent.Layout(prefW: 130);
            var inv = Text(bar, "Inventory", "仓库 0/20", 22, UIColors.Neutral);
            inv.Layout(prefW: 120);
            var menuButton = MakeButton(bar, "MenuButton", "主菜单", ButtonStyle.Outline, UIColors.Neutral, 130, 50, out var menuLabel, 22);
            var menuConfirm = AddConfirm(menuButton, menuLabel, "确认返回？");

            var view = bar.gameObject.AddComponent<HudView>();
            Wire(view, ("phaseText", phase), ("dayText", day), ("moneyText", money), ("goalText", goal),
                ("rentText", rent), ("inventoryText", inv), ("timeGroup", time.gameObject), ("timeFill", fill), ("timeText", timeText),
                ("menuButton", menuConfirm));
            return view;
        }

        /// <summary>
        /// 背景音乐悬浮窗：贴在右下角音符按钮的上方，里面是当前曲名 +「下一首」+ 音量滑条。
        /// 下面垫一层全屏透明按钮，点悬浮窗外面任何地方（包括再点一次音符按钮）都会关掉。
        /// </summary>
        private static (GameObject panel, Button closeArea, TMP_Text title, Button next, Slider slider, TMP_Text volume)
            BuildMusicPanel(RectTransform root, float bottom, float right)
        {
            var closeRt = Rect("MusicCloseArea", root).Stretch();
            closeRt.AddImage(null, Color.clear, raycast: true);
            var closeArea = closeRt.gameObject.AddComponent<Button>();
            closeArea.transition = Selectable.Transition.None;
            closeArea.navigation = new Navigation { mode = Navigation.Mode.None };

            var panel = Panel("MusicPanel", root, "ui_panel_tooltip", UIColors.Primary);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1, 0);
            panel.anchoredPosition = new Vector2(-right, bottom);
            panel.sizeDelta = new Vector2(480, 236);
            panel.GetComponent<Image>().raycastTarget = true; // 点悬浮窗本身不会穿透到下面的关闭层
            panel.VLayout(14, Pad(26, 26, 20, 22));

            Text(panel, "Header", "背景音乐", 22, UIColors.Dim).Layout(prefH: 32);

            var trackRow = Rect("Track", panel).Layout(prefH: 56);
            trackRow.HLayout(12, Pad(0));
            var title = Text(trackRow, "Title", "Sanctuary", 28, UIColors.Primary, bold: true);
            title.Layout(flexW: 1, prefH: 42);
            var next = MakeButton(trackRow, "NextButton", "下一首", ButtonStyle.Outline, UIColors.Primary, 130, 50, out _, 22);

            var volumeRow = Rect("Volume", panel).Layout(prefH: 44);
            volumeRow.HLayout(14, Pad(0));
            Text(volumeRow, "Label", "音量", 22, UIColors.Neutral).Layout(prefW: 52, prefH: 34);
            var slider = BuildSlider(volumeRow, "Slider");
            ((RectTransform)slider.transform).Layout(flexW: 1, prefH: 32);
            var volume = Text(volumeRow, "Value", "45%", 22, UIColors.Neutral, TextAlignmentOptions.MidlineRight);
            volume.Layout(prefW: 64, prefH: 34);

            closeRt.gameObject.SetActive(false);
            panel.gameObject.SetActive(false);
            return (panel.gameObject, closeArea, title, next, slider, volume);
        }

        /// <summary>横向滑条（0~1）：底槽用进度条底图，填充用进度条填充图，手柄是一个小方块。</summary>
        private static Slider BuildSlider(Transform parent, string name)
        {
            var root = Rect(name, parent);

            var track = Panel("Background", root, "ui_progress_bg", UIColors.Neutral);
            track.anchorMin = new Vector2(0, 0.5f);
            track.anchorMax = new Vector2(1, 0.5f);
            track.sizeDelta = new Vector2(0, 16);
            track.GetComponent<Image>().raycastTarget = true; // 点底槽任意位置可以直接跳过去

            var fillArea = Rect("Fill Area", root);
            fillArea.anchorMin = new Vector2(0, 0.5f);
            fillArea.anchorMax = new Vector2(1, 0.5f);
            fillArea.sizeDelta = new Vector2(0, 16);
            var fill = Rect("Fill", fillArea);
            fill.sizeDelta = Vector2.zero;
            fill.AddImage(LoadSprite("ui_progress_fill"), UIColors.Primary);

            // 手柄可活动范围左右各缩进半个手柄宽，拖到两端时手柄不会伸出底槽
            var handleArea = Rect("Handle Slide Area", root).Stretch(10, 0, 10, 0);
            var handle = Rect("Handle", handleArea);
            handle.sizeDelta = new Vector2(20, 0);
            var handleImage = handle.AddImage(LoadSprite("ui_button_primary"), UIColors.Primary);
            handleImage.raycastTarget = true;

            var slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0.45f;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            return slider;
        }

        /// <summary>给一块界面加独立的子 Canvas（interactive = 里面有按钮 / 滚动，需要自己的 GraphicRaycaster）。</summary>
        private static void SplitCanvas(Transform node, bool interactive)
        {
            var canvas = node.gameObject.AddComponent<Canvas>();
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
            if (interactive) node.gameObject.AddComponent<GraphicRaycaster>();
        }

        /// <summary>给按钮加两步确认（第一次点显示 confirmText，几秒内再点才执行）。</summary>
        private static ConfirmButton AddConfirm(Button button, TMP_Text label, string confirmText)
        {
            var confirm = button.gameObject.AddComponent<ConfirmButton>();
            var so = new SerializedObject(confirm);
            so.FindProperty("label").objectReferenceValue = label;
            so.FindProperty("confirmText").stringValue = confirmText;
            so.ApplyModifiedPropertiesWithoutUndo();
            return confirm;
        }

        // ================================================================ 主菜单

        private static MainMenuView BuildMainMenu(RectTransform canvas)
        {
            // 全屏不透明底，挡住下面的对局界面和点击
            var root = Rect("MainMenu", canvas).Stretch();
            root.AddImage(null, UIColors.Background, raycast: true);

            // ---- 第一层：标题 + 三个按钮
            var mainGroup = Rect("MainGroup", root);
            mainGroup.anchorMin = mainGroup.anchorMax = new Vector2(0.5f, 0.5f);
            mainGroup.sizeDelta = new Vector2(640, 760);
            mainGroup.VLayout(22, Pad(0), TextAnchor.UpperCenter);

            Text(mainGroup, "Title", "边境补给站", 96, UIColors.Primary, TextAlignmentOptions.Center, bold: true).Layout(prefH: 130);
            Text(mainGroup, "Subtitle", "个人开发求职demo", 28, UIColors.Dim, TextAlignmentOptions.Center).Layout(prefH: 40);
            Rect("Divider", mainGroup).Layout(prefH: 8).AddImage(LoadSprite("ui_divider"), UIColors.Accent, sliced: false).preserveAspect = false;
            Rect("Gap", mainGroup).Layout(prefH: 40);

            var newGame = MakeButton(mainGroup, "NewGameButton", "开始新游戏", ButtonStyle.Primary, UIColors.Primary, 640, 84, out _, 34);
            var load = MakeButton(mainGroup, "LoadButton", "加载存档", ButtonStyle.Outline, UIColors.Primary, 640, 84, out var loadLabel, 32);
            var quit = MakeButton(mainGroup, "QuitButton", "退出游戏", ButtonStyle.Outline, UIColors.Danger, 640, 84, out _, 32);
            var message = Text(mainGroup, "Message", "每天打烊后自动存档", 22, UIColors.Dim, TextAlignmentOptions.Center);
            message.Layout(prefH: 40);

            // ---- 右下角：背景音乐（方形按钮 + 音符图标），点开悬浮窗
            const float musicSize = 88f, musicMargin = 40f;
            var music = MakeButton(root, "MusicButton", "", ButtonStyle.Outline, UIColors.Primary, musicSize, musicSize, out var musicButtonLabel);
            Object.DestroyImmediate(musicButtonLabel.gameObject);
            var musicRt = (RectTransform)music.transform;
            musicRt.anchorMin = musicRt.anchorMax = musicRt.pivot = new Vector2(1, 0);
            musicRt.anchoredPosition = new Vector2(-musicMargin, musicMargin);
            musicRt.sizeDelta = new Vector2(musicSize, musicSize);
            var note = Rect("Icon", music.transform.Find("Visual")).Stretch(18, 18, 18, 18)
                .AddImage(LoadSprite("icon_music"), UIColors.Primary, sliced: false);
            note.preserveAspect = true;
            note.raycastTarget = false;

            // ---- 第二层：存档列表
            var loadGroup = Panel("LoadGroup", root, "ui_panel_main", UIColors.Primary);
            loadGroup.anchorMin = loadGroup.anchorMax = new Vector2(0.5f, 0.5f);
            loadGroup.sizeDelta = new Vector2(1280, 820);
            loadGroup.VLayout(14, Pad(48, 48, 40, 40));

            Text(loadGroup, "Title", "加载存档", 40, UIColors.Primary, bold: true).Layout(prefH: 56);
            Text(loadGroup, "Hint", "一局游戏一个存档，每天打烊后自动覆盖。已结束的对局只能删除。", 22, UIColors.Dim).Layout(prefH: 32);
            var empty = Text(loadGroup, "Empty", "还没有存档。", 24, UIColors.Dim);
            empty.Layout(prefH: 40);
            ScrollList(loadGroup, "List", out var content, 10).Layout(flexH: 1);
            var row = BuildSaveRow(content);

            var footer = Rect("Footer", loadGroup).Layout(prefH: 60);
            footer.HLayout(16, Pad(0));
            var loadMessage = Text(footer, "Message", "", 22, UIColors.Dim);
            loadMessage.Layout(flexW: 1);
            var back = MakeButton(footer, "BackButton", "返回", ButtonStyle.Outline, UIColors.Neutral, 180, 56, out _, 26);
            loadGroup.gameObject.SetActive(false);

            // 最后创建 = 画在最上层（盖住存档列表等）
            var musicUi = BuildMusicPanel(root, musicSize + musicMargin + 12f, musicMargin);

            var view = root.gameObject.AddComponent<MainMenuView>();
            Wire(view, ("mainGroup", mainGroup.gameObject), ("newGameButton", newGame), ("loadButton", load),
                ("loadLabel", loadLabel), ("quitButton", quit), ("messageText", message),
                ("loadGroup", loadGroup.gameObject), ("rowTemplate", row), ("emptyText", empty),
                ("loadMessageText", loadMessage), ("backButton", back), ("musicButton", music),
                ("musicPanel", musicUi.panel), ("musicCloseArea", musicUi.closeArea), ("musicLabel", musicUi.title),
                ("nextTrackButton", musicUi.next), ("volumeSlider", musicUi.slider), ("volumeText", musicUi.volume));
            return view;
        }

        private static SaveRowView BuildSaveRow(RectTransform content)
        {
            var row = Panel("RowTemplate", content, "ui_panel_sub", UIColors.Neutral.WithAlpha(0.35f)).Layout(prefH: 96);
            row.HLayout(18, Pad(24, 20, 10, 10));

            var texts = Rect("Texts", row).Layout(flexW: 1);
            texts.VLayout(4, Pad(0), TextAnchor.MiddleLeft);
            var title = Text(texts, "Title", "第 1 / 7 天 · 资金 1,000", 28, UIColors.Neutral, bold: true);
            title.Layout(prefH: 38);
            var detail = Text(texts, "Detail", "", 20, UIColors.Dim);
            detail.Layout(prefH: 28);

            // 右侧一列：上面是状态，下面是保存时间（本地时间，精确到秒）
            var side = Rect("Side", row).Layout(prefW: 250);
            side.VLayout(4, Pad(0), TextAnchor.MiddleRight);
            var status = Text(side, "Status", "进行中", 22, UIColors.Primary, TextAlignmentOptions.MidlineRight);
            status.Layout(prefH: 34);
            var savedTime = Text(side, "SavedTime", "2026-01-01 00:00:00", 20, UIColors.Neutral, TextAlignmentOptions.MidlineRight);
            savedTime.Layout(prefH: 28);
            var load = MakeButton(row, "LoadButton", "加载", ButtonStyle.Primary, UIColors.Primary, 140, 60, out _, 26);
            var delete = MakeButton(row, "DeleteButton", "删除", ButtonStyle.Outline, UIColors.Danger, 170, 60, out var deleteLabel, 24);
            AddConfirm(delete, deleteLabel, "确认删除？");

            var view = row.gameObject.AddComponent<SaveRowView>();
            Wire(view, ("titleText", title), ("detailText", detail), ("statusText", status), ("savedTimeText", savedTime),
                ("loadButton", load), ("deleteButton", delete), ("deleteLabel", deleteLabel));
            return view;
        }

        // ================================================================ 早上：批发市场

        private static MarketView BuildMarket(RectTransform main)
        {
            var screen = Panel("MarketScreen", main, "ui_panel_main", UIColors.Primary).Stretch();
            screen.VLayout(14, Pad(40, 40, 32, 32));

            Text(screen, "Title", "批发市场", 36, UIColors.Primary, bold: true).Layout(prefH: 50);
            var hint = Text(screen, "Hint", "批发价 = 市价 × 0.7", 22, UIColors.Dim);
            hint.Layout(prefH: 32);

            var list = VirtualScrollList(screen, "List", out var content);
            list.Layout(flexH: 1);
            var row = BuildMarketRow(content);

            var footer = Rect("Footer", screen).Layout(prefH: 64);
            footer.HLayout(16, Pad(0), TextAnchor.MiddleRight);
            Spacer(footer, horizontal: true);
            var open = MakeButton(footer, "OpenShopButton", "开门营业", ButtonStyle.Primary, UIColors.Primary, 260, 60, out _, 28);

            var view = screen.gameObject.AddComponent<MarketView>();
            Wire(view, ("rowTemplate", row), ("virtualScroll", list), ("hintText", hint), ("openShopButton", open));
            return view;
        }

        private static MarketRowView BuildMarketRow(RectTransform content)
        {
            var row = Panel("RowTemplate", content, "ui_panel_sub", UIColors.Neutral.WithAlpha(0.35f)).Layout(prefH: 76);
            row.HLayout(18, Pad(16, 16, 8, 8));

            var icon = Rect("Icon", row).Layout(prefW: 56, prefH: 56).AddImage(null, UIColors.Primary, sliced: false);
            icon.preserveAspect = true;
            var name = Text(row, "Name", "商品名", 26, UIColors.Neutral);
            name.Layout(flexW: 1, minW: 180);
            var category = Text(row, "Category", "补给", 20, UIColors.Dim);
            category.Layout(prefW: 60);
            var price = Text(row, "Price", "市价 100", 22, UIColors.Neutral);
            price.Layout(prefW: 130);
            var change = Text(row, "Change", "—", 22, UIColors.Dim);
            change.Layout(prefW: 80);
            var stock = Text(row, "Stock", "", 20, UIColors.Dim);
            stock.Layout(prefW: 80);
            var buy = MakeButton(row, "BuyButton", "进货 70", ButtonStyle.Outline, UIColors.Primary, 170, 52, out var buyLabel, 22);

            var view = row.gameObject.AddComponent<MarketRowView>();
            Wire(view, ("icon", icon), ("nameText", name), ("categoryText", category), ("priceText", price),
                ("changeText", change), ("stockText", stock), ("buyButton", buy), ("buyLabel", buyLabel));
            return view;
        }

        // ================================================================ 白天：柜台

        private static CounterView BuildCounter(RectTransform main)
        {
            var screen = Panel("CounterScreen", main, "ui_panel_main", UIColors.Primary).Stretch();
            screen.HLayout(36, Pad(40, 40, 32, 32), TextAnchor.UpperLeft, expandHeight: true);

            // ---- 左：顾客窗口
            var left = Rect("CustomerColumn", screen).Layout(prefW: 380);
            left.VLayout(10, Pad(0), TextAnchor.UpperCenter);
            var window = Panel("Window", left, "ui_window_frame", UIColors.Primary).Layout(prefH: 420);
            var portrait = Rect("Portrait", window).Stretch(36, 48, 36, 0)
                .AddImage(LoadSprite("ui_silhouette"), UIColors.Primary.WithAlpha(0.55f), sliced: false);
            portrait.material = HologramMaterial; // 全息投影：扫描线、干扰、色差
            portrait.gameObject.AddComponent<UIEffectCoords>();
            var customerName = Text(left, "Name", "顾客", 32, UIColors.Neutral, TextAlignmentOptions.Center, bold: true);
            customerName.Layout(prefH: 46);
            var intent = Text(left, "Intent", "", 22, UIColors.Neutral, TextAlignmentOptions.Center);
            intent.enableWordWrapping = true;
            intent.Layout(prefH: 64);
            var description = Text(left, "Description", "", 18, UIColors.Dim, TextAlignmentOptions.Center);
            description.enableWordWrapping = true;
            description.fontStyle = FontStyles.Italic;
            description.Layout(prefH: 52);
            var mood = Text(left, "Mood", "", 22, UIColors.Dim, TextAlignmentOptions.Center);
            mood.Layout(prefH: 32);

            // ---- 右：交易区
            var right = Rect("DealColumn", screen).Layout(flexW: 1);
            right.VLayout(18, Pad(0));

            // 顾客来卖：物品卡
            var seller = Panel("SellerGroup", right, "ui_panel_sub", UIColors.Neutral);
            seller.VLayout(16, Pad(24, 24, 20, 20));
            var head = Rect("Head", seller).Layout(prefH: 124); // 名称 47 + 两行信息各 32 + 间距 12
            head.HLayout(20, Pad(0));
            var itemIcon = Rect("ItemIcon", head).Layout(prefW: 100, prefH: 100).AddImage(null, UIColors.Primary, sliced: false);
            itemIcon.preserveAspect = true;
            var itemIconEffect = AddItemIconEffect(itemIcon);
            var info = Rect("Info", head).Layout(flexW: 1);
            info.VLayout(6, Pad(0), TextAnchor.MiddleLeft);
            var itemName = Text(info, "Name", "物品", 32, UIColors.Neutral, bold: true);
            itemName.Layout(prefH: 42);
            var itemInfo = Text(info, "Info", "", 22, UIColors.Dim);
            itemInfo.Layout(prefH: 30);
            var appraisal = Text(info, "Appraisal", "", 22, UIColors.Dim);
            appraisal.Layout(prefH: 30);
            var sellerButtons = Rect("Buttons", seller).Layout(prefH: 56);
            sellerButtons.HLayout(16, Pad(0));
            var appraise = MakeButton(sellerButtons, "AppraiseButton", "鉴定", ButtonStyle.Outline, UIColors.Primary, 200, 54, out var appraiseLabel, 22);
            var beginHaggle = MakeButton(sellerButtons, "BeginHaggleButton", "开始谈价", ButtonStyle.Primary, UIColors.Primary, 200, 54, out var beginLabel, 24);

            // 顾客来买：从仓库挑货
            var buyer = Panel("BuyerGroup", right, "ui_panel_sub", UIColors.Neutral).Layout(prefH: 330);
            buyer.VLayout(10, Pad(24, 24, 20, 20));
            var wanted = Text(buyer, "Wanted", "想买：补给类", 26, UIColors.Neutral);
            wanted.Layout(prefH: 36);
            var noMatch = Text(buyer, "NoMatch", "仓库里没有对方想要的东西，只能送客了。", 22, UIColors.Danger);
            noMatch.Layout(prefH: 30);
            ScrollList(buyer, "Choices", out var choiceContent, 6).Layout(flexH: 1);
            var choice = BuildInventoryRow(choiceContent, forCounter: true);

            // 砍价区
            var haggle = Panel("HaggleGroup", right, "ui_panel_sub", UIColors.Accent);
            haggle.VLayout(14, Pad(24, 24, 20, 20));
            var counterRow = Rect("CounterRow", haggle).Layout(prefH: 56);
            counterRow.HLayout(16, Pad(0));
            var counterLabel = Text(counterRow, "Label", "对方要价", 24, UIColors.Neutral);
            counterLabel.Layout(prefW: 120);
            var counterPrice = Text(counterRow, "Price", "0", 44, UIColors.Accent, bold: true);
            counterPrice.Layout(prefW: 240);
            var offerRow = Rect("OfferRow", haggle).Layout(prefH: 60);
            offerRow.HLayout(16, Pad(0));
            var priceLabel = Text(offerRow, "Label", "你的出价", 24, UIColors.Neutral);
            priceLabel.Layout(prefW: 120);
            var priceInput = IntegerInput(offerRow, "PriceInput", 220, 56, "输入价格", 28);
            var offer = MakeButton(offerRow, "OfferButton", "报价", ButtonStyle.Primary, UIColors.Primary, 150, 56, out _, 26);
            var accept = MakeButton(offerRow, "AcceptButton", "接受 0", ButtonStyle.Outline, UIColors.Accent, 210, 56, out var acceptLabel, 24);

            Spacer(right, horizontal: false);
            var bottom = Rect("Bottom", right).Layout(prefH: 56);
            bottom.HLayout(0, Pad(0), TextAnchor.MiddleRight);
            Spacer(bottom, horizontal: true);
            var dismiss = MakeButton(bottom, "DismissButton", "送客", ButtonStyle.Outline, UIColors.Danger, 180, 54, out _, 24);

            var view = screen.gameObject.AddComponent<CounterView>();
            Wire(view,
                ("portrait", portrait), ("customerNameText", customerName), ("intentText", intent), ("descriptionText", description), ("moodText", mood),
                ("sellerGroup", seller.gameObject), ("itemIcon", itemIcon), ("itemIconEffect", itemIconEffect), ("itemNameText", itemName), ("itemInfoText", itemInfo),
                ("appraisalText", appraisal), ("appraiseButton", appraise), ("appraiseLabel", appraiseLabel),
                ("beginHaggleButton", beginHaggle), ("beginHaggleLabel", beginLabel),
                ("buyerGroup", buyer.gameObject), ("wantedText", wanted), ("noMatchText", noMatch), ("choiceTemplate", choice),
                ("haggleGroup", haggle.gameObject), ("counterLabelText", counterLabel), ("counterPriceText", counterPrice),
                ("priceLabelText", priceLabel), ("priceInput", priceInput), ("offerButton", offer),
                ("acceptButton", accept), ("acceptLabel", acceptLabel), ("dismissButton", dismiss));
            return view;
        }

        // ================================================================ 晚上：结算

        private static ReportView BuildReport(RectTransform main)
        {
            var screen = Panel("ReportScreen", main, "ui_panel_main", UIColors.Accent).Stretch();
            screen.VLayout(24, Pad(64, 64, 52, 52));

            var title = Text(screen, "Title", "第 1 天 · 打烊结算", 40, UIColors.Primary, bold: true);
            title.Layout(prefH: 60);
            Rect("Divider", screen).Layout(prefH: 8).AddImage(LoadSprite("ui_divider"), UIColors.Accent, sliced: false).preserveAspect = false;
            // 左边报表，右边店铺升级
            var content = Rect("Content", screen).Layout(flexH: 1);
            content.HLayout(40, Pad(0), TextAnchor.UpperLeft, expandHeight: true);
            var body = Text(content, "Body", "", 28, UIColors.Neutral, TextAlignmentOptions.TopLeft);
            body.enableWordWrapping = true;
            body.lineSpacing = 20;
            body.overflowMode = TextOverflowModes.Overflow;
            body.Layout(prefW: 100, flexW: 1); // 首选宽度给小值，剩下的空间都分给报表，升级栏保持固定宽度

            var upgrades = Panel("Upgrades", content, "ui_panel_sub", UIColors.Accent).Layout(prefW: 440, minW: 440);
            upgrades.VLayout(14, Pad(24, 24, 20, 20), TextAnchor.UpperLeft);
            Text(upgrades, "Title", "店铺升级", 28, UIColors.Accent, bold: true).Layout(prefH: 40);
            var hint = Text(upgrades, "Hint", "打烊后可以用资金升级店铺。", 20, UIColors.Dim);
            hint.Layout(prefH: 28);
            var toolRow = BuildUpgradeRow(upgrades, "ToolRow", "普通鉴定工具");
            var promotionRow = BuildUpgradeRow(upgrades, "PromotionRow", "店铺推广");

            var footer = Rect("Footer", screen).Layout(prefH: 64);
            footer.HLayout(16, Pad(0), TextAnchor.MiddleRight);
            Spacer(footer, horizontal: true);
            var next = MakeButton(footer, "NextButton", "进入下一天", ButtonStyle.Primary, UIColors.Accent, 260, 60, out var nextLabel, 28);

            var view = screen.gameObject.AddComponent<ReportView>();
            Wire(view, ("titleText", title), ("bodyText", body), ("nextButton", next), ("nextLabel", nextLabel),
                ("upgradeGroup", upgrades.gameObject), ("toolRow", toolRow), ("promotionRow", promotionRow));
            return view;
        }

        /// <summary>一项店铺升级：名称、两行说明、右下角购买按钮。</summary>
        private static UpgradeRowView BuildUpgradeRow(RectTransform parent, string name, string title)
        {
            var row = Panel(name, parent, "ui_panel_sub", UIColors.Neutral.WithAlpha(0.3f)).Layout(prefH: 170);
            row.VLayout(6, Pad(18, 18, 14, 14));
            var nameText = Text(row, "Name", title, 26, UIColors.Neutral, bold: true);
            nameText.Layout(prefH: 36);
            var desc = Text(row, "Desc", "", 20, UIColors.Dim, TextAlignmentOptions.TopLeft);
            desc.enableWordWrapping = true;
            desc.Layout(prefH: 56);
            var buttons = Rect("Buttons", row).Layout(prefH: 50);
            buttons.HLayout(0, Pad(0), TextAnchor.MiddleRight);
            Spacer(buttons, horizontal: true);
            var buy = MakeButton(buttons, "BuyButton", "购买", ButtonStyle.Outline, UIColors.Accent, 200, 48, out var buyLabel, 22);

            var view = row.gameObject.AddComponent<UpgradeRowView>();
            Wire(view, ("nameText", nameText), ("descText", desc), ("buyButton", buy), ("buyLabel", buyLabel));
            return view;
        }

        // ================================================================ 右侧：仓库 + 日志

        private static InventoryView BuildInventory(RectTransform side)
        {
            var panel = Panel("InventoryPanel", side, "ui_panel_main", UIColors.Neutral).Layout(prefH: 1, flexH: 0.62f);
            panel.VLayout(10, Pad(28, 28, 26, 26));

            var title = Text(panel, "Title", "仓库　0/20", 28, UIColors.Neutral, bold: true);
            title.Layout(prefH: 40);
            var empty = Text(panel, "Empty", "仓库空空如也，去批发市场进点货吧。", 20, UIColors.Dim);
            empty.Layout(prefH: 30);
            var list = VirtualScrollList(panel, "List", out var content);
            list.Layout(flexH: 1);
            var row = BuildInventoryRow(content, forCounter: false);

            var view = panel.gameObject.AddComponent<InventoryView>();
            Wire(view, ("titleText", title), ("emptyText", empty), ("rowTemplate", row), ("virtualScroll", list));
            return view;
        }

        private static InventoryRowView BuildInventoryRow(RectTransform content, bool forCounter)
        {
            // 名称 32 + 间距 2 + 明细 27 + 上下边距 12 = 73
            var row = Panel("RowTemplate", content, "ui_panel_sub", UIColors.Neutral.WithAlpha(0.3f)).Layout(prefH: 74);
            row.HLayout(14, Pad(12, 12, 6, 6));
            row.GetComponent<Image>().raycastTarget = true; // 悬浮提示需要接收鼠标
            var tooltip = row.gameObject.AddComponent<TooltipTrigger>();

            var icon = Rect("Icon", row).Layout(prefW: 48, prefH: 48).AddImage(null, UIColors.Primary, sliced: false);
            icon.preserveAspect = true;
            var iconEffect = AddItemIconEffect(icon);
            var texts = Rect("Texts", row).Layout(flexW: 1);
            texts.VLayout(2, Pad(0), TextAnchor.MiddleLeft);
            var name = Text(texts, "Name", "物品", 22, UIColors.Neutral);
            name.Layout(prefH: 30);
            var detail = Text(texts, "Detail", "", 18, UIColors.Dim);
            detail.Layout(prefH: 24);
            var tag = Text(row, "Tag", "", 20, UIColors.Dim, TextAlignmentOptions.MidlineRight);
            tag.enableAutoSizing = true; // 「真伪不明·会验货」这类长标签自动缩小
            tag.fontSizeMin = 12;
            tag.fontSizeMax = 20;
            tag.Layout(prefW: 110);

            // 柜台挑货行：「拿给他看」；仓库行：营业时鉴定未鉴定的物品（按钮隐藏时不占位置）
            Button select;
            TextMeshProUGUI selectLabel;
            if (forCounter)
                select = MakeButton(row, "SelectButton", "拿给他看", ButtonStyle.Outline, UIColors.Accent, 140, 48, out selectLabel, 20);
            else
                select = MakeButton(row, "SelectButton", "鉴定", ButtonStyle.Outline, UIColors.Primary, 72, 44, out selectLabel, 18);
            select.gameObject.SetActive(false);

            var view = row.gameObject.AddComponent<InventoryRowView>();
            Wire(view, ("icon", icon), ("nameText", name), ("detailText", detail), ("tagText", tag),
                ("selectButton", select), ("selectLabel", selectLabel), ("tooltip", tooltip), ("iconEffect", iconEffect));
            return view;
        }

        // ================================================================ 早上：事件弹窗

        private static IncidentView BuildIncident(RectTransform game)
        {
            // 全屏压暗并挡住点击：事件处理完之前不能进货、开门
            var root = Rect("IncidentOverlay", game).Stretch();
            root.AddImage(null, new Color(0f, 0f, 0f, 0.62f), raycast: true);

            var dialog = Panel("Dialog", root, "ui_panel_main", UIColors.Accent);
            dialog.anchorMin = dialog.anchorMax = new Vector2(0.5f, 0.5f);
            dialog.sizeDelta = new Vector2(980, 680);
            dialog.VLayout(16, Pad(56, 56, 44, 44));

            var title = Text(dialog, "Title", "事件", 38, UIColors.Accent, bold: true);
            title.Layout(prefH: 54);
            Rect("Divider", dialog).Layout(prefH: 8).AddImage(LoadSprite("ui_divider"), UIColors.Accent, sliced: false).preserveAspect = false;

            var speaker = Text(dialog, "Speaker", "说话人", 26, UIColors.Primary, bold: true);
            speaker.Layout(prefH: 38);

            // 正文本身是一个透明按钮：点一下跳过打字机效果
            var bodyRoot = Rect("Body", dialog).Layout(flexH: 1);
            bodyRoot.AddImage(null, Color.clear, raycast: true);
            var skip = bodyRoot.gameObject.AddComponent<Button>();
            skip.transition = Selectable.Transition.None;
            skip.navigation = new Navigation { mode = Navigation.Mode.None };
            var body = Text(bodyRoot, "Text", "", 28, UIColors.Neutral, TextAlignmentOptions.TopLeft);
            body.rectTransform.Stretch();
            body.enableWordWrapping = true;
            body.lineSpacing = 16;
            body.overflowMode = TextOverflowModes.Overflow;

            var outcomes = Text(dialog, "Outcomes", "", 24, UIColors.Neutral, TextAlignmentOptions.TopLeft);
            outcomes.enableWordWrapping = true;
            outcomes.overflowMode = TextOverflowModes.Overflow;
            outcomes.Layout(prefH: 90);

            var choices = Rect("Choices", dialog);
            choices.VLayout(12, Pad(0));
            var choice = MakeButton(choices, "ChoiceTemplate", "选项", ButtonStyle.Outline, UIColors.Primary, 868, 62, out _, 26);

            var footer = Rect("Footer", dialog).Layout(prefH: 64);
            footer.HLayout(0, Pad(0), TextAnchor.MiddleRight);
            Spacer(footer, horizontal: true);
            var close = MakeButton(footer, "CloseButton", "知道了", ButtonStyle.Primary, UIColors.Accent, 220, 60, out _, 28);

            var view = root.gameObject.AddComponent<IncidentView>();
            Wire(view, ("titleText", title), ("speakerText", speaker), ("bodyText", body), ("outcomeText", outcomes),
                ("choiceTemplate", choice), ("closeButton", close), ("skipArea", skip));
            root.gameObject.SetActive(false);
            return view;
        }

        // ================================================================ 悬浮提示（最上层）

        private const float TooltipWidth = 400f;

        private static TooltipView BuildTooltip(RectTransform canvas)
        {
            var layer = Rect("TooltipLayer", canvas).Stretch();

            // 轴心在左上角、锚点在画布中心：TooltipView 直接把鼠标的画布坐标赋给 anchoredPosition
            var panel = Rect("Tooltip", layer);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0f, 1f);
            panel.sizeDelta = new Vector2(TooltipWidth, 200f);
            var group = panel.gameObject.AddComponent<CanvasGroup>();
            panel.VLayout(8, Pad(20, 20, 16, 18));
            var fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // 素材自带深色底 + 白描边，整体染成青色 → 青色描边 + 深青底
            panel.AddImage(LoadSprite("ui_panel_tooltip"), UIColors.Primary);

            var header = Rect("Header", panel).Layout(prefH: 68); // 标题 38 + 间距 2 + 副标题 27
            header.HLayout(14, Pad(0), TextAnchor.MiddleLeft);
            var icon = Rect("Icon", header).Layout(prefW: 56, prefH: 56).AddImage(null, Color.white, sliced: false);
            icon.preserveAspect = true;
            var titles = Rect("Titles", header).Layout(flexW: 1);
            titles.VLayout(2, Pad(0), TextAnchor.MiddleLeft);
            var title = Text(titles, "Title", "物品名", 26, UIColors.Primary, bold: true);
            title.Layout(prefH: 32);
            var subtitle = Text(titles, "Subtitle", "", 18, UIColors.Dim);
            subtitle.Layout(prefH: 24);
            subtitle.richText = true;

            Rect("Divider", panel).Layout(prefH: 2).AddImage(LoadSprite("ui_divider"), UIColors.Primary.WithAlpha(0.35f));

            var body = Text(panel, "Body", "", 20, UIColors.Neutral, TextAlignmentOptions.TopLeft);
            body.enableWordWrapping = true;
            body.overflowMode = TextOverflowModes.Overflow;
            body.lineSpacing = 18;
            body.richText = true;

            var footer = Text(panel, "Footer", "", 17, UIColors.Dim, TextAlignmentOptions.TopLeft);
            footer.enableWordWrapping = true;
            footer.overflowMode = TextOverflowModes.Overflow;

            var view = layer.gameObject.AddComponent<TooltipView>();
            Wire(view, ("panel", panel), ("group", group), ("icon", icon), ("titleText", title),
                ("subtitleText", subtitle), ("bodyText", body), ("footerText", footer));
            return view;
        }

        private static LogView BuildLog(RectTransform side)
        {
            var panel = Panel("LogPanel", side, "ui_panel_sub", UIColors.Neutral).Layout(prefH: 1, flexH: 0.38f);
            panel.VLayout(6, Pad(24, 24, 18, 18));

            Text(panel, "Title", "日志（滚轮可以往回翻）", 22, UIColors.Dim).Layout(prefH: 30);
            var list = VirtualScrollList(panel, "List", out var content);
            list.Layout(flexH: 1);
            // 每行一个文字，高度由 LogView 按内容测量（长句会换行）
            var line = Text(content, "LineTemplate", "", 19, UIColors.Neutral, TextAlignmentOptions.TopLeft);
            line.enableWordWrapping = true;
            line.overflowMode = TextOverflowModes.Overflow;

            var view = panel.gameObject.AddComponent<LogView>();
            Wire(view, ("scroll", list), ("lineTemplate", line));
            return view;
        }
    }
}
