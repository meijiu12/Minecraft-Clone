using System;
using UnityEngine;

/// <summary>
/// 玩家与 3D NPC 射线聚焦及 F 键交互控制器（W2D6 核心交互控制器）。
///
/// 职责边界：
/// 1. 仅向 Layer 7 = NPC 发射聚焦射线，与 BlockHighlight / BlockInteraction 互不干扰；
/// 2. 所有输入严格通过 InputManager.Instance.InteractPressed（F 键）读取；
/// 3. 按 F 交互后对外广播 OnNpcInteracted 事件，同时在 Week 2 阶段直接联动 RagServiceMockSmokeTest
///    向 Python 服务端发起带当前 NPC ID 与 L1 实时状态快照的真实请求（Week 3 接入完整中文对话面板）。
/// </summary>
public class NpcInteractionController : MonoBehaviour
{
    public static NpcInteractionController Instance { get; private set; }

    [Header("NPC 交互检测设置")]
    [SerializeField] private float maxInteractDistance = 6.5f;

    /// <summary>玩家按下 F 键与某名 NPC 发起交互时广播（供 Week 3 DialogueUI 订阅）。</summary>
    public static event Action<NpcInteractable> OnNpcInteracted;

    private NpcInteractable focusedNpc;
    private Camera cachedCam;
    private RagServiceMockSmokeTest smokeTest;

    /// <summary>当前玩家准星正聚焦的 NPC（未聚焦时为 null）。</summary>
    public NpcInteractable FocusedNpc => focusedNpc;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        cachedCam = Camera.main;
        if (cachedCam == null) cachedCam = FindObjectOfType<Camera>();
        smokeTest = GetComponent<RagServiceMockSmokeTest>();
        if (smokeTest == null) smokeTest = FindObjectOfType<RagServiceMockSmokeTest>();
    }

    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.State != GameManager.GameState.Playing)
        {
            ClearFocus();
            return;
        }

        if (cachedCam == null) cachedCam = Camera.main;
        if (cachedCam == null) cachedCam = FindObjectOfType<Camera>();
        if (cachedCam == null) return;

        UpdateNpcFocusRaycast();

        if (focusedNpc != null && InputManager.Instance != null && InputManager.Instance.InteractPressed)
        {
            TriggerInteract(focusedNpc);
        }
    }

    /// <summary>向 Layer 7 (NPC) 发射中心射线，更新当前聚焦 NPC 的 3D 名牌提示状态。</summary>
    private void UpdateNpcFocusRaycast()
    {
        int npcMask = LayerMask.GetMask("NPC");
        Ray ray = new Ray(cachedCam.transform.position, cachedCam.transform.forward);
        NpcInteractable hitNpc = null;

        if (npcMask != 0 && Physics.Raycast(ray, out RaycastHit hit, maxInteractDistance, npcMask))
        {
            hitNpc = hit.collider.GetComponentInParent<NpcInteractable>();
        }

        if (hitNpc != focusedNpc)
        {
            if (focusedNpc != null) focusedNpc.SetFocused(false);
            focusedNpc = hitNpc;
            if (focusedNpc != null) focusedNpc.SetFocused(true);
        }
    }

    /// <summary>清除当前聚焦高亮。</summary>
    private void ClearFocus()
    {
        if (focusedNpc != null)
        {
            focusedNpc.SetFocused(false);
            focusedNpc = null;
        }
    }

    /// <summary>执行与指定 NPC 的交互：优先打开中文多轮对话与任务面板（Week 3），未装配面板时回退至联调冒烟器。</summary>
    public void TriggerInteract(NpcInteractable npc)
    {
        if (npc == null) return;
        Debug.Log($"[NpcInteractionController] 玩家与 {npc.DisplayName} ({npc.NpcId}) 发起 F 键交互！");
        OnNpcInteracted?.Invoke(npc);

        if (NpcDialoguePanel.Instance != null)
        {
            NpcDialoguePanel.Instance.OpenForNpc(npc);
            return;
        }

        if (smokeTest == null)
        {
            smokeTest = GetComponent<RagServiceMockSmokeTest>();
            if (smokeTest == null) smokeTest = FindObjectOfType<RagServiceMockSmokeTest>();
        }
        if (smokeTest != null)
        {
            string prompt = npc.Profile != null && !string.IsNullOrEmpty(npc.Profile.defaultPrompt)
                ? npc.Profile.defaultPrompt
                : "你好，请结合我的状态给我派一个合适的任务。";
            smokeTest.TriggerSmokeTest(prompt, npc.NpcId);
        }
    }
}
