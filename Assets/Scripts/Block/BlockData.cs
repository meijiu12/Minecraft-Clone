using UnityEngine;

/// <summary>
/// 方块数据门面 —— 兼容旧调用点（ChunkRenderer / ItemEntity）
/// 数据已全部迁移到 BlockDefinition(SO) + BlockDatabase，本类只做转发
/// </summary>
public static class BlockData
{
    /// <summary>未注册方块的兜底 UV：整个图集铺满一面（便于发现漏配）</summary>
    private static readonly Vector2[] FallbackUV =
    {
        new Vector2(0f, 0f),
        new Vector2(1f, 0f),
        new Vector2(1f, 1f),
        new Vector2(0f, 1f),
    };

    public static Vector2[] GetFaceUVs(BlockType type, int faceIndex)
    {
        BlockDefinition def = BlockDatabase.Get(type);
        return def != null ? def.GetFaceUVs(faceIndex) : FallbackUV;
    }

    public static bool IsSolid(BlockType type)
    {
        if (type == BlockType.Air) return false;
        BlockDefinition def = BlockDatabase.Get(type);
        return def == null || def.isSolid;
    }
}
