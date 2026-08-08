using UnityEngine;
using UnityEditor;
using System.IO;
using System.Collections.Generic;

/// <summary>
/// 纹理图集自动生成工具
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

    private void OnGUI()
    {
        GUILayout.Label("纹理图集生成器", EditorStyles.boldLabel);
        GUILayout.Space(10);
        
        atlasColumns = EditorGUILayout.IntField("每行几个纹理", atlasColumns);
        tileSize = EditorGUILayout.IntField("每个纹理大小（像素）", tileSize);

        GUILayout.Space(10);
        GUILayout.Label($"将扫描 Textures 文件夹下所有 PNG");

        if (GUILayout.Button("生成图集", GUILayout.Height(40)))
        {
            BuildAtlas();
        }
    }

    private void BuildAtlas()
    {
        // 1. 找到所有 PNG
        List<string> pngFiles = new List<string>();
        FindAllPngs("Assets/Textures", pngFiles);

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

            //Debug.Log($"  [{i}] {Path.GetFileName(path)} → 位置 (列{col}, 行{row})");
        }

        atlas.Apply();

        // 5. 保存
        string savePath = "Assets/Textures/BlockAtlas.png";
        File.WriteAllBytes(savePath, atlas.EncodeToPNG());
        AssetDatabase.Refresh();

        // 6. 设置导入参数
        TextureImporter atlasImp = AssetImporter.GetAtPath(savePath) as TextureImporter;
        if (atlasImp != null)
        {
            atlasImp.textureType = TextureImporterType.Default;
            atlasImp.filterMode = FilterMode.Point;
            atlasImp.textureCompression = TextureImporterCompression.Uncompressed;
            atlasImp.wrapMode = TextureWrapMode.Clamp;
            atlasImp.maxTextureSize = 256;
            atlasImp.isReadable = true;
            atlasImp.SaveAndReimport();
        }

        for (int i = 0; i < pngFiles.Count; i++)
        {
            Debug.Log($"   TEX_索引{i} = {Path.GetFileName(pngFiles[i])}");
        }
        //Debug.Log($"================================");
    }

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
