#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Week 3 场景与中文 uGUI 一键装配工具（Week3DialogueUiSetup，幂等安全可重复运行）。
///
/// 执行内容：
/// 1. 遵循 create-ui 规范先备份 SampleScene.unity 至 Temp/restore/；
/// 2. 挂载 RagNpcServiceClient 与 QuestManager 运行时单例；
/// 3. 在 HUDCanvas/HUDPanel 右上角装配 QuestTrackerHUD 追踪卡片；
/// 4. 在 HUDCanvas 下装配继承 UIPanel 的 NpcDialoguePanel 完整多轮对话 + 7 要素任务卡片 +
///    可折叠 L2 Top-5 证据 & L4 四类校验抽屉，所有文字使用 NotoSansSC-Regular SDF 中文清晰字体。
/// </summary>
public static class Week3DialogueUiSetup
{
    private const string FontAssetPath = "Assets/UI/Fonts/NotoSansSC-Regular SDF.asset";

    // —— 统一视觉设计色板（Warm Voxel-Craft Frontier Journal）——
    private static readonly Color BackdropColor      = new Color(0.03f, 0.05f, 0.08f, 0.72f);
    private static readonly Color PanelBgColor       = new Color(0.08f, 0.10f, 0.14f, 0.96f);
    private static readonly Color CardBgColor        = new Color(0.12f, 0.16f, 0.22f, 0.96f);
    private static readonly Color HeaderBgColor      = new Color(0.10f, 0.14f, 0.20f, 1.00f);
    private static readonly Color InputBgColor       = new Color(0.06f, 0.08f, 0.12f, 1.00f);
    private static readonly Color AccentGold         = new Color(0.95f, 0.72f, 0.29f, 1.00f);
    private static readonly Color AccentBlue         = new Color(0.22f, 0.45f, 0.72f, 1.00f);
    private static readonly Color AccentEmerald      = new Color(0.16f, 0.62f, 0.40f, 1.00f);
    private static readonly Color SecondaryBtnColor  = new Color(0.20f, 0.26f, 0.36f, 1.00f);
    private static readonly Color DangerBtnColor     = new Color(0.58f, 0.22f, 0.24f, 1.00f);
    private static readonly Color TextPrimary        = new Color(0.95f, 0.96f, 0.98f, 1.00f);
    private static readonly Color TextSecondary      = new Color(0.64f, 0.71f, 0.80f, 1.00f);
    private static readonly Color HudCardBgColor     = new Color(0.07f, 0.10f, 0.14f, 0.84f);

    [MenuItem("Tools/GraduationDesign/Week3 一键装配对话面板与L4系统")]
    public static void SetupWeek3InActiveScene()
    {
        // 1. 保存场景恢复点（create-ui 规范）
        var scene = EditorSceneManager.GetActiveScene();
        if (!string.IsNullOrEmpty(scene.path) && File.Exists(scene.path))
        {
            Directory.CreateDirectory("Temp/restore");
            File.Copy(scene.path, Path.Combine("Temp/restore", Path.GetFileName(scene.path)), true);
        }

        TMP_FontAsset cnFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        if (cnFont == null)
        {
            Debug.LogWarning($"[Week3Setup] 未找到中文字体资产 {FontAssetPath}，将回退至 TMP 默认字体。");
        }

        // 2. 挂载 RagNpcServiceClient 与 QuestManager 到场景核心 World 对象上（幂等）
        World worldObj = Object.FindObjectOfType<World>();
        GameObject host = worldObj != null ? worldObj.gameObject : new GameObject("RagQuestSystem");
        if (host.GetComponent<RagNpcServiceClient>() == null)
            host.AddComponent<RagNpcServiceClient>();
        if (host.GetComponent<QuestManager>() == null)
            host.AddComponent<QuestManager>();

        // 3. 查找 HUDCanvas 与 HUDPanel
        Canvas hudCanvas = FindCanvasByName("HUDCanvas");
        if (hudCanvas == null)
        {
            Debug.LogError("[Week3Setup] 场景中未找到 HUDCanvas，终止装配！");
            return;
        }

        // 4. 装配右上角 QuestTrackerHUD（挂在 HUDPanel 下）
        Transform hudPanelTf = hudCanvas.transform.Find("HUDPanel");
        if (hudPanelTf != null)
        {
            BuildQuestTrackerHud(hudPanelTf, cnFont);
        }

        // 5. 装配多轮中文对话与动态任务面板 NpcDialoguePanel（挂在 HUDCanvas 下，与 HUDPanel 同级）
        BuildNpcDialoguePanel(hudCanvas.transform, cnFont);

        EditorUtility.SetDirty(hudCanvas.gameObject);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Week3Setup] Week 3 L4 客户端、QuestManager、QuestTrackerHUD 与 NpcDialoguePanel 全部装配并保存成功！");
    }

    /// <summary>按名称查找场景 Canvas。</summary>
    private static Canvas FindCanvasByName(string name)
    {
        Canvas[] all = Object.FindObjectsOfType<Canvas>(true);
        foreach (Canvas c in all)
            if (c.name == name) return c;
        return all.Length > 0 ? all[0] : null;
    }

    /// <summary>在 HUDPanel 右上角构建常驻任务追踪与玩家状态卡片（安全边距 24px）。</summary>
    private static void BuildQuestTrackerHud(Transform hudPanelTf, TMP_FontAsset cnFont)
    {
        Transform old = hudPanelTf.Find("QuestTrackerHUD");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        GameObject root = CreateUiPanel("QuestTrackerHUD", hudPanelTf, HudCardBgColor, false);
        RectTransform rt = root.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-24f, -24f);
        rt.sizeDelta = new Vector2(440f, 128f);

        AddOutline(root, new Color(0.95f, 0.72f, 0.29f, 0.55f), 1.5f);

        var vlg = root.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
        vlg.padding = new RectOffset(16, 16, 12, 12);
        vlg.spacing = 6f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        // 仅在带 LayoutGroup 的根节点上挂载 ContentSizeFitter，令卡片紧贴内容高度零留白浪费
        var csf = root.AddComponent<UnityEngine.UI.ContentSizeFitter>();
        csf.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

        TMP_Text header = CreateTmpText("StatusHeader", root.transform, cnFont, 16f, TextPrimary, TextAlignmentOptions.Left, false);
        header.text = "<b><color=#F2B84B>Lv.1</color></b> (EXP 0) | 翠绿平原 | 已完 0";
        SetLayoutElement(header.gameObject, minH: 24f, prefH: 24f);

        GameObject divider = CreateUiPanel("Divider", root.transform, new Color(0.95f, 0.72f, 0.29f, 0.35f), false);
        SetLayoutElement(divider, minH: 2f, prefH: 2f);

        TMP_Text body = CreateTmpText("QuestListText", root.transform, cnFont, 15f, TextPrimary, TextAlignmentOptions.TopLeft, false);
        body.text = "暂无追踪中的动态任务，走近村庄 NPC 按 [F] 对话。";

        TMP_Text toast = CreateTmpText("ToastText", root.transform, cnFont, 15f, AccentGold, TextAlignmentOptions.Left, false);
        toast.text = "";
        toast.gameObject.SetActive(false);

        TMP_Text hint = CreateTmpText("InteractHintText", root.transform, cnFont, 13f, TextSecondary, TextAlignmentOptions.Right, false);
        hint.text = "[F] 对准 NPC 对话  ·  [E] 背包  ·  [ESC] 暂停";

        QuestTrackerHUD tracker = root.AddComponent<QuestTrackerHUD>();
        tracker.ConfigureReferences(header, body, toast);
    }

    /// <summary>在 HUDCanvas 下构建完整 1560×880 中文多轮对话与可解释性任务面板。</summary>
    private static void BuildNpcDialoguePanel(Transform canvasTf, TMP_FontAsset cnFont)
    {
        Transform old = canvasTf.Find("NpcDialoguePanel");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        // 根节点：全屏半透明遮罩（挂 NpcDialoguePanel : UIPanel）
        GameObject backdrop = CreateUiPanel("NpcDialoguePanel", canvasTf, BackdropColor, true);
        StretchFull(backdrop.GetComponent<RectTransform>());

        // 主窗口卡片（1580 × 890，占 1920×1080 约 82% 视野，留足排版呼吸空间）
        GameObject window = CreateUiPanel("DialogueWindow", backdrop.transform, PanelBgColor, true);
        RectTransform winRt = window.GetComponent<RectTransform>();
        winRt.anchorMin = new Vector2(0.5f, 0.5f);
        winRt.anchorMax = new Vector2(0.5f, 0.5f);
        winRt.pivot = new Vector2(0.5f, 0.5f);
        winRt.anchoredPosition = Vector2.zero;
        winRt.sizeDelta = new Vector2(1580f, 890f);
        AddOutline(window, new Color(0.95f, 0.72f, 0.29f, 0.45f), 2f);

        var rootVlg = window.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
        rootVlg.padding = new RectOffset(24, 24, 20, 20);
        rootVlg.spacing = 14f;
        rootVlg.childControlWidth = true;
        rootVlg.childControlHeight = true;
        rootVlg.childForceExpandWidth = true;
        rootVlg.childForceExpandHeight = false;

        // ==================== 1. 顶栏（70px） ====================
        GameObject topBar = CreateUiPanel("TopHeaderBar", window.transform, HeaderBgColor, false);
        SetLayoutElement(topBar, minH: 68f, prefH: 68f);
        var topHlg = topBar.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        topHlg.padding = new RectOffset(18, 14, 10, 10);
        topHlg.spacing = 14f;
        topHlg.childAlignment = TextAnchor.MiddleLeft;
        topHlg.childControlWidth = true;
        topHlg.childControlHeight = true;
        topHlg.childForceExpandWidth = false;
        topHlg.childForceExpandHeight = true;

        TMP_Text npcTitle = CreateTmpText("NpcTitleText", topBar.transform, cnFont, 26f, TextPrimary, TextAlignmentOptions.MidlineLeft, false);
        npcTitle.text = "<b>村长·林恩</b> · 新手营地统筹者";
        SetLayoutElement(npcTitle.gameObject, minW: 340f, prefW: 380f);

        TMP_Text statePill = CreateTmpText("PlayerStatePill", topBar.transform, cnFont, 16f, TextPrimary, TextAlignmentOptions.MidlineLeft, false);
        statePill.text = "L1实时状态  Lv.1 · 翠绿平原 · 工具T0 · 已完0项";
        SetLayoutElement(statePill.gameObject, minW: 380f, flexW: 1f);

        TMP_Text sessionMeta = CreateTmpText("SessionMetaText", topBar.transform, cnFont, 15f, TextSecondary, TextAlignmentOptions.MidlineRight, false);
        sessionMeta.text = "新会话就绪";
        SetLayoutElement(sessionMeta.gameObject, minW: 250f, prefW: 290f);

        var (btnNewSession, _) = CreateButton("NewSessionButton", topBar.transform, "新会话", SecondaryBtnColor, cnFont, 16f, TextPrimary);
        SetLayoutElement(btnNewSession.gameObject, minW: 96f, prefW: 96f);

        var (btnClose, _) = CreateButton("CloseButton", topBar.transform, "关闭 ESC", DangerBtnColor, cnFont, 16f, TextPrimary);
        SetLayoutElement(btnClose.gameObject, minW: 112f, prefW: 112f);

        // ==================== 2. 主内容双栏区（左 56% 对话 / 右 44% 任务与可解释性） ====================
        GameObject bodyRow = new GameObject("MainContentRow", typeof(RectTransform));
        bodyRow.transform.SetParent(window.transform, false);
        SetLayoutElement(bodyRow, minH: 740f, flexH: 1f);

        var bodyHlg = bodyRow.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        bodyHlg.spacing = 18f;
        bodyHlg.childControlWidth = true;
        bodyHlg.childControlHeight = true;
        bodyHlg.childForceExpandWidth = false;
        bodyHlg.childForceExpandHeight = true;

        // ---------- 左栏：多轮历史聊天区 + 快捷意图 + 输入框 ----------
        GameObject leftCol = CreateUiPanel("LeftDialogueColumn", bodyRow.transform, CardBgColor, false);
        SetLayoutElement(leftCol, minW: 830f, prefW: 850f, flexW: 0.56f);
        var leftVlg = leftCol.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
        leftVlg.padding = new RectOffset(16, 16, 16, 16);
        leftVlg.spacing = 12f;
        leftVlg.childControlWidth = true;
        leftVlg.childControlHeight = true;
        leftVlg.childForceExpandWidth = true;
        leftVlg.childForceExpandHeight = false;

        TMP_Text chatSectionLabel = CreateTmpText("ChatSectionLabel", leftCol.transform, cnFont, 18f, AccentGold, TextAlignmentOptions.Left, false);
        chatSectionLabel.text = "<b>多轮对话记录（支持 ≥5 轮上下文记忆）</b>";
        SetLayoutElement(chatSectionLabel.gameObject, minH: 26f, prefH: 26f);

        // ScrollRect（严格遵循 ugui-skill：Content 挂 ContentSizeFitter，子元素不挂）
        var (chatScroll, chatText) = CreateScrollableTextArea("ChatScrollView", leftCol.transform, cnFont, 18f, InputBgColor);
        SetLayoutElement(chatScroll.gameObject, minH: 480f, flexH: 1f);

        // 3 个快捷意图按钮行
        GameObject quickRow = new GameObject("QuickIntentRow", typeof(RectTransform));
        quickRow.transform.SetParent(leftCol.transform, false);
        SetLayoutElement(quickRow, minH: 44f, prefH: 44f);
        var quickHlg = quickRow.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        quickHlg.spacing = 10f;
        quickHlg.childControlWidth = true;
        quickHlg.childControlHeight = true;
        quickHlg.childForceExpandWidth = true;
        quickHlg.childForceExpandHeight = true;

        var (btnQuickQuest, _) = CreateButton("QuickQuestButton", quickRow.transform, "★ 推荐适合我的任务", AccentBlue, cnFont, 16f, TextPrimary);
        var (btnQuickBiome, _) = CreateButton("QuickBiomeButton", quickRow.transform, "聊聊附近群系与资源", SecondaryBtnColor, cnFont, 16f, TextPrimary);
        var (btnQuickGear, _)  = CreateButton("QuickGearButton",  quickRow.transform, "查看我的装备建议",   SecondaryBtnColor, cnFont, 16f, TextPrimary);

        // 底部中文输入与双发送按钮行
        GameObject inputRow = new GameObject("InputBarRow", typeof(RectTransform));
        inputRow.transform.SetParent(leftCol.transform, false);
        SetLayoutElement(inputRow, minH: 52f, prefH: 52f);
        var inputHlg = inputRow.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        inputHlg.spacing = 10f;
        inputHlg.childControlWidth = true;
        inputHlg.childControlHeight = true;
        inputHlg.childForceExpandWidth = false;
        inputHlg.childForceExpandHeight = true;

        TMP_InputField inputField = CreateTmpInputField("PlayerInputField", inputRow.transform, cnFont, "输入想对 NPC 说的话（按回车发送并请求任务）...");
        SetLayoutElement(inputField.gameObject, minW: 420f, flexW: 1f);

        var (btnSendQuest, _) = CreateButton("SendQuestButton", inputRow.transform, "发送并派任务", AccentGold, cnFont, 16f, new Color(0.08f, 0.10f, 0.14f, 1f));
        SetLayoutElement(btnSendQuest.gameObject, minW: 145f, prefW: 145f);

        var (btnSendChat, _) = CreateButton("SendChatOnlyButton", inputRow.transform, "仅对话", SecondaryBtnColor, cnFont, 16f, TextPrimary);
        SetLayoutElement(btnSendChat.gameObject, minW: 92f, prefW: 92f);

        // ---------- 右栏：7 要素动态任务卡片 + 操作按钮 + 可折叠 RAG/L4 可解释性抽屉 ----------
        GameObject rightCol = CreateUiPanel("RightQuestColumn", bodyRow.transform, CardBgColor, false);
        SetLayoutElement(rightCol, minW: 620f, prefW: 660f, flexW: 0.44f);
        var rightVlg = rightCol.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
        rightVlg.padding = new RectOffset(16, 16, 16, 16);
        rightVlg.spacing = 12f;
        rightVlg.childControlWidth = true;
        rightVlg.childControlHeight = true;
        rightVlg.childForceExpandWidth = true;
        rightVlg.childForceExpandHeight = false;

        TMP_Text questHeader = CreateTmpText("QuestHeaderText", rightCol.transform, cnFont, 21f, AccentGold, TextAlignmentOptions.Left, false);
        questHeader.text = "<b>动态任务详情卡片</b>";
        SetLayoutElement(questHeader.gameObject, minH: 30f, prefH: 32f);

        // 任务 7 要素滚动展示区
        var (questScroll, questBody) = CreateScrollableTextArea("QuestDetailScroll", rightCol.transform, cnFont, 17f, InputBgColor);
        SetLayoutElement(questScroll.gameObject, minH: 250f, prefH: 290f, flexH: 0.55f);

        // 接取 & 交付操作行
        GameObject actionRow = new GameObject("QuestActionRow", typeof(RectTransform));
        actionRow.transform.SetParent(rightCol.transform, false);
        SetLayoutElement(actionRow, minH: 48f, prefH: 48f);
        var actHlg = actionRow.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        actHlg.spacing = 12f;
        actHlg.childControlWidth = true;
        actHlg.childControlHeight = true;
        actHlg.childForceExpandWidth = true;
        actHlg.childForceExpandHeight = true;

        var (btnAccept, lblAccept) = CreateButton("AcceptQuestButton", actionRow.transform, "接取此任务", AccentBlue, cnFont, 17f, TextPrimary);
        var (btnTurnIn, lblTurnIn) = CreateButton("TurnInQuestButton", actionRow.transform, "暂无待交付任务", AccentEmerald, cnFont, 17f, TextPrimary);

        // 可折叠 RAG Top-5 证据与 L4 规则校验开关
        var (btnToggleExplain, lblToggleExplain) = CreateButton(
            "ToggleExplainButton", rightCol.transform, "▼ 收起 RAG Top-5 证据与 L4 规则校验明细", SecondaryBtnColor, cnFont, 15f, TextPrimary);
        SetLayoutElement(btnToggleExplain.gameObject, minH: 38f, prefH: 38f);

        // 可解释性抽屉正文（滚动区）
        var (explainScroll, explainText) = CreateScrollableTextArea("ExplainDrawerScroll", rightCol.transform, cnFont, 15f, InputBgColor);
        SetLayoutElement(explainScroll.gameObject, minH: 190f, prefH: 230f, flexH: 0.45f);

        // 挂载控制器并绑定全部引用
        NpcDialoguePanel panel = backdrop.AddComponent<NpcDialoguePanel>();
        panel.ConfigureReferences(
            npcTitle, statePill, sessionMeta, btnNewSession, btnClose,
            chatScroll, chatText,
            btnQuickQuest, btnQuickBiome, btnQuickGear,
            inputField, btnSendQuest, btnSendChat,
            questHeader, questBody,
            btnAccept, lblAccept, btnTurnIn, lblTurnIn,
            btnToggleExplain, lblToggleExplain,
            explainScroll.gameObject, explainText);

        // 保持场景中初始激活，确保运行时 Awake() 正常执行以注册单例并订阅 GameManager.OnStateChanged，
        // Awake() 会立刻根据初始状态（MainMenu）自动将面板隐藏
        backdrop.SetActive(true);
    }

    // ==================== uGUI 构建原子工具 ====================

    private static GameObject CreateUiPanel(string name, Transform parent, Color color, bool raycastTarget)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
        go.transform.SetParent(parent, false);
        UnityEngine.UI.Image img = go.GetComponent<UnityEngine.UI.Image>();
        img.color = color;
        img.raycastTarget = raycastTarget;
        return go;
    }

    private static TMP_Text CreateTmpText(
        string name, Transform parent, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align, bool raycastTarget)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI txt = go.GetComponent<TextMeshProUGUI>();
        if (font != null) txt.font = font;
        txt.fontSize = size;
        txt.enableAutoSizing = false;
        txt.color = color;
        txt.alignment = align;
        txt.enableWordWrapping = true;
        txt.richText = true;
        txt.raycastTarget = raycastTarget;
        return txt;
    }

    private static (UnityEngine.UI.Button button, TMP_Text label) CreateButton(
        string name, Transform parent, string labelText, Color bgColor, TMP_FontAsset font, float fontSize, Color textColor)
    {
        GameObject go = CreateUiPanel(name, parent, bgColor, true);
        UnityEngine.UI.Button btn = go.AddComponent<UnityEngine.UI.Button>();
        UnityEngine.UI.Image img = go.GetComponent<UnityEngine.UI.Image>();
        btn.targetGraphic = img;

        // 明确的悬停/按下/禁用视觉反馈态（遵循 ui-visual-design.md）
        UnityEngine.UI.ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
        cb.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
        cb.disabledColor = new Color(0.45f, 0.48f, 0.52f, 0.55f);
        cb.fadeDuration = 0.12f;
        btn.colors = cb;

        TMP_Text lbl = CreateTmpText("Label", go.transform, font, fontSize, textColor, TextAlignmentOptions.Center, false);
        lbl.text = $"<b>{labelText}</b>";
        StretchFull(lbl.rectTransform, 6f);
        return (btn, lbl);
    }

    private static (UnityEngine.UI.ScrollRect scroll, TMP_Text bodyText) CreateScrollableTextArea(
        string name, Transform parent, TMP_FontAsset font, float fontSize, Color bgColor)
    {
        GameObject scrollGo = CreateUiPanel(name, parent, bgColor, true);
        UnityEngine.UI.ScrollRect scroll = scrollGo.AddComponent<UnityEngine.UI.ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 28f;

        GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(UnityEngine.UI.RectMask2D));
        viewport.transform.SetParent(scrollGo.transform, false);
        RectTransform vpRt = viewport.GetComponent<RectTransform>();
        StretchFull(vpRt, 12f);

        GameObject content = new GameObject("Content", typeof(RectTransform));
        content.transform.SetParent(viewport.transform, false);
        RectTransform contentRt = content.GetComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0f, 1f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.pivot = new Vector2(0.5f, 1f);
        contentRt.anchoredPosition = Vector2.zero;
        contentRt.sizeDelta = new Vector2(0f, 40f);

        var cVlg = content.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
        cVlg.childControlWidth = true;
        cVlg.childControlHeight = true;
        cVlg.childForceExpandWidth = true;
        cVlg.childForceExpandHeight = false;

        // ContentSizeFitter 仅挂于带 LayoutGroup 的 Content 上（绝不挂在子 TMP_Text 上）
        var csf = content.AddComponent<UnityEngine.UI.ContentSizeFitter>();
        csf.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

        TMP_Text body = CreateTmpText("BodyText", content.transform, font, fontSize, TextPrimary, TextAlignmentOptions.TopLeft, false);
        body.text = "";

        scroll.viewport = vpRt;
        scroll.content = contentRt;
        return (scroll, body);
    }

    private static TMP_InputField CreateTmpInputField(
        string name, Transform parent, TMP_FontAsset font, string placeholderText)
    {
        GameObject go = CreateUiPanel(name, parent, InputBgColor, true);
        AddOutline(go, new Color(0.32f, 0.42f, 0.56f, 0.85f), 1.5f);

        GameObject textArea = new GameObject("TextArea", typeof(RectTransform), typeof(UnityEngine.UI.RectMask2D));
        textArea.transform.SetParent(go.transform, false);
        RectTransform areaRt = textArea.GetComponent<RectTransform>();
        StretchFull(areaRt, 12f);

        TMP_Text placeholder = CreateTmpText("Placeholder", textArea.transform, font, 17f, TextSecondary, TextAlignmentOptions.MidlineLeft, false);
        placeholder.text = placeholderText;
        StretchFull(placeholder.rectTransform);

        TMP_Text textComp = CreateTmpText("Text", textArea.transform, font, 17f, TextPrimary, TextAlignmentOptions.MidlineLeft, false);
        textComp.text = "";
        StretchFull(textComp.rectTransform);

        TMP_InputField input = go.AddComponent<TMP_InputField>();
        input.textViewport = areaRt;
        input.textComponent = textComp;
        input.placeholder = placeholder;
        input.fontAsset = font;
        input.pointSize = 17f;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.caretColor = AccentGold;
        input.selectionColor = new Color(0.95f, 0.72f, 0.29f, 0.30f);
        return input;
    }

    private static void AddOutline(GameObject go, Color color, float dist)
    {
        UnityEngine.UI.Outline ol = go.AddComponent<UnityEngine.UI.Outline>();
        ol.effectColor = color;
        ol.effectDistance = new Vector2(dist, -dist);
    }

    private static void StretchFull(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    private static void SetLayoutElement(
        GameObject go, float minW = -1f, float prefW = -1f, float flexW = -1f,
        float minH = -1f, float prefH = -1f, float flexH = -1f)
    {
        UnityEngine.UI.LayoutElement le = go.GetComponent<UnityEngine.UI.LayoutElement>();
        if (le == null) le = go.AddComponent<UnityEngine.UI.LayoutElement>();
        if (minW >= 0f) le.minWidth = minW;
        if (prefW >= 0f) le.preferredWidth = prefW;
        if (flexW >= 0f) le.flexibleWidth = flexW;
        if (minH >= 0f) le.minHeight = minH;
        if (prefH >= 0f) le.preferredHeight = prefH;
        if (flexH >= 0f) le.flexibleHeight = flexH;
    }
}
#endif
