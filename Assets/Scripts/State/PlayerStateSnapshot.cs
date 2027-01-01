using System;
using System.Collections.Generic;

/// <summary>三维世界坐标 DTO（与 Python app/schemas.py Vector3Pos 1:1 对齐）。</summary>
[Serializable]
public class Vector3PosDTO
{
    public float x;
    public float y;
    public float z;
}

/// <summary>背包单类物品汇总项 DTO（兼容 Unity 原生 JsonUtility 列表序列化）。</summary>
[Serializable]
public class ItemCountEntryDTO
{
    public string item_id;
    public string name;
    public int count;
}

/// <summary>进行中任务摘要项 DTO（与 Python ActiveQuestEntry 1:1 对齐）。</summary>
[Serializable]
public class ActiveQuestEntryDTO
{
    public string quest_id;
    public string objective_type = "gather";
    public string target_id;
    public int current_count;
    public int required_count = 1;
}

/// <summary>维度 1：背包构成快照（5 项业务字段）。</summary>
[Serializable]
public class InventorySnapshotDTO
{
    public List<ItemCountEntryDTO> items = new List<ItemCountEntryDTO>();
    public string selected_hotbar_item = "";
    public string equipped_tool_id = "";
    public int equipped_tool_tier = 0;
    public int free_slot_count = 36;
}

/// <summary>维度 2：等级与技能快照（4 项业务字段）。</summary>
[Serializable]
public class ProgressionSnapshotDTO
{
    public int player_level = 1;
    public int player_exp = 0;
    public List<string> unlocked_skills = new List<string>();
    public int total_blocks_mined = 0;
}

/// <summary>维度 3：任务进度快照（3 项业务字段）。</summary>
[Serializable]
public class QuestStateSnapshotDTO
{
    public List<ActiveQuestEntryDTO> active_quests = new List<ActiveQuestEntryDTO>();
    public List<string> completed_quest_ids = new List<string>();
    public int completed_count = 0;
}

/// <summary>维度 4：所处群系与环境快照（5 项业务字段）。</summary>
[Serializable]
public class EnvironmentSnapshotDTO
{
    public string current_biome = "bio_plains";
    public Vector3PosDTO position = new Vector3PosDTO();
    public int loaded_chunk_radius = 5;
    public string time_of_day = "day";
    public string weather = "clear";
}

/// <summary>
/// L1 玩家实时运行时状态快照顶层模型（4 大维度共 17 项核心业务字段 ≥ 12 项硬指标）。
/// 所有字段名与 Python app/schemas.py PlayerStateSnapshot 严格一致，可直接通过 JsonUtility 极速序列化。
/// </summary>
[Serializable]
public class PlayerStateSnapshot
{
    public string schema_version = "1.0";
    public long captured_at_ms = 0;
    public float capture_cost_ms = 0f;
    public InventorySnapshotDTO inventory = new InventorySnapshotDTO();
    public ProgressionSnapshotDTO progression = new ProgressionSnapshotDTO();
    public QuestStateSnapshotDTO quest_state = new QuestStateSnapshotDTO();
    public EnvironmentSnapshotDTO environment = new EnvironmentSnapshotDTO();
}

/// <summary>发送给 Python POST /api/v1/chat_quest 的标准请求载荷 DTO。</summary>
[Serializable]
public class ChatQuestRequestDTO
{
    public string session_id;
    public string npc_id = "npc_chief";
    public string player_message;
    public PlayerStateSnapshot player_state;
    public bool request_quest = true;
    public bool enable_state_weighting = true;
}
