using UnityEngine;
using System.Collections.Generic;
using System.Collections;

/// <summary>
/// 世界管理器 —— 无限世界：以玩家为中心动态加载/卸载区块
/// </summary>
public class World : MonoBehaviour
{
    [Header("世界设置")]
    [SerializeField] private int renderDistance = 4;  // 渲染半径（区块数），如 4 = 玩家周围 9×9=81 个区块
    [SerializeField] private int loadRadiusExtra = 1; // 加载比渲染多 1 圈，确保区块在"后台"提前准备好

    [Header("玩家")]
    [SerializeField] private Transform player;

    private TerrainGenerator terrainGenerator;

    // 改用 Dictionary，Key 为区块坐标 (cx, cz)，支持负数坐标
    private Dictionary<Vector2Int, Chunk> chunks = new Dictionary<Vector2Int, Chunk>();

    // 记录上一帧玩家所在区块，用于检测是否需要加载/卸载
    private Vector2Int lastPlayerChunk;

    private void Awake()
    {
        terrainGenerator = GetComponent<TerrainGenerator>();
    }

    private void Start()
    {
        if (player == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) player = playerObj.transform;
        }

        // 获取初始玩家位置所在区块
        lastPlayerChunk = GetChunkCoordFromWorldPos(player.position);
        // 首次加载
        LoadChunksAround(lastPlayerChunk);
    }

    private void Update()
    {
        if (player == null) return;

        Vector2Int currentChunk = GetChunkCoordFromWorldPos(player.position);

        // 只有玩家跨区块时才触发加载/卸载
        if (currentChunk != lastPlayerChunk)
        {
            LoadChunksAround(currentChunk);
            UnloadDistantChunks(currentChunk);
            lastPlayerChunk = currentChunk;
        }
    }

    // ==================== 区块坐标工具 ====================

    /// <summary>
    /// 世界坐标 -> 区块坐标
    /// 注意：负数坐标需要 floor 而非截断
    /// </summary>
    public static Vector2Int GetChunkCoordFromWorldPos(Vector3 worldPos)
    {
        return new Vector2Int(
            Mathf.FloorToInt(worldPos.x / Chunk.Width),
            Mathf.FloorToInt(worldPos.z / Chunk.Depth)
        );
    }

    /// <summary>
    /// 根据世界坐标查找所属区块（无限世界版，不存在就返回 null）
    /// </summary>
    public Chunk GetChunkAt(Vector3Int worldPos)
    {
        Vector2Int coord = new Vector2Int(
            Mathf.FloorToInt((float)worldPos.x / Chunk.Width),
            Mathf.FloorToInt((float)worldPos.z / Chunk.Depth)
        );
        chunks.TryGetValue(coord, out Chunk chunk);
        return chunk;
    }

    /// <summary>
    /// 根据区块坐标获取区块
    /// </summary>
    public Chunk GetChunkByCoord(int cx, int cz)
    {
        chunks.TryGetValue(new Vector2Int(cx, cz), out Chunk chunk);
        return chunk;
    }

    /// <summary>
    /// 世界坐标 -> 区块内本地坐标
    /// </summary>
    public Vector3Int WorldToLocal(Vector3Int worldPos)
    {
        int cx = Mathf.FloorToInt((float)worldPos.x / Chunk.Width);
        int cz = Mathf.FloorToInt((float)worldPos.z / Chunk.Depth);

        int localX = worldPos.x - cx * Chunk.Width;
        int localZ = worldPos.z - cz * Chunk.Depth;

        // 处理负数情况（C# 的 % 对负数结果仍为负）
        if (localX < 0) localX += Chunk.Width;
        if (localZ < 0) localZ += Chunk.Depth;

        return new Vector3Int(localX, worldPos.y, localZ);
    }

    // ==================== 区块加载/卸载 ====================

    /// <summary>
    /// 以 center 为中心，加载 (loadRadius) 圈内的所有区块
    /// loadRadius = renderDistance + loadRadiusExtra
    /// </summary>
    private void LoadChunksAround(Vector2Int center)
    {
        int loadRadius = renderDistance + loadRadiusExtra;

        for (int dx = -loadRadius; dx <= loadRadius; dx++)
        {
            for (int dz = -loadRadius; dz <= loadRadius; dz++)
            {
                Vector2Int coord = new Vector2Int(center.x + dx, center.y + dz);
                if (!chunks.ContainsKey(coord))
                {
                    StartCoroutine(CreateChunkAsync(coord.x, coord.y));
                }
            }
        }
    }

    /// <summary>
    /// 卸载距离中心超过 loadRadius 的区块
    /// </summary>
    private void UnloadDistantChunks(Vector2Int center)
    {
        int loadRadius = renderDistance + loadRadiusExtra + 1; // 多保留一圈缓冲

        List<Vector2Int> toRemove = new List<Vector2Int>();
        foreach (var kvp in chunks)
        {
            int dx = Mathf.Abs(kvp.Key.x - center.x);
            int dz = Mathf.Abs(kvp.Key.y - center.y);
            if (dx > loadRadius || dz > loadRadius)
            {
                toRemove.Add(kvp.Key);
            }
        }

        foreach (var coord in toRemove)
        {
            if (chunks.TryGetValue(coord, out Chunk chunk))
            {
                Destroy(chunk.gameObject);
                chunks.Remove(coord);
            }
        }
    }

    /// <summary>
    /// 异步创建一个区块（分帧生成避免卡顿）
    /// </summary>
    private IEnumerator CreateChunkAsync(int cx, int cz)
    {
        GameObject chunkObj = new GameObject($"Chunk_{cx}_{cz}");
        chunkObj.transform.parent = transform;
        chunkObj.transform.position = new Vector3(cx * Chunk.Width, 0, cz * Chunk.Depth);

        Chunk chunk = chunkObj.AddComponent<Chunk>();
        chunk.Initialize();

        ChunkRenderer renderer = chunkObj.AddComponent<ChunkRenderer>();
        renderer.SetChunkCoord(cx, cz);
        renderer.SetWorldReference(this);

        // 生成地形
        terrainGenerator.GenerateTerrain(chunk);

        // 分帧构建 Mesh（将 BuildMesh() 拆分为协程版本）
        yield return StartCoroutine(renderer.BuildMeshAsync());

        chunks[new Vector2Int(cx, cz)] = chunk;
    }

    // ==================== 兼容旧接口 ====================

    /// <summary>
    /// 获取指定区块索引对应的区块（兼容旧接口，调用 GetChunkByCoord）
    /// </summary>
    public Chunk GetChunkByIndex(int cx, int cz)
    {
        return GetChunkByCoord(cx, cz);
    }
}
