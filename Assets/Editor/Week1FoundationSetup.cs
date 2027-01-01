#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// Week 1（Day 6 & Day 7）一键资产装配与场景接线编辑器工具。
/// 执行内容：
/// 1. 为 NotoSansSC-Regular.otf 创建合规 TMP Dynamic SDF 字体并挂入 LiberationSans 与全局 TMP Fallback；
/// 2. 回填现有 6 方块 + 5 物品标准 contentId，并自动创建 Sand/Sandstone/OakPlanks/Cobblestone/CoalOre/IronOre
///    及核心工具/矿材 ItemDefinition（独立 UI Sprite 导入）；
/// 3. 自动触发 TextureAtlasBuilder 重建 Resources/BlockAtlas.png、BlockTextureIndex.cs 并回写全部 12 方块图集索引；
/// 4. 将全部 12 方块注册进 World.BlockDatabase，挂载 WorldEnvironment、GameContentRegistry、
///    PlayerProgression、PlayerStateCollector 与 RagServiceMockSmokeTest 并保存 SampleScene。
/// </summary>
public static class Week1FoundationSetup
{
    private const string FontPath = "Assets/UI/Fonts/NotoSansSC-Regular.otf";
    private const string TmpFontAssetPath = "Assets/UI/Fonts/NotoSansSC-Regular SDF.asset";

    [MenuItem("Tools/毕业设计/一键装配 Week1 资产与场景")]
    public static void RunFullWeek1Setup()
    {
        SetupChineseTmpFont();
        SetupItemSpritesImportSettings();
        List<BlockDefinition> allBlocks = SetupBlockAndItemAssets(out List<ItemDefinition> allItems);
        RebuildBlockAtlas();
        WireActiveScene(allBlocks, allItems);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[Week1FoundationSetup] 全部装配完成！方块数={allBlocks.Count}，物品数={allItems.Count}。");
    }

    /// <summary>创建符合 optimize-text-mesh-pro 规范的中文 Dynamic SDF 字体并配置回退链。</summary>
    public static string SetupChineseTmpFont()
    {
        Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        if (sourceFont == null)
        {
            Debug.LogError($"[Week1FoundationSetup] 未找到中文字体源文件: {FontPath}");
            return "MISSING_FONT";
        }

        // 确保 Include Font Data 开启（Dynamic SDF 必需）
        var fontImp = AssetImporter.GetAtPath(FontPath) as TrueTypeFontImporter;
        if (fontImp != null && !fontImp.includeFontData)
        {
            fontImp.includeFontData = true;
            fontImp.SaveAndReimport();
        }

        TMP_FontAsset cnFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpFontAssetPath);
        if (cnFont == null)
        {
            // 按 optimize-text-mesh-pro 指南：CJK 采样 44、Padding 5（~11%）、1024x1024 Dynamic SDFAA
            cnFont = TMP_FontAsset.CreateFontAsset(
                sourceFont,
                44,
                5,
                GlyphRenderMode.SDFAA,
                1024,
                1024,
                AtlasPopulationMode.Dynamic,
                true
            );
            cnFont.name = "NotoSansSC-Regular SDF";

            AssetDatabase.CreateAsset(cnFont, TmpFontAssetPath);
            if (cnFont.material != null)
                AssetDatabase.AddObjectToAsset(cnFont.material, cnFont);
            if (cnFont.atlasTextures != null)
            {
                foreach (var tex in cnFont.atlasTextures)
                {
                    if (tex != null) AssetDatabase.AddObjectToAsset(tex, cnFont);
                }
            }
        }

        // 确保 Scale = 1.0 且 Clear Dynamic Data On Build = true
        var fi = cnFont.faceInfo;
        fi.scale = 1.0f;
        cnFont.faceInfo = fi;
        var soFont = new SerializedObject(cnFont);
        var clearProp = soFont.FindProperty("m_ClearDynamicDataOnBuild");
        if (clearProp != null) clearProp.boolValue = true;
        soFont.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(cnFont);

        // 挂载到 LiberationSans SDF 主字体 Fallback 列表
        string[] primaryGuids = AssetDatabase.FindAssets("LiberationSans SDF t:TMP_FontAsset");
        foreach (string g in primaryGuids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            var primary = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(p);
            if (primary == null) continue;
            if (primary.fallbackFontAssetTable == null)
                primary.fallbackFontAssetTable = new List<TMP_FontAsset>();
            if (!primary.fallbackFontAssetTable.Contains(cnFont))
            {
                primary.fallbackFontAssetTable.Add(cnFont);
                EditorUtility.SetDirty(primary);
            }
        }

        // 同时挂载到 TMP Settings 全局 Fallback 列表，确保所有中文字段自动生效
        if (TMP_Settings.fallbackFontAssets != null && !TMP_Settings.fallbackFontAssets.Contains(cnFont))
        {
            TMP_Settings.fallbackFontAssets.Add(cnFont);
            EditorUtility.SetDirty(TMP_Settings.instance);
        }

        AssetDatabase.SaveAssets();
        return $"OK: atlas={cnFont.atlasWidth}x{cnFont.atlasHeight}, mode={cnFont.atlasPopulationMode}, scale={cnFont.faceInfo.scale}";
    }

    /// <summary>确保 Assets/UI/Textures/Items Textures/ 下新增 PNG 均以 Sprite (Point/NoCompression) 导入。</summary>
    private static void SetupItemSpritesImportSettings()
    {
        string dir = "Assets/UI/Textures/Items Textures";
        if (!Directory.Exists(dir)) return;

        foreach (string file in Directory.GetFiles(dir, "*.png"))
        {
            string assetPath = file.Replace("\\", "/");
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp == null) continue;
            bool dirty = false;
            if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; dirty = true; }
            if (imp.filterMode != FilterMode.Point) { imp.filterMode = FilterMode.Point; dirty = true; }
            if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
            if (imp.mipmapEnabled) { imp.mipmapEnabled = false; dirty = true; }
            if (dirty) imp.SaveAndReimport();
        }
    }

    /// <summary>回填旧资产并创建 Day 6 首批核心方块与物品 ScriptableObject。</summary>
    private static List<BlockDefinition> SetupBlockAndItemAssets(out List<ItemDefinition> allItems)
    {
        allItems = new List<ItemDefinition>();

        // 1. 回填既有 5 个物品资产的 contentId
        allItems.Add(BackfillExistingItem("Assets/Data/Items/GrassBlock.asset", "blk_grass", "草方块", 64, 0, 1, true, BlockType.GrassBlock));
        allItems.Add(BackfillExistingItem("Assets/Data/Items/DirtBlock.asset", "blk_dirt", "泥土", 64, 0, 1, true, BlockType.Dirt));
        allItems.Add(BackfillExistingItem("Assets/Data/Items/StoneBlock.asset", "blk_stone", "石头", 64, 0, 1, true, BlockType.Stone));
        allItems.Add(BackfillExistingItem("Assets/Data/Items/OakBlock.asset", "blk_oak_log", "橡木原木", 64, 0, 1, true, BlockType.oak));
        allItems.Add(BackfillExistingItem("Assets/Data/Items/LeavesBlock.asset", "blk_leaves", "杜鹃树叶", 64, 0, 1, true, BlockType.leaves));

        // 2. 创建新方块对应可放置物品 + 矿材/工具/徽章非放置物品
        var sandItem = CreateOrUpdateItem("Assets/Data/Items/SandBlock.asset", "blk_sand", "沙子", "Assets/UI/Textures/Items Textures/sand.png", 64, 0, 1, true, BlockType.Sand);
        var sandstoneItem = CreateOrUpdateItem("Assets/Data/Items/SandstoneBlock.asset", "blk_sandstone", "砂岩", "Assets/UI/Textures/Items Textures/sandstone.png", 64, 0, 2, true, BlockType.Sandstone);
        var oakPlanksItem = CreateOrUpdateItem("Assets/Data/Items/OakPlanksBlock.asset", "blk_oak_planks", "橡木木板", "Assets/UI/Textures/Items Textures/oak_planks.png", 64, 0, 1, true, BlockType.OakPlanks);
        var cobbleItem = CreateOrUpdateItem("Assets/Data/Items/CobblestoneBlock.asset", "blk_cobblestone", "圆石", "Assets/UI/Textures/Items Textures/cobblestone.png", 64, 0, 1, true, BlockType.Cobblestone);
        var coalItem = CreateOrUpdateItem("Assets/Data/Items/Coal.asset", "item_coal", "煤炭", "Assets/UI/Textures/Items Textures/coal.png", 64, 0, 2, false, BlockType.Air);
        var rawIronItem = CreateOrUpdateItem("Assets/Data/Items/RawIron.asset", "item_raw_iron", "粗铁", "Assets/UI/Textures/Items Textures/raw_iron.png", 64, 0, 3, false, BlockType.Air);
        var woodPickItem = CreateOrUpdateItem("Assets/Data/Items/WoodenPickaxe.asset", "item_wooden_pickaxe", "木镐", "Assets/UI/Textures/Items Textures/wooden_pickaxe.png", 1, 1, 1, false, BlockType.Air);
        var stonePickItem = CreateOrUpdateItem("Assets/Data/Items/StonePickaxe.asset", "item_stone_pickaxe", "石镐", "Assets/UI/Textures/Items Textures/stone_pickaxe.png", 1, 2, 2, false, BlockType.Air);
        var emeraldItem = CreateOrUpdateItem("Assets/Data/Items/EmeraldToken.asset", "item_emerald_token", "村庄绿宝石徽章", "Assets/UI/Textures/Items Textures/emerald_token.png", 64, 0, 1, false, BlockType.Air);

        allItems.AddRange(new[] { sandItem, sandstoneItem, oakPlanksItem, cobbleItem, coalItem, rawIronItem, woodPickItem, stonePickItem, emeraldItem });
        allItems.RemoveAll(it => it == null);

        // 3. 回填既有 6 个方块资产的 contentId 与 breakable
        var blocks = new List<BlockDefinition>
        {
            BackfillExistingBlock("Assets/Data/Blocks/Grass.asset", "blk_grass", "草方块", true),
            BackfillExistingBlock("Assets/Data/Blocks/Dirt.asset", "blk_dirt", "泥土", true),
            BackfillExistingBlock("Assets/Data/Blocks/Stone.asset", "blk_stone", "石头", true),
            BackfillExistingBlock("Assets/Data/Blocks/Bedrock.asset", "blk_bedrock", "基岩", false),
            BackfillExistingBlock("Assets/Data/Blocks/Oak.asset", "blk_oak_log", "橡木原木", true),
            BackfillExistingBlock("Assets/Data/Blocks/Leaves.asset", "blk_leaves", "杜鹃树叶", true),
            // 4. 创建新增 6 个标准方块资产
            CreateOrUpdateBlock("Assets/Data/Blocks/Sand.asset", BlockType.Sand, "blk_sand", "沙子", true, sandItem, "Assets/Textures/6biomes_ores/sand.png"),
            CreateOrUpdateBlock("Assets/Data/Blocks/Sandstone.asset", BlockType.Sandstone, "blk_sandstone", "砂岩", true, sandstoneItem, "Assets/Textures/6biomes_ores/sandstone.png"),
            CreateOrUpdateBlock("Assets/Data/Blocks/OakPlanks.asset", BlockType.OakPlanks, "blk_oak_planks", "橡木木板", true, oakPlanksItem, "Assets/Textures/6biomes_ores/oak_planks.png"),
            CreateOrUpdateBlock("Assets/Data/Blocks/Cobblestone.asset", BlockType.Cobblestone, "blk_cobblestone", "圆石", true, cobbleItem, "Assets/Textures/6biomes_ores/cobblestone.png"),
            CreateOrUpdateBlock("Assets/Data/Blocks/CoalOre.asset", BlockType.CoalOre, "blk_coal_ore", "煤矿石", true, coalItem, "Assets/Textures/6biomes_ores/coal_ore.png"),
            CreateOrUpdateBlock("Assets/Data/Blocks/IronOre.asset", BlockType.IronOre, "blk_iron_ore", "铁矿石", true, rawIronItem, "Assets/Textures/6biomes_ores/iron_ore.png"),
        };
        blocks.RemoveAll(b => b == null);
        AssetDatabase.SaveAssets();
        return blocks;
    }

    private static ItemDefinition BackfillExistingItem(
        string path, string contentId, string displayName, int maxStack, int toolTier, int minLevel, bool placeable, BlockType bt)
    {
        var def = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
        if (def == null) return null;
        def.contentId = contentId;
        if (string.IsNullOrEmpty(def.itemName)) def.itemName = displayName;
        def.maxStackSize = maxStack;
        def.toolTier = toolTier;
        def.minLevel = minLevel;
        def.placeable = placeable;
        def.blockType = bt;
        EditorUtility.SetDirty(def);
        return def;
    }

    private static ItemDefinition CreateOrUpdateItem(
        string path, string contentId, string itemName, string spritePath, int maxStack, int toolTier, int minLevel, bool placeable, BlockType bt)
    {
        var def = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
        if (def == null)
        {
            def = ScriptableObject.CreateInstance<ItemDefinition>();
            AssetDatabase.CreateAsset(def, path);
        }
        def.contentId = contentId;
        def.itemName = itemName;
        def.icon = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        def.maxStackSize = maxStack;
        def.toolTier = toolTier;
        def.minLevel = minLevel;
        def.placeable = placeable;
        def.blockType = bt;
        EditorUtility.SetDirty(def);
        return def;
    }

    private static BlockDefinition BackfillExistingBlock(string path, string contentId, string displayName, bool breakable)
    {
        var def = AssetDatabase.LoadAssetAtPath<BlockDefinition>(path);
        if (def == null) return null;
        def.contentId = contentId;
        if (string.IsNullOrEmpty(def.displayName) || def.displayName == "方块") def.displayName = displayName;
        def.breakable = breakable;
        EditorUtility.SetDirty(def);
        return def;
    }

    private static BlockDefinition CreateOrUpdateBlock(
        string path, BlockType type, string contentId, string displayName, bool breakable, ItemDefinition dropItem, string texPath)
    {
        var def = AssetDatabase.LoadAssetAtPath<BlockDefinition>(path);
        if (def == null)
        {
            def = ScriptableObject.CreateInstance<BlockDefinition>();
            AssetDatabase.CreateAsset(def, path);
        }
        def.type = type;
        def.contentId = contentId;
        def.displayName = displayName;
        def.isSolid = true;
        def.breakable = breakable;
        def.dropItem = dropItem;
        def.textureMode = BlockTextureMode.Uniform;
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        def.topTexture = tex;
        def.sideTexture = tex;
        def.bottomTexture = tex;
        EditorUtility.SetDirty(def);
        return def;
    }

    /// <summary>复用现有 TextureAtlasBuilder 重建世界图集并回写全部 BlockDefinition 索引。</summary>
    private static void RebuildBlockAtlas()
    {
        var win = ScriptableObject.CreateInstance<TextureAtlasBuilder>();
        MethodInfo mi = typeof(TextureAtlasBuilder).GetMethod("BuildAtlas", BindingFlags.Instance | BindingFlags.NonPublic);
        if (mi != null)
            mi.Invoke(win, null);
        UnityEngine.Object.DestroyImmediate(win);
    }

    /// <summary>将 Day 6 与 Day 7 新组件接线至当前 SampleScene 并保存场景。</summary>
    private static void WireActiveScene(List<BlockDefinition> allBlocks, List<ItemDefinition> allItems)
    {
        GameObject worldGo = GameObject.Find("World");
        if (worldGo != null)
        {
            var db = worldGo.GetComponent<BlockDatabase>();
            if (db != null)
            {
                var so = new SerializedObject(db);
                var prop = so.FindProperty("blocks");
                prop.ClearArray();
                for (int i = 0; i < allBlocks.Count; i++)
                {
                    prop.InsertArrayElementAtIndex(i);
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = allBlocks[i];
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(db);
            }
            if (worldGo.GetComponent<WorldEnvironment>() == null)
                worldGo.AddComponent<WorldEnvironment>();
        }

        GameObject gmGo = GameObject.Find("GameManager");
        if (gmGo != null)
        {
            var reg = gmGo.GetComponent<GameContentRegistry>() ?? gmGo.AddComponent<GameContentRegistry>();
            reg.SetRegisteredItems(allItems);
            EditorUtility.SetDirty(reg);

            if (gmGo.GetComponent<RagServiceMockSmokeTest>() == null)
                gmGo.AddComponent<RagServiceMockSmokeTest>();
        }

        GameObject playerGo = GameObject.Find("Player");
        if (playerGo != null)
        {
            if (playerGo.GetComponent<PlayerProgression>() == null)
                playerGo.AddComponent<PlayerProgression>();
            if (playerGo.GetComponent<PlayerStateCollector>() == null)
                playerGo.AddComponent<PlayerStateCollector>();
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
    }
}
#endif
