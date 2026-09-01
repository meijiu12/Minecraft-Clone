// Assets/Editor/TextureAtlasBuilder.cs —— 升级版
using UnityEngine;
using UnityEditor;
using System.IO;
using System.Text;
using System.Collections.Generic;

/// <summary>
/// 纹理图集自动生成工具（升级版）
/// 扫描 Textures 下独立 PNG → 拼图集到 Resources → 自动生成索引常量文件
/// </summary>
public class TextureAtlasBuilder : EditorWindow
{
    [MenuItem("Tools/生成纹理图集")]
    public static void ShowWindow()
    {
        GetWindow<TextureAtlasBuilder>("纹理图集生成器");
    }

    private int atlasColumns = 4;
    private int tileSize = 16;

    // ===================== 新增：输出配置 =====================
    private const string SavePath      = "Assets/Resources/BlockAtlas.png";          // 改：与 Resources.Load 路径一致
    private const string GeneratedDir  = "Assets/Scripts/Block/Generated";           // 新增：常量文件输出目录
    private const string GeneratedFile = GeneratedDir + "/BlockTextureIndex.cs";

    private void OnGUI()
    {
        GUILayout.Label("纹理图集生成器", EditorStyles.boldLabel);
        GUILayout.Space(10);

        atlasColumns = EditorGUILayout.IntField("每行几个纹理", atlasColumns);
        tileSize = EditorGUILayout.IntField("每个纹理大小（像素）", tileSize);

        GUILayout.Space(10);
        GUILayout.Label($"将扫描 Textures 文件夹下所有 PNG");
        GUILayout.Label($"输出图集: {SavePath}");
        GUILayout.Label($"自动生成: {GeneratedFile}");

        if (GUILayout.Button("生成图集", GUILayout.Height(40)))
        {
            BuildAtlas();
        }
    }

    private void BuildAtlas()
    {
        // 1. 找到所有 PNG（排除输出文件本身，防自己拼自己）
        List<string> pngFiles = new List<string>();
        FindAllPngs("Assets/Textures", pngFiles);
        pngFiles.RemoveAll(p => p.EndsWith("BlockAtlas.png"));   // 新增：防 Bug1

        if (pngFiles.Count == 0)
        {
            Debug.LogError("Textures 文件夹里没有 PNG 文件！");
            return;
        }

        // 排序保证一致性
        pngFiles.Sort();

        // 2. 计算图集大小
        int rows = Mathf.CeilToInt((float)pngFiles.Count / atlasColumns);
        int atlasWidth = atlasColumns * tileSize;
        int atlasHeight = rows * tileSize;

        // 3. 创建图集
        Texture2D atlas = new Texture2D(atlasWidth, atlasHeight, TextureFormat.RGBA32, false);
        atlas.filterMode = FilterMode.Point;
        atlas.wrapMode = TextureWrapMode.Clamp;

        Color[] clear = new Color[atlasWidth * atlasHeight];
        for (int i = 0; i < clear.Length; i++)
            clear[i] = Color.clear;
        atlas.SetPixels(clear);

        // 4. 逐个贴纹理
        for (int i = 0; i < pngFiles.Count; i++)
        {
            string path = pngFiles[i];
            int col = i % atlasColumns;
            int row = rows - 1 - (i / atlasColumns);

            // 确保可读
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && !importer.isReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null)
            {
                Debug.LogWarning($"无法加载: {path}");
                continue;
            }

            Texture2D scaled = ScaleTexture(tex, tileSize, tileSize);
            Color[] pixels = scaled.GetPixels();
            atlas.SetPixels(col * tileSize, row * tileSize, tileSize, tileSize, pixels);
        }

        atlas.Apply();

        // 5. 保存到 Resources（新增：和加载路径一致，修 Bug2）
        Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
        File.WriteAllBytes(SavePath, atlas.EncodeToPNG());
        AssetDatabase.Refresh();

        // 6. 设置导入参数（新增 mipmapEnabled = false 防接缝）
        TextureImporter atlasImp = AssetImporter.GetAtPath(SavePath) as TextureImporter;
        if (atlasImp != null)
        {
            atlasImp.textureType = TextureImporterType.Default;
            atlasImp.filterMode = FilterMode.Point;
            atlasImp.textureCompression = TextureImporterCompression.Uncompressed;
            atlasImp.wrapMode = TextureWrapMode.Clamp;
            atlasImp.maxTextureSize = 256;
            atlasImp.isReadable = true;
            atlasImp.mipmapEnabled = false;
            atlasImp.SaveAndReimport();
        }

        // 7. 新增：自动生成索引常量文件
        GenerateIndexFile(pngFiles, rows);

        // 8. 新增：回写 BlockDefinition 资产的图集索引
        WriteBackBlockDefinitions(pngFiles);

        // 9. 输出对照表
        Debug.Log($"✅ 图集生成完成: {pngFiles.Count} 张贴图 → {atlasColumns}x{rows} ({atlasWidth}x{atlasHeight}px)");
        for (int i = 0; i < pngFiles.Count; i++)
            Debug.Log($"   [{i}] {ToConstName(pngFiles[i])}  =  {Path.GetFileName(pngFiles[i])}");
    }

    // ===================== 新增：常量文件生成 =====================
    private void GenerateIndexFile(List<string> pngFiles, int rows)
    {
        // 命名冲突检测
        var seen = new Dictionary<string, string>();
        foreach (string p in pngFiles)
        {
            string name = ToConstName(p);
            if (seen.TryGetValue(name, out string first))
            {
                Debug.LogError($"常量名冲突: {p} 与 {first} 都生成 {name}，请改名！");
                return;
            }
            seen[name] = p;
        }

        var sb = new StringBuilder();
        sb.AppendLine("// ============================================================");
        sb.AppendLine("// AUTO-GENERATED by TextureAtlasBuilder — 请勿手动编辑！");
        sb.AppendLine("// 重新生成：Unity 菜单 Tools/生成纹理图集");
        sb.AppendLine("// ============================================================");
        sb.AppendLine();
        sb.AppendLine("/// <summary>纹理图集索引（与 BlockAtlas.png 格子顺序严格对应）</summary>");
        sb.AppendLine("public static class BlockTextureIndex");
        sb.AppendLine("{");
        sb.AppendLine($"    public const int AtlasColumns = {atlasColumns};");
        sb.AppendLine($"    public const int AtlasRows = {rows};");
        sb.AppendLine();
        for (int i = 0; i < pngFiles.Count; i++)
            sb.AppendLine($"    public const int {ToConstName(pngFiles[i])} = {i};");
        sb.AppendLine("}");

        Directory.CreateDirectory(GeneratedDir);
        File.WriteAllText(GeneratedFile, sb.ToString(), new UTF8Encoding(true));
        AssetDatabase.ImportAsset(GeneratedFile, ImportAssetOptions.ForceUpdate);
    }

        // ===================== 新增：回写 BlockDefinition 索引 =====================

    /// <summary>根据扫描结果，回写所有 BlockDefinition 资产的 top/side/bottom 图集索引</summary>
    private void WriteBackBlockDefinitions(List<string> pngFiles)
    {
        // 1. 构建 文件名(不含扩展名) → 图集索引 映射
        var texIndexByName = new Dictionary<string, int>();
        for (int i = 0; i < pngFiles.Count; i++)
        {
            string name = Path.GetFileNameWithoutExtension(pngFiles[i]);
            if (!texIndexByName.ContainsKey(name))
                texIndexByName[name] = i;
        }

        // 2. 找出所有 BlockDefinition 资产
        string[] guids = AssetDatabase.FindAssets("t:BlockDefinition");
        if (guids.Length == 0)
        {
            Debug.Log("[图集] 未找到 BlockDefinition 资产，跳过索引回写");
            return;
        }

        int updated = 0;
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            BlockDefinition def = AssetDatabase.LoadAssetAtPath<BlockDefinition>(path);
            if (def == null) continue;

            int top    = ResolveTextureIndex(def.topTexture, texIndexByName);
            int side   = ResolveTextureIndex(def.sideTexture, texIndexByName);
            int bottom = ResolveTextureIndex(def.bottomTexture, texIndexByName);

            // 3. 按纹理模式折叠：未用到的贴图复用已用的索引
            switch (def.textureMode)
            {
                case BlockTextureMode.Uniform:
                    side = bottom = top;
                    break;
                case BlockTextureMode.TopBottomSide:
                    bottom = top;
                    break;
                case BlockTextureMode.TopDifferent:
                    bottom = side;
                    break;
            }

            def.Editor_SetAtlasIndex(top, side, bottom);
            EditorUtility.SetDirty(def);
            updated++;
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[图集] 已回写 {updated} 个 BlockDefinition 的索引");
    }

    /// <summary>贴图 → 图集索引；未找到返回 0 并告警</summary>
    private int ResolveTextureIndex(Texture2D tex, Dictionary<string, int> texIndexByName)
    {
        if (tex == null) return 0;
        if (texIndexByName.TryGetValue(tex.name, out int index)) return index;
        Debug.LogWarning($"[图集] 贴图 {tex.name} 不在图集扫描目录中，索引设为 0（请把贴图放进 Assets/Textures/）");
        return 0;
    }

    /// <summary>文件名 → 常量名: grass_block_side.png → TEX_GRASS_BLOCK_SIDE</summary>
    private string ToConstName(string pngPath)
    {
        string fileName = Path.GetFileNameWithoutExtension(pngPath);
        var sb = new StringBuilder("TEX_");
        foreach (char c in fileName)
        {
            if (char.IsLetterOrDigit(c)) sb.Append(char.ToUpperInvariant(c));
            else sb.Append('_');
        }
        string result = sb.ToString();
        while (result.Contains("__")) result = result.Replace("__", "_");
        return result.TrimEnd('_');
    }

    // ===================== 原有方法（不变） =====================
    private void FindAllPngs(string folderPath, List<string> result)
    {
        if (!Directory.Exists(folderPath)) return;

        foreach (string file in Directory.GetFiles(folderPath, "*.png"))
            result.Add(file.Replace("\\", "/"));

        foreach (string dir in Directory.GetDirectories(folderPath))
            FindAllPngs(dir, result);
    }

    private Texture2D ScaleTexture(Texture2D source, int width, int height)
    {
        RenderTexture rt = RenderTexture.GetTemporary(width, height);
        rt.filterMode = FilterMode.Point;
        RenderTexture.active = rt;
        Graphics.Blit(source, rt);

        Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, false);
        result.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        result.Apply();

        RenderTexture.ReleaseTemporary(rt);
        return result;
    }
}
