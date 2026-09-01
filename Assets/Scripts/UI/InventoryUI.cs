using UnityEngine;

/// <summary>
/// 物品栏开关 —— 只负责检测 E 键，把状态切换委托给 GameManager
/// 挂到 Inventory 物体上
/// </summary>
public class InventoryUI : MonoBehaviour
{
    private void Update()
    {
        if (!InputManager.Instance.InventoryPressed) return;

        // 游戏中按 E → 打开；物品栏状态按 E → 关闭
        if (GameManager.Instance.State == GameManager.GameState.Playing)
            GameManager.Instance.OpenInventory();
        else if (GameManager.Instance.State == GameManager.GameState.Inventory)
            GameManager.Instance.CloseInventory();
    }
}
