using UnityEngine;

/// <summary>
/// 方块交互 —— 左键破坏 / 右键放置
/// 挂在 Camera 上，和 BlockHighlight 协同工作
/// </summary>
[RequireComponent(typeof(Camera))]
public class BlockInteraction : MonoBehaviour
{
    [Header("交互设置")]
    [SerializeField] private float interactionRange = 8f;

    [Header("世界引用")]
    [SerializeField] private World world;

    private Camera cam;

    private void Start()
    {
        cam = GetComponent<Camera>();
    }

    private void Update()
    {
        // 如果鼠标被锁定（游戏模式），才处理交互
        if (Cursor.lockState != CursorLockMode.Locked)
            return;

        // 从屏幕中心发射射线
        Ray ray = new Ray(cam.transform.position, cam.transform.forward);

        int layerMask = ~LayerMask.GetMask("Player");  // 忽略 Player 层
        if (Physics.Raycast(ray, out RaycastHit hit, interactionRange,layerMask))
        {
            // 计算命中的方块世界坐标
            Vector3Int hitBlockPos = GetBlockPosition(hit);

            // 左键 → 破坏方块
            if (Input.GetMouseButtonDown(0))
            {
                DestroyBlock(hitBlockPos);
            }

            // 右键 → 放置方块
            if (Input.GetMouseButtonDown(1))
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
    }

    /// <summary>
    /// 在指定位置放置方块
    /// </summary>
    private void PlaceBlock(Vector3Int worldPos)
    {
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

        // 放置泥土方块（后续可以改成选择方块类型）
        chunk.SetBlock(localPos.x, localPos.y, localPos.z, BlockType.Dirt);

        // 重建本区块 Mesh
        chunk.GetComponent<ChunkRenderer>().BuildMesh();

        // 检查并重建相邻区块
        RebuildNeighborIfOnEdge(worldPos, localPos);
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
        // 玩家的 CharacterController 通常半径 0.5，高度 2
        Vector3 playerPos = transform.parent.position;
        Bounds playerBounds = new Bounds(
            playerPos + Vector3.up,  // CharacterController 中心偏上
            new Vector3(1f, 2f, 1f)
        );

        Bounds blockBounds = new Bounds(
            (Vector3)worldPos + Vector3.one * 0.5f,
            Vector3.one
        );

        return playerBounds.Intersects(blockBounds);
    }
}
