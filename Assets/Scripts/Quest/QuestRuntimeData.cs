using System;

/// <summary>单个动态任务在客户端运行时的生命周期状态枚举。</summary>
public enum QuestRuntimeStatus
{
    /// <summary>进行中（尚未达到目标数量）。</summary>
    InProgress = 0,
    /// <summary>目标已达成，等待返回 NPC 处交付领奖。</summary>
    ReadyToTurnIn = 1,
    /// <summary>已完成并已发放物品与经验奖励。</summary>
    Completed = 2
}

/// <summary>
/// 运行时任务实例状态模型（W3D3 核心数据类）。
/// 包装来自 L3/L4 的不可变 QuestPayloadDTO，维护实时进度、交付状态、时间戳与 L1 快照转换。
/// </summary>
[Serializable]
public class ActiveQuestRuntime
{
    public QuestPayloadDTO payload;
    public int currentCount;
    public int baselineInventoryCount;
    public QuestRuntimeStatus status = QuestRuntimeStatus.InProgress;
    public long acceptedAtMs;
    public long completedAtMs;
    public bool fromLocalFallback;

    /// <summary>任务唯一标识。</summary>
    public string QuestId => payload != null ? payload.quest_id : "";

    /// <summary>任务要求达成的目标总数（至少为 1）。</summary>
    public int RequiredCount => payload != null && payload.target_count > 0 ? payload.target_count : 1;

    /// <summary>任务是否已满足交付条件。</summary>
    public bool IsReadyToTurnIn => status == QuestRuntimeStatus.ReadyToTurnIn || currentCount >= RequiredCount;

    /// <summary>当前进度百分比 [0, 1]。</summary>
    public float Progress01 => RequiredCount > 0 ? (float)currentCount / RequiredCount : 1f;

    /// <summary>转换为写入 L1 PlayerStateCollector 的标准 ActiveQuestEntryDTO。</summary>
    public ActiveQuestEntryDTO ToStateEntry()
    {
        return new ActiveQuestEntryDTO
        {
            quest_id = QuestId,
            objective_type = payload != null ? payload.objective_type : "gather",
            target_id = payload != null ? payload.target_id : "",
            current_count = currentCount,
            required_count = RequiredCount
        };
    }

    /// <summary>输出人类可读的中文类型标签。</summary>
    public static string GetObjectiveTypeLabel(string objectiveType)
    {
        switch (objectiveType)
        {
            case "gather":  return "采集";
            case "place":   return "建造";
            case "explore": return "勘测";
            case "deliver": return "交付";
            default:        return "委托";
        }
    }
}
