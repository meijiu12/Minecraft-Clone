using UnityEngine;

/// <summary>
/// 区块 —— Minecraft 世界的基本单元
/// 一个区块大小是 16 × 128 × 16 个方块
/// </summary>
public class Chunk : MonoBehaviour
{
    // 区块尺寸常量
    public const int Width = 16;     // X轴
    public const int Height = 128;   // Y轴（先设128，比256省内存）
    public const int Depth = 16;     // Z轴

    // 存储所有方块的三维数组
    public BlockType[,,] blocks;

    // Mesh 相关组件
    private MeshFilter meshFilter;
    private MeshRenderer meshRenderer;

    /// <summary>
    /// 初始化区块
    /// </summary>
    public void Initialize()
    {
        // 获取或添加 Mesh 组件
        meshFilter = gameObject.AddComponent<MeshFilter>();
        meshRenderer = gameObject.AddComponent<MeshRenderer>();

        // 创建材质并加载纹理图集
        Material mat = new Material(Shader.Find("Custom/BlockTextureUnlit"));
        Texture2D atlas = Resources.Load<Texture2D>("BlockAtlas");
        //if (atlas != null)
        //{
        //    mat.mainTexture = atlas;
        //}
        if (atlas != null)
        {
            mat.mainTexture = atlas;
            Debug.Log("✅ BlockAtlas 加载成功！");
        }
        else
        {
            Debug.LogError("❌ 找不到 BlockAtlas！请确认它在 Assets/Resources/ 文件夹下");
        }
        meshRenderer.material = mat;

        // 初始化方块数组
        blocks = new BlockType[Width, Height, Depth];

        // 全部设为空气
        for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
                for (int z = 0; z < Depth; z++)
                    blocks[x, y, z] = BlockType.Air;
    }

    /// <summary>
    /// 获取指定位置的方块
    /// </summary>
    public BlockType GetBlock(int x, int y, int z)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height || z < 0 || z >= Depth)
            return BlockType.Air;
        return blocks[x, y, z];
    }

    /// <summary>
    /// 设置指定位置的方块
    /// </summary>
    public void SetBlock(int x, int y, int z, BlockType type)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height || z < 0 || z >= Depth)
            return;
        blocks[x, y, z] = type;
    }
}
