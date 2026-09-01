using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 方块注册表 —— 集中管理所有 BlockDefinition 资产
/// 挂载：把本组件挂到场景中任意物体（建议挂到 World 同物体上）
/// 查询：BlockDatabase.Get(BlockType)
/// </summary>
public class BlockDatabase : MonoBehaviour
{
    public static BlockDatabase Instance { get; private set; }

    [SerializeField] private List<BlockDefinition> blocks = new List<BlockDefinition>();

    private Dictionary<BlockType, BlockDefinition> byType;

    /// <summary>所有已注册的方块定义（编辑器/工具遍历用）</summary>
    public IReadOnlyList<BlockDefinition> AllBlocks => blocks;

    private void Awake()
    {
        Instance = this;
        RebuildIndex();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>重建 类型→定义 查找表（编辑器增删方块后调用）</summary>
    public void RebuildIndex()
    {
        byType = new Dictionary<BlockType, BlockDefinition>();
        foreach (BlockDefinition def in blocks)
        {
            if (def == null) continue;
            if (!byType.ContainsKey(def.type))
                byType.Add(def.type, def);
        }
    }

    /// <summary>主查询入口：根据 BlockType 取定义（未注册返回 null）</summary>
    public static BlockDefinition Get(BlockType type)
    {
        BlockDatabase db = Instance;
        if (db == null)
        {
            // 兜底：场景里找不到实例时（例如忘了挂组件），自动查找
#pragma warning disable CS0618 // 兼容旧 Unity API
            db = Object.FindObjectOfType<BlockDatabase>();
#pragma warning restore CS0618
            if (db == null) return null;
        }
        return db.Lookup(type);
    }

    private BlockDefinition Lookup(BlockType type)
    {
        if (byType == null) RebuildIndex();
        byType.TryGetValue(type, out BlockDefinition def);
        return def;
    }
}
