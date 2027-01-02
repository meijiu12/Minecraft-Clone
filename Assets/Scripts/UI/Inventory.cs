using UnityEngine;
using System;

/// <summary>
/// 库存单例 —— 物品栏数据的唯一来源（单一数据源）
/// 索引 0~35 对应物品栏 36 格；27~35 与快捷栏共用
/// </summary>
public class Inventory : MonoBehaviour
{
    public static Inventory Instance { get; private set; }

    public const int SlotCount = 36;
    public const int HotbarStartIndex = 27;
    /// <summary>光标物品（鼠标上拿着的物品），独立于 36 格之外</summary>
    public ItemStack cursorStack = new ItemStack(null, 0);
    private ItemStack[] items;
    public int selectedHotbarIndex = HotbarStartIndex;

    /// <summary>数据变化时广播，UI 监听刷新</summary>
    public event Action OnInventoryChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // 初始化 36 个空格子（空格子 = def 为 null）
        items = new ItemStack[SlotCount];
        for (int i = 0; i < SlotCount; i++)
            items[i] = new ItemStack(null, 0);
    }

    // ===== 查询 =====
    public ItemStack GetItem(int index) => items[index];

    // ===== 修改（都走 NotifyChanged） =====
    public void SetItem(int index, ItemStack stack)
    {
        items[index] = stack;
        NotifyChanged();
    }

    public void SwapItems(int a, int b)
    {
        ItemStack tmp = items[a];
        items[a] = items[b];
        items[b] = tmp;
        NotifyChanged();
    }

    /// <summary>第一个空格子；没有返回 -1</summary>
    public int FirstEmptySlot()
    {
        for (int i = 0; i < SlotCount; i++)
            if (items[i].IsEmpty)
                return i;
        return -1;
    }

    /// <summary>预留：尝试加入物品，返回没装下的剩余数量</summary>
    public int AddItem(ItemStack stack)
    {
        int remaining = stack.count;

        // 快捷栏(27~35)优先，再主体(0~26)
        remaining = StackIntoExisting(stack, remaining, HotbarStartIndex, SlotCount);   // 快捷栏堆同类
        remaining = StackIntoExisting(stack, remaining, 0, HotbarStartIndex);           // 主体堆同类
        remaining = PlaceIntoEmpty(stack, remaining, HotbarStartIndex, SlotCount);      // 快捷栏放空格
        remaining = PlaceIntoEmpty(stack, remaining, 0, HotbarStartIndex);              // 主体放空格

        NotifyChanged();
        return remaining;
    }

    /// <summary>在 [from, to) 区间内，把物品堆进已有同类堆</summary>
    private int StackIntoExisting(ItemStack stack, int remaining, int from, int to)
    {
        for (int i = from; i < to && remaining > 0; i++)
        {
            ItemStack slot = items[i];
            if (!slot.IsEmpty && slot.def == stack.def && !slot.IsFull)
                remaining = slot.Add(remaining);
        }
        return remaining;
    }

    /// <summary>在 [from, to) 区间内，把物品放进空格子</summary>
    private int PlaceIntoEmpty(ItemStack stack, int remaining, int from, int to)
    {
        for (int i = from; i < to && remaining > 0; i++)
        {
            if (items[i].IsEmpty)
            {
                ItemStack slot = new ItemStack(stack.def, 0);
                remaining = slot.Add(remaining);
                items[i] = slot;
            }
        }
        return remaining;
    }

    /// <summary>从指定格子消耗 amount 个；返回实际消耗的数量</summary>
    public int ConsumeItem(int index, int amount)
    {
        ItemStack stack = items[index];
        if (stack == null || stack.IsEmpty) return 0;   // 空格子，没得消耗

        int removed = stack.Remove(amount);             // Remove 返回实际移除数
        if (stack.count <= 0)
            items[index] = new ItemStack(null, 0);      // 减没了 → 换空盒子

        NotifyChanged();
        return removed;
    }


    /// <summary>点击格子：左键或右键</summary>
    /// <param name="index">格子索引</param>
    public void ClickSlot(int index, bool rightClick)
    {
        if (index < 0 || index >= SlotCount) return;   // 防御：非法索引直接忽略
        if (rightClick) RightClickSlot(index);
        else            LeftClickSlot(index);
        NotifyChanged();                               // 改完统一广播，UI 刷新
    }

    private void LeftClickSlot(int index)
    {
        ItemStack slot = items[index];     // 被点的格子
        ItemStack cursor = cursorStack;    // 光标物品

        if (cursor.IsEmpty && slot.IsEmpty) return;   // 情况1：都空

        if (cursor.IsEmpty)                            // 情况2：光标空 → 拿起整格
        {
            cursorStack = slot;
            items[index] = new ItemStack(null, 0);
        }
        else if (slot.IsEmpty)                         // 情况3：光标有、格子空 → 放下整格
        {
            items[index] = cursor;
            cursorStack = new ItemStack(null, 0);
        }
        else if (slot.def == cursor.def)               // 情况4a：同种 → 堆叠
        {
            int remaining = slot.Add(cursor.count);    // 往格子里装，返回装不下的剩余
            cursorStack = remaining <= 0
                ? new ItemStack(null, 0)               // 全装下了 → 光标清空
                : new ItemStack(cursor.def, remaining);// 装不下 → 光标剩 remaining
        }
        else                                           // 情况4b：异种 → 交换
        {
            items[index] = cursor;
            cursorStack = slot;
        }
    }

    private void RightClickSlot(int index)
    {
        ItemStack slot = items[index];     // 被点的格子
        ItemStack cursor = cursorStack;    // 光标物品

        if (cursor.IsEmpty && slot.IsEmpty) return;        // 都空

        if (cursor.IsEmpty)                                 // 光标空 → 拿起一半
        {
            int half = (slot.count + 1) / 2;               // 向上取整：3→2，1→1
            cursorStack = new ItemStack(slot.def, half);   // ★ 光标拿到"新盒子"装一半
            slot.count -= half;                            // 格子里减掉一半
            if (slot.count <= 0) items[index] = new ItemStack(null, 0);   // 减没了 → 换空盒子
        }
        else if (slot.IsEmpty)                             // 光标有、格子空 → 放 1 个
        {
            items[index] = new ItemStack(cursor.def, 1);   // 格子装 1 个
            cursor.count--;                                // 光标减 1
            if (cursor.count <= 0) cursorStack = new ItemStack(null, 0);
        }
        else if (slot.def == cursor.def && !slot.IsFull)   // 同种且未满 → 放 1 个
        {
            slot.count++;                                  // 格子 +1
            cursor.count--;                                // 光标 -1
            if (cursor.count <= 0) cursorStack = new ItemStack(null, 0);
        }
        else                                               // 异种（或同种已满）→ 交换
        {
            items[index] = cursor;
            cursorStack = slot;
        }
    }

    /// <summary>关闭物品栏时把光标物品放回物品栏</summary>
    public void ReturnCursorToInventory()
    {
        if (cursorStack == null || cursorStack.IsEmpty) return;   // 光标本来就没东西，直接返回

        int remaining = AddItem(cursorStack);                     // 把光标物品尽量塞回物品栏
        cursorStack = remaining > 0
            ? new ItemStack(cursorStack.def, remaining)           // 塞不下 → 光标剩 remaining 个
            : new ItemStack(null, 0);                             // 全塞下了 → 光标清空
        NotifyChanged();                                          // 光标变化也要广播，刷新 CursorItem
    }



    private void NotifyChanged()
    {
        OnInventoryChanged?.Invoke();
    }
}
