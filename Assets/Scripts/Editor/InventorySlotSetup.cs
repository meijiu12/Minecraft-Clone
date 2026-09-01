using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 一键配置物品栏 36 个格子的编辑器工具：
/// 1. 统一命名（去掉多余空格）
/// 2. 自动挂 InventorySlot 组件
/// 3. 自动找 ItemImage / CountText 子物体并赋值
/// 4. 按格子名里的数字设置 index（0~35）
/// </summary>
public static class InventorySlotSetup
{
    [MenuItem("Tools/Inventory/配置 36 个 Slot(挂脚本+引用+index)")]
    public static void SetupAllSlots()
    {
        int configured = 0;
        int failed = 0;

        // 遍历场景里所有名字以 InventorySlot 开头的物体（含隐藏的）
        foreach (GameObject go in Object.FindObjectsOfType<GameObject>(true))
        {
            if (!go.name.StartsWith("InventorySlot"))
                continue;

            // 1. 去掉名字里的空格，统一命名
            string cleaned = go.name.Replace(" ", "");
            if (go.name != cleaned)
                go.name = cleaned;

            // 2. 从名字里解析 index（"InventorySlot_28" -> 28）
            int index;
            if (!int.TryParse(cleaned.Substring("InventorySlot_".Length), out index))
            {
                Debug.LogWarning("无法解析索引：" + cleaned);
                failed++;
                continue;
            }

            // 3. 挂 InventorySlot 组件（没有才挂）
            InventorySlot slot = go.GetComponent<InventorySlot>();
            if (slot == null)
                slot = go.AddComponent<InventorySlot>();

            // 4. 设置 index（public 字段，可直接赋值）
            slot.index = index;

            // 5. 找子物体引用
            Image itemImage = go.transform.Find("ItemImage")?.GetComponent<Image>();
            TextMeshProUGUI countText = go.transform.Find("CountText")?.GetComponent<TextMeshProUGUI>();

            if (itemImage == null || countText == null)
            {
                Debug.LogError($"{cleaned} 缺少 ItemImage 或 CountText 子物体！");
                failed++;
                continue;
            }

            // 用 SerializedObject 写入私有 [SerializeField] 字段
            SerializedObject so = new SerializedObject(slot);
            so.FindProperty("itemImage").objectReferenceValue = itemImage;
            so.FindProperty("countText").objectReferenceValue = countText;
            so.ApplyModifiedProperties();

            configured++;
        }

        Debug.Log($"配置完成：成功 {configured} 个，失败 {failed} 个。记得 Ctrl+S 保存场景。");
    }
}
