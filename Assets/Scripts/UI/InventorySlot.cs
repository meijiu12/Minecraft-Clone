using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;   // ← 新增

/// <summary>
/// 物品栏单个格子的显示 —— 纯显示层，数据来自 Inventory
/// 挂到 InventorySlot_0 ~ InventorySlot_35
/// index 与 Inventory.items 索引一一对应（0~35）
/// </summary>
public class InventorySlot : MonoBehaviour, IPointerClickHandler 
{
    [Header("格子索引")]
    public int index;   // 对应 Inventory.items 的索引：Slot_0=0 ... Slot_35=35

    [Header("子物体引用")]
    [SerializeField] private Image itemImage;         // 物品贴图
    [SerializeField] private TextMeshProUGUI countText; // 数量文字

    private void Start()
    {
        // 订阅数据变化事件：数据一变就刷新
        Inventory.Instance.OnInventoryChanged += RefreshFromData;
        RefreshFromData();   // 订阅后立刻刷一次，显示当前数据
    }

    private void OnDestroy()
    {
        // 取消订阅，防止悬挂引用
        if (Inventory.Instance != null)
            Inventory.Instance.OnInventoryChanged -= RefreshFromData;
    }

    private void RefreshFromData()
    {
        ItemStack stack = Inventory.Instance.GetItem(index);
        Refresh(stack);
    }

    /// <summary>根据物品堆叠刷新贴图和数量显示</summary>
    public void Refresh(ItemStack stack)
    {
        if (stack == null || stack.IsEmpty)
        {
            // 空格子：贴图隐藏、数量隐藏
            itemImage.enabled = false;
            countText.enabled = false;
            return;
        }

        // 有物品：贴图显示（icon 为空时用占位颜色）
        itemImage.enabled = true;
        if (stack.def.icon != null)
            itemImage.sprite = stack.def.icon;

        // 数量 = 1 时隐藏文字（MC 风格）
        countText.enabled = stack.count > 1;
        countText.text = stack.count.ToString();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (Inventory.Instance == null || GameManager.Instance == null) return;
        if (GameManager.Instance.State != GameManager.GameState.Inventory) return;

        bool right = eventData.button == PointerEventData.InputButton.Right;
        Inventory.Instance.ClickSlot(index, right);
    }

}
