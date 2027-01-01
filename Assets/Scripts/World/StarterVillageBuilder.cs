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
        // 等待 World.Start 加载周边区块（最多等待 3 秒兜底）
        float waited = 0f;
        while (waited < 3f)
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

        BuildVillageStructures();
    }

    /// <summary>判断村庄覆盖的四角区块是否已加载完成。</summary>
    private bool AreVillageChunksLoaded()
    {
        if (world == null) return false;
        int minX = plazaCenterXZ.x - plazaHalfSize - 2;
        int maxX = plazaCenterXZ.x + plazaHalfSize + 2;
        int minZ = plazaCenterXZ.y - plazaHalfSize - 2;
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

        // 2. 西北角：村长议事木屋亭（npc_chief）
        BuildPavilion(cx - 4, baseY, cz + 3, BlockType.oak, floorMain, dirtyChunks);

        // 3. 东北角：巴隆锻造工坊石亭（npc_blacksmith，附带煤矿石与圆石锻台）
        BuildPavilion(cx + 4, baseY, cz + 3, floorBorder, BlockType.Stone, dirtyChunks);
        SetBlockAndTrack(cx + 5, baseY + 1, cz + 3, coalDecor, dirtyChunks);

        // 4. 正北侧：长老编年史石亭（npc_elder，砂岩立柱配木板檐）
        BuildPavilion(cx, baseY, cz + 4, sandTrim, floorMain, dirtyChunks);

        // 5. 批量重建所有受改动区块的渲染网格与碰撞体
        foreach (Chunk c in dirtyChunks)
        {
            ChunkRenderer cr = c.GetComponent<ChunkRenderer>();
            if (cr != null) cr.BuildMesh();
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
