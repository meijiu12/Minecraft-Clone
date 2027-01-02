using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// 右上角 HUD 任务追踪与玩家 L1 状态常驻卡片（QuestTrackerHUD，W3D4 核心 UI 组件）。
///
/// 职责与视觉规范：
/// 1. 挂载于 HUDPanel 下，随 HUDPanel 自动响应 GameManager.OnStateChanged（Playing 显示、Dialogue/MainMenu 隐藏）；
/// 2. 实时订阅 QuestManager.OnQuestsChanged、QuestManager.OnQuestCompleted 与 PlayerStateCollector.OnSnapshotUpdated，
///    零每帧轮询 GC，及时展示玩家等级/经验/当前群系及最多 3 条活跃任务进度与完成奖励提示。
/// </summary>
public class QuestTrackerHUD : MonoBehaviour
{
    public static QuestTrackerHUD Instance { get; private set; }

    [Header("文本引用（由 Week3DialogueUiSetup 自动装配）")]
    [SerializeField] private TMP_Text statusHeaderText;
    [SerializeField] private TMP_Text questListText;
    [SerializeField] private TMP_Text toastText;

    private static readonly Dictionary<string, string> BiomeNames = new Dictionary<string, string>
    {
        { "bio_plains", "翠绿平原" },
        { "bio_forest", "橡木森林" },
        { "bio_rocky_hills", "裸岩山地" },
        { "bio_sandy_arid", "荒漠沙地" }
    };

    private float toastRemainingSeconds;
    private bool subscribedQuestManager;
    private bool subscribedStateCollector;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnEnable()
    {
        TrySubscribeSources();
        RefreshDisplay();
    }

    private void Start()
    {
        TrySubscribeSources();
        RefreshDisplay();
    }

    private void OnDestroy()
    {
        // 在 OnDestroy（而非 OnDisable）才退订，确保在 Dialogue 态隐藏 HUD 期间完成的任务
        // 依然能捕获绿色领奖 Toast 并在回到 Playing 态瞬间完整呈现给玩家
        UnsubscribeSources();
    }

    private void Update()
    {
        if (!subscribedQuestManager || !subscribedStateCollector)
            TrySubscribeSources();

        if (toastRemainingSeconds > 0f)
        {
            toastRemainingSeconds -= Time.deltaTime;
            if (toastRemainingSeconds <= 0f && toastText != null)
            {
                toastText.text = "";
                toastText.gameObject.SetActive(false);
            }
        }
    }

    /// <summary>供编辑器脚本自动绑定文本节点引用。</summary>
    public void ConfigureReferences(TMP_Text header, TMP_Text listBody, TMP_Text toast)
    {
        statusHeaderText = header;
        questListText = listBody;
        toastText = toast;
    }

    /// <summary>在 HUD 卡片底部弹出短暂的中文任务反馈提示（如任务接取/完成领奖）。</summary>
    public void ShowToast(string message, float durationSeconds = 5f)
    {
        if (toastText == null) return;
        toastText.text = message;
        toastText.gameObject.SetActive(!string.IsNullOrEmpty(message));
        toastRemainingSeconds = durationSeconds;
    }

    /// <summary>立即根据最新 L1 快照与 QuestManager 活跃任务重绘 HUD 追踪面板。</summary>
    public void RefreshDisplay()
    {
        if (statusHeaderText != null)
        {
            int lvl = PlayerProgression.Instance != null ? PlayerProgression.Instance.PlayerLevel : 1;
            int exp = PlayerProgression.Instance != null ? PlayerProgression.Instance.PlayerExp : 0;
            string biomeId = "bio_plains";
            if (PlayerStateCollector.Instance != null
                && PlayerStateCollector.Instance.CurrentSnapshot != null
                && PlayerStateCollector.Instance.CurrentSnapshot.environment != null)
            {
                biomeId = PlayerStateCollector.Instance.CurrentSnapshot.environment.current_biome;
            }
            string biomeCn = BiomeNames.TryGetValue(biomeId, out string b) ? b : biomeId;
            int doneCount = QuestManager.Instance != null ? QuestManager.Instance.CompletedQuestIds.Count : 0;

            statusHeaderText.text =
                $"<b><color=#F2B84B>Lv.{lvl}</color></b> <color=#CBD5E1>(EXP {exp})</color>  |  <color=#7DD3FC>{biomeCn}</color>  |  已完 <b>{doneCount}</b>";
        }

        if (questListText == null) return;

        if (QuestManager.Instance == null || QuestManager.Instance.ActiveQuests.Count == 0)
        {
            questListText.text =
                "<color=#94A3B8>暂无追踪中的动态任务\n走近村庄 NPC 准星对准后按 <color=#F2B84B>[F]</color> 发起对话接取委托。</color>";
            return;
        }

        var sb = new StringBuilder();
        IReadOnlyList<ActiveQuestRuntime> list = QuestManager.Instance.ActiveQuests;
        int showCount = Mathf.Min(3, list.Count);
        for (int i = 0; i < showCount; i++)
        {
            ActiveQuestRuntime q = list[i];
            if (q == null || q.payload == null) continue;
            string typeTag = ActiveQuestRuntime.GetObjectiveTypeLabel(q.payload.objective_type);
            if (q.IsReadyToTurnIn)
            {
                sb.AppendLine(
                    $"<color=#4ADE80>★ [{typeTag}] <b>{q.payload.title}</b> ({q.currentCount}/{q.RequiredCount}) — 返回 NPC 交付领奖！</color>");
            }
            else
            {
                sb.AppendLine(
                    $"• <color=#F2B84B>[{typeTag}]</color> <b>{q.payload.title}</b>  <color=#E2E8F0>{q.payload.target_name} {q.currentCount}/{q.RequiredCount}</color>");
            }
        }
        if (list.Count > showCount)
            sb.Append($"<color=#94A3B8>……另有 {list.Count - showCount} 项进行中任务</color>");

        questListText.text = sb.ToString().TrimEnd();
    }

    /// <summary>响应任务完成事件并弹出绿色领奖通知。</summary>
    private void HandleQuestCompleted(ActiveQuestRuntime quest, string rewardSummary)
    {
        ShowToast($"<color=#4ADE80>[√] {rewardSummary}</color>", 6f);
        RefreshDisplay();
    }

    /// <summary>响应 L1 状态快照更新事件。</summary>
    private void HandleSnapshotUpdated(PlayerStateSnapshot snap)
    {
        RefreshDisplay();
    }

    /// <summary>幂等订阅 QuestManager 与 PlayerStateCollector 事件源。</summary>
    private void TrySubscribeSources()
    {
        if (!subscribedQuestManager && QuestManager.Instance != null)
        {
            QuestManager.Instance.OnQuestsChanged += RefreshDisplay;
            QuestManager.Instance.OnQuestCompleted += HandleQuestCompleted;
            subscribedQuestManager = true;
        }
        if (!subscribedStateCollector && PlayerStateCollector.Instance != null)
        {
            PlayerStateCollector.Instance.OnSnapshotUpdated += HandleSnapshotUpdated;
            subscribedStateCollector = true;
        }
    }

    /// <summary>退订事件避免内存泄漏。</summary>
    private void UnsubscribeSources()
    {
        if (subscribedQuestManager && QuestManager.Instance != null)
        {
            QuestManager.Instance.OnQuestsChanged -= RefreshDisplay;
            QuestManager.Instance.OnQuestCompleted -= HandleQuestCompleted;
            subscribedQuestManager = false;
        }
        if (subscribedStateCollector && PlayerStateCollector.Instance != null)
        {
            PlayerStateCollector.Instance.OnSnapshotUpdated -= HandleSnapshotUpdated;
            subscribedStateCollector = false;
        }
    }
}
