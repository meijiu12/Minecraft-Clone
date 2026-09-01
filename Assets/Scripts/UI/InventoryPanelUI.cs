using UnityEngine;

/// <summary>
/// 物品栏面板 —— 只在 Inventory 状态显示
/// </summary>
public class InventoryPanel : UIPanel
{
    protected override bool ShouldShow(GameManager.GameState state)
    {
        return state == GameManager.GameState.Inventory;
    }
}
