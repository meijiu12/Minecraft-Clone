/// <summary>
/// 方块类型枚举 —— 定义体素世界中所有的方块种类。
/// 0~6 严格保留原项目既有枚举值不变，7~12 与 Python content_registry.json 一一对齐。
/// </summary>
public enum BlockType
{
    Air = 0,         // 空气（空方块）
    GrassBlock = 1,  // 草方块 (blk_grass)
    Dirt = 2,        // 泥土 (blk_dirt)
    Stone = 3,       // 石头 (blk_stone)
    Bedrock = 4,     // 基岩 (blk_bedrock，绝对不可破坏)
    oak = 5,         // 橡木原木 (blk_oak_log)
    leaves = 6,      // 杜鹃树叶 (blk_leaves)
    Sand = 7,        // 沙子 (blk_sand)
    Sandstone = 8,   // 砂岩 (blk_sandstone)
    OakPlanks = 9,   // 橡木木板 (blk_oak_planks)
    Cobblestone = 10,// 圆石 (blk_cobblestone)
    CoalOre = 11,    // 煤矿石 (blk_coal_ore)
    IronOre = 12,    // 铁矿石 (blk_iron_ore)
}
