using UnityEngine;

/// <summary>
/// 区块 —— Minecraft 世界的基本单元（16 × 128 × 16）
/// 存储：ushort[,,]，低 8 位 = 方块类型，高 8 位 = 状态 variant（默认 0）
/// </summary>
public class Chunk : MonoBehaviour
{
    public const int Width = 16;
    public const int Height = 128;
    public const int Depth = 16;

    // 位运算常量
    public const int TypeMask = 0x00FF;      // 低 8 位：类型
    public const int VariantShift = 8;        // 高 8 位：variant 偏移

    // 存储（ushort 默认值 0 = Air，省掉显式填空气的循环）
    private ushort[,,] blocks;

    private MeshFilter meshFilter;
    private MeshRenderer meshRenderer;

    // 静态共享材质：所有 Chunk 共用一份，不再每个 Chunk new 一份
    private static Material sharedMaterial;

    public static Material GetSharedMaterial()
    {
        if (sharedMaterial == null)
        {
            sharedMaterial = new Material(Shader.Find("Custom/BlockTextureUnlit"));
            sharedMaterial.mainTexture = ResourceLoader.BlockAtlas;
        }
        return sharedMaterial;
    }

    public void Initialize()
    {
        meshFilter = gameObject.AddComponent<MeshFilter>();
        meshRenderer = gameObject.AddComponent<MeshRenderer>();

        meshRenderer.material = GetSharedMaterial();;

        blocks = new ushort[Width, Height, Depth];   // 全 0 = Air
    }

    // ==================== 类型 API（兼容旧调用点，variant 恒为 0） ====================

    public BlockType GetBlock(int x, int y, int z)
    {
        if (OutOfBounds(x, y, z)) return BlockType.Air;
        return (BlockType)(blocks[x, y, z] & TypeMask);
    }

    public void SetBlock(int x, int y, int z, BlockType type)
    {
        if (OutOfBounds(x, y, z)) return;
        blocks[x, y, z] = (ushort)(int)type;   // variant 清零
    }

    // ==================== 状态 API（多状态方块用） ====================

    /// <summary>读完整状态：低 8 位类型 + 高 8 位 variant</summary>
    public ushort GetBlockState(int x, int y, int z)
    {
        if (OutOfBounds(x, y, z)) return 0;   // 越界 = Air(0)
        return blocks[x, y, z];
    }

    /// <summary>读 variant（0~255）</summary>
    public byte GetVariant(int x, int y, int z)
    {
        if (OutOfBounds(x, y, z)) return 0;
        return (byte)(blocks[x, y, z] >> VariantShift);
    }

    /// <summary>写完整状态</summary>
    public void SetBlockState(int x, int y, int z, ushort state)
    {
        if (OutOfBounds(x, y, z)) return;
        blocks[x, y, z] = state;
    }

    /// <summary>写类型 + variant（如：SetBlock(x, y, z, BlockType.oak, 1)）</summary>
    public void SetBlock(int x, int y, int z, BlockType type, byte variant)
    {
        if (OutOfBounds(x, y, z)) return;
        blocks[x, y, z] = (ushort)((int)type | (variant << VariantShift));
    }

    private bool OutOfBounds(int x, int y, int z)
    {
        return x < 0 || x >= Width || y < 0 || y >= Height || z < 0 || z >= Depth;
    }
}
