using UnityEngine;
using System.Collections.Generic;
using System.Collections;

/// <summary>
/// 世界管理器 —— 无限世界：以玩家为中心动态加载/卸载区块
/// </summary>
public class World : MonoBehaviour
{
    [Header("世界设置")]
    [SerializeField] private int renderDistance = 4;
    [SerializeField] private int loadRadiusExtra = 1;

    [Header("玩家")]
    [SerializeField] private Transform player;

    [Header("Debug 可视化")]
    [SerializeField] private bool showChunkBorders = false;
    [SerializeField] private Color borderColorX = Color.red;
    [SerializeField] private Color borderColorZ = Color.blue;
    [SerializeField] private Color borderColorY = Color.green;

    private TerrainGenerator terrainGenerator;
    private Dictionary<Vector2Int, Chunk> chunks = new Dictionary<Vector2Int, Chunk>();
    private Vector2Int lastPlayerChunk;
    private GameObject borderLinesContainer;

    /// <summary>当前世界已加载区块半径（renderDistance + loadRadiusExtra），供 L1 状态快照读取。</summary>
    public int LoadedChunkRadius => renderDistance + loadRadiusExtra;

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

        lastPlayerChunk = GetChunkCoordFromWorldPos(player.position);
        LoadChunksAround(lastPlayerChunk);
    }

    private void Update()
    {
        if (InputManager.Instance.ToggleGizmosPressed)
        {
            ToggleChunkBorders();
        }

        if (player == null) return;

        Vector2Int currentChunk = GetChunkCoordFromWorldPos(player.position);

        if (currentChunk != lastPlayerChunk)
        {
            LoadChunksAround(currentChunk);
            UnloadDistantChunks(currentChunk);
            lastPlayerChunk = currentChunk;
        }
    }

    // ==================== 区块坐标工具 ====================

    public static Vector2Int GetChunkCoordFromWorldPos(Vector3 worldPos)
    {
        return new Vector2Int(
            Mathf.FloorToInt(worldPos.x / Chunk.Width),
            Mathf.FloorToInt(worldPos.z / Chunk.Depth)
        );
    }

    public Chunk GetChunkAt(Vector3Int worldPos)
    {
        Vector2Int coord = new Vector2Int(
            Mathf.FloorToInt((float)worldPos.x / Chunk.Width),
            Mathf.FloorToInt((float)worldPos.z / Chunk.Depth)
        );
        chunks.TryGetValue(coord, out Chunk chunk);
        return chunk;
    }

    public Chunk GetChunkByCoord(int cx, int cz)
    {
        chunks.TryGetValue(new Vector2Int(cx, cz), out Chunk chunk);
        return chunk;
    }

    /// <summary>判断某个区块坐标是否在当前加载范围内（renderDistance + loadRadiusExtra）</summary>
    public bool IsChunkWithinLoadRadius(Vector2Int chunkCoord)
    {
        if (player == null) return false;
        Vector2Int playerChunk = GetChunkCoordFromWorldPos(player.position);
        int loadRadius = renderDistance + loadRadiusExtra;
        return Mathf.Abs(chunkCoord.x - playerChunk.x) <= loadRadius
            && Mathf.Abs(chunkCoord.y - playerChunk.y) <= loadRadius;
    }


    public Vector3Int WorldToLocal(Vector3Int worldPos)
    {
        int cx = Mathf.FloorToInt((float)worldPos.x / Chunk.Width);
        int cz = Mathf.FloorToInt((float)worldPos.z / Chunk.Depth);

        int localX = worldPos.x - cx * Chunk.Width;
        int localZ = worldPos.z - cz * Chunk.Depth;

        if (localX < 0) localX += Chunk.Width;
        if (localZ < 0) localZ += Chunk.Depth;

        return new Vector3Int(localX, worldPos.y, localZ);
    }

    // ==================== 区块加载/卸载 ====================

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
                    // ★ 玩家所在区块同步构建（这一帧就有碰撞体），其余异步分帧
                    StartCoroutine(CreateChunkAsync(coord.x, coord.y, coord == center));
                }
            }
        }

        RefreshBordersIfVisible();
    }

    private void UnloadDistantChunks(Vector2Int center)
    {
        int loadRadius = renderDistance + loadRadiusExtra + 1;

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

        RefreshBordersIfVisible();
    }

    /// <summary>
    /// 创建一个区块（协程，异步分帧）
    /// </summary>
    private IEnumerator CreateChunkAsync(int cx, int cz, bool sync)
    {
        GameObject chunkObj = new GameObject($"Chunk_{cx}_{cz}");
        chunkObj.transform.parent = transform;
        chunkObj.transform.position = new Vector3(cx * Chunk.Width, 0, cz * Chunk.Depth);

        Chunk chunk = chunkObj.AddComponent<Chunk>();
        chunk.Initialize();

        ChunkRenderer renderer = chunkObj.AddComponent<ChunkRenderer>();
        renderer.SetChunkCoord(cx, cz);
        renderer.SetWorldReference(this);

        terrainGenerator.GenerateTerrain(chunk);
        chunks[new Vector2Int(cx, cz)] = chunk;

        if (sync)
        {
            // ★ 玩家所在区块：同步构建，这一帧就有碰撞体
            renderer.BuildMesh();
        }
        else
        {
            yield return StartCoroutine(renderer.BuildMeshAsync());
        }       
        
    }


    // ==================== 兼容旧接口 ====================

    public Chunk GetChunkByIndex(int cx, int cz)
    {
        return GetChunkByCoord(cx, cz);
    }

    // ==================== 区块边界可视化 ====================

    private void ToggleChunkBorders()
    {
        showChunkBorders = !showChunkBorders;

        if (showChunkBorders)
        {
            CreateBorderLines();
        }
        else
        {
            if (borderLinesContainer != null)
                Destroy(borderLinesContainer);
        }
    }

    private void CreateBorderLines()
    {
        if (borderLinesContainer != null)
            Destroy(borderLinesContainer);

        borderLinesContainer = new GameObject("ChunkBorderLines");
        borderLinesContainer.transform.parent = transform;

        HashSet<Vector2Int> loadedChunks = new HashSet<Vector2Int>(chunks.Keys);

        // 获取玩家当前所在区块
        Vector2Int playerChunk = GetChunkCoordFromWorldPos(player.position);

        foreach (var kv in chunks)
        {
            Vector2Int coord = kv.Key;
            float originX = coord.x * Chunk.Width;
            float originZ = coord.y * Chunk.Depth;

            if (coord == playerChunk)
            {
                // 玩家所在区块：完整网格
                DrawChunkBorderGrid(originX, originZ, coord, loadedChunks);
            }
            else
            {
                // 其他区块：只画四个角的绿色竖线
                DrawChunkCornerPillars(originX, originZ, coord, loadedChunks);
            }
        }
    }



    private void DrawChunkBorderGrid(float originX, float originZ, Vector2Int coord, HashSet<Vector2Int> loadedChunks)
    {
        int w = Chunk.Width;
        int h = Chunk.Height;
        int d = Chunk.Depth;

        // ===== 每个方向单独判断邻居 =====
        bool hasLeft  = loadedChunks.Contains(new Vector2Int(coord.x - 1, coord.y));
        bool hasRight = loadedChunks.Contains(new Vector2Int(coord.x + 1, coord.y));
        bool hasBack  = loadedChunks.Contains(new Vector2Int(coord.x, coord.y - 1));
        bool hasFront = loadedChunks.Contains(new Vector2Int(coord.x, coord.y + 1));

        // ===== X 轴方向的线（红色）— 沿 X 轴走的水平线 =====
        // 在 Z=0 面上
        if (hasBack)
        {
            for (int y = 0; y <= h; y++)
            {
                CreateLine(
                    new Vector3(originX, y, originZ),
                    new Vector3(originX + w, y, originZ),
                    borderColorX, "X_Z0_Y" + y);
            }
        }
        // 在 Z=D 面上
        if (hasFront)
        {
            float zEdge = originZ + d;
            for (int y = 0; y <= h; y++)
            {
                CreateLine(
                    new Vector3(originX, y, zEdge),
                    new Vector3(originX + w, y, zEdge),
                    borderColorX, "X_ZD_Y" + y);
            }
        }

        // ===== Z 轴方向的线（蓝色）— 沿 Z 轴走的水平线 =====
        // 在 X=0 面上
        if (hasLeft)
        {
            for (int y = 0; y <= h; y++)
            {
                CreateLine(
                    new Vector3(originX, y, originZ),
                    new Vector3(originX, y, originZ + d),
                    borderColorZ, "Z_X0_Y" + y);
            }
        }
        // 在 X=W 面上
        if (hasRight)
        {
            float xEdge = originX + w;
            for (int y = 0; y <= h; y++)
            {
                CreateLine(
                    new Vector3(xEdge, y, originZ),
                    new Vector3(xEdge, y, originZ + d),
                    borderColorZ, "Z_XW_Y" + y);
            }
        }

        // ===== Y 轴方向的线（绿色）— 竖直的线 =====
        // X=0 面上的竖线
        if (hasLeft)
        {
            for (int z = 0; z <= d; z++)
            {
                CreateLine(
                    new Vector3(originX, 0, originZ + z),
                    new Vector3(originX, h, originZ + z),
                    borderColorY, "Y_X0_Z" + z);
            }
        }
        // X=W 面上的竖线
        if (hasRight)
        {
            float xEdge = originX + w;
            for (int z = 0; z <= d; z++)
            {
                CreateLine(
                    new Vector3(xEdge, 0, originZ + z),
                    new Vector3(xEdge, h, originZ + z),
                    borderColorY, "Y_XW_Z" + z);
            }
        }
        // Z=0 面上的竖线
        if (hasBack)
        {
            for (int x = 0; x <= w; x++)
            {
                CreateLine(
                    new Vector3(originX + x, 0, originZ),
                    new Vector3(originX + x, h, originZ),
                    borderColorY, "Y_Z0_X" + x);
            }
        }
        // Z=D 面上的竖线
        if (hasFront)
        {
            float zEdge = originZ + d;
            for (int x = 0; x <= w; x++)
            {
                CreateLine(
                    new Vector3(originX + x, 0, zEdge),
                    new Vector3(originX + x, h, zEdge),
                    borderColorY, "Y_ZD_X" + x);
            }
        }
    }

    
    /// <summary>
    /// 非玩家区块：只画四个角上的绿色竖线（从 y=0 到 y=128）
    /// </summary>
    private void DrawChunkCornerPillars(float originX, float originZ, Vector2Int coord, HashSet<Vector2Int> loadedChunks)
    {
        int w = Chunk.Width;
        int h = Chunk.Height;
        int d = Chunk.Depth;

        // 只在有邻居的角上画竖线
        bool hasLeft  = loadedChunks.Contains(new Vector2Int(coord.x - 1, coord.y));
        bool hasRight = loadedChunks.Contains(new Vector2Int(coord.x + 1, coord.y));
        bool hasBack  = loadedChunks.Contains(new Vector2Int(coord.x, coord.y - 1));
        bool hasFront = loadedChunks.Contains(new Vector2Int(coord.x, coord.y + 1));

        if (hasLeft && hasBack)
        {
            CreateLine(
                new Vector3(originX, 0, originZ),
                new Vector3(originX, h, originZ),
                borderColorY, "Pillar_LB_" + coord);
        }
        if (hasLeft && hasFront)
        {
            CreateLine(
                new Vector3(originX, 0, originZ + d),
                new Vector3(originX, h, originZ + d),
                borderColorY, "Pillar_LF_" + coord);
        }
        if (hasRight && hasBack)
        {
            CreateLine(
                new Vector3(originX + w, 0, originZ),
                new Vector3(originX + w, h, originZ),
                borderColorY, "Pillar_RB_" + coord);
        }
        if (hasRight && hasFront)
        {
            CreateLine(
                new Vector3(originX + w, 0, originZ + d),
                new Vector3(originX + w, h, originZ + d),
                borderColorY, "Pillar_RF_" + coord);
        }
    }

    private void CreateLine(Vector3 start, Vector3 end, Color color, string name)
    {
        GameObject lineObj = new GameObject("Line_" + name);
        lineObj.transform.parent = borderLinesContainer.transform;

        LineRenderer lr = lineObj.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.SetPosition(0, start);
        lr.SetPosition(1, end);
        lr.startWidth = 0.01f;
        lr.endWidth = 0.01f;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = color;
        lr.endColor = color;
        lr.useWorldSpace = true;
    }

    private void RefreshBordersIfVisible()
    {
        if (showChunkBorders)
        {
            CreateBorderLines();
        }
    }
}
