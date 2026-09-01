using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 光标物品显示 —— 跟随鼠标的图标 + 数量
/// 挂到 Inventory/CursorItem 物体上
/// </summary>
public class CursorItem : MonoBehaviour
{
    [Header("子物体引用")]
    [SerializeField] private Image itemImage;           // CursorItem/ItemImage
    [SerializeField] private TextMeshProUGUI countText; // CursorItem/CountText
    [SerializeField] private RectTransform rectTransform;

    private void Awake()
    {
        // 光标物品永远不参与点击检测，否则会挡住鼠标下的格子，导致"放不下"
        foreach (var graphic in GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;
    }

    private void Start()
    {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        Inventory.Instance.OnInventoryChanged += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (Inventory.Instance != null)
            Inventory.Instance.OnInventoryChanged -= Refresh;
    }

    private void Update()
    {
        if (Inventory.Instance == null || !gameObject.activeSelf) return;
        rectTransform.position = InputManager.Instance.MousePosition;   // 跟随鼠标
    }

    private void Refresh()
    {
        ItemStack stack = Inventory.Instance.cursorStack;
        bool show = stack != null && !stack.IsEmpty;
        gameObject.SetActive(show);                    // 显隐由数据驱动

        if (!show) return;

        itemImage.enabled = true;
        if (stack.def.icon != null)
            itemImage.sprite = stack.def.icon;

        countText.enabled = stack.count > 1;           // 数量=1 隐藏（MC 风格）
        countText.text = stack.count.ToString();
    }
}
