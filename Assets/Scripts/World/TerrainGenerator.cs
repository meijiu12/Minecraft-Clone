using UnityEngine;

/// <summary>
/// 地形生成器 —— 多倍频 Perlin 噪声地形 + 确定性四群系分布 + 矿脉与树木生成。
/// 两趟遍历：先地形与地表/矿脉、后树木，避免树冠被地形覆写。
/// 群系由确定性温度/湿度双噪声决定，保证任意坐标查询 GetBiomeAt(x, z) 与地表生成 100% 一致。
/// </summary>
public class TerrainGenerator : MonoBehaviour
{
    [Header("地形设置")]
    [SerializeField] private int groundLevel = 60;
    [SerializeField] private float noiseAmplitude = 30f;
    [SerializeField] private int seed = 0;

    [Header("噪声叠加")]
    [SerializeField] private float octave1Scale = 0.02f;
    [SerializeField] private float octave1Weight = 0.6f;
    [SerializeField] private float octave2Scale = 0.05f;
    [SerializeField] private float octave2Weight = 0.3f;
    [SerializeField] private float octave3Scale = 0.1f;
    [SerializeField] private float octave3Weight = 0.1f;

    [Header("地形塑形")]
    [Tooltip(">1 = 更多平原，<1 = 更多起伏。推荐 1.5~2.5")]
    [SerializeField] private float terrainFlatness = 1.8f;

    [Header("四群系双噪声设置（Day 6 新增）")]
    [Tooltip("群系过渡尺度，越小每片群系面积越宽广")]
    [SerializeField] private float biomeNoiseScale = 0.0055f;
    [Tooltip("出生点周边强制保留为翠绿平原的安全半径（格）")]
    [SerializeField] private float spawnPlainsRadius = 28f;
    [Tooltip("裸岩山地额外海拔抬升系数")]
    [SerializeField] private float rockyHillsHeightBoost = 10f;

    [Header("树木设置")]
    [SerializeField] private float treeChance = 0.02f;         // 基础概率
    [SerializeField] private int treeMinTrunk = 4;
    [SerializeField] private int treeMaxTrunk = 6;
    [SerializeField] private float treeNoiseScale = 0.08f;     // 森林聚团尺度
    [SerializeField] private float treeNoiseThreshold = 0.45f; // 噪声超此值才可能长树

    private float noiseOffsetX;
    private float noiseOffsetZ;
    private float treeNoiseOffsetX;
    private float treeNoiseOffsetZ;
    private float tempOffsetX;
    private float tempOffsetZ;
    private float humidOffsetX;
    private float humidOffsetZ;
    private bool offsetsInitialized;

    private void Awake()
    {
        InitNoiseOffsets();
    }

    /// <summary>初始化种子与各类噪声偏移（幂等：重复调用无副作用），保证任意调用时序安全。</summary>
    public void InitNoiseOffsets()
    {
        if (offsetsInitialized) return;
        offsetsInitialized = true;

        if (seed == 0)
            seed = Random.Range(1, 100000);

        System.Random rng = new System.Random(seed);
        noiseOffsetX = (float)rng.NextDouble() * 10000f;
        noiseOffsetZ = (float)rng.NextDouble() * 10000f;
        treeNoiseOffsetX = (float)rng.NextDouble() * 10000f;
        treeNoiseOffsetZ = (float)rng.NextDouble() * 10000f;
        tempOffsetX = (float)rng.NextDouble() * 10000f;
        tempOffsetZ = (float)rng.NextDouble() * 10000f;
        humidOffsetX = (float)rng.NextDouble() * 10000f;
        humidOffsetZ = (float)rng.NextDouble() * 10000f;

        Debug.Log($"地形种子: {seed}");
    }

    /// <summary>获取当前世界随机种子。</summary>
    public int Seed => seed;

    /// <summary>
    /// 基于确定性温度/湿度双噪声判定指定世界坐标所属群系。
    /// 供地形生成、L1 实时状态感知器与 L4 可达性规则校验共享，确保全局口径唯一。
    /// </summary>
    public BiomeType GetBiomeAt(float worldX, float worldZ)
    {
        InitNoiseOffsets();

        // 出生点周边安全半径内恒定为翠绿平原，保障新手村庄选址平稳
        if ((worldX * worldX + worldZ * worldZ) <= (spawnPlainsRadius * spawnPlainsRadius))
            return BiomeType.Plains;

        float temperature = Mathf.PerlinNoise(
            worldX * biomeNoiseScale + tempOffsetX,
            worldZ * biomeNoiseScale + tempOffsetZ
        );
        float humidity = Mathf.PerlinNoise(
            worldX * biomeNoiseScale + humidOffsetX,
            worldZ * biomeNoiseScale + humidOffsetZ
        );

        // 四象限确定性划分：高温干燥→荒漠沙地，低温低湿→裸岩山地，高湿→橡木森林，温和→翠绿平原
        if (temperature >= 0.58f && humidity < 0.48f)
            return BiomeType.SandyArid;
        if (temperature < 0.43f && humidity < 0.52f)
            return BiomeType.RockyHills;
        if (humidity >= 0.53f)
            return BiomeType.Forest;
        return BiomeType.Plains;
    }

    /// <summary>获取某世界坐标的地面高度 —— 与 GenerateTerrain 采用同一公式，保证玩家出生与地表一致。</summary>
    public float GetSurfaceHeightAt(float worldX, float worldZ)
    {
        InitNoiseOffsets();
        return ComputeTerrainHeight(worldX, worldZ, GetBiomeAt(worldX, worldZ));
    }

    /// <summary>计算带群系地貌调制的地表高度。</summary>
    private int ComputeTerrainHeight(float worldX, float worldZ, BiomeType biome)
    {
        float rawNoise = GetHeightNoise(worldX, worldZ);
        float flatness = biome == BiomeType.RockyHills ? Mathf.Max(1.1f, terrainFlatness * 0.72f) : terrainFlatness;
        float shapedNoise = Mathf.Sign(rawNoise) * Mathf.Pow(Mathf.Abs(rawNoise), flatness);

        float heightF = groundLevel + shapedNoise * noiseAmplitude;
        if (biome == BiomeType.RockyHills)
        {
            // 裸岩山地整体海拔抬升并平滑过渡
            float ridge = Mathf.PerlinNoise(worldX * 0.015f + tempOffsetX, worldZ * 0.015f + tempOffsetZ);
            heightF += ridge * rockyHillsHeightBoost;
        }
        else if (biome == BiomeType.SandyArid)
        {
            // 荒漠沙地以平缓波浪沙丘为主
            heightF = groundLevel + shapedNoise * (noiseAmplitude * 0.55f);
        }

        return Mathf.Clamp(Mathf.RoundToInt(heightF), 1, Chunk.Height - 1);
    }

    /// <summary>
    /// 为目标区块生成完整体素地形、群系地表、浅层矿脉与植被树木。
    /// </summary>
    public void GenerateTerrain(Chunk chunk)
    {
        InitNoiseOffsets();

        int chunkX = Mathf.RoundToInt(chunk.transform.position.x / Chunk.Width);
        int chunkZ = Mathf.RoundToInt(chunk.transform.position.z / Chunk.Depth);

        System.Random treeRng = new System.Random(
            seed ^ (chunkX * 73856093) ^ (chunkZ * 19349663)
        );

        bool hasSand = BlockDatabase.Get(BlockType.Sand) != null;
        bool hasSandstone = BlockDatabase.Get(BlockType.Sandstone) != null;
        bool hasCoalOre = BlockDatabase.Get(BlockType.CoalOre) != null;
        bool hasIronOre = BlockDatabase.Get(BlockType.IronOre) != null;

        // ========== 第一趟：填充地形与群系表层/矿脉 ==========
        for (int x = 0; x < Chunk.Width; x++)
        {
            for (int z = 0; z < Chunk.Depth; z++)
            {
                float worldX = chunkX * Chunk.Width + x;
                float worldZ = chunkZ * Chunk.Depth + z;

                BiomeType biome = GetBiomeAt(worldX, worldZ);
                int terrainHeight = ComputeTerrainHeight(worldX, worldZ, biome);

                for (int y = 0; y < Chunk.Height; y++)
                {
                    if (y == 0)
                    {
                        chunk.SetBlock(x, y, z, BlockType.Bedrock);
                    }
                    else if (y > terrainHeight)
                    {
                        chunk.SetBlock(x, y, z, BlockType.Air);
                    }
                    else if (biome == BiomeType.SandyArid)
                    {
                        if (y >= terrainHeight - 2)
                            chunk.SetBlock(x, y, z, hasSand ? BlockType.Sand : BlockType.Dirt);
                        else if (y >= terrainHeight - 5)
                            chunk.SetBlock(x, y, z, hasSandstone ? BlockType.Sandstone : BlockType.Stone);
                        else
                            chunk.SetBlock(x, y, z, BlockType.Stone);
                    }
                    else if (biome == BiomeType.RockyHills)
                    {
                        // 裸岩山地高处直接裸露岩石与煤铁矿脉露头，低坡保留少量泥土
                        bool bareRock = terrainHeight >= groundLevel + 3 || y < terrainHeight - 1;
                        if (bareRock)
                        {
                            chunk.SetBlock(x, y, z, PickRockyHillsStoneOrOre(worldX, y, worldZ, terrainHeight, hasCoalOre, hasIronOre));
                        }
                        else if (y == terrainHeight)
                        {
                            chunk.SetBlock(x, y, z, BlockType.Stone);
                        }
                        else
                        {
                            chunk.SetBlock(x, y, z, BlockType.Dirt);
                        }
                    }
                    else
                    {
                        // 翠绿平原与橡木森林：经典草方块 + 4 层泥土 + 地下岩层
                        if (y < terrainHeight - 4)
                            chunk.SetBlock(x, y, z, BlockType.Stone);
                        else if (y < terrainHeight)
                            chunk.SetBlock(x, y, z, BlockType.Dirt);
                        else
                            chunk.SetBlock(x, y, z, BlockType.GrassBlock);
                    }
                }
            }
        }

        // ========== 第二趟：按群系密度生成橡树 ==========
        for (int x = 0; x < Chunk.Width; x++)
        {
            for (int z = 0; z < Chunk.Depth; z++)
            {
                float worldX = chunkX * Chunk.Width + x;
                float worldZ = chunkZ * Chunk.Depth + z;

                BiomeType biome = GetBiomeAt(worldX, worldZ);
                if (biome == BiomeType.SandyArid || biome == BiomeType.RockyHills)
                    continue;

                // 出生点与新手村庄核心区域强制禁树（x∈[-10, 10], z∈[-6, 18]），杜绝玩家出生在树下被树叶卡住
                if (worldX >= -10f && worldX <= 10f && worldZ >= -6f && worldZ <= 18f)
                    continue;

                int terrainHeight = GetTerrainHeight(chunk, x, z);
                bool isGrassTop = (terrainHeight >= 1
                    && chunk.GetBlock(x, terrainHeight, z) == BlockType.GrassBlock);
                bool notOnEdge = (x >= 2 && x <= Chunk.Width - 3
                               && z >= 2 && z <= Chunk.Depth - 3);

                float treePlaceNoise = Mathf.PerlinNoise(
                    (worldX * treeNoiseScale) + treeNoiseOffsetX,
                    (worldZ * treeNoiseScale) + treeNoiseOffsetZ
                );

                // 橡木森林高密度成片生树，翠绿平原仅零星点缀
                float threshold = biome == BiomeType.Forest ? 0.28f : treeNoiseThreshold;
                float effectiveChance = biome == BiomeType.Forest ? treeChance * 2.5f : treeChance * 0.35f;

                bool inTreePatch = treePlaceNoise > threshold;
                bool randomHit = treeRng.NextDouble() < effectiveChance;
                bool fitsHeight = (terrainHeight + treeMaxTrunk + 3) < Chunk.Height;

                if (isGrassTop && notOnEdge && inTreePatch && randomHit && fitsHeight)
                {
                    GenerateTree(chunk, x, terrainHeight, z, treeRng);
                }
            }
        }
    }

    /// <summary>在裸岩山地岩层中按确定性伪随机哈希镶嵌浅表煤矿石与中深铁矿石。</summary>
    private BlockType PickRockyHillsStoneOrOre(
        float worldX, int y, float worldZ, int surfaceY, bool hasCoalOre, bool hasIronOre)
    {
        int hash = ((int)worldX * 374761393) ^ (y * 668265263) ^ ((int)worldZ * 2147483647) ^ seed;
        hash = (hash ^ (hash >> 13)) * 1274126177;
        float r = ((hash & 0x7FFFFFFF) % 1000) / 1000f;

        if (hasCoalOre && y >= surfaceY - 10 && r < 0.045f)
            return BlockType.CoalOre;
        if (hasIronOre && y <= surfaceY - 2 && y >= 12 && r >= 0.045f && r < 0.072f)
            return BlockType.IronOre;
        return BlockType.Stone;
    }

    /// <summary>读取某一列的地形高度（从上往下找到最后一个非空气方块）。</summary>
    private int GetTerrainHeight(Chunk chunk, int x, int z)
    {
        for (int y = Chunk.Height - 1; y >= 0; y--)
        {
            if (chunk.GetBlock(x, y, z) != BlockType.Air)
                return y;
        }
        return 0;
    }

    /// <summary>在指定草地列生成单棵橡树（4~6 格树干 + 4 层杜鹃树叶树冠）。</summary>
    private void GenerateTree(Chunk chunk, int x, int terrainY, int z, System.Random rng)
    {
        int trunkHeight = rng.Next(treeMinTrunk, treeMaxTrunk + 1);
        int trunkBase = terrainY + 1;
        int trunkTop = trunkBase + trunkHeight;

        for (int y = trunkBase; y < trunkTop; y++)
            chunk.SetBlock(x, y, z, BlockType.oak);

        int leafBaseY = trunkTop - 1;
        for (int dy = -2; dy <= 1; dy++)
        {
            int leafY = leafBaseY + dy;
            int radius = (dy == -2 || dy == 1) ? 1 : 2;

            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dz = -radius; dz <= radius; dz++)
                {
                    if (radius == 2 && Mathf.Abs(dx) == 2 && Mathf.Abs(dz) == 2)
                        continue;

                    int bx = x + dx;
                    int bz = z + dz;
                    if (bx < 0 || bx >= Chunk.Width || bz < 0 || bz >= Chunk.Depth || leafY >= Chunk.Height)
                        continue;
                    if (dx == 0 && dz == 0 && leafY < trunkTop)
                        continue;

                    if (chunk.GetBlock(bx, leafY, bz) == BlockType.Air)
                        chunk.SetBlock(bx, leafY, bz, BlockType.leaves);
                }
            }
        }
    }

    /// <summary>计算三倍频叠加地形高度噪声（映射至 [-1, 1]）。</summary>
    private float GetHeightNoise(float worldX, float worldZ)
    {
        float noise = 0f;
        noise += Mathf.PerlinNoise((worldX * octave1Scale) + noiseOffsetX, (worldZ * octave1Scale) + noiseOffsetZ) * octave1Weight;
        noise += Mathf.PerlinNoise((worldX * octave2Scale) + noiseOffsetX + 500f, (worldZ * octave2Scale) + noiseOffsetZ + 500f) * octave2Weight;
        noise += Mathf.PerlinNoise((worldX * octave3Scale) + noiseOffsetX + 1000f, (worldZ * octave3Scale) + noiseOffsetZ + 1000f) * octave3Weight;
        return (noise * 2f) - 1f;
    }
}
