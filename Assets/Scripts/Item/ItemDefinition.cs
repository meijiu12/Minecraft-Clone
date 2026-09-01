using UnityEngine;

/// <summary>
/// 物品类型定义 —— 每种物品一份资产，存"这类物品"的固定属性
/// 通过 CreateAssetMenu 在 Project 面板右键创建
/// </summary>
[CreateAssetMenu(fileName = "NewItem", menuName = "Inventory/ItemDefinition")]
public class ItemDefinition : ScriptableObject
{
    [Header("基本信息")]
    public string itemName;          // 显示名，如"草方块""雪球"
    public Sprite icon;              // UI 贴图

    [Header("堆叠")]
    public int maxStackSize = 64;    // 堆叠上限：方块64 / 雪球16 / 药水8

    [Header("放置")]
    public bool placeable;           // 是否可放到世界里（方块=true，药水=false）
    public BlockType blockType;      // placeable=true 时，对应的世界方块类型
}
