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

            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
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
            var menu = BuildMainMenu(canvas); // 盖在对局界面之上
            BuildTooltip(canvas); // 最后创建 = 渲染在最上层

            var uiRoot = go.AddComponent<GameUIRoot>();
            Wire(uiRoot, ("mainMenu", menu), ("gameRoot", game.gameObject),
                ("hud", hud), ("market", market), ("counter", counter), ("report", report),
                ("inventory", inventory), ("log", log));

            var so = new SerializedObject(uiRoot);
            var icons = so.FindProperty("categoryIcons");
            string[] names = { "icon_cat_supplies", "icon_cat_weapon", "icon_cat_tech", "icon_cat_medical", "icon_cat_relic" };
            icons.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++) icons.GetArrayElementAtIndex(i).objectReferenceValue = LoadSprite(names[i]);
            so.ApplyModifiedPropertiesWithoutUndo();

            var sound = go.AddComponent<UISound>();
            Wire(sound, ("hover", LoadClip("sfx_ui_hover")), ("press", LoadClip("sfx_ui_press")),
                ("release", LoadClip("sfx_ui_release")), ("deny", LoadClip("sfx_ui_deny")),
                ("moneyUp", LoadClip("sfx_money_up")), ("moneyDown", LoadClip("sfx_money_down")));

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
            Rect("Icon", time).Layout(prefW: 36, prefH: 36).AddImage(LoadSprite("icon_time"), UIColors.Neutral, sliced: false);
            var barBg = Panel("Bar", time, "ui_progress_bg", UIColors.Neutral).Layout(prefW: 200, prefH: 22);
            var fill = Rect("Fill", barBg).Stretch();
            fill.AddImage(LoadSprite("ui_progress_fill"), UIColors.Primary);
            var timeText = Text(time, "Text", "剩余 480 分钟", 22, UIColors.Neutral);
            timeText.Layout(prefW: 160);

            Spacer(bar, horizontal: true);

            Rect("MoneyIcon", bar).Layout(prefW: 46, prefH: 46).AddImage(LoadSprite("icon_money"), UIColors.Accent, sliced: false);
            var money = Text(bar, "Money", "1,000", 40, UIColors.Accent, bold: true);
            money.Layout(prefW: 150);
            var goal = Text(bar, "Goal", "目标 2000", 22, UIColors.Dim);
            goal.Layout(prefW: 120);
            var rent = Text(bar, "Rent", "房租 100/天", 22, UIColors.Dim);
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
            Text(mainGroup, "Subtitle", "倒卖 · 鉴定 · 砍价，在边境活下去", 28, UIColors.Dim, TextAlignmentOptions.Center).Layout(prefH: 40);
            Rect("Divider", mainGroup).Layout(prefH: 8).AddImage(LoadSprite("ui_divider"), UIColors.Accent, sliced: false).preserveAspect = false;
            Rect("Gap", mainGroup).Layout(prefH: 40);

            var newGame = MakeButton(mainGroup, "NewGameButton", "开始新游戏", ButtonStyle.Primary, UIColors.Primary, 640, 84, out _, 34);
            var load = MakeButton(mainGroup, "LoadButton", "加载存档", ButtonStyle.Outline, UIColors.Primary, 640, 84, out var loadLabel, 32);
            var quit = MakeButton(mainGroup, "QuitButton", "退出游戏", ButtonStyle.Outline, UIColors.Danger, 640, 84, out _, 32);
            var message = Text(mainGroup, "Message", "每天打烊后自动存档", 22, UIColors.Dim, TextAlignmentOptions.Center);
            message.Layout(prefH: 40);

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

            var view = root.gameObject.AddComponent<MainMenuView>();
            Wire(view, ("mainGroup", mainGroup.gameObject), ("newGameButton", newGame), ("loadButton", load),
                ("loadLabel", loadLabel), ("quitButton", quit), ("messageText", message),
                ("loadGroup", loadGroup.gameObject), ("rowTemplate", row), ("emptyText", empty),
                ("loadMessageText", loadMessage), ("backButton", back));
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

            ScrollList(screen, "List", out var content).Layout(flexH: 1);
            var row = BuildMarketRow(content);

            var footer = Rect("Footer", screen).Layout(prefH: 64);
            footer.HLayout(16, Pad(0), TextAnchor.MiddleRight);
            Spacer(footer, horizontal: true);
            var open = MakeButton(footer, "OpenShopButton", "开门营业", ButtonStyle.Primary, UIColors.Primary, 260, 60, out _, 28);

            var view = screen.gameObject.AddComponent<MarketView>();
            Wire(view, ("rowTemplate", row), ("hintText", hint), ("openShopButton", open));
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
            var head = Rect("Head", seller).Layout(prefH: 110);
            head.HLayout(20, Pad(0));
            var itemIcon = Rect("ItemIcon", head).Layout(prefW: 100, prefH: 100).AddImage(null, UIColors.Primary, sliced: false);
            itemIcon.preserveAspect = true;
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
            var appraise = MakeButton(sellerButtons, "AppraiseButton", "鉴定（30 分钟）", ButtonStyle.Outline, UIColors.Primary, 240, 54, out var appraiseLabel, 22);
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
                ("sellerGroup", seller.gameObject), ("itemIcon", itemIcon), ("itemNameText", itemName), ("itemInfoText", itemInfo),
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
            var body = Text(screen, "Body", "", 28, UIColors.Neutral, TextAlignmentOptions.TopLeft);
            body.enableWordWrapping = true;
            body.lineSpacing = 20;
            body.overflowMode = TextOverflowModes.Overflow;
            body.Layout(flexH: 1);

            var footer = Rect("Footer", screen).Layout(prefH: 64);
            footer.HLayout(16, Pad(0), TextAnchor.MiddleRight);
            Spacer(footer, horizontal: true);
            var next = MakeButton(footer, "NextButton", "进入下一天", ButtonStyle.Primary, UIColors.Accent, 260, 60, out var nextLabel, 28);

            var view = screen.gameObject.AddComponent<ReportView>();
            Wire(view, ("titleText", title), ("bodyText", body), ("nextButton", next), ("nextLabel", nextLabel));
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
            ScrollList(panel, "List", out var content, 6).Layout(flexH: 1);
            var row = BuildInventoryRow(content, forCounter: false);

            var view = panel.gameObject.AddComponent<InventoryView>();
            Wire(view, ("titleText", title), ("emptyText", empty), ("rowTemplate", row));
            return view;
        }

        private static InventoryRowView BuildInventoryRow(RectTransform content, bool forCounter)
        {
            var row = Panel("RowTemplate", content, "ui_panel_sub", UIColors.Neutral.WithAlpha(0.3f)).Layout(prefH: 68);
            row.HLayout(14, Pad(12, 12, 6, 6));
            row.GetComponent<Image>().raycastTarget = true; // 悬浮提示需要接收鼠标
            var tooltip = row.gameObject.AddComponent<TooltipTrigger>();

            var icon = Rect("Icon", row).Layout(prefW: 48, prefH: 48).AddImage(null, UIColors.Primary, sliced: false);
            icon.preserveAspect = true;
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
                ("selectButton", select), ("selectLabel", selectLabel), ("tooltip", tooltip));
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

            var header = Rect("Header", panel).Layout(prefH: 60);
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

            Text(panel, "Title", "日志", 22, UIColors.Dim).Layout(prefH: 30);
            var mask = Rect("TextMask", panel).Layout(flexH: 1);
            mask.gameObject.AddComponent<RectMask2D>();
            var text = Text(mask, "Text", "", 19, UIColors.Neutral, TextAlignmentOptions.BottomLeft);
            text.rectTransform.Stretch();
            text.enableWordWrapping = true;
            text.overflowMode = TextOverflowModes.Overflow;

            var view = panel.gameObject.AddComponent<LogView>();
            Wire(view, ("text", text));
            return view;
        }
    }
}
