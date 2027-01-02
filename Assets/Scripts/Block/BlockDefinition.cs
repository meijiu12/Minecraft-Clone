using UnityEngine;

/// <summary>方块贴图模式 —— 决定 6 个面如何取用贴图</summary>
public enum BlockTextureMode
{
    Uniform,        // 六面同一张（只用 topTexture）
    TopBottomSide,  // 顶底相同、侧面另一张（topTexture + sideTexture）
    TopSideBottom,  // 顶/侧/底三张都不同（三个贴图都用）
    TopDifferent,   // 仅顶面不同，其余五面相同（topTexture + sideTexture）
}

/// <summary>
/// 方块定义资产 —— 每种方块一个 .asset，替代写死在 BlockData.cs 里的配置表
/// 创建：Project 面板右键 → Create → Blocks → BlockDefinition
/// 加新方块：建资产 → 拖贴图 → 加入 BlockDatabase → 跑 Tools/生成纹理图集（自动回写索引）
/// </summary>
[CreateAssetMenu(fileName = "NewBlock", menuName = "Blocks/BlockDefinition", order = 0)]
public class BlockDefinition : ScriptableObject
{
    [Header("识别")]
    [Tooltip("对应 BlockType 枚举值（③ 存储升级 ushort 后可改为 int id，彻底告别改枚举）")]
    public BlockType type;
    [Tooltip("双端统一标准内容 ID（与 Python configs/content_registry.json 严格一致，如 blk_oak_log）")]
    public string contentId = "";
    public string displayName = "方块";

    [Header("物理 / 逻辑")]
    [Tooltip("是否阻挡玩家（碰撞）")]
    public bool isSolid = true;
    [Tooltip("是否允许玩家破坏采集（基岩为 false）")]
    public bool breakable = true;
    [Tooltip("半透明方块（玻璃、水），用于未来渲染排序")]
    public bool isTransparent;
    [Tooltip("放置时是否可被覆盖（草、水）")]
    public bool isReplaceable;
    [Header("掉落")]
    [Tooltip("破坏后掉落的物品（留空 = 不掉）")]
    public ItemDefinition dropItem;


    [Header("贴图源（图集工具扫描用，贴图需放在 Assets/Textures/ 下）")]
    public BlockTextureMode textureMode = BlockTextureMode.TopDifferent;
    public Texture2D topTexture;
    public Texture2D sideTexture;
    public Texture2D bottomTexture;

    [Header("图集索引（Tools/生成纹理图集 自动回写，勿手改）")]
    [SerializeField] private int topTex;
    [SerializeField] private int sideTex;
    [SerializeField] private int bottomTex;

    /// <summary>按面索引取图集格子索引：0~3 侧面，4 顶面，5 底面</summary>
    public int GetTextureIndex(int faceIndex)
    {
        switch (faceIndex)
        {
            case 4:  return topTex;
            case 5:  return bottomTex;
            default: return sideTex;
        }
    }

    /// <summary>按面索引取 UV（左下、右下、右上、左上，与 ChunkRenderer.AddFace 顶点顺序一致）</summary>
    public Vector2[] GetFaceUVs(int faceIndex)
    {
        return GetUVsForIndex(GetTextureIndex(faceIndex));
    }

    private static Vector2[] GetUVsForIndex(int index)
    {
        int col = index % BlockTextureIndex.AtlasColumns;
        int row = index / BlockTextureIndex.AtlasColumns;

        float uStep = 1f / BlockTextureIndex.AtlasColumns;
        float vStep = 1f / BlockTextureIndex.AtlasRows;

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

#if UNITY_EDITOR
    /// <summary>由 TextureAtlasBuilder 回写图集索引（勿在运行时调用）</summary>
    public void Editor_SetAtlasIndex(int top, int side, int bottom)
    {
        topTex = top;
        sideTex = side;
        bottomTex = bottom;
    }
#endif
}
