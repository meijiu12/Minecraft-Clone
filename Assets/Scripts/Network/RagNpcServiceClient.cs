using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;

/// <summary>
/// 单轮 NPC 对话与动态任务生成完整闭环结果（由 RagNpcServiceClient 产出并交付 UI 与实验脚本）。
/// </summary>
[Serializable]
public class RagTurnOutcome
{
    public string sessionId = "";
    public string npcId = "npc_chief";
    public string npcName = "";
    public int turnIndex = 1;
    public string replyText = "";
    public bool hasQuest = false;
    public QuestPayloadDTO quest;
    public List<RetrievedKnowledgeHitDTO> retrievedTopK = new List<RetrievedKnowledgeHitDTO>();

    // L4 规则校验与降级透明审计字段（供可解释性侧栏与第 5 章实验直接采集）
    public QuestValidationResult initialValidation;
    public QuestValidationResult finalValidation;
    public bool usedRetry = false;
    public bool retrySucceeded = false;
    public bool usedFallback = false;
    public string fallbackReason = "";
    public float fallbackCostMs = 0f;

    // 端到端分阶段耗时拆解与提供方元数据
    public float captureMs = 0f;
    public float networkMs = 0f;
    public float totalMs = 0f;
    public string llmProvider = "";
    public string modelName = "";
    public bool usedCache = false;
}

/// <summary>
/// Unity 生产级 RAG + 大模型 NPC 任务服务客户端（RagNpcServiceClient，W3D2 核心组件）。
///
/// 完整实现四层架构的客户端编排闭环：
/// 1. L1 实时采集：通过只读接口 IPlayerStateProvider（PlayerStateCollector）获取 17 项状态快照；
/// 2. L2/L3 异步通信：向 Python FastAPI POST /api/v1/chat_quest 发起带多轮 session_id 的请求；
/// 3. L4 四类规则校验：收到任务后立即经 QuestValidator.Validate() 核验可达性/物品/难度/状态一致性；
/// 4. 预算内单次受控重试：首次校验失败且耗时仍在时间预算内时，自动附带 retry_feedback 发起一次重试；
/// 5. ≤ 200ms 安全模板降级：一旦遇到网络断开、超时（>3s）、JSON 畸形解析失败或重试后仍不合法，
///    立刻在本地执行 QuestFallbackGenerator.Generate() 并保证降级任务 100% 通过四类校验。
/// </summary>
public class RagNpcServiceClient : MonoBehaviour
{
    public static RagNpcServiceClient Instance { get; private set; }

    [Header("Python RAG 服务端点与预算控制")]
    [SerializeField] private string chatQuestUrl = "http://127.0.0.1:8000/api/v1/chat_quest";
    [Tooltip("单次 HTTP 请求超时秒数（对齐任务书端到端 ≤3s 红线）")]
    [SerializeField] private int httpTimeoutSeconds = 3;
    [Tooltip("允许触发单次受控重试的最大已消耗时间阈值（毫秒），超限则直接降级守住 3s 预算")]
    [SerializeField] private float retryBudgetThresholdMs = 1900f;

    [Header("四层模块独立开关（支持消融实验与故障演练）")]
    [SerializeField] private bool enableStateWeighting = true;
    [SerializeField] private bool enableL4Validation = true;
    [SerializeField] private bool enableSingleRetry = true;
    [SerializeField] private bool enableLocalFallback = true;

    private readonly Dictionary<string, string> npcSessionIds = new Dictionary<string, string>();
    private readonly Dictionary<string, int> npcLocalTurnCounters = new Dictionary<string, int>();
    private bool isBusy;

    /// <summary>当前是否有进行中的网络对话请求。</summary>
    public bool IsBusy => isBusy;

    /// <summary>最近一次后端健康探测是否在线。</summary>
    public bool IsBackendOnline { get; private set; }

    /// <summary>最近一次探测到的后端模型提供方标签（deepseek / mock / offline）。</summary>
    public string BackendProviderLabel { get; private set; } = "未检测";

    /// <summary>最近一次完成的对话/任务闭环结果（供调试与自动化测试读取）。</summary>
    public RagTurnOutcome LastOutcome { get; private set; }

    /// <summary>配置或读取当前 RAG 服务端接口 URL（支持实验脚本切换离线地址测试断网降级）。</summary>
    public string ChatQuestUrl
    {
        get => chatQuestUrl;
        set => chatQuestUrl = value;
    }

    /// <summary>开关玩家状态条件加权检索。</summary>
    public bool EnableStateWeighting
    {
        get => enableStateWeighting;
        set => enableStateWeighting = value;
    }

    /// <summary>开关 L4 四类规则校验。</summary>
    public bool EnableL4Validation
    {
        get => enableL4Validation;
        set => enableL4Validation = value;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    /// <summary>获取或创建某位 NPC 专属的多轮对话会话 ID（保障 ≥ 5 轮上下文隔离不丢失）。</summary>
    public string GetOrCreateSessionId(string npcId)
    {
        string key = string.IsNullOrEmpty(npcId) ? "npc_chief" : npcId;
        if (!npcSessionIds.TryGetValue(key, out string sid) || string.IsNullOrEmpty(sid))
        {
            sid = $"sess_unity_{key}_{Guid.NewGuid().ToString("N").Substring(0, 8)}";
            npcSessionIds[key] = sid;
            npcLocalTurnCounters[key] = 0;
        }
        return sid;
    }

    /// <summary>重置某位 NPC 的对话会话（开启全新多轮会话）。</summary>
    public void ResetSession(string npcId)
    {
        string key = string.IsNullOrEmpty(npcId) ? "npc_chief" : npcId;
        npcSessionIds[key] = $"sess_unity_{key}_{Guid.NewGuid().ToString("N").Substring(0, 8)}";
        npcLocalTurnCounters[key] = 0;
    }

    /// <summary>异步非阻塞探测 Python RAG 后端健康状态（GET /api/v1/health，1 秒超时），供 UI 顶栏直观显示。</summary>
    public void ProbeBackendHealth(Action<bool, string> onResult = null)
    {
        StartCoroutine(ProbeHealthCoroutine(onResult));
    }

    /// <summary>健康检查协程：自动由 chatQuestUrl 推导 /api/v1/health 地址并发起轻量探测。</summary>
    private IEnumerator ProbeHealthCoroutine(Action<bool, string> onResult)
    {
        string healthUrl = chatQuestUrl.Replace("/chat_quest", "/health");
        using (UnityWebRequest req = UnityWebRequest.Get(healthUrl))
        {
            req.timeout = 1;
            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success && req.downloadHandler != null)
            {
                try
                {
                    HealthProbeDTO dto = JsonUtility.FromJson<HealthProbeDTO>(req.downloadHandler.text);
                    IsBackendOnline = dto != null && dto.status == "ok";
                    BackendProviderLabel = (dto != null && !string.IsNullOrEmpty(dto.llm_provider))
                        ? dto.llm_provider
                        : "online";
                }
                catch
                {
                    IsBackendOnline = true;
                    BackendProviderLabel = "online";
                }
            }
            else
            {
                IsBackendOnline = false;
                BackendProviderLabel = "offline";
            }
        }
        onResult?.Invoke(IsBackendOnline, BackendProviderLabel);
    }

    /// <summary>
    /// 异步发起一轮 NPC 对话与任务生成闭环（含 L1 采集 + L2/L3 通信 + L4 校验/重试/200ms降级）。
    /// </summary>
    /// <param name="npcId">交互 NPC 标准 ID。</param>
    /// <param name="playerMessage">玩家输入或快捷意图文本。</param>
    /// <param name="requestQuest">是否请求下发/更新可执行任务。</param>
    /// <param name="onCompleted">闭环完成回调，始终返回非空 RagTurnOutcome。</param>
    /// <param name="debugMockMode">可选 Mock 故障注入模式（仅实验/测试使用，正常传 null）。</param>
    /// <param name="keepFaultOnRetry">测试二次校验失败降级时设为 true；正常单次自愈重试为 false。</param>
    public void SendTurn(
        string npcId,
        string playerMessage,
        bool requestQuest,
        Action<RagTurnOutcome> onCompleted,
        string debugMockMode = null,
        bool keepFaultOnRetry = false)
    {
        if (isBusy)
        {
            Debug.LogWarning("[RagNpcServiceClient] 上一轮对话请求尚未结束，已忽略重复提交。");
            return;
        }
        StartCoroutine(ExecuteTurnCoroutine(
            string.IsNullOrEmpty(npcId) ? "npc_chief" : npcId,
            string.IsNullOrWhiteSpace(playerMessage) ? "请结合我的状态推荐一个合适的任务。" : playerMessage.Trim(),
            requestQuest,
            debugMockMode,
            keepFaultOnRetry,
            onCompleted));
    }

    /// <summary>单轮完整闭环协程：L1 采集 → 首次请求 → L4 校验 → 受控单次重试 → ≤200ms 降级。</summary>
    private IEnumerator ExecuteTurnCoroutine(
        string npcId,
        string playerMessage,
        bool requestQuest,
        string debugMockMode,
        bool keepFaultOnRetry,
        Action<RagTurnOutcome> onCompleted)
    {
        isBusy = true;
        Stopwatch totalSw = Stopwatch.StartNew();
        string sessionId = GetOrCreateSessionId(npcId);
        int localTurn = npcLocalTurnCounters.TryGetValue(npcId, out int c) ? c + 1 : 1;
        npcLocalTurnCounters[npcId] = localTurn;

        var outcome = new RagTurnOutcome
        {
            sessionId = sessionId,
            npcId = npcId,
            turnIndex = localTurn
        };

        // ========== 步骤 1：L1 实时状态采集 ==========
        PlayerStateSnapshot snap;
        float captureMs = 0f;
        IPlayerStateProvider provider = PlayerStateCollector.Instance;
        if (provider != null)
        {
            snap = provider.RefreshAndGetSnapshot(out captureMs);
        }
        else
        {
            snap = new PlayerStateSnapshot();
            snap.environment.current_biome = "bio_plains";
        }
        outcome.captureMs = (float)Math.Round(captureMs, 3);

        // ========== 步骤 2：首次异步调用 Python RAG/LLM 服务端 ==========
        string reqJson = BuildRequestJson(sessionId, npcId, playerMessage, snap, requestQuest, null, debugMockMode);
        ChatQuestResponseDTO resp = null;
        string netError = null;
        float firstNetMs = 0f;

        yield return PostChatQuestCoroutine(reqJson, (parsed, err, elapsedMs) =>
        {
            resp = parsed;
            netError = err;
            firstNetMs = elapsedMs;
        });
        outcome.networkMs = (float)Math.Round(firstNetMs, 2);

        // ========== 步骤 3：网络/超时/解析异常 → 立即执行 ≤200ms 本地安全降级 ==========
        if (resp == null || !string.IsNullOrEmpty(netError))
        {
            ApplyLocalFallback(outcome, npcId, snap, requestQuest,
                string.IsNullOrEmpty(netError) ? "服务端无响应或返回空报文" : netError);
            FinishOutcome(outcome, totalSw, onCompleted);
            yield break;
        }

        PopulateFromResponse(outcome, resp);

        // ========== 步骤 4：L4 四类规则校验 + 预算内单次受控重试 + 二次失败降级 ==========
        if (enableL4Validation && resp.has_quest && resp.quest != null)
        {
            QuestValidationResult val1 = QuestValidator.Validate(resp.quest, snap, GameContentRegistry.Instance);
            outcome.initialValidation = val1;
            outcome.finalValidation = val1;

            if (!val1.IsPassed)
            {
                string hitSummary = string.Join(", ", val1.report.hit_rules);
                Debug.LogWarning(
                    $"[RagNpcServiceClient] L4 首次规则校验未通过（命中：{hitSummary}），耗时={val1.validationCostMs:F3}ms");

                bool hasBudgetForRetry = enableSingleRetry
                    && totalSw.Elapsed.TotalMilliseconds < retryBudgetThresholdMs;

                if (hasBudgetForRetry)
                {
                    outcome.usedRetry = true;
                    string retryFault = keepFaultOnRetry ? debugMockMode : null;
                    string retryJson = BuildRequestJson(
                        sessionId, npcId, playerMessage, snap, requestQuest, val1.report, retryFault);

                    ChatQuestResponseDTO retryResp = null;
                    string retryErr = null;
                    float retryNetMs = 0f;

                    yield return PostChatQuestCoroutine(retryJson, (parsed, err, elapsedMs) =>
                    {
                        retryResp = parsed;
                        retryErr = err;
                        retryNetMs = elapsedMs;
                    });
                    outcome.networkMs = (float)Math.Round(outcome.networkMs + retryNetMs, 2);

                    if (retryResp != null && string.IsNullOrEmpty(retryErr)
                        && retryResp.has_quest && retryResp.quest != null)
                    {
                        QuestValidationResult val2 = QuestValidator.Validate(
                            retryResp.quest, snap, GameContentRegistry.Instance);
                        outcome.finalValidation = val2;
                        if (val2.IsPassed)
                        {
                            PopulateFromResponse(outcome, retryResp);
                            outcome.retrySucceeded = true;
                            Debug.Log(
                                $"[RagNpcServiceClient] L4 单次受控重试自愈成功！总耗时={totalSw.Elapsed.TotalMilliseconds:F1}ms");
                        }
                    }
                }

                // 若未通过重试自愈（或无剩余重试预算），触发 ≤200ms 本地安全模板降级
                if (outcome.finalValidation == null || !outcome.finalValidation.IsPassed)
                {
                    if (enableLocalFallback)
                    {
                        ApplyLocalFallback(outcome, npcId, snap, true,
                            $"L4规则校验拦截({hitSummary})且重试未通过");
                    }
                }
            }
        }

        FinishOutcome(outcome, totalSw, onCompleted);
    }

    /// <summary>执行单次 UnityWebRequest POST 并安全反序列化 ChatQuestResponseDTO。</summary>
    private IEnumerator PostChatQuestCoroutine(
        string reqJson,
        Action<ChatQuestResponseDTO, string, float> callback)
    {
        byte[] bodyRaw = Encoding.UTF8.GetBytes(reqJson);
        using (var req = new UnityWebRequest(chatQuestUrl, "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(bodyRaw);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
            req.timeout = httpTimeoutSeconds;

            Stopwatch netSw = Stopwatch.StartNew();
            yield return req.SendWebRequest();
            netSw.Stop();
            float elapsedMs = (float)netSw.Elapsed.TotalMilliseconds;

            if (req.result != UnityWebRequest.Result.Success)
            {
                string errMsg = $"HTTP {req.responseCode} / {req.error}";
                callback?.Invoke(null, errMsg, elapsedMs);
                yield break;
            }

            string rawText = req.downloadHandler != null ? req.downloadHandler.text : "";
            if (string.IsNullOrWhiteSpace(rawText))
            {
                callback?.Invoke(null, "服务端返回空响应正文", elapsedMs);
                yield break;
            }

            try
            {
                ChatQuestResponseDTO parsed = JsonUtility.FromJson<ChatQuestResponseDTO>(rawText);
                if (parsed == null || string.IsNullOrWhiteSpace(parsed.reply_text))
                {
                    callback?.Invoke(null, "JSON 解析缺少核心字段 reply_text", elapsedMs);
                    yield break;
                }
                callback?.Invoke(parsed, null, elapsedMs);
            }
            catch (Exception ex)
            {
                callback?.Invoke(null, $"JSON 解析异常: {ex.Message}", elapsedMs);
            }
        }
    }

    /// <summary>按是否携带 retry_feedback / debug_mock_mode 精确选择无冗余 null 字段的请求 DTO。</summary>
    private string BuildRequestJson(
        string sessionId,
        string npcId,
        string playerMessage,
        PlayerStateSnapshot snap,
        bool requestQuest,
        ValidationReportDTO retryFeedback,
        string debugMockMode)
    {
        bool hasRetry = retryFeedback != null;
        bool hasFault = !string.IsNullOrEmpty(debugMockMode);

        if (hasRetry && !hasFault)
        {
            return JsonUtility.ToJson(new ChatQuestRetryRequestDTO
            {
                session_id = sessionId,
                npc_id = npcId,
                player_message = playerMessage,
                player_state = snap,
                request_quest = requestQuest,
                enable_state_weighting = enableStateWeighting,
                retry_feedback = retryFeedback
            }, false);
        }

        if (hasFault)
        {
            return JsonUtility.ToJson(new ChatQuestDebugRequestDTO
            {
                session_id = sessionId,
                npc_id = npcId,
                player_message = playerMessage,
                player_state = snap,
                request_quest = requestQuest,
                enable_state_weighting = enableStateWeighting,
                debug_mock_mode = debugMockMode
            }, false);
        }

        return JsonUtility.ToJson(new ChatQuestRequestDTO
        {
            session_id = sessionId,
            npc_id = npcId,
            player_message = playerMessage,
            player_state = snap,
            request_quest = requestQuest,
            enable_state_weighting = enableStateWeighting
        }, false);
    }

    /// <summary>将 Python 成功响应字段映射至 RagTurnOutcome。</summary>
    private static void PopulateFromResponse(RagTurnOutcome outcome, ChatQuestResponseDTO resp)
    {
        outcome.sessionId = string.IsNullOrEmpty(resp.session_id) ? outcome.sessionId : resp.session_id;
        outcome.turnIndex = resp.turn_index > 0 ? resp.turn_index : outcome.turnIndex;
        outcome.npcName = resp.npc_name;
        outcome.replyText = resp.reply_text;
        outcome.hasQuest = resp.has_quest && resp.quest != null && !string.IsNullOrEmpty(resp.quest.quest_id);
        outcome.quest = outcome.hasQuest ? resp.quest : null;
        outcome.retrievedTopK = resp.retrieved_top_k ?? new List<RetrievedKnowledgeHitDTO>();
        outcome.llmProvider = resp.llm_provider;
        outcome.modelName = resp.model_name;
        outcome.usedCache = resp.used_cache;
    }

    /// <summary>执行本地 ≤200ms 模板降级并将校验通过的兜底任务写入闭环结果。</summary>
    private static void ApplyLocalFallback(
        RagTurnOutcome outcome,
        string npcId,
        PlayerStateSnapshot snap,
        bool needQuest,
        string reason)
    {
        FallbackGenerationResult fb = QuestFallbackGenerator.Generate(
            npcId, snap, reason, GameContentRegistry.Instance);

        outcome.usedFallback = true;
        outcome.fallbackReason = fb.fallbackReason;
        outcome.fallbackCostMs = fb.fallbackCostMs;
        outcome.npcName = fb.npcName;
        outcome.replyText = fb.replyText;
        outcome.llmProvider = "local_fallback";
        outcome.modelName = "template_v1";

        if (needQuest && fb.quest != null)
        {
            outcome.hasQuest = true;
            outcome.quest = fb.quest;
            outcome.finalValidation = fb.validation;
        }
        else
        {
            outcome.hasQuest = false;
            outcome.quest = null;
        }

        Debug.LogWarning(
            $"[RagNpcServiceClient] 已触发 L4 本地降级 | 原因={fb.fallbackReason} | " +
            $"降级耗时={fb.fallbackCostMs:F3}ms (<=200ms) | 降级任务校验通过={(fb.validation != null && fb.validation.IsPassed)}");
    }

    /// <summary>收尾计时、同步在线状态标签、缓存最近结果并通知调用方回调。</summary>
    private void FinishOutcome(
        RagTurnOutcome outcome,
        Stopwatch totalSw,
        Action<RagTurnOutcome> onCompleted)
    {
        totalSw.Stop();
        outcome.totalMs = (float)Math.Round(totalSw.Elapsed.TotalMilliseconds, 2);
        if (!outcome.usedFallback)
        {
            IsBackendOnline = true;
            BackendProviderLabel = string.IsNullOrEmpty(outcome.llmProvider) ? "online" : outcome.llmProvider;
        }
        else if (outcome.fallbackReason != null && outcome.fallbackReason.Contains("Cannot connect"))
        {
            IsBackendOnline = false;
            BackendProviderLabel = "offline";
        }
        LastOutcome = outcome;
        isBusy = false;
        onCompleted?.Invoke(outcome);
    }
}
