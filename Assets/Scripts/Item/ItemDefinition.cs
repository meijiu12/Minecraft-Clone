using UnityEngine;

/// <summary>
/// 物品类型定义 —— 每种物品一份 ScriptableObject 资产，存储物品固有属性及双端统一 ID。
/// 通过 CreateAssetMenu 在 Project 面板右键创建。
/// </summary>
[CreateAssetMenu(fileName = "NewItem", menuName = "Inventory/ItemDefinition")]
public class ItemDefinition : ScriptableObject
{
    [Header("双端统一识别")]
    [Tooltip("与 Python configs/content_registry.json 对齐的标准 ID（如 blk_oak_log / item_wooden_pickaxe）")]
    public string contentId = "";

    [Header("基本信息")]
    public string itemName;          // 显示名，如"草方块""木镐"
    public Sprite icon;              // UI 贴图（与世界方块图集 BlockAtlas.png 严格隔离）

    [Header("堆叠与成长属性")]
    public int maxStackSize = 64;    // 堆叠上限：方块64 / 苹果16 / 工具1
    [Tooltip("工具阶位：0=非工具/材料，1=木制，2=石制，3=铁制")]
    public int toolTier = 0;
    [Tooltip("推荐最低使用/获取等级（1~10）")]
    public int minLevel = 1;

    [Header("放置")]
    public bool placeable;           // 是否可放到世界里（方块=true，工具/矿材=false）
    public BlockType blockType;      // placeable=true 时，对应的世界方块类型
}
