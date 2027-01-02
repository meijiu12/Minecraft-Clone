using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 双端统一内容注册表（Unity 客户端镜像）。
/// 与 Python 服务端 configs/content_registry.json 保持严格一一对齐，为 L1 状态快照采集、
/// NPC 对话上下文及 L4 C# 规则任务校验器提供 O(1) 白名单查询与资产解析。
/// </summary>
public class GameContentRegistry : MonoBehaviour
{
    public static GameContentRegistry Instance { get; private set; }

    [Header("已注册物品资产清单（供运行时按 contentId 发奖/查表）")]
    [SerializeField] private List<ItemDefinition> registeredItems = new List<ItemDefinition>();

    private readonly Dictionary<string, ItemDefinition> itemsById = new Dictionary<string, ItemDefinition>();
    private readonly Dictionary<BlockType, string> blockTypeToId = new Dictionary<BlockType, string>
    {
        { BlockType.GrassBlock,  "blk_grass" },
        { BlockType.Dirt,        "blk_dirt" },
        { BlockType.Stone,       "blk_stone" },
        { BlockType.Bedrock,     "blk_bedrock" },
        { BlockType.oak,         "blk_oak_log" },
        { BlockType.leaves,      "blk_leaves" },
        { BlockType.Sand,        "blk_sand" },
        { BlockType.Sandstone,   "blk_sandstone" },
        { BlockType.OakPlanks,   "blk_oak_planks" },
        { BlockType.Cobblestone, "blk_cobblestone" },
        { BlockType.CoalOre,     "blk_coal_ore" },
        { BlockType.IronOre,     "blk_iron_ore" },
    };

    // 与 Python configs/content_registry.json 严格同步的四大白名单集合
    private static readonly HashSet<string> ValidBiomeIds = new HashSet<string>
    {
        "bio_plains", "bio_forest", "bio_rocky_hills", "bio_sandy_arid"
    };

    private static readonly HashSet<string> ValidItemIds = new HashSet<string>
    {
        "blk_grass", "blk_dirt", "blk_stone", "blk_oak_log", "blk_leaves",
        "blk_sand", "blk_sandstone", "blk_oak_planks", "blk_cobblestone",
        "blk_coal_ore", "blk_iron_ore",
        "item_stick", "item_coal", "item_raw_iron", "item_iron_ingot",
        "item_torch_bundle", "item_wooden_pickaxe", "item_stone_pickaxe",
        "item_iron_pickaxe", "item_wooden_axe", "item_stone_sword",
        "item_apple", "item_gunpowder", "item_emerald_token"
    };

    private static readonly HashSet<string> ValidNpcIds = new HashSet<string>
    {
        "npc_chief", "npc_blacksmith", "npc_elder"
    };

    private static readonly HashSet<string> ValidSkillIds = new HashSet<string>
    {
        "skl_basic_gathering", "skl_woodcutting", "skl_stone_mining",
        "skl_basic_crafting", "skl_deep_ore_mining", "skl_biome_navigation"
    };

    private static readonly HashSet<string> UnbreakableBlockIds = new HashSet<string>
    {
        "blk_bedrock"
    };

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        RebuildIndex();
    }

    /// <summary>重建 contentId 到 ItemDefinition 的 O(1) 运行时查找字典。</summary>
    public void RebuildIndex()
    {
        itemsById.Clear();
        foreach (ItemDefinition def in registeredItems)
        {
            if (def == null) continue;
            string id = ResolveItemContentId(def);
            if (!string.IsNullOrEmpty(id) && !itemsById.ContainsKey(id))
                itemsById.Add(id, def);
        }
    }

    /// <summary>按 BlockType 解析其双端标准 contentId（未登记返回空串）。</summary>
    public string GetBlockContentId(BlockType type)
    {
        BlockDefinition def = BlockDatabase.Get(type);
        if (def != null && !string.IsNullOrEmpty(def.contentId))
            return def.contentId;
        return blockTypeToId.TryGetValue(type, out string id) ? id : "";
    }

    /// <summary>安全解析 ItemDefinition 的标准 contentId（若未手填则自动回退到 blockType 映射）。</summary>
    public string ResolveItemContentId(ItemDefinition def)
    {
        if (def == null) return "";
        if (!string.IsNullOrEmpty(def.contentId)) return def.contentId;
        if (def.placeable && blockTypeToId.TryGetValue(def.blockType, out string blkId))
            return blkId;
        return def.name;
    }

    /// <summary>按标准 contentId 获取对应 ItemDefinition 资产（可用于任务发奖与掉落解析）。</summary>
    public ItemDefinition GetItemById(string contentId)
    {
        if (string.IsNullOrEmpty(contentId)) return null;
        if (itemsById.Count == 0 && registeredItems.Count > 0) RebuildIndex();
        itemsById.TryGetValue(contentId, out ItemDefinition def);
        return def;
    }

    /// <summary>判断物品/方块 ID 是否存在于双端合法白名单中。</summary>
    public static bool IsValidItemId(string id) => !string.IsNullOrEmpty(id) && ValidItemIds.Contains(id);

    /// <summary>判断群系 ID 是否存在于双端合法白名单中。</summary>
    public static bool IsValidBiomeId(string id) => !string.IsNullOrEmpty(id) && ValidBiomeIds.Contains(id);

    /// <summary>判断 NPC ID 是否存在于双端合法白名单中。</summary>
    public static bool IsValidNpcId(string id) => !string.IsNullOrEmpty(id) && ValidNpcIds.Contains(id);

    /// <summary>判断技能 ID 是否存在于双端合法白名单中。</summary>
    public static bool IsValidSkillId(string id) => !string.IsNullOrEmpty(id) && ValidSkillIds.Contains(id);

    /// <summary>判断目标方块是否属于不可破坏受保护方块（如基岩 blk_bedrock）。</summary>
    public static bool IsUnbreakableBlockId(string id) => !string.IsNullOrEmpty(id) && UnbreakableBlockIds.Contains(id);

    /// <summary>编辑器自动回填注册物品列表用。</summary>
    public void SetRegisteredItems(List<ItemDefinition> items)
    {
        registeredItems = items ?? new List<ItemDefinition>();
        RebuildIndex();
    }
}
