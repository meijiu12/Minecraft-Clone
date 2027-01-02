using UnityEngine;

/// <summary>
/// 快捷栏选中框控制器 —— 滚轮 + 数字键 1~9 切换选中格
/// 挂在 Selector 物体上
/// </summary>
public class HotbarSelector : MonoBehaviour
{
    [Header("引用")]
    [SerializeField] private RectTransform[] slots;   // 9 个槽位，按顺序 Slot_0 ~ Slot_8

    private int selectedIndex = 0;

    private void Start()
    {
        SnapToSlot(selectedIndex);
        // 初始也同步一次，保证数据层和视觉一致
        if (Inventory.Instance != null)
            Inventory.Instance.selectedHotbarIndex = Inventory.HotbarStartIndex + selectedIndex;
    }

    private void Update()
    {
        // 仅在 Playing 态响应数字键 1~9 与滚轮切换，防止在 NPC 对话框打字/滚动聊天记录时误切快捷栏
        if (GameManager.Instance != null && GameManager.Instance.State != GameManager.GameState.Playing)
            return;

        // 1) 数字键 1~9 直接跳到对应格（Alpha1+i：1→0, 2→1 ... 9→8）
        int num = InputManager.Instance.NumberKeyPressed(slots.Length);
        if (num >= 0) { Select(num); return; }

        // 2) 滚轮切换：上滚 > 0，下滚 < 0
        float scroll = InputManager.Instance.Scroll;
        if (scroll > 0f)
            Select(selectedIndex - 1);
        else if (scroll < 0f)
            Select(selectedIndex + 1);
    }

    private void LateUpdate()
    {
        // 持续对齐，防止改分辨率 / 布局重排后错位
        SnapToSlot(selectedIndex);
    }

    private void Select(int index)
    {
        if (slots == null || slots.Length == 0) return;

        // 循环切换：滚轮滚过头就绕到另一端
        selectedIndex = ((index % slots.Length) + slots.Length) % slots.Length;
        SnapToSlot(selectedIndex);

         // ★ 同步到数据层：数据层的 selectedHotbarIndex 对应 items[27+selectedIndex]
        if (Inventory.Instance != null)
            Inventory.Instance.selectedHotbarIndex = Inventory.HotbarStartIndex + selectedIndex;
    }

    private void SnapToSlot(int index)
    {
        // 用世界坐标对齐：只要 Selector 和 Slot 的 Pivot 都居中，就能完美覆盖
        transform.position = slots[index].position;
    }
}
