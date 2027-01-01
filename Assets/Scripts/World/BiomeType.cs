/// <summary>
/// 体素世界四大主群系枚举（与 Python configs/content_registry.json 严格一一对应）。
/// </summary>
public enum BiomeType
{
    Plains = 0,      // bio_plains      翠绿平原（新手村与平缓草地）
    Forest = 1,      // bio_forest      橡木森林（高密度橡树林区）
    RockyHills = 2,  // bio_rocky_hills 裸岩山地（高海拔岩石与煤铁矿脉）
    SandyArid = 3,   // bio_sandy_arid  荒漠沙地（沙丘砂岩与干旱地貌）
}

/// <summary>
/// BiomeType 双端标准 ID 与中文名称转换扩展工具。
/// </summary>
public static class BiomeTypeExtensions
{
    /// <summary>转换为 Python 服务端与知识库使用的标准群系 ID。</summary>
    public static string ToContentId(this BiomeType biome)
    {
        switch (biome)
        {
            case BiomeType.Plains:     return "bio_plains";
            case BiomeType.Forest:     return "bio_forest";
            case BiomeType.RockyHills: return "bio_rocky_hills";
            case BiomeType.SandyArid:  return "bio_sandy_arid";
            default:                   return "bio_plains";
        }
    }

    /// <summary>转换为面向玩家的中文群系显示名。</summary>
    public static string ToChineseName(this BiomeType biome)
    {
        switch (biome)
        {
            case BiomeType.Plains:     return "翠绿平原";
            case BiomeType.Forest:     return "橡木森林";
            case BiomeType.RockyHills: return "裸岩山地";
            case BiomeType.SandyArid:  return "荒漠沙地";
            default:                   return "翠绿平原";
        }
    }
}
