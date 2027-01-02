using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// 体素世界 NPC 多轮中文对话、动态任务卡片与可解释性证据面板（NpcDialoguePanel，W3D4 核心 UI）。
///
/// 架构与视觉设计严格对齐项目规范：
/// 1. 继承 UIPanel 并自动订阅 GameManager.OnStateChanged，仅在 GameState.Dialogue 下显示；
/// 2. 所有文本统一使用项目中文 SDF 字体（NotoSansSC-Regular SDF），关闭 AutoSize；
/// 3. 左侧完整保留每个 NPC 独立的 ≥5 轮滚动历史聊天记录、3 枚快捷意图按钮与中文输入框；
/// 4. 右侧完整呈现任务书要求的全部 7 项动态任务要素（目标/对象/数量/地点/难度/奖励/生成理由）
///    及一键【接取任务 / 交付领奖】按钮，并提供可折叠的【L2 Top-5 知识证据 & L4 四类规则校验明细】抽屉。
/// </summary>
public class NpcDialoguePanel : UIPanel
{
    public static NpcDialoguePanel Instance { get; private set; }

    [Header("顶栏组件引用")]
    [SerializeField] private TMP_Text npcTitleText;
    [SerializeField] private TMP_Text playerStatePillText;
    [SerializeField] private TMP_Text sessionMetaText;
    [SerializeField] private UnityEngine.UI.Button newSessionButton;
    [SerializeField] private UnityEngine.UI.Button closeButton;

    [Header("左侧多轮聊天区引用")]
    [SerializeField] private UnityEngine.UI.ScrollRect chatScrollRect;
    [SerializeField] private TMP_Text chatHistoryText;
    [SerializeField] private UnityEngine.UI.Button quickQuestButton;
    [SerializeField] private UnityEngine.UI.Button quickBiomeButton;
    [SerializeField] private UnityEngine.UI.Button quickGearButton;
    [SerializeField] private TMP_InputField playerInputField;
    [SerializeField] private UnityEngine.UI.Button sendQuestButton;
    [SerializeField] private UnityEngine.UI.Button sendChatOnlyButton;

    [Header("右侧动态任务卡片与可解释性抽屉引用")]
    [SerializeField] private TMP_Text questHeaderText;
    [SerializeField] private TMP_Text questBodyText;
    [SerializeField] private UnityEngine.UI.Button acceptQuestButton;
    [SerializeField] private TMP_Text acceptQuestButtonLabel;
    [SerializeField] private UnityEngine.UI.Button turnInQuestButton;
    [SerializeField] private TMP_Text turnInQuestButtonLabel;
    [SerializeField] private UnityEngine.UI.Button toggleExplainButton;
    [SerializeField] private TMP_Text toggleExplainButtonLabel;
    [SerializeField] private GameObject explainDrawerRoot;
    [SerializeField] private TMP_Text explainBodyText;

    [Header("音效占位钩子（可选拖入 UI 点击音效）")]
    [SerializeField] private AudioClip clickSfx;

    private static readonly Dictionary<string, string> BiomeNames = new Dictionary<string, string>
    {
        { "bio_plains", "翠绿平原" },
        { "bio_forest", "橡木森林" },
        { "bio_rocky_hills", "裸岩山地" },
        { "bio_sandy_arid", "荒漠沙地" }
    };

    private readonly Dictionary<string, List<string>> chatLogByNpc = new Dictionary<string, List<string>>();
    private readonly Dictionary<string, RagTurnOutcome> lastOutcomeByNpc = new Dictionary<string, RagTurnOutcome>();

    private NpcInteractable currentNpc;
    private string currentNpcId = "npc_chief";
    private string currentNpcName = "村长·林恩";
    private string currentNpcRole = "新手营地统筹者";
    private bool explainExpanded = true;
    private bool waitingResponse;

    /// <summary>当前正在对话的 NPC ID。</summary>
    public string CurrentNpcId => currentNpcId;

    /// <summary>当前是否正在等待服务端/降级响应。</summary>
    public bool IsWaitingResponse => waitingResponse;

    protected override bool ShouldShow(GameManager.GameState state)
    {
        return state == GameManager.GameState.Dialogue;
    }

    protected override void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        WireButtonEvents();
        base.Awake();
    }

    /// <summary>供编辑器脚本自动注入全部 uGUI 节点引用。</summary>
    public void ConfigureReferences(
        TMP_Text npcTitle,
        TMP_Text statePill,
        TMP_Text sessionMeta,
        UnityEngine.UI.Button btnNewSession,
        UnityEngine.UI.Button btnClose,
        UnityEngine.UI.ScrollRect scrollRect,
        TMP_Text chatText,
        UnityEngine.UI.Button btnQuickQuest,
        UnityEngine.UI.Button btnQuickBiome,
        UnityEngine.UI.Button btnQuickGear,
        TMP_InputField inputField,
        UnityEngine.UI.Button btnSendQuest,
        UnityEngine.UI.Button btnSendChat,
        TMP_Text qHeader,
        TMP_Text qBody,
        UnityEngine.UI.Button btnAccept,
        TMP_Text lblAccept,
        UnityEngine.UI.Button btnTurnIn,
        TMP_Text lblTurnIn,
        UnityEngine.UI.Button btnToggleExplain,
        TMP_Text lblToggleExplain,
        GameObject explainRoot,
        TMP_Text explainText)
    {
        npcTitleText = npcTitle;
        playerStatePillText = statePill;
        sessionMetaText = sessionMeta;
        newSessionButton = btnNewSession;
        closeButton = btnClose;
        chatScrollRect = scrollRect;
        chatHistoryText = chatText;
        quickQuestButton = btnQuickQuest;
        quickBiomeButton = btnQuickBiome;
        quickGearButton = btnQuickGear;
        playerInputField = inputField;
        sendQuestButton = btnSendQuest;
        sendChatOnlyButton = btnSendChat;
        questHeaderText = qHeader;
        questBodyText = qBody;
        acceptQuestButton = btnAccept;
        acceptQuestButtonLabel = lblAccept;
        turnInQuestButton = btnTurnIn;
        turnInQuestButtonLabel = lblTurnIn;
        toggleExplainButton = btnToggleExplain;
        toggleExplainButtonLabel = lblToggleExplain;
        explainDrawerRoot = explainRoot;
        explainBodyText = explainText;
    }

    /// <summary>打开面板并绑定目标 3D NPC（由 NpcInteractionController 按 F 键触发）。</summary>
    public void OpenForNpc(NpcInteractable npc)
    {
        currentNpc = npc;
        if (npc != null && npc.Profile != null)
        {
            currentNpcId = npc.NpcId;
            currentNpcName = npc.DisplayName;
            currentNpcRole = npc.Profile.roleTitle;
        }
        else
        {
            currentNpcId = "npc_chief";
            currentNpcName = "村长·林恩";
            currentNpcRole = "新手营地统筹者";
        }

        if (GameManager.Instance != null)
            GameManager.Instance.OpenDialogue();
        else
            gameObject.SetActive(true);

        EnsureNpcGreetingLine();
        RefreshAllViews();

        // 打开面板时异步轻探测后端在线状态，便于玩家直观辨别当前为云端 DeepSeek 还是本地 L4 离线降级
        if (RagNpcServiceClient.Instance != null)
        {
            RagNpcServiceClient.Instance.ProbeBackendHealth((_, __) => RefreshHeaderView());
        }
    }

    /// <summary>关闭对话面板并返回第一人称游戏状态。</summary>
    public void CloseDialoguePanel()
    {
        PlayUiClickFeedback();
        if (GameManager.Instance != null)
            GameManager.Instance.CloseDialogue();
        else
            gameObject.SetActive(false);
    }

    /// <summary>发起一轮对话/任务请求（可供按钮点击与自动化验收脚本共同调用）。</summary>
    public void SubmitPlayerMessage(string message, bool requestQuest, string debugMockMode = null)
    {
        if (waitingResponse) return;
        string trimmed = string.IsNullOrWhiteSpace(message)
            ? (requestQuest ? "请结合我当前状态派发一个合适的任务。" : "聊聊附近群系和资源吧。")
            : message.Trim();

        if (playerInputField != null)
            playerInputField.text = "";

        AppendChatLine(currentNpcId, $"<color=#7DD3FC><b>【你】</b></color> {trimmed}");
        AppendChatLine(currentNpcId, "<color=#94A3B8><i>（正在采集 L1 状态并请求 RAG 检索与生成，请稍候…）</i></color>");

        waitingResponse = true;
        SetInteractiveButtonsEnabled(false);
        RefreshChatView();

        RagNpcServiceClient client = RagNpcServiceClient.Instance;
        if (client == null)
        {
            client = FindObjectOfType<RagNpcServiceClient>();
        }
        if (client == null)
        {
            // 极端兜底：即便场景未挂客户端也直接走本地 ≤200ms 模板降级而不崩溃（满足模块解耦指标）
            PlayerStateSnapshot snap = PlayerStateCollector.Instance != null
                ? PlayerStateCollector.Instance.RefreshAndGetSnapshot(out _)
                : new PlayerStateSnapshot();
            FallbackGenerationResult fb = QuestFallbackGenerator.Generate(
                currentNpcId, snap, "客户端未挂载 RagNpcServiceClient", GameContentRegistry.Instance);
            HandleTurnCompleted(new RagTurnOutcome
            {
                npcId = currentNpcId,
                npcName = fb.npcName,
                turnIndex = 1,
                replyText = fb.replyText,
                hasQuest = requestQuest && fb.quest != null,
                quest = requestQuest ? fb.quest : null,
                finalValidation = fb.validation,
                usedFallback = true,
                fallbackReason = fb.fallbackReason,
                fallbackCostMs = fb.fallbackCostMs,
                totalMs = fb.fallbackCostMs,
                llmProvider = "local_fallback",
                modelName = "template_v1"
            });
            return;
        }

        client.SendTurn(currentNpcId, trimmed, requestQuest, HandleTurnCompleted, debugMockMode);
    }

    /// <summary>切换底部“Top-5 知识证据与 L4 四类规则校验明细”可解释性抽屉展开状态。</summary>
    public void ToggleExplainDrawer()
    {
        PlayUiClickFeedback();
        explainExpanded = !explainExpanded;
        RefreshExplainDrawer();
    }

    /// <summary>接收单轮 RAG + LLM + L4 闭环结果，更新多轮聊天、任务卡片与可解释性明细。</summary>
    private void HandleTurnCompleted(RagTurnOutcome outcome)
    {
        waitingResponse = false;
        SetInteractiveButtonsEnabled(true);

        if (outcome == null)
        {
            RefreshAllViews();
            return;
        }

        // 移除末尾临时等待占位行
        if (chatLogByNpc.TryGetValue(outcome.npcId, out List<string> lines) && lines.Count > 0)
        {
            if (lines[lines.Count - 1].Contains("请稍候"))
                lines.RemoveAt(lines.Count - 1);
        }

        string speaker = string.IsNullOrEmpty(outcome.npcName) ? currentNpcName : outcome.npcName;
        string modeTag = outcome.usedFallback
            ? $"<color=#FBBF24>[L4降级 {outcome.fallbackCostMs:F1}ms]</color>"
            : (outcome.usedCache
                ? "<color=#38BDF8>[缓存命中]</color>"
                : $"<color=#4ADE80>[{outcome.llmProvider} · 第{outcome.turnIndex}轮]</color>");

        AppendChatLine(outcome.npcId,
            $"<color=#F2B84B><b>【{speaker}】</b></color> {modeTag}\n{outcome.replyText}");

        if (outcome.usedRetry)
        {
            string retryTag = outcome.retrySucceeded
                ? "<color=#4ADE80>[√] L4 规则校验拦截违规草案后，单次受控重试已自动修正通过。</color>"
                : "<color=#FBBF24>[!] L4 规则校验拦截后重试仍未达标，已自动切换本地安全模板降级。</color>";
            AppendChatLine(outcome.npcId, retryTag);
        }

        lastOutcomeByNpc[outcome.npcId] = outcome;
        RefreshAllViews();
    }

    /// <summary>点击【接取此任务】按钮：写入 QuestManager 并同步更新 HUD 与 L1 快照。</summary>
    public void OnAcceptQuestClicked()
    {
        PlayUiClickFeedback();
        if (!lastOutcomeByNpc.TryGetValue(currentNpcId, out RagTurnOutcome outcome)
            || outcome == null || !outcome.hasQuest || outcome.quest == null)
            return;

        if (QuestManager.Instance == null)
        {
            AppendChatLine(currentNpcId, "<color=#F87171>[系统] 场景中未挂载 QuestManager，无法接取任务。</color>");
            RefreshChatView();
            return;
        }

        bool ok = QuestManager.Instance.TryAcceptQuest(outcome.quest, outcome.usedFallback, out string msg);
        string color = ok ? "#4ADE80" : "#FBBF24";
        AppendChatLine(currentNpcId, $"<color={color}><b>[任务系统]</b> {msg}</color>");
        if (ok && QuestTrackerHUD.Instance != null)
            QuestTrackerHUD.Instance.ShowToast($"<color=#F2B84B>★ {msg}</color>", 4f);

        RefreshAllViews();
    }

    /// <summary>点击【交付任务领奖】按钮：校验进度、发奖升级并更新聊天与 HUD。</summary>
    public void OnTurnInQuestClicked()
    {
        PlayUiClickFeedback();
        if (QuestManager.Instance == null) return;

        ActiveQuestRuntime readyQuest = QuestManager.Instance.FindQuestByNpc(currentNpcId, true);
        if (readyQuest == null) return;

        bool ok = QuestManager.Instance.TryCompleteQuest(readyQuest.QuestId, out string summary);
        string color = ok ? "#4ADE80" : "#FBBF24";
        AppendChatLine(currentNpcId, $"<color={color}><b>[任务交付]</b> {summary}</color>");
        RefreshAllViews();
    }

    /// <summary>点击【新会话】按钮：清空当前 NPC 对话记录并重置后端 session_id。</summary>
    private void OnNewSessionClicked()
    {
        PlayUiClickFeedback();
        if (RagNpcServiceClient.Instance != null)
            RagNpcServiceClient.Instance.ResetSession(currentNpcId);
        chatLogByNpc.Remove(currentNpcId);
        lastOutcomeByNpc.Remove(currentNpcId);
        EnsureNpcGreetingLine();
        RefreshAllViews();

        // 打开面板时异步轻探测后端在线状态，便于玩家直观辨别当前为云端 DeepSeek 还是本地 L4 离线降级
        if (RagNpcServiceClient.Instance != null)
        {
            RagNpcServiceClient.Instance.ProbeBackendHealth((_, __) => RefreshHeaderView());
        }
    }

    /// <summary>绑定全部按钮点击与输入框回车提交事件（幂等，在 Awake 执行一次）。</summary>
    private void WireButtonEvents()
    {
        if (closeButton != null)
            closeButton.onClick.AddListener(CloseDialoguePanel);
        if (newSessionButton != null)
            newSessionButton.onClick.AddListener(OnNewSessionClicked);

        if (quickQuestButton != null)
            quickQuestButton.onClick.AddListener(() =>
            {
                PlayUiClickFeedback();
                string prompt = currentNpc != null && currentNpc.Profile != null && !string.IsNullOrEmpty(currentNpc.Profile.defaultPrompt)
                    ? currentNpc.Profile.defaultPrompt
                    : "请结合我的背包、等级和当前群系，给我派一个合适的动态任务。";
                SubmitPlayerMessage(prompt, true);
            });
        if (quickBiomeButton != null)
            quickBiomeButton.onClick.AddListener(() =>
            {
                PlayUiClickFeedback();
                SubmitPlayerMessage("介绍一下我当前所处群系的地貌特征、常见方块和适合新手收集的资源吧。", false);
            });
        if (quickGearButton != null)
            quickGearButton.onClick.AddListener(() =>
            {
                PlayUiClickFeedback();
                SubmitPlayerMessage("以我现在的等级和手头工具，下一步应该准备哪些基础装备和合成材料？", false);
            });

        if (sendQuestButton != null)
            sendQuestButton.onClick.AddListener(() =>
            {
                PlayUiClickFeedback();
                string text = playerInputField != null ? playerInputField.text : "";
                SubmitPlayerMessage(text, true);
            });
        if (sendChatOnlyButton != null)
            sendChatOnlyButton.onClick.AddListener(() =>
            {
                PlayUiClickFeedback();
                string text = playerInputField != null ? playerInputField.text : "";
                SubmitPlayerMessage(text, false);
            });
        if (playerInputField != null)
            playerInputField.onSubmit.AddListener(text =>
            {
                if (!string.IsNullOrWhiteSpace(text))
                    SubmitPlayerMessage(text, true);
            });

        if (acceptQuestButton != null)
            acceptQuestButton.onClick.AddListener(OnAcceptQuestClicked);
        if (turnInQuestButton != null)
            turnInQuestButton.onClick.AddListener(OnTurnInQuestClicked);
        if (toggleExplainButton != null)
            toggleExplainButton.onClick.AddListener(ToggleExplainDrawer);
    }

    /// <summary>同步刷新顶栏、聊天气泡、右侧任务卡片、按钮状态与可解释性抽屉。</summary>
    public void RefreshAllViews()
    {
        RefreshHeaderView();
        RefreshChatView();
        RefreshQuestCardView();
        RefreshExplainDrawer();
    }

    /// <summary>刷新顶栏 NPC 标题、实时 L1 玩家状态胶囊与会话轮次统计。</summary>
    private void RefreshHeaderView()
    {
        if (npcTitleText != null)
            npcTitleText.text = $"<b>{currentNpcName}</b>  <size=78%><color=#94A3B8>· {currentNpcRole}</color></size>";

        if (playerStatePillText != null)
        {
            PlayerStateSnapshot snap = PlayerStateCollector.Instance != null
                ? PlayerStateCollector.Instance.RefreshAndGetSnapshot(out _)
                : new PlayerStateSnapshot();
            string biomeId = snap.environment != null ? snap.environment.current_biome : "bio_plains";
            string biomeCn = BiomeNames.TryGetValue(biomeId, out string b) ? b : biomeId;
            int lvl = snap.progression != null ? snap.progression.player_level : 1;
            int tier = snap.inventory != null ? snap.inventory.equipped_tool_tier : 0;
            int done = snap.quest_state != null ? snap.quest_state.completed_count : 0;

            playerStatePillText.text =
                $"<color=#F2B84B>L1实时状态</color>  Lv.{lvl} · {biomeCn} · 工具T{tier} · 已完{done}项";
        }

        if (sessionMetaText != null)
        {
            string connBadge = "";
            if (RagNpcServiceClient.Instance != null)
            {
                string prov = RagNpcServiceClient.Instance.BackendProviderLabel;
                if (RagNpcServiceClient.Instance.IsBackendOnline)
                {
                    string cnProv = prov == "deepseek" ? "DeepSeek云端" : (prov == "mock" ? "Mock联调" : "RAG在线");
                    connBadge = $"<color=#4ADE80>[在线·{cnProv}]</color>  ";
                }
                else if (prov == "offline")
                {
                    connBadge = "<color=#FBBF24>[离线·L4降级]</color>  ";
                }
            }

            if (lastOutcomeByNpc.TryGetValue(currentNpcId, out RagTurnOutcome outcome) && outcome != null)
            {
                string src = outcome.usedFallback
                    ? $"降级 {outcome.fallbackCostMs:F1}ms"
                    : $"{outcome.totalMs:F0}ms";
                sessionMetaText.text = $"{connBadge}第<b>{outcome.turnIndex}</b>轮 · {src}";
            }
            else
            {
                sessionMetaText.text = $"{connBadge}新会话就绪 (≥5轮记忆)";
            }
        }
    }

    /// <summary>刷新左侧多轮滚动聊天正文并在下一帧布局完成后平滑置底，杜绝多轮长文本滚动滞后。</summary>
    private void RefreshChatView()
    {
        if (chatHistoryText == null) return;
        if (!chatLogByNpc.TryGetValue(currentNpcId, out List<string> lines) || lines.Count == 0)
        {
            chatHistoryText.text = "";
            return;
        }
        chatHistoryText.text = string.Join("\n\n", lines);
        Canvas.ForceUpdateCanvases();
        if (chatScrollRect != null)
            chatScrollRect.verticalNormalizedPosition = 0f;
        if (isActiveAndEnabled && chatScrollRect != null)
            StartCoroutine(ScrollToBottomNextFrame());
    }

    /// <summary>等待一帧让 ContentSizeFitter 完成重新排版后精确滚动至聊天底部。</summary>
    private System.Collections.IEnumerator ScrollToBottomNextFrame()
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        if (chatScrollRect != null)
            chatScrollRect.verticalNormalizedPosition = 0f;
    }

    /// <summary>刷新右侧 7 要素动态任务卡片与【接取 / 交付】操作按钮状态。</summary>
    private void RefreshQuestCardView()
    {
        ActiveQuestRuntime activeNpcQuest = QuestManager.Instance != null
            ? QuestManager.Instance.FindQuestByNpc(currentNpcId, true)
            : null;
        lastOutcomeByNpc.TryGetValue(currentNpcId, out RagTurnOutcome outcome);

        QuestPayloadDTO displayQuest = null;
        bool isFromActive = false;
        // 若该 NPC 已有可立即交付的任务，优先高亮展示待交付任务避免被旧候选遮挡
        if (activeNpcQuest != null && activeNpcQuest.IsReadyToTurnIn && activeNpcQuest.payload != null)
        {
            displayQuest = activeNpcQuest.payload;
            isFromActive = true;
        }
        else if (outcome != null && outcome.hasQuest && outcome.quest != null)
        {
            displayQuest = outcome.quest;
        }
        else if (activeNpcQuest != null && activeNpcQuest.payload != null)
        {
            displayQuest = activeNpcQuest.payload;
            isFromActive = true;
        }

        if (displayQuest == null)
        {
            if (questHeaderText != null)
                questHeaderText.text = "<b>动态任务详情卡片</b>  <color=#94A3B8>(等待生成)</color>";
            if (questBodyText != null)
                questBodyText.text =
                    "<color=#94A3B8>点击左侧「推荐适合我的任务」或在输入框中描述你的需求，系统将基于你的实时 L1 状态与 RAG 知识库为你生成合法任务。</color>";
        }
        else
        {
            string typeTag = ActiveQuestRuntime.GetObjectiveTypeLabel(displayQuest.objective_type);
            string biomeCn = BiomeNames.TryGetValue(displayQuest.target_biome, out string bn)
                ? bn
                : displayQuest.target_biome;

            string sourceBadge = (outcome != null && outcome.usedFallback)
                ? "<color=#FBBF24>[L4安全降级]</color>"
                : (isFromActive ? "<color=#38BDF8>[进行中]</color>" : "<color=#4ADE80>[已通过L4校验]</color>");

            if (questHeaderText != null)
                questHeaderText.text = $"<b>[{typeTag}] {displayQuest.title}</b>  {sourceBadge}";

            var sb = new StringBuilder();
            sb.AppendLine($"<color=#E2E8F0>{displayQuest.description}</color>");
            sb.AppendLine();

            ActiveQuestRuntime tracked = QuestManager.Instance != null
                ? QuestManager.Instance.FindActiveQuest(displayQuest.quest_id)
                : null;
            string progressStr = tracked != null
                ? $"（当前进度 <b><color=#4ADE80>{tracked.currentCount}/{tracked.RequiredCount}</color></b>）"
                : "";

            sb.AppendLine($"<color=#F2B84B>■ 目标对象：</color>{displayQuest.target_name} × {displayQuest.target_count}  <color=#94A3B8>({displayQuest.target_id})</color> {progressStr}");
            sb.AppendLine($"<color=#F2B84B>■ 任务地点：</color>{biomeCn}  <color=#94A3B8>({displayQuest.target_biome})</color>");
            sb.AppendLine($"<color=#F2B84B>■ 难度等级：</color>Lv.{displayQuest.difficulty_level}  |  <color=#F2B84B>经验奖励：</color>+{displayQuest.reward_exp} EXP");

            var rewardParts = new List<string>();
            if (displayQuest.rewards != null)
            {
                foreach (QuestRewardEntryDTO r in displayQuest.rewards)
                {
                    if (r == null) continue;
                    string rName = string.IsNullOrEmpty(r.item_name) ? r.item_id : r.item_name;
                    rewardParts.Add($"{rName}×{r.count}");
                }
            }
            sb.AppendLine($"<color=#F2B84B>■ 物品奖励：</color>{(rewardParts.Count > 0 ? string.Join("、", rewardParts) : "无")}");

            if (displayQuest.cited_kb_ids != null && displayQuest.cited_kb_ids.Count > 0)
                sb.AppendLine($"<color=#7DD3FC>■ 引用知识库：</color>{string.Join(", ", displayQuest.cited_kb_ids)}");

            sb.Append($"<color=#CBD5E1>■ 生成理由：</color><color=#94A3B8>{displayQuest.rationale}</color>");

            if (questBodyText != null)
                questBodyText.text = sb.ToString();
        }

        // 更新【接取任务】按钮状态
        if (acceptQuestButton != null)
        {
            bool hasCandidate = outcome != null && outcome.hasQuest && outcome.quest != null;
            bool alreadyActive = hasCandidate && QuestManager.Instance != null
                && QuestManager.Instance.FindActiveQuest(outcome.quest.quest_id) != null;
            bool alreadyDone = hasCandidate && QuestManager.Instance != null
                && QuestManager.Instance.IsQuestCompleted(outcome.quest.quest_id);

            acceptQuestButton.interactable = hasCandidate && !alreadyActive && !alreadyDone && !waitingResponse;
            if (acceptQuestButtonLabel != null)
            {
                acceptQuestButtonLabel.text = alreadyDone
                    ? "该任务已完成"
                    : (alreadyActive ? "任务进行中" : "接取此任务");
            }
        }

        // 更新【交付任务领奖】按钮状态
        if (turnInQuestButton != null)
        {
            bool canTurnIn = activeNpcQuest != null && activeNpcQuest.IsReadyToTurnIn && !waitingResponse;
            turnInQuestButton.interactable = canTurnIn;
            if (turnInQuestButtonLabel != null)
            {
                if (activeNpcQuest == null)
                    turnInQuestButtonLabel.text = "暂无待交付任务";
                else if (activeNpcQuest.IsReadyToTurnIn)
                    turnInQuestButtonLabel.text = "★ 交付任务领奖";
                else
                    turnInQuestButtonLabel.text = $"进行中 ({activeNpcQuest.currentCount}/{activeNpcQuest.RequiredCount})";
            }
        }
    }

    /// <summary>刷新底部可折叠“L2 Top-5 知识证据与 L4 四类校验报告”可解释性抽屉。</summary>
    private void RefreshExplainDrawer()
    {
        if (explainDrawerRoot != null)
            explainDrawerRoot.SetActive(explainExpanded);
        if (toggleExplainButtonLabel != null)
            toggleExplainButtonLabel.text = explainExpanded
                ? "▼ 收起 RAG Top-5 证据与 L4 规则校验明细"
                : "▶ 展开 RAG Top-5 证据与 L4 规则校验明细";

        if (!explainExpanded || explainBodyText == null) return;

        if (!lastOutcomeByNpc.TryGetValue(currentNpcId, out RagTurnOutcome outcome) || outcome == null)
        {
            explainBodyText.text = "<color=#94A3B8>发起一次对话后，此处将透明展示 L2 条件加权检索 Top-5 得分明细与 L4 四类规则校验结果。</color>";
            return;
        }

        var sb = new StringBuilder();

        // 1. L4 四类规则校验审计区（统一使用思源黑体原生支持的 [√]/[×]/→ 字符，杜绝缺字方块）
        QuestValidationResult v = outcome.finalValidation ?? outcome.initialValidation;
        if (v != null)
        {
            string r1 = v.reachabilityPassed ? "<color=#4ADE80>[√]可达性</color>" : "<color=#F87171>[×]不可达</color>";
            string r2 = v.itemLegalityPassed ? "<color=#4ADE80>[√]物品合法</color>" : "<color=#F87171>[×]物品非法</color>";
            string r3 = v.difficultyRangePassed ? "<color=#4ADE80>[√]难度匹配</color>" : "<color=#F87171>[×]难度越级</color>";
            string r4 = v.stateConsistencyPassed ? "<color=#4ADE80>[√]状态一致</color>" : "<color=#F87171>[×]状态冲突</color>";
            sb.AppendLine($"<b><color=#F2B84B>[L4 四类规则校验 · {v.validationCostMs:F2}ms]</color></b>  {r1}  {r2}  {r3}  {r4}");
            if (outcome.usedFallback)
                sb.AppendLine($"<color=#FBBF24>→ 已触发本地模板降级（{outcome.fallbackCostMs:F2}ms ≤ 200ms）：{outcome.fallbackReason}</color>");
            else if (outcome.usedRetry)
                sb.AppendLine($"<color=#38BDF8>→ 首次命中规则 [{string.Join(",", outcome.initialValidation.report.hit_rules)}]，单次重试修正成功！</color>");
        }
        else
        {
            sb.AppendLine("<b><color=#F2B84B>[L4 规则校验]</color></b> 本轮为纯闲聊问答，未下发新任务。");
        }

        // 2. L2 Top-5 条件加权检索证据区
        sb.AppendLine($"<b><color=#7DD3FC>[L2 Top-{outcome.retrievedTopK.Count} 条件加权检索证据]</color></b>  (L1采集 {outcome.captureMs:F2}ms / 总计 {outcome.totalMs:F0}ms)");
        if (outcome.retrievedTopK == null || outcome.retrievedTopK.Count == 0)
        {
            sb.Append("<color=#94A3B8>（本轮未返回云端向量命中，已由本地安全模板兜底）</color>");
        }
        else
        {
            int count = Mathf.Min(5, outcome.retrievedTopK.Count);
            for (int i = 0; i < count; i++)
            {
                RetrievedKnowledgeHitDTO hit = outcome.retrievedTopK[i];
                if (hit == null || hit.item == null || hit.scores == null) continue;
                sb.AppendLine(
                    $"#{hit.rank} [{hit.item.id}] <b>{hit.item.name}</b> <color=#94A3B8>(Lv.{hit.item.min_level}~{hit.item.max_level})</color> " +
                    $"总分=<color=#4ADE80>{hit.scores.final_score:F3}</color> " +
                    $"<color=#94A3B8>(语{hit.scores.sem_score:F2}/级{hit.scores.level_score:F2}/群{hit.scores.biome_score:F2}/进{hit.scores.progress_score:F2})</color>");
            }
        }

        explainBodyText.text = sb.ToString().TrimEnd();
    }

    /// <summary>确保首次与该 NPC 对话时预置自然开场白。</summary>
    private void EnsureNpcGreetingLine()
    {
        if (chatLogByNpc.TryGetValue(currentNpcId, out List<string> lines) && lines.Count > 0)
            return;

        string intro = currentNpcId == "npc_blacksmith"
            ? "欢迎来到锻造工坊！把你的背包与工具情况告诉我，我给你安排趁手的采石、挖矿或工坊筹备活儿。"
            : (currentNpcId == "npc_elder"
                ? "你好，旅者。编年史石亭记载着体素世界四大群系的秘闻，你可以随时向我打听知识或接取勘测委托。"
                : "欢迎来到新手村庄广场！你可以直接向我询问周边资源，或让我根据你的实时状态派发合适任务。");

        AppendChatLine(currentNpcId, $"<color=#F2B84B><b>【{currentNpcName}】</b></color>\n{intro}");
    }

    /// <summary>向指定 NPC 的多轮聊天历史追加一条富文本记录。</summary>
    private void AppendChatLine(string npcId, string richLine)
    {
        if (!chatLogByNpc.TryGetValue(npcId, out List<string> list))
        {
            list = new List<string>();
            chatLogByNpc[npcId] = list;
        }
        list.Add(richLine);
    }

    /// <summary>在网络请求期间统一禁用/恢复发送与快捷按钮防止重复并发请求。</summary>
    private void SetInteractiveButtonsEnabled(bool enabled)
    {
        if (quickQuestButton != null) quickQuestButton.interactable = enabled;
        if (quickBiomeButton != null) quickBiomeButton.interactable = enabled;
        if (quickGearButton != null) quickGearButton.interactable = enabled;
        if (sendQuestButton != null) sendQuestButton.interactable = enabled;
        if (sendChatOnlyButton != null) sendChatOnlyButton.interactable = enabled;
        if (newSessionButton != null) newSessionButton.interactable = enabled;
    }

    /// <summary>UI 按钮点击音效占位反馈（挂载 clickSfx 后自动播放）。</summary>
    private void PlayUiClickFeedback()
    {
        if (clickSfx != null && Camera.main != null)
            AudioSource.PlayClipAtPoint(clickSfx, Camera.main.transform.position, 0.5f);
    }
}
