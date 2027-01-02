using System;
using System.Collections.Generic;

/// <summary>
/// Unity ↔ Python 双端 L3/L4 响应与任务校验数据传输对象集合（W3D1 核心契约）。
///
/// 设计约束：
/// 1. 字段名与 Python 后端 app/schemas.py 100% 保持 snake_case 一致，可直接通过 Unity 原生
///    JsonUtility 实现零第三方依赖、亚毫秒级反序列化；
/// 2. 针对 Unity JsonUtility 会将 null 引用字段序列化为空对象/空字符串的固有特性，将
///    普通请求、带 L4 重试反馈请求与 Mock 故障注入请求拆分为独立 DTO，杜绝触发 FastAPI 422 校验错误。
/// </summary>

/// <summary>L4 规则校验结果传输对象（与 Python ValidationReportDTO 1:1 对齐）。</summary>
[Serializable]
public class ValidationReportDTO
{
    public bool passed = true;
    public List<string> hit_rules = new List<string>();
    public List<string> reject_reasons = new List<string>();
    public List<string> fix_suggestions = new List<string>();
}

/// <summary>带 L4 校验失败反馈的单次受控重试请求载荷 DTO。</summary>
[Serializable]
public class ChatQuestRetryRequestDTO
{
    public string session_id;
    public string npc_id = "npc_chief";
    public string player_message;
    public PlayerStateSnapshot player_state;
    public bool request_quest = true;
    public bool enable_state_weighting = true;
    public ValidationReportDTO retry_feedback;
}

/// <summary>仅用于 Mock 模式 5 类故障定向注入测试的请求载荷 DTO。</summary>
[Serializable]
public class ChatQuestDebugRequestDTO
{
    public string session_id;
    public string npc_id = "npc_chief";
    public string player_message;
    public PlayerStateSnapshot player_state;
    public bool request_quest = true;
    public bool enable_state_weighting = true;
    public string debug_mock_mode = "normal";
}

/// <summary>知识条目精简反序列化模型（用于客户端可解释性 Top-5 证据侧栏展示）。</summary>
[Serializable]
public class KnowledgeItemDTO
{
    public string id = "";
    public string content_id = "";
    public string name = "";
    public string category = "";
    public List<string> aliases = new List<string>();
    public string obtain_method = "";
    public int min_level = 1;
    public int max_level = 10;
    public List<string> biomes = new List<string>();
    public string rarity = "common";
    public List<string> related_ids = new List<string>();
    public bool game_implemented = false;
    public string description = "";
}

/// <summary>条件加权检索单条候选的四因子得分明细 DTO。</summary>
[Serializable]
public class ScoreBreakdownDTO
{
    public float sem_score;
    public float level_score;
    public float biome_score;
    public float progress_score;
    public float final_score;
}

/// <summary>检索排序后输出的单个候选知识命中项 DTO。</summary>
[Serializable]
public class RetrievedKnowledgeHitDTO
{
    public int rank;
    public KnowledgeItemDTO item = new KnowledgeItemDTO();
    public string chunk_text = "";
    public ScoreBreakdownDTO scores = new ScoreBreakdownDTO();
}

/// <summary>任务物品奖励单项 DTO（须存在于 GameContentRegistry 合法白名单）。</summary>
[Serializable]
public class QuestRewardEntryDTO
{
    public string item_id = "";
    public string item_name = "";
    public int count = 1;
}

/// <summary>
/// 结构化动态任务载荷 DTO（完整涵盖任务书要求的全部 7 项核心要素：
/// 目标类型、对象、数量、地点/群系、难度、奖励及引用依据与生成理由）。
/// </summary>
[Serializable]
public class QuestPayloadDTO
{
    public string quest_id = "";
    public string title = "";
    public string description = "";
    public string giver_npc_id = "npc_chief";
    public string objective_type = "gather";
    public string target_id = "";
    public string target_name = "";
    public int target_count = 1;
    public string target_biome = "bio_plains";
    public Vector3PosDTO target_position_hint;
    public int difficulty_level = 1;
    public List<string> required_skills = new List<string>();
    public List<QuestRewardEntryDTO> rewards = new List<QuestRewardEntryDTO>();
    public int reward_exp = 50;
    public List<string> cited_kb_ids = new List<string>();
    public string rationale = "";
}

/// <summary>Python 服务端分阶段处理耗时拆解 DTO（毫秒）。</summary>
[Serializable]
public class TimingBreakdownDTO
{
    public float retrieve_ms;
    public float llm_ms;
    public float total_ms;
}

/// <summary>Python GET /api/v1/health 轻量探测响应模型（供 UI 顶栏展示后端在线与模型状态）。</summary>
[Serializable]
public class HealthProbeDTO
{
    public string status = "";
    public string llm_provider = "";
    public string llm_model = "";
    public int kb_entry_count = 0;
}

/// <summary>Python POST /api/v1/chat_quest 标准响应顶层模型。</summary>
[Serializable]
public class ChatQuestResponseDTO
{
    public string session_id = "";
    public int turn_index = 1;
    public string npc_id = "npc_chief";
    public string npc_name = "";
    public string reply_text = "";
    public bool has_quest = false;
    public QuestPayloadDTO quest;
    public List<RetrievedKnowledgeHitDTO> retrieved_top_k = new List<RetrievedKnowledgeHitDTO>();
    public string llm_provider = "";
    public string model_name = "";
    public bool used_cache = false;
    public TimingBreakdownDTO timing = new TimingBreakdownDTO();
}
