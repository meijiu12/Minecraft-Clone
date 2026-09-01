using UnityEngine;
using UnityEngine.UI;
using TMPro;   

/// <summary>
/// 快捷栏单个格子的显示 —— 纯显示层，数据来自 Inventory
/// 挂到 Slot_0 ~ Slot_8
/// </summary>
public class HotbarSlot : MonoBehaviour
{
    [Header("格子索引")]
    public int index = 27;   // 对应 Inventory.items 的索引，Slot_0=27 ... Slot_8=35

    [Header("子物体引用")]
    [SerializeField] private Image itemImage;   // 物品贴图
    [SerializeField] private TextMeshProUGUI countText;    // 数量文字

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
}
