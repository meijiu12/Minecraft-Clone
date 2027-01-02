using System;
using UnityEngine;

/// <summary>
/// 方块交互 —— 左键破坏 / 右键放置
/// 挂在 Camera 上，和 BlockHighlight 协同工作
/// </summary>
[RequireComponent(typeof(Camera))]
public class BlockInteraction : MonoBehaviour
{
    /// <summary>方块成功被玩家破坏时广播（供 L1 玩家成长与任务追踪模块订阅）</summary>
    public static event Action<BlockType, Vector3Int> OnBlockMined;

    /// <summary>方块成功被玩家放置时广播（供任务建造进度追踪模块订阅）</summary>
    public static event Action<BlockType, Vector3Int> OnBlockPlaced;
    [Header("交互设置")]
    [SerializeField] private float interactionRange = 8f;

    [Header("世界引用")]
    [SerializeField] private World world;

    [Header("玩家引用")]
    [SerializeField] private Transform playerRoot;   // Player 根节点（重叠检测用）

    private Camera cam;

    [Header("掉落物")]
    [SerializeField] private ItemDefinition grassBlockItem;   // 草方块的物品定义（拖 GrassBlock.asset）

    private void Start()
    {
        cam = GetComponent<Camera>();
    }

    private void Update()
    {
        // 如果鼠标被锁定（游戏模式），才处理交互
        if (Cursor.lockState != CursorLockMode.Locked)
            return;

        // 准星正聚焦于村庄 NPC 时屏蔽方块挖掘/放置，防止误拆 NPC 身后亭台方块
        if (NpcInteractionController.Instance != null && NpcInteractionController.Instance.FocusedNpc != null)
            return;

        // 从屏幕中心发射射线
        Ray ray = new Ray(cam.transform.position, cam.transform.forward);

        int layerMask = ~LayerMask.GetMask("Player", "NPC");  // 忽略 Player 与 NPC 层，防止点击 NPC 误破坏/误放置方块
        if (Physics.Raycast(ray, out RaycastHit hit, interactionRange,layerMask))
        {
            // 计算命中的方块世界坐标
            Vector3Int hitBlockPos = GetBlockPosition(hit);

            // 左键 → 破坏方块
            if (InputManager.Instance.BreakPressed)
            {
                DestroyBlock(hitBlockPos);
            }

            // 右键 → 放置方块
            if (InputManager.Instance.PlacePressed)
            {
                Vector3Int placePos = hitBlockPos + Vector3Int.RoundToInt(hit.normal);
                PlaceBlock(placePos);
            }
        }
    }

    /// <summary>
    /// 根据射线命中信息计算方块的世界坐标
    /// </summary>
    private Vector3Int GetBlockPosition(RaycastHit hit)
    {
        // 从命中点沿法线方向稍微后退，得到方块内部点
        Vector3 innerPoint = hit.point - hit.normal * 0.01f;
        return new Vector3Int(
            Mathf.FloorToInt(innerPoint.x),
            Mathf.FloorToInt(innerPoint.y),
            Mathf.FloorToInt(innerPoint.z)
        );
    }

    /// <summary>
    /// 破坏指定位置的方块
    /// </summary>
    private void DestroyBlock(Vector3Int worldPos)
    {
        Chunk chunk = world.GetChunkAt(worldPos);
        if (chunk == null) return;

        // 转换为区块本地坐标
        Vector3Int localPos = world.WorldToLocal(worldPos);

        // 基岩不可破坏
        BlockType block = chunk.GetBlock(localPos.x, localPos.y, localPos.z);
        if (block == BlockType.Bedrock)
        {
            Debug.Log("基岩不可破坏！");
            return;
        }

        if (block == BlockType.Air)
            return;

        // 修改数据
        chunk.SetBlock(localPos.x, localPos.y, localPos.z, BlockType.Air);

        // 重建本区块 Mesh
        chunk.GetComponent<ChunkRenderer>().BuildMesh();

        // 检查并重建相邻区块（如果在区块边缘）
        RebuildNeighborIfOnEdge(worldPos, localPos);

        // 生成掉落物并通知订阅者（L1 状态感知与挖掘统计）
        SpawnDrop(block, worldPos);
        OnBlockMined?.Invoke(block, worldPos);

    }

        /// <summary>破坏方块后生成掉落物</summary>
    private void SpawnDrop(BlockType block, Vector3Int worldPos)
    {
        // ★ 从方块定义里拿掉落物，数据驱动（不再硬编码）
        BlockDefinition blockDef = BlockDatabase.Get(block);
        if (blockDef == null || blockDef.dropItem == null) return;   // 未注册 / 不掉

        GameObject go = new GameObject("ItemEntity");
        go.transform.position = (Vector3)worldPos + Vector3.one * 0.5f;   // ★ 方块中心
        ItemEntity entity = go.AddComponent<ItemEntity>();
        entity.Initialize(blockDef.dropItem, 1);                            // 掉 1 个
    }

    

    /// <summary>获取快捷栏当前选中的可放置物品；空手或不可放置返回 null</summary>
    private ItemStack GetSelectedPlaceableItem()
    {
        if (Inventory.Instance == null) return null;

        ItemStack selected = Inventory.Instance.GetItem(Inventory.Instance.selectedHotbarIndex);

        if (selected == null || selected.IsEmpty) return null;   // 空手
        if (!selected.def.placeable) return null;                // 不可放置

        return selected;
    }

    /// <summary>
    /// 在指定位置放置方块
    /// </summary>
    private void PlaceBlock(Vector3Int worldPos)
    {
        // ★ 先获取选中的可放置物品；空手/不可放置直接返回
        ItemStack selected = GetSelectedPlaceableItem();
        if (selected == null) return;

        Chunk chunk = world.GetChunkAt(worldPos);
        if (chunk == null) return;

        // 转换为区块本地坐标
        Vector3Int localPos = world.WorldToLocal(worldPos);

        // 位置已被占用？
        BlockType existingBlock = chunk.GetBlock(localPos.x, localPos.y, localPos.z);
        if (existingBlock != BlockType.Air)
            return;

        // 检查是否和玩家重叠
        if (IsPositionOccupiedByPlayer(worldPos))
            return;

        // ★ 放置选中物品对应的方块类型（不再是硬编码的 currentBlock）
        chunk.SetBlock(localPos.x, localPos.y, localPos.z, selected.def.blockType);

        // 重建本区块 Mesh
        chunk.GetComponent<ChunkRenderer>().BuildMesh();

        // 检查并重建相邻区块
        RebuildNeighborIfOnEdge(worldPos, localPos);

        // ★ 放置成功后，消耗 1 个并广播放置事件
        Inventory.Instance.ConsumeItem(Inventory.Instance.selectedHotbarIndex, 1);
        OnBlockPlaced?.Invoke(selected.def.blockType, worldPos);
    }

    /// <summary>
    /// 如果方块在区块边缘，重建相邻区块
    /// </summary>
    private void RebuildNeighborIfOnEdge(Vector3Int worldPos, Vector3Int localPos)
    {
        int cx = Mathf.FloorToInt((float)worldPos.x / Chunk.Width);
        int cz = Mathf.FloorToInt((float)worldPos.z / Chunk.Depth);

        // 左边缘 (x=0) → 重建左边区块
        if (localPos.x == 0)
            RebuildChunkIfExists(cx - 1, cz);

        // 右边缘 (x=15) → 重建右边区块
        if (localPos.x == Chunk.Width - 1)
            RebuildChunkIfExists(cx + 1, cz);

        // 后边缘 (z=0) → 重建后面区块
        if (localPos.z == 0)
            RebuildChunkIfExists(cx, cz - 1);

        // 前边缘 (z=15) → 重建前面区块
        if (localPos.z == Chunk.Depth - 1)
            RebuildChunkIfExists(cx, cz + 1);
    }

    /// <summary>
    /// 重建指定索引的区块（如果存在）
    /// </summary>
    private void RebuildChunkIfExists(int cx, int cz)
    {
        Chunk neighborChunk = world.GetChunkByIndex(cx, cz);
        if (neighborChunk != null)
        {
            neighborChunk.GetComponent<ChunkRenderer>().BuildMesh();
        }
    }

    /// <summary>
    /// 检查指定位置是否和玩家重叠
    /// </summary>
    private bool IsPositionOccupiedByPlayer(Vector3Int worldPos)
    {
        if (playerRoot == null)
            return false;

        // 优先读 BoxCollider 真实包围盒，贴合 0.6×1.8×0.6 的碰撞体
        BoxCollider box = playerRoot.GetComponent<BoxCollider>();
        Bounds playerBounds = box != null
            ? box.bounds
            : new Bounds(playerRoot.position + Vector3.up, new Vector3(1f, 2f, 1f));

        // ★ 玩家包围盒向内缩 0.1，容忍"贴边"：贴墙/踩顶面时的边界接触不算占用
        playerBounds.Expand(-0.1f);
        
        Bounds blockBounds = new Bounds(
            (Vector3)worldPos + Vector3.one * 0.5f,
            Vector3.one
        );

        return playerBounds.Intersects(blockBounds);
    }
}
