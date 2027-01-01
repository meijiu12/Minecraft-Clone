#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Week 2（W2D5 & W2D6）Unity 资产全量补齐（24/24 注册物品）与村庄/NPC 场景一键接线工具。
/// </summary>
public static class Week2NpcVillageSetup
{
    [MenuItem("Tools/毕业设计/一键装配 Week2 全量资产与村庄NPC")]
    public static void RunWeek2Setup()
    {
        ConfigureNewItemSprites();
        List<ItemDefinition> all24Items = EnsureAll24RegisteredItems();
        WireVillageAndNpcComponents(all24Items);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[Week2NpcVillageSetup] 装配完成！已注册全量物品数={all24Items.Count}/24，村庄与 3 NPC 组件已挂载并保存场景。");
    }

    /// <summary>确保新增 UI 物品图标以 Point/Uncompressed Sprite 格式导入（与 BlockAtlas.png 严格隔离）。</summary>
    private static void ConfigureNewItemSprites()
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

    /// <summary>补齐 content_registry.json 中的剩余 10 项物品资产，使 Unity 达到 24/24 完整覆盖。</summary>
    private static List<ItemDefinition> EnsureAll24RegisteredItems()
    {
        // 补建尚未创建的 10 项资产（2 矿石块物品 + 8 工具/材料物品）
        CreateOrUpdateItem("Assets/Data/Items/CoalOreBlock.asset", "blk_coal_ore", "煤矿石", "Assets/UI/Textures/Items Textures/coal_ore.png", 64, 0, 2, true, BlockType.CoalOre);
        CreateOrUpdateItem("Assets/Data/Items/IronOreBlock.asset", "blk_iron_ore", "铁矿石", "Assets/UI/Textures/Items Textures/iron_ore.png", 64, 0, 3, true, BlockType.IronOre);
        CreateOrUpdateItem("Assets/Data/Items/Stick.asset", "item_stick", "木棍", "Assets/UI/Textures/Items Textures/stick.png", 64, 0, 1, false, BlockType.Air);
        CreateOrUpdateItem("Assets/Data/Items/IronIngot.asset", "item_iron_ingot", "铁锭", "Assets/UI/Textures/Items Textures/iron_ingot.png", 64, 0, 3, false, BlockType.Air);
        CreateOrUpdateItem("Assets/Data/Items/TorchBundle.asset", "item_torch_bundle", "火把束", "Assets/UI/Textures/Items Textures/torch_bundle.png", 32, 0, 2, false, BlockType.Air);
        CreateOrUpdateItem("Assets/Data/Items/IronPickaxe.asset", "item_iron_pickaxe", "铁镐", "Assets/UI/Textures/Items Textures/iron_pickaxe.png", 1, 3, 4, false, BlockType.Air);
        CreateOrUpdateItem("Assets/Data/Items/WoodenAxe.asset", "item_wooden_axe", "木斧", "Assets/UI/Textures/Items Textures/wooden_axe.png", 1, 1, 1, false, BlockType.Air);
        CreateOrUpdateItem("Assets/Data/Items/StoneSword.asset", "item_stone_sword", "石剑", "Assets/UI/Textures/Items Textures/stone_sword.png", 1, 2, 2, false, BlockType.Air);
        CreateOrUpdateItem("Assets/Data/Items/Apple.asset", "item_apple", "林间红苹果", "Assets/UI/Textures/Items Textures/apple.png", 16, 0, 1, false, BlockType.Air);
        CreateOrUpdateItem("Assets/Data/Items/Gunpowder.asset", "item_gunpowder", "苦力怕火药", "Assets/UI/Textures/Items Textures/gunpowder.png", 64, 0, 3, false, BlockType.Air);

        // 扫描全部 Assets/Data/Items 资产汇总至 GameContentRegistry
        var allItems = new List<ItemDefinition>();
        string[] guids = AssetDatabase.FindAssets("t:ItemDefinition", new[] { "Assets/Data/Items" });
        foreach (string guid in guids)
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            ItemDefinition def = AssetDatabase.LoadAssetAtPath<ItemDefinition>(p);
            if (def != null) allItems.Add(def);
        }
        AssetDatabase.SaveAssets();
        return allItems;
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

    /// <summary>在 SampleScene 挂载 StarterVillageBuilder、NpcVillageSpawner、NpcInteractionController 并更新 24 物品注册表。</summary>
    private static void WireVillageAndNpcComponents(List<ItemDefinition> all24Items)
    {
        GameObject worldGo = GameObject.Find("World");
        if (worldGo != null)
        {
            if (worldGo.GetComponent<StarterVillageBuilder>() == null)
                worldGo.AddComponent<StarterVillageBuilder>();
            if (worldGo.GetComponent<NpcVillageSpawner>() == null)
                worldGo.AddComponent<NpcVillageSpawner>();
        }

        GameObject gmGo = GameObject.Find("GameManager");
        if (gmGo != null)
        {
            var reg = gmGo.GetComponent<GameContentRegistry>() ?? gmGo.AddComponent<GameContentRegistry>();
            reg.SetRegisteredItems(all24Items);
            EditorUtility.SetDirty(reg);

            if (gmGo.GetComponent<NpcInteractionController>() == null)
                gmGo.AddComponent<NpcInteractionController>();
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
    }
}
#endif
