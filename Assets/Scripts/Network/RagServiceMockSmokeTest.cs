using System.Collections;
using System.Diagnostics;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;

/// <summary>
/// Unity ↔ Python FastAPI 模拟接口首次跨进程握手联调测试器（Day 7 验收组件）。
///
/// 使用方式：
/// 1. 在 Play 模式下按 F9（严格走 InputManager.Instance.RagSmokeTestPressed），
///    或在 Inspector 右键点击 ContextMenu 触发；
/// 2. 自动通过 IPlayerStateProvider（PlayerStateCollector）读取实时 17 项状态 JSON，
///    异步 POST 至 http://127.0.0.1:8000/api/v1/chat_quest，并在 Console 完整打印
///    采集耗时、HTTP 耗时、玩家状态摘要、Top-5 检索证据及模拟生成的结构化任务 JSON。
/// </summary>
public class RagServiceMockSmokeTest : MonoBehaviour
{
    [Header("Python 服务端配置")]
    [SerializeField] private string chatQuestUrl = "http://127.0.0.1:8000/api/v1/chat_quest";
    [SerializeField] private string sessionId = "sess_unity_w1d7_smoke";
    [SerializeField] private string defaultNpcId = "npc_chief";
    [SerializeField] private string defaultMessage = "附近有什么适合我采集的资源？请给我派个合适的任务。";
    [SerializeField] private int timeoutSeconds = 3;

    private bool isRequesting;

    /// <summary>最近一次跨进程联调的完整响应正文（便于自动化校验脚本读取）。</summary>
    public string LastResponseBody { get; private set; } = "";

    /// <summary>最近一次跨进程联调是否成功返回 HTTP 200。</summary>
    public bool LastSucceeded { get; private set; }

    /// <summary>最近一次 L1 状态采集耗时（毫秒）。</summary>
    public float LastCaptureMs { get; private set; }

    /// <summary>最近一次 HTTP 往返耗时（毫秒）。</summary>
    public float LastRoundTripMs { get; private set; }

    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.State != GameManager.GameState.Playing)
            return;
        if (InputManager.Instance != null && InputManager.Instance.RagSmokeTestPressed)
        {
            TriggerSmokeTest();
        }
    }

    /// <summary>手动或热键发起一次 Unity → Python FastAPI 实时状态握手联调。</summary>
    [ContextMenu("发送当前状态至 Python Mock 接口联调 (F9)")]
    public void TriggerSmokeTest()
    {
        TriggerSmokeTest(defaultMessage, defaultNpcId);
    }

    /// <summary>按自定义消息与 NPC ID 发起一次跨进程联调请求。</summary>
    public void TriggerSmokeTest(string message, string npcId)
    {
        if (isRequesting)
        {
            Debug.LogWarning("[RagSmokeTest] 上一次联调请求尚在进行中，请稍候。");
            return;
        }
        StartCoroutine(SendSmokeTestCoroutine(
            string.IsNullOrEmpty(message) ? defaultMessage : message,
            string.IsNullOrEmpty(npcId) ? defaultNpcId : npcId));
    }

    /// <summary>协程执行：采集 L1 实时快照 → UnityWebRequest POST → 解析并打印结果。</summary>
    private IEnumerator SendSmokeTestCoroutine(string message, string npcId)
    {
        isRequesting = true;
        LastSucceeded = false;
        LastResponseBody = "";

        IPlayerStateProvider provider = PlayerStateCollector.Instance;
        if (provider == null)
        {
            Debug.LogError("[RagSmokeTest] 场景中未找到 PlayerStateCollector 实例，无法采集 L1 状态！");
            isRequesting = false;
            yield break;
        }

        // 1. 通过只读接口实时采集状态快照并计时
        string stateJson = provider.CaptureJsonSnapshot(out float captureMs);
        LastCaptureMs = captureMs;
        PlayerStateSnapshot snap = provider.CurrentSnapshot;

        var payload = new ChatQuestRequestDTO
        {
            session_id = sessionId,
            npc_id = npcId,
            player_message = message,
            player_state = snap,
            request_quest = true,
            enable_state_weighting = true
        };
        string reqJson = JsonUtility.ToJson(payload, false);

        Debug.Log(
            $"[RagSmokeTest] >>> 发起双端握手 | L1采集={captureMs:F3}ms (<=200ms) | " +
            $"群系={snap.environment.current_biome} | 等级=Lv.{snap.progression.player_level} | " +
            $"背包物品类数={snap.inventory.items.Count} | 空格={snap.inventory.free_slot_count} | 状态JSON长度={stateJson.Length}");

        // 2. 通过 UnityWebRequest 发送 HTTP POST（严格控制超时预算）
        byte[] bodyRaw = Encoding.UTF8.GetBytes(reqJson);
        using (var req = new UnityWebRequest(chatQuestUrl, "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(bodyRaw);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
            req.timeout = timeoutSeconds;

            Stopwatch sw = Stopwatch.StartNew();
            yield return req.SendWebRequest();
            sw.Stop();
            LastRoundTripMs = (float)sw.Elapsed.TotalMilliseconds;

            if (req.result == UnityWebRequest.Result.Success)
            {
                LastSucceeded = true;
                LastResponseBody = req.downloadHandler.text;
                Debug.Log(
                    $"[RagSmokeTest] <<< 握手成功 HTTP {req.responseCode} | RTT={LastRoundTripMs:F2}ms | " +
                    $"响应内容:\n{LastResponseBody}");
            }
            else
            {
                LastResponseBody = req.downloadHandler != null ? req.downloadHandler.text : "";
                Debug.LogError(
                    $"[RagSmokeTest] <<< 请求失败 HTTP {req.responseCode} | RTT={LastRoundTripMs:F2}ms | " +
                    $"Error={req.error} | Body={LastResponseBody}");
            }
        }

        isRequesting = false;
    }
}
