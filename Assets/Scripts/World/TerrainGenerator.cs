using UnityEngine;

/// <summary>
/// 地形生成器 —— Perlin 噪声地形 + 树木生成
/// 两趟遍历：先地形、后树木，避免树冠被覆写。
/// 幂次塑形曲线：制造平原。
/// 独立树木噪声：控制森林/空地分布。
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

    [Header("树木设置")]
    [SerializeField] private float treeChance = 0.02f;         // 基础概率（降低）
    [SerializeField] private int treeMinTrunk = 4;
    [SerializeField] private int treeMaxTrunk = 6;
    [SerializeField] private float treeNoiseScale = 0.08f;     // 森林聚团尺度
    [SerializeField] private float treeNoiseThreshold = 0.45f; // 噪声超此值才可能长树

    private float noiseOffsetX;
    private float noiseOffsetZ;
    private float treeNoiseOffsetX;
    private float treeNoiseOffsetZ;
    private bool offsetsInitialized;   

   private void Awake()
    {
        InitNoiseOffsets();
    }

/// <summary>初始化种子与噪声偏移（幂等：调用多次也没副作用），保证任何时序调用都安全</summary>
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

        Debug.Log($"地形种子: {seed}");
    }

    public int Seed => seed;

    /// <summary>获取某世界坐标的地面高度 —— 与地形生成用同一套公式，保证一致</summary>
    public float GetSurfaceHeightAt(float worldX, float worldZ)
    {
        InitNoiseOffsets();   // 保险：未初始化就先初始化

        float rawNoise = GetHeightNoise(worldX, worldZ);
        float shapedNoise = Mathf.Sign(rawNoise) * Mathf.Pow(Mathf.Abs(rawNoise), terrainFlatness);
        int height = groundLevel + Mathf.RoundToInt(shapedNoise * noiseAmplitude);
        return Mathf.Clamp(height, 1, Chunk.Height - 1);
    }

    /// <summary>
    /// 生成地形
    /// </summary>
    public void GenerateTerrain(Chunk chunk)
    {
        int chunkX = Mathf.RoundToInt(chunk.transform.position.x / Chunk.Width);
        int chunkZ = Mathf.RoundToInt(chunk.transform.position.z / Chunk.Depth);

        System.Random treeRng = new System.Random(
            seed ^ (chunkX * 73856093) ^ (chunkZ * 19349663)
        );

        // ========== 第一趟：填充地形（所有列） ==========
        for (int x = 0; x < Chunk.Width; x++)
        {
            for (int z = 0; z < Chunk.Depth; z++)
            {
                float worldX = chunkX * Chunk.Width + x;
                float worldZ = chunkZ * Chunk.Depth + z;

                float rawNoise = GetHeightNoise(worldX, worldZ);

                // 幂次塑形：压扁中间值，制造平原
                float shapedNoise = Mathf.Sign(rawNoise) 
                    * Mathf.Pow(Mathf.Abs(rawNoise), terrainFlatness);

                int terrainHeight = groundLevel 
                    + Mathf.RoundToInt(shapedNoise * noiseAmplitude);
                terrainHeight = Mathf.Clamp(terrainHeight, 1, Chunk.Height - 1);

                for (int y = 0; y < Chunk.Height; y++)
                {
                    if (y == 0)
                        chunk.SetBlock(x, y, z, BlockType.Bedrock);
                    else if (y < terrainHeight - 4)
                        chunk.SetBlock(x, y, z, BlockType.Stone);
                    else if (y < terrainHeight)
                        chunk.SetBlock(x, y, z, BlockType.Dirt);
                    else if (y == terrainHeight)
                        chunk.SetBlock(x, y, z, BlockType.GrassBlock);
                    else
                        chunk.SetBlock(x, y, z, BlockType.Air);
                }
            }
        }

        // ========== 第二趟：生成树木（地形已全部填完） ==========
        for (int x = 0; x < Chunk.Width; x++)
        {
            for (int z = 0; z < Chunk.Depth; z++)
            {
                float worldX = chunkX * Chunk.Width + x;
                float worldZ = chunkZ * Chunk.Depth + z;

                // 从已填充的数据里读取这一列的地形高度
                int terrainHeight = GetTerrainHeight(chunk, x, z);

                bool isGrassTop = (terrainHeight >= 1
                    && chunk.GetBlock(x, terrainHeight, z) == BlockType.GrassBlock);

                bool notOnEdge = (x >= 2 && x <= Chunk.Width - 3
                               && z >= 2 && z <= Chunk.Depth - 3);

                // 独立树木噪声：控制森林聚团
                float treePlaceNoise = Mathf.PerlinNoise(
                    (worldX * treeNoiseScale) + treeNoiseOffsetX,
                    (worldZ * treeNoiseScale) + treeNoiseOffsetZ
                );
                bool inForest = treePlaceNoise > treeNoiseThreshold;

                bool randomHit = treeRng.NextDouble() < treeChance;
                bool fitsHeight = (terrainHeight + treeMaxTrunk + 3) < Chunk.Height;

                if (isGrassTop && notOnEdge && inForest && randomHit && fitsHeight)
                {
                    GenerateTree(chunk, x, terrainHeight, z, treeRng);
                }
            }
        }
    }

    /// <summary>
    /// 读取某一列的地形高度（从下往上找到最后一个非空气方块）
    /// </summary>
    private int GetTerrainHeight(Chunk chunk, int x, int z)
    {
        for (int y = Chunk.Height - 1; y >= 0; y--)
        {
            if (chunk.GetBlock(x, y, z) != BlockType.Air)
                return y;
        }
        return 0;
    }

    private void GenerateTree(Chunk chunk, int x, int terrainY, int z, System.Random rng)
    {
        int trunkHeight = rng.Next(treeMinTrunk, treeMaxTrunk + 1);
        int trunkBase = terrainY + 1;
        int trunkTop = trunkBase + trunkHeight;

        // 树干
        for (int y = trunkBase; y < trunkTop; y++)
        {
            chunk.SetBlock(x, y, z, BlockType.oak);
        }

        // 树冠（4 层）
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

                    if (bx < 0 || bx >= Chunk.Width
                     || bz < 0 || bz >= Chunk.Depth
                     || leafY >= Chunk.Height)
                        continue;

                    if (dx == 0 && dz == 0 && leafY < trunkTop)
                        continue;

                    if (chunk.GetBlock(bx, leafY, bz) == BlockType.Air)
                    {
                        chunk.SetBlock(bx, leafY, bz, BlockType.leaves);
                    }
                }
            }
        }
    }

    private float GetHeightNoise(float worldX, float worldZ)
    {
        float noise = 0f;

        noise += Mathf.PerlinNoise(
            (worldX * octave1Scale) + noiseOffsetX,
            (worldZ * octave1Scale) + noiseOffsetZ
        ) * octave1Weight;

        noise += Mathf.PerlinNoise(
            (worldX * octave2Scale) + noiseOffsetX + 500f,
            (worldZ * octave2Scale) + noiseOffsetZ + 500f
        ) * octave2Weight;

        noise += Mathf.PerlinNoise(
            (worldX * octave3Scale) + noiseOffsetX + 1000f,
            (worldZ * octave3Scale) + noiseOffsetZ + 1000f
        ) * octave3Weight;

        return (noise * 2f) - 1f;
    }
}
