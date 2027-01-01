using System;
using UnityEngine;

/// <summary>
/// 村庄 NPC 基础元数据定义（与 Python configs/content_registry.json 的 npcs 清单严格对齐）。
/// </summary>
[Serializable]
public class NpcProfile
{
    [Tooltip("与 Python content_registry.json 对齐的标准 NPC ID（如 npc_chief）")]
    public string npcId = "npc_chief";

    [Tooltip("NPC 中文显示名（将渲染于 3D 世界空间名牌与对话面板标题）")]
    public string displayName = "村长·林恩";

    [Tooltip("NPC 职业与职能头衔")]
    public string roleTitle = "新手营地统筹者";

    [Tooltip("玩家按 F 交互时默认触发的开场问句（Week 3 对话面板可由玩家自由输入）")]
    public string defaultPrompt = "你好，请结合我当前的等级、群系与背包状态，为我推荐一个合适的任务。";

    [Tooltip("NPC 服装主色（用于体素风格 3D 躯干区分）")]
    public Color robeColor = new Color(0.20f, 0.48f, 0.78f);

    [Tooltip("NPC 围巾/腰带点缀色")]
    public Color accentColor = new Color(0.92f, 0.76f, 0.25f);

    [Tooltip("相对新手村庄中央广场中心的站位偏移（X, Z）")]
    public Vector2 plazaOffset = new Vector2(-4f, 2f);
}
