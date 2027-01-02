using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 新手村庄程序化营地建造器（W2D5 核心场景模块）。
/// 在出生点周边平坦翠绿平原（bio_plains）确定性建造体素风格新手村庄中央广场及三大 NPC 功能亭：
/// 1. 村长议事木屋亭（西北侧，npc_chief）
/// 2. 巴隆锻造工坊石亭（东北侧，npc_blacksmith）
/// 3. 长老编年史石亭（正北侧，npc_elder）
/// 所有建筑均通过 Chunk.SetBlock 写入真实体素数据并重建 ChunkRenderer 网格，支持真实碰撞与挖掘交互。
/// </summary>
public class StarterVillageBuilder : MonoBehaviour
{
    [Header("村庄选址（相对世界原点）")]
    [SerializeField] private Vector2Int plazaCenterXZ = new Vector2Int(0, 8);
    [SerializeField] private int plazaHalfSize = 5;

    private World world;
    private TerrainGenerator terrainGenerator;

    /// <summary>新手村庄落成后广播（供 NpcVillageSpawner 精准对齐地面高度）。</summary>
    public event Action OnVillageBuilt;

    /// <summary>新手村庄是否已成功落成。</summary>
    public bool IsBuilt { get; private set; }

    /// <summary>村庄中央广场地面基准高度 Y。</summary>
    public int PlazaSurfaceY { get; private set; } = 60;

    /// <summary>村庄中央广场世界中心坐标（供 NpcVillageSpawner 定位 3 名 NPC 站位）。</summary>
    public Vector3 PlazaCenterWorld => new Vector3(plazaCenterXZ.x + 0.5f, PlazaSurfaceY + 1f, plazaCenterXZ.y + 0.5f);

    private void Awake()
    {
        world = GetComponent<World>();
        if (world == null) world = FindObjectOfType<World>();
        terrainGenerator = GetComponent<TerrainGenerator>();
        if (terrainGenerator == null) terrainGenerator = FindObjectOfType<TerrainGenerator>();
    }

    private void Start()
    {
        StartCoroutine(BuildVillageWhenChunksReady());
    }

    /// <summary>等待出生点周边区块加载完毕后，一次性建造新手村庄并刷新相关区块网格。</summary>
    private IEnumerator BuildVillageWhenChunksReady()
    {
        // 持续等待村庄区块加载完成（最多 15 秒，避免异步分帧未完成就提前跳过）
        float waited = 0f;
        while (waited < 15f)
        {
            if (AreVillageChunksLoaded()) break;
            waited += 0.1f;
            yield return new WaitForSeconds(0.1f);
        }

        if (!AreVillageChunksLoaded())
        {
            Debug.LogWarning("[StarterVillageBuilder] 村庄所在区块尚未全部就绪，跳过建造。");
            yield break;
        }

        // 等一帧确保 ChunkRenderer 初始异步网格完成后再覆盖写入，避免旧网格协程覆盖村庄方块
        yield return null;
        BuildVillageStructures();
    }

    /// <summary>判断村庄与南侧迎宾步道覆盖的全部区块是否已加载完成。</summary>
    private bool AreVillageChunksLoaded()
    {
        if (world == null) return false;
        int minX = plazaCenterXZ.x - plazaHalfSize - 2;
        int maxX = plazaCenterXZ.x + plazaHalfSize + 2;
        int minZ = Mathf.Min(plazaCenterXZ.y - plazaHalfSize - 2, -3);
        int maxZ = plazaCenterXZ.y + plazaHalfSize + 2;
        return world.GetChunkAt(new Vector3Int(minX, 60, minZ)) != null
            && world.GetChunkAt(new Vector3Int(maxX, 60, minZ)) != null
            && world.GetChunkAt(new Vector3Int(minX, 60, maxZ)) != null
            && world.GetChunkAt(new Vector3Int(maxX, 60, maxZ)) != null;
    }

    /// <summary>在真实体素区块中写入广场地砖与三座 NPC 标志建筑，并触发受影响区块 Mesh 重建。</summary>
    public void BuildVillageStructures()
    {
        if (IsBuilt || world == null || terrainGenerator == null) return;

        PlazaSurfaceY = Mathf.Clamp(
            Mathf.RoundToInt(terrainGenerator.GetSurfaceHeightAt(plazaCenterXZ.x, plazaCenterXZ.y)),
            20,
            Chunk.Height - 12
        );

        var dirtyChunks = new HashSet<Chunk>();
        int cx = plazaCenterXZ.x;
        int cz = plazaCenterXZ.y;
        int baseY = PlazaSurfaceY;

        BlockType floorMain = BlockDatabase.Get(BlockType.OakPlanks) != null ? BlockType.OakPlanks : BlockType.oak;
        BlockType floorBorder = BlockDatabase.Get(BlockType.Cobblestone) != null ? BlockType.Cobblestone : BlockType.Stone;
        BlockType sandTrim = BlockDatabase.Get(BlockType.Sandstone) != null ? BlockType.Sandstone : BlockType.Stone;
        BlockType coalDecor = BlockDatabase.Get(BlockType.CoalOre) != null ? BlockType.CoalOre : BlockType.Stone;

        // 1. 铺平中央广场地基并清理上方 6 格空气（确保视野开阔、树木不穿模）
        for (int dx = -plazaHalfSize; dx <= plazaHalfSize; dx++)
        {
            for (int dz = -plazaHalfSize; dz <= plazaHalfSize; dz++)
            {
                int wx = cx + dx;
                int wz = cz + dz;

                // 向下补齐地基防悬空
                for (int y = baseY - 3; y < baseY; y++)
                    SetBlockAndTrack(wx, y, wz, BlockType.Dirt, dirtyChunks);

                bool isBorder = Mathf.Abs(dx) == plazaHalfSize || Mathf.Abs(dz) == plazaHalfSize;
                bool isCrossPath = dx == 0 || dz == 0;
                BlockType surface = isBorder ? floorBorder : (isCrossPath ? floorBorder : floorMain);
                SetBlockAndTrack(wx, baseY, wz, surface, dirtyChunks);

                // 清空上方空间
                for (int y = baseY + 1; y <= baseY + 6; y++)
                    SetBlockAndTrack(wx, y, wz, BlockType.Air, dirtyChunks);
            }
        }

        // 1.5 铺设从出生点 (0, 0) 直通广场南缘的 3 格宽迎宾圆石步道并清空上方树叶/杂块
        for (int wx = cx - 1; wx <= cx + 1; wx++)
        {
            for (int wz = -2; wz < cz - plazaHalfSize; wz++)
            {
                for (int y = baseY - 2; y < baseY; y++)
                    SetBlockAndTrack(wx, y, wz, BlockType.Dirt, dirtyChunks);
                SetBlockAndTrack(wx, baseY, wz, floorBorder, dirtyChunks);
                for (int y = baseY + 1; y <= baseY + 6; y++)
                    SetBlockAndTrack(wx, y, wz, BlockType.Air, dirtyChunks);
            }
        }

        // 2. 西北角：村长议事木屋亭（npc_chief）
        BuildPavilion(cx - 4, baseY, cz + 3, BlockType.oak, floorMain, dirtyChunks);

        // 3. 东北角：巴隆锻造工坊石亭（npc_blacksmith，附带煤矿石与圆石锻台）
        BuildPavilion(cx + 4, baseY, cz + 3, floorBorder, BlockType.Stone, dirtyChunks);
        SetBlockAndTrack(cx + 5, baseY + 1, cz + 3, coalDecor, dirtyChunks);

        // 4. 正北侧：长老编年史石亭（npc_elder，砂岩立柱配木板檐）
        BuildPavilion(cx, baseY, cz + 4, sandTrim, floorMain, dirtyChunks);

        // 4.5 南侧迎宾木石村门柱（宽 5 格、高 4 格敞开村门，完整框出村庄广场与 3 位 NPC）
        for (int h = 1; h <= 4; h++)
        {
            SetBlockAndTrack(cx - 3, baseY + h, cz - plazaHalfSize, BlockType.oak, dirtyChunks);
            SetBlockAndTrack(cx + 3, baseY + h, cz - plazaHalfSize, BlockType.oak, dirtyChunks);
        }
        for (int ox = -3; ox <= 3; ox++)
            SetBlockAndTrack(cx + ox, baseY + 5, cz - plazaHalfSize, floorMain, dirtyChunks);

        // 5. 批量重建所有受改动区块的渲染网格与碰撞体
        foreach (Chunk c in dirtyChunks)
        {
            ChunkRenderer cr = c.GetComponent<ChunkRenderer>();
            if (cr != null) cr.BuildMesh();
        }

        // 5.5 若玩家此时位于村庄广场/步道范围内且高度低于新铺地面，自动平稳抬升防止卡脚
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            Vector3 p = playerObj.transform.position;
            bool inFootprint = p.x >= cx - plazaHalfSize - 1 && p.x <= cx + plazaHalfSize + 1
                            && p.z >= -3f && p.z <= cz + plazaHalfSize + 1;
            if (inFootprint && p.y < baseY + 1.05f)
                playerObj.transform.position = new Vector3(p.x, baseY + 1.2f, p.z);
        }

        IsBuilt = true;
        OnVillageBuilt?.Invoke();
        Debug.Log($"[StarterVillageBuilder] 新手村庄中央广场落成于 ({cx}, Y={baseY}, {cz})，刷新区块数={dirtyChunks.Count}");
    }

    /// <summary>建造一座 3×3 轻型体素亭台（四角立柱 + 顶棚），保证 NPC 视野开阔易交互。</summary>
    private void BuildPavilion(
        int centerX, int baseY, int centerZ, BlockType pillarBlock, BlockType roofBlock, HashSet<Chunk> dirtyChunks)
    {
        int[] offsets = { -1, 1 };
        foreach (int ox in offsets)
        {
            foreach (int oz in offsets)
            {
                for (int h = 1; h <= 3; h++)
                    SetBlockAndTrack(centerX + ox, baseY + h, centerZ + oz, pillarBlock, dirtyChunks);
            }
        }
        for (int ox = -1; ox <= 1; ox++)
        {
            for (int oz = -1; oz <= 1; oz++)
                SetBlockAndTrack(centerX + ox, baseY + 4, centerZ + oz, roofBlock, dirtyChunks);
        }
    }

    /// <summary>向指定世界坐标安全写入方块并记录待重建的 Chunk。</summary>
    private void SetBlockAndTrack(int wx, int wy, int wz, BlockType type, HashSet<Chunk> dirtyChunks)
    {
        if (wy <= 0 || wy >= Chunk.Height) return;
        Vector3Int worldPos = new Vector3Int(wx, wy, wz);
        Chunk chunk = world.GetChunkAt(worldPos);
        if (chunk == null) return;
        Vector3Int local = world.WorldToLocal(worldPos);
        chunk.SetBlock(local.x, local.y, local.z, type);
        dirtyChunks.Add(chunk);
    }
}
