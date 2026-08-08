using UnityEngine;

/// <summary>
/// 方块数据 —— 纹理UV映射（数据驱动版）
/// </summary>
public static class BlockData
{
    // ==================== 图集配置 ====================
    public const int AtlasColumns = 4;
    public const int AtlasRows = 2;

    // ==================== 纹理索引常量 ====================
    // 注意：索引和图集重建后的顺序严格对应！
    private const int TEX_BEDROCK       = 0;
    private const int TEX_DIRT          = 1;
    private const int TEX_GRASS_SIDE    = 2;
    private const int TEX_GRASS_TOP     = 3;
    private const int TEX_STONE         = 4;
    private const int TEX_GREEN_LEAVES  = 5;
    private const int TEX_OAK_SIDE      = 6;
    private const int TEX_OAK_TOP       = 7;

    // ==================== 纹理配置结构体 ====================

    public struct BlockTextureConfig
    {
        public int topTex;      // +Y（面索引 4）
        public int bottomTex;   // -Y（面索引 5）
        public int sideTex;     // 四个侧面（面索引 0~3）

        /// <summary>六面全用同一张贴图</summary>
        public static BlockTextureConfig Uniform(int tex)
        {
            return new BlockTextureConfig { topTex = tex, bottomTex = tex, sideTex = tex };
        }

        /// <summary>顶面和底面相同，侧面是另一张</summary>
        public static BlockTextureConfig TopBottomSide(int topBottom, int side)
        {
            return new BlockTextureConfig { topTex = topBottom, bottomTex = topBottom, sideTex = side };
        }

        /// <summary>顶、侧、底各不同</summary>
        public static BlockTextureConfig TopSideBottom(int top, int side, int bottom)
        {
            return new BlockTextureConfig { topTex = top, sideTex = side, bottomTex = bottom };
        }

        /// <summary>仅顶面不同，其余五面一样</summary>
        public static BlockTextureConfig TopDifferent(int top, int other)
        {
            return new BlockTextureConfig { topTex = top, bottomTex = other, sideTex = other };
        }
    }

    // ==================== 配置表（按 BlockType 枚举顺序排列） ====================

    private static readonly BlockTextureConfig[] textureConfigs = new BlockTextureConfig[]
    {
        // [0] Air
        BlockTextureConfig.Uniform(0),

        // [1] Grass — 顶面草皮 / 侧面侧边 / 底面泥土
        BlockTextureConfig.TopSideBottom(TEX_GRASS_TOP, TEX_GRASS_SIDE, TEX_DIRT),

        // [2] Dirt
        BlockTextureConfig.Uniform(TEX_DIRT),

        // [3] Stone
        BlockTextureConfig.Uniform(TEX_STONE),

        // [4] Bedrock
        BlockTextureConfig.Uniform(TEX_BEDROCK),

        // [5] Oak — 顶底年轮 / 侧面树皮
        BlockTextureConfig.TopBottomSide(TEX_OAK_TOP, TEX_OAK_SIDE),

        // [6] Leaves
        BlockTextureConfig.Uniform(TEX_GREEN_LEAVES),
    };

    // ==================== UV 查询 ====================

    public static Vector2[] GetFaceUVs(BlockType type, int faceIndex)
    {
        BlockTextureConfig config = textureConfigs[(int)type];

        int texIndex;
        if (faceIndex == 4)
            texIndex = config.topTex;
        else if (faceIndex == 5)
            texIndex = config.bottomTex;
        else
            texIndex = config.sideTex;

        return GetUVsForIndex(texIndex);
    }

    private static Vector2[] GetUVsForIndex(int index)
    {
        int col = index % AtlasColumns;
        int row = index / AtlasColumns;

        float uStep = 1f / AtlasColumns;
        float vStep = 1f / AtlasRows;

        float uMin = col * uStep;
        float uMax = (col + 1) * uStep;
        float vMin = 1f - (row + 1) * vStep;
        float vMax = 1f - row * vStep;

        return new Vector2[]
        {
            new Vector2(uMin, vMin),  // 左下
            new Vector2(uMax, vMin),  // 右下
            new Vector2(uMax, vMax),  // 右上
            new Vector2(uMin, vMax),  // 左上
        };
    }

    public static bool IsSolid(BlockType type)
    {
        return type != BlockType.Air;
    }
}
