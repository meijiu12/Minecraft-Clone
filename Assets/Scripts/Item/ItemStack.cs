using UnityEngine;

/// <summary>
/// 物品堆叠数据类 —— 一种物品定义 + 当前数量
/// 纯数据，不依赖 MonoBehaviour；用 class（引用类型）方便光标物品与格子交换
/// 空格子 = def 为 null
/// </summary>
public class ItemStack
{
    public ItemDefinition def;   // 这是哪种物品（引用定义资产）；null = 空
    public int count;            // 当前数量

    public bool IsEmpty => def == null || count <= 0;
    public bool IsFull  => def != null && count >= def.maxStackSize;

    public ItemStack(ItemDefinition def, int count)
    {
        this.def = def;
        this.count = count;
    }

    /// <summary>尝试加入 amount 个，返回没能加入的剩余数量（>=0）</summary>
    public int Add(int amount)
    {
        int space = def.maxStackSize - count;
        int added = Mathf.Min(space, amount);
        count += added;
        return amount - added;
    }

    /// <summary>尝试移除 amount 个，返回实际移除的数量</summary>
    public int Remove(int amount)
    {
        int removed = Mathf.Min(count, amount);
        count -= removed;
        return removed;
    }
}
