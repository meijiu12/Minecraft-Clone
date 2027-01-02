using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 体素世界四类可执行任务生命周期管理器（QuestManager，W3D3 核心游戏闭环组件）。
///
/// 核心职责与闭环设计：
/// 1. 任务接取与容量管理：接收通过 L4 规则校验（或本地模板降级）的 QuestPayloadDTO，
///    防重接、维护最多 5 条并发活跃任务，并即时回写 PlayerStateCollector L1 状态缓存；
/// 2. 四类玩法实时追踪：
///    - gather  ：订阅 BlockInteraction.OnBlockMined（兼容方块本身 ID 及掉落物 ID，如挖煤矿石产出煤炭）
///                并联动 Inventory 增量同步；
///    - place   ：订阅 BlockInteraction.OnBlockPlaced 精确累加放置数量；
///    - explore ：周期检测 TerrainGenerator.GetBiomeAt 玩家实时所处群系，抵达即达成；
///    - deliver ：订阅 Inventory.OnInventoryChanged 实时统计背包持有量，交付时自动扣除目标物资；
/// 3. 发奖升级与 L1 双向闭环：任务交付时通过 GameContentRegistry 解析 24/24 注册物品发放至背包，
///    调用 PlayerProgression.AddExperience() 发放经验并触发升级，随后立即推送至 L1 快照。
/// </summary>
public class QuestManager : MonoBehaviour
{
    public static QuestManager Instance { get; private set; }

    [Header("任务系统配置")]
    [SerializeField] private int maxActiveQuests = 5;
    [SerializeField] private float explorePollInterval = 0.4f;

    private readonly List<ActiveQuestRuntime> activeQuests = new List<ActiveQuestRuntime>();
    private readonly List<string> completedQuestIds = new List<string>();
    private readonly List<ActiveQuestRuntime> completedHistory = new List<ActiveQuestRuntime>();

    private TerrainGenerator terrainGenerator;
    private Transform playerTransform;
    private float exploreTimer;
    private bool subscribedInventory;

    /// <summary>任意任务被接取、进度推进、完成或放弃时广播（供 HUD 与对话面板刷新）。</summary>
    public event Action OnQuestsChanged;

    /// <summary>单条任务成功交付发奖时广播（携带任务实例与实际发放的奖励文本摘要）。</summary>
    public event Action<ActiveQuestRuntime, string> OnQuestCompleted;

    /// <summary>当前进行中/待交付的活跃任务只读列表。</summary>
    public IReadOnlyList<ActiveQuestRuntime> ActiveQuests => activeQuests;

    /// <summary>历史已完成任务 ID 只读列表。</summary>
    public IReadOnlyList<string> CompletedQuestIds => completedQuestIds;

    /// <summary>历史已完成任务详情只读列表。</summary>
    public IReadOnlyList<ActiveQuestRuntime> CompletedHistory => completedHistory;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        ResolveDependencies();
    }

    private void OnEnable()
    {
        BlockInteraction.OnBlockMined += HandleBlockMined;
        BlockInteraction.OnBlockPlaced += HandleBlockPlaced;
        TrySubscribeInventory();
    }

    private void Start()
    {
        ResolveDependencies();
        TrySubscribeInventory();
        SyncToL1StateCollector();
    }

    private void OnDisable()
    {
        BlockInteraction.OnBlockMined -= HandleBlockMined;
        BlockInteraction.OnBlockPlaced -= HandleBlockPlaced;
        if (subscribedInventory && Inventory.Instance != null)
        {
            Inventory.Instance.OnInventoryChanged -= HandleInventoryChanged;
            subscribedInventory = false;
        }
    }

    private void Update()
    {
        if (!subscribedInventory && Inventory.Instance != null)
            TrySubscribeInventory();

        if (activeQuests.Count == 0) return;

        exploreTimer += Time.deltaTime;
        if (exploreTimer >= explorePollInterval)
        {
            exploreTimer = 0f;
            RefreshExploreQuests();
        }
    }

    // ==================== 核心生命周期操作 ====================

    /// <summary>接取一条经过 L4 校验的动态任务，返回是否接取成功及提示信息。</summary>
    public bool TryAcceptQuest(QuestPayloadDTO payload, bool fromFallback, out string message)
    {
        if (payload == null || string.IsNullOrEmpty(payload.quest_id))
        {
            message = "任务数据为空，无法接取。";
            return false;
        }
        if (activeQuests.Count >= maxActiveQuests)
        {
            message = $"进行中任务已达上限（{maxActiveQuests} 项），请先交付或放弃现有任务。";
            return false;
        }
        if (completedQuestIds.Contains(payload.quest_id))
        {
            message = "该任务已完成，无需重复接取。";
            return false;
        }
        foreach (ActiveQuestRuntime existing in activeQuests)
        {
            if (existing.QuestId == payload.quest_id
                || (existing.payload.objective_type == payload.objective_type
                    && existing.payload.target_id == payload.target_id))
            {
                message = $"已存在相同目标的进行中任务「{existing.payload.title}」。";
                return false;
            }
        }

        int ownedNow = CountItemInInventory(payload.target_id);
        var runtime = new ActiveQuestRuntime
        {
            payload = payload,
            currentCount = payload.objective_type == "deliver"
                ? Mathf.Min(payload.target_count, ownedNow)
                : 0,
            baselineInventoryCount = ownedNow,
            status = QuestRuntimeStatus.InProgress,
            acceptedAtMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            fromLocalFallback = fromFallback
        };

        // 接取瞬间立即检查是否已满足达成条件（例如交付类背包已有足够材料，或探索类已位于目标群系）
        if (payload.objective_type == "explore")
            CheckSingleExploreQuest(runtime);
        else if (runtime.currentCount >= runtime.RequiredCount)
            runtime.status = QuestRuntimeStatus.ReadyToTurnIn;

        activeQuests.Add(runtime);
        SyncToL1StateCollector();
        OnQuestsChanged?.Invoke();

        message = $"已接取任务「{payload.title}」！（{runtime.currentCount}/{runtime.RequiredCount}）";
        Debug.Log($"[QuestManager] {message} | id={payload.quest_id} | type={payload.objective_type} | target={payload.target_id}");
        return true;
    }

    /// <summary>尝试交付指定活跃任务：校验进度、扣除 deliver 物资、发放 24 项注册表奖励与经验升级。</summary>
    public bool TryCompleteQuest(string questId, out string rewardSummary)
    {
        rewardSummary = "";
        ActiveQuestRuntime target = FindActiveQuest(questId);
        if (target == null)
        {
            rewardSummary = "未找到对应的进行中任务。";
            return false;
        }

        // 交付前实时复核一次探索/背包最新状态
        if (target.payload.objective_type == "explore")
            CheckSingleExploreQuest(target);
        else if (target.payload.objective_type == "deliver")
            RefreshDeliverQuest(target);

        if (!target.IsReadyToTurnIn)
        {
            rewardSummary = $"任务进度尚未达成（当前 {target.currentCount}/{target.RequiredCount}）。";
            return false;
        }

        // 1. 交付类任务（deliver）须真实从背包扣除对应目标物品
        if (target.payload.objective_type == "deliver")
        {
            int owned = CountItemInInventory(target.payload.target_id);
            if (owned < target.RequiredCount)
            {
                target.currentCount = owned;
                target.status = QuestRuntimeStatus.InProgress;
                OnQuestsChanged?.Invoke();
                rewardSummary = $"背包内「{target.payload.target_name}」数量不足（{owned}/{target.RequiredCount}），无法交付。";
                return false;
            }
            ConsumeItemFromInventory(target.payload.target_id, target.RequiredCount);
        }

        // 2. 发放结构化物品奖励（背包满格时将溢出奖励自动掉落至玩家身前，杜绝静默吞奖励）
        var grantedParts = new List<string>();
        bool anyDropped = false;
        if (target.payload.rewards != null && Inventory.Instance != null && GameContentRegistry.Instance != null)
        {
            ResolveDependencies();
            foreach (QuestRewardEntryDTO reward in target.payload.rewards)
            {
                if (reward == null || reward.count <= 0) continue;
                ItemDefinition itemDef = GameContentRegistry.Instance.GetItemById(reward.item_id);
                if (itemDef != null)
                {
                    int overflow = Inventory.Instance.AddItem(new ItemStack(itemDef, reward.count));
                    int added = reward.count - overflow;
                    string label = string.IsNullOrEmpty(reward.item_name) ? itemDef.itemName : reward.item_name;
                    if (overflow > 0)
                    {
                        SpawnOverflowRewardDrop(itemDef, overflow);
                        anyDropped = true;
                        grantedParts.Add(added > 0 ? $"{label}×{added}(+{overflow}掉脚边)" : $"{label}×{overflow}(已掉脚边)");
                    }
                    else
                    {
                        grantedParts.Add($"{label}×{added}");
                    }
                }
            }
        }
        if (anyDropped)
            Debug.Log("[QuestManager] 背包已满，溢出任务奖励已作为 3D 掉落物生成在玩家身前。");

        // 3. 发放经验值并触发自动升级与技能解锁
        int expGain = Mathf.Max(0, target.payload.reward_exp);
        if (expGain > 0 && PlayerProgression.Instance != null)
        {
            PlayerProgression.Instance.AddExperience(expGain);
            grantedParts.Add($"经验+{expGain}");
        }

        // 4. 移入已完成队列并立即回写 L1 状态感知快照
        target.status = QuestRuntimeStatus.Completed;
        target.completedAtMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        activeQuests.Remove(target);
        if (!completedQuestIds.Contains(target.QuestId))
            completedQuestIds.Add(target.QuestId);
        completedHistory.Add(target);

        rewardSummary = grantedParts.Count > 0
            ? $"任务完成！获得奖励：{string.Join("、", grantedParts)}"
            : "任务完成！";

        SyncToL1StateCollector();
        OnQuestsChanged?.Invoke();
        OnQuestCompleted?.Invoke(target, rewardSummary);

        Debug.Log($"[QuestManager] 成功交付任务「{target.payload.title}」({target.QuestId}) | {rewardSummary}");
        return true;
    }

    /// <summary>放弃指定活跃任务并同步 L1 状态。</summary>
    public bool AbandonQuest(string questId)
    {
        ActiveQuestRuntime target = FindActiveQuest(questId);
        if (target == null) return false;
        activeQuests.Remove(target);
        SyncToL1StateCollector();
        OnQuestsChanged?.Invoke();
        Debug.Log($"[QuestManager] 已放弃任务「{target.payload.title}」({questId})");
        return true;
    }

    /// <summary>查找指定 NPC 派发的待交付或进行中任务（供对话面板展示交付按钮）。</summary>
    public ActiveQuestRuntime FindQuestByNpc(string npcId, bool preferReadyToTurnIn = true)
    {
        ActiveQuestRuntime fallbackMatch = null;
        foreach (ActiveQuestRuntime q in activeQuests)
        {
            if (q.payload == null || q.payload.giver_npc_id != npcId) continue;
            if (preferReadyToTurnIn && q.IsReadyToTurnIn) return q;
            if (fallbackMatch == null) fallbackMatch = q;
        }
        return fallbackMatch;
    }

    /// <summary>判断指定 questId 是否已在历史完成记录中。</summary>
    public bool IsQuestCompleted(string questId)
    {
        return !string.IsNullOrEmpty(questId) && completedQuestIds.Contains(questId);
    }

    /// <summary>查找指定 questId 的活跃任务实例。</summary>
    public ActiveQuestRuntime FindActiveQuest(string questId)
    {
        if (string.IsNullOrEmpty(questId)) return null;
        foreach (ActiveQuestRuntime q in activeQuests)
        {
            if (q.QuestId == questId) return q;
        }
        return null;
    }

    // ==================== 四类玩法事件追踪 ====================

    /// <summary>响应方块破坏事件：推进匹配的 gather 采集任务（同时兼容方块 ID 与其掉落物 ID）。</summary>
    public void HandleBlockMined(BlockType minedType, Vector3Int pos)
    {
        if (activeQuests.Count == 0) return;

        string blockId = GameContentRegistry.Instance != null
            ? GameContentRegistry.Instance.GetBlockContentId(minedType)
            : "";
        string dropItemId = ResolveDropItemId(minedType);

        bool changed = false;
        foreach (ActiveQuestRuntime q in activeQuests)
        {
            if (q.payload == null || q.payload.objective_type != "gather" || q.IsReadyToTurnIn)
                continue;

            bool matched = (!string.IsNullOrEmpty(blockId) && q.payload.target_id == blockId)
                        || (!string.IsNullOrEmpty(dropItemId) && q.payload.target_id == dropItemId);
            if (matched)
            {
                q.currentCount = Mathf.Min(q.RequiredCount, q.currentCount + 1);
                if (q.currentCount >= q.RequiredCount)
                    q.status = QuestRuntimeStatus.ReadyToTurnIn;
                changed = true;
            }
        }

        if (changed)
        {
            SyncToL1StateCollector();
            OnQuestsChanged?.Invoke();
        }
    }

    /// <summary>响应方块放置事件：推进匹配的 place 建造任务。</summary>
    public void HandleBlockPlaced(BlockType placedType, Vector3Int pos)
    {
        if (activeQuests.Count == 0) return;

        string blockId = GameContentRegistry.Instance != null
            ? GameContentRegistry.Instance.GetBlockContentId(placedType)
            : "";
        if (string.IsNullOrEmpty(blockId)) return;

        bool changed = false;
        foreach (ActiveQuestRuntime q in activeQuests)
        {
            if (q.payload == null || q.payload.objective_type != "place" || q.IsReadyToTurnIn)
                continue;

            if (q.payload.target_id == blockId)
            {
                q.currentCount = Mathf.Min(q.RequiredCount, q.currentCount + 1);
                if (q.currentCount >= q.RequiredCount)
                    q.status = QuestRuntimeStatus.ReadyToTurnIn;
                changed = true;
            }
        }

        if (changed)
        {
            SyncToL1StateCollector();
            OnQuestsChanged?.Invoke();
        }
    }

    /// <summary>响应背包变更事件：实时同步 deliver 交付任务及 gather 拾取增量。</summary>
    private void HandleInventoryChanged()
    {
        if (activeQuests.Count == 0) return;

        bool changed = false;
        foreach (ActiveQuestRuntime q in activeQuests)
        {
            if (q.payload == null) continue;
            if (q.payload.objective_type == "deliver")
            {
                if (RefreshDeliverQuest(q)) changed = true;
            }
            else if (q.payload.objective_type == "gather" && !q.IsReadyToTurnIn)
            {
                int owned = CountItemInInventory(q.payload.target_id);
                int gained = Mathf.Max(0, owned - q.baselineInventoryCount);
                int updated = Mathf.Min(q.RequiredCount, Mathf.Max(q.currentCount, gained));
                if (updated != q.currentCount)
                {
                    q.currentCount = updated;
                    if (q.currentCount >= q.RequiredCount)
                        q.status = QuestRuntimeStatus.ReadyToTurnIn;
                    changed = true;
                }
            }
        }

        if (changed)
        {
            SyncToL1StateCollector();
            OnQuestsChanged?.Invoke();
        }
    }

    /// <summary>轮询刷新所有 explore 群系勘测任务。</summary>
    public void RefreshExploreQuests()
    {
        ResolveDependencies();
        if (terrainGenerator == null || playerTransform == null) return;

        bool changed = false;
        foreach (ActiveQuestRuntime q in activeQuests)
        {
            if (q.payload != null && q.payload.objective_type == "explore" && !q.IsReadyToTurnIn)
            {
                if (CheckSingleExploreQuest(q)) changed = true;
            }
        }

        if (changed)
        {
            SyncToL1StateCollector();
            OnQuestsChanged?.Invoke();
        }
    }

    /// <summary>检查单条 explore 任务是否已踏入目标群系。</summary>
    private bool CheckSingleExploreQuest(ActiveQuestRuntime q)
    {
        ResolveDependencies();
        if (terrainGenerator == null || playerTransform == null || q.payload == null) return false;

        string currentBiome = terrainGenerator
            .GetBiomeAt(playerTransform.position.x, playerTransform.position.z)
            .ToContentId();
        if (currentBiome == q.payload.target_id || currentBiome == q.payload.target_biome)
        {
            q.currentCount = q.RequiredCount;
            q.status = QuestRuntimeStatus.ReadyToTurnIn;
            return true;
        }
        return false;
    }

    /// <summary>按当前背包库存实时刷新 deliver 任务进度。</summary>
    private bool RefreshDeliverQuest(ActiveQuestRuntime q)
    {
        int owned = CountItemInInventory(q.payload.target_id);
        int clamped = Mathf.Min(q.RequiredCount, owned);
        QuestRuntimeStatus nextStatus = clamped >= q.RequiredCount
            ? QuestRuntimeStatus.ReadyToTurnIn
            : QuestRuntimeStatus.InProgress;

        if (clamped != q.currentCount || nextStatus != q.status)
        {
            q.currentCount = clamped;
            q.status = nextStatus;
            return true;
        }
        return false;
    }

    // ==================== 背包汇总、消耗与 L1 同步工具 ====================

    /// <summary>背包满格时将溢出任务奖励生成 3D 掉落物于玩家身前安全位置，防止奖励丢失。</summary>
    private void SpawnOverflowRewardDrop(ItemDefinition itemDef, int count)
    {
        if (itemDef == null || count <= 0) return;
        Vector3 dropPos = playerTransform != null
            ? playerTransform.position + playerTransform.forward * 1.4f + Vector3.up * 0.6f
            : new Vector3(0.5f, 60f, 5.5f);

        GameObject go = new GameObject($"QuestRewardDrop_{itemDef.contentId}");
        go.transform.position = dropPos;
        ItemEntity entity = go.AddComponent<ItemEntity>();
        entity.Initialize(itemDef, count);
    }

    /// <summary>统计 36 格背包中指定标准 contentId 物品的持有总数。</summary>
    public int CountItemInInventory(string contentId)
    {
        if (string.IsNullOrEmpty(contentId) || Inventory.Instance == null) return 0;
        int total = 0;
        for (int i = 0; i < Inventory.SlotCount; i++)
        {
            ItemStack slot = Inventory.Instance.GetItem(i);
            if (slot == null || slot.IsEmpty || slot.def == null) continue;
            string slotId = GameContentRegistry.Instance != null
                ? GameContentRegistry.Instance.ResolveItemContentId(slot.def)
                : slot.def.contentId;
            if (slotId == contentId) total += slot.count;
        }
        return total;
    }

    /// <summary>跨格子从背包消耗指定数量的标准物品（供 deliver 交付任务扣除）。</summary>
    private void ConsumeItemFromInventory(string contentId, int required)
    {
        if (required <= 0 || Inventory.Instance == null) return;
        int remaining = required;
        for (int i = 0; i < Inventory.SlotCount && remaining > 0; i++)
        {
            ItemStack slot = Inventory.Instance.GetItem(i);
            if (slot == null || slot.IsEmpty || slot.def == null) continue;
            string slotId = GameContentRegistry.Instance != null
                ? GameContentRegistry.Instance.ResolveItemContentId(slot.def)
                : slot.def.contentId;
            if (slotId != contentId) continue;
            int consumed = Inventory.Instance.ConsumeItem(i, remaining);
            remaining -= consumed;
        }
    }

    /// <summary>解析方块破坏后对应掉落物的标准 contentId（如煤矿石→煤炭、石头→圆石）。</summary>
    private static string ResolveDropItemId(BlockType type)
    {
        BlockDefinition bdef = BlockDatabase.Get(type);
        if (bdef != null && bdef.dropItem != null && GameContentRegistry.Instance != null)
            return GameContentRegistry.Instance.ResolveItemContentId(bdef.dropItem);
        return "";
    }

    /// <summary>将最新活跃任务与历史已完成 ID 实时推送至 L1 PlayerStateCollector。</summary>
    private void SyncToL1StateCollector()
    {
        if (PlayerStateCollector.Instance == null) return;
        var entries = new List<ActiveQuestEntryDTO>(activeQuests.Count);
        foreach (ActiveQuestRuntime q in activeQuests)
            entries.Add(q.ToStateEntry());
        PlayerStateCollector.Instance.UpdateQuestStateCache(entries, new List<string>(completedQuestIds));
    }

    /// <summary>自动绑定场景中玩家与地形生成器引用。</summary>
    private void ResolveDependencies()
    {
        if (terrainGenerator == null) terrainGenerator = FindObjectOfType<TerrainGenerator>();
        if (playerTransform == null)
        {
            GameObject pObj = GameObject.FindGameObjectWithTag("Player");
            if (pObj != null) playerTransform = pObj.transform;
        }
    }

    /// <summary>幂等订阅 Inventory 变更事件。</summary>
    private void TrySubscribeInventory()
    {
        if (!subscribedInventory && Inventory.Instance != null)
        {
            Inventory.Instance.OnInventoryChanged += HandleInventoryChanged;
            subscribedInventory = true;
        }
    }
}
