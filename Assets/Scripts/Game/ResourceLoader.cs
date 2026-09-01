using UnityEngine;

/// <summary>
/// 资源加载统一入口 —— 所有 Resources.Load 都走这里
/// 未来切 Addressables / AssetBundle 只需改这一个文件，业务代码无感
/// </summary>
public static class ResourceLoader
{
    private static Texture2D blockAtlas;

    /// <summary>方块图集（带缓存）</summary>
    public static Texture2D BlockAtlas
    {
        get
        {
            if (blockAtlas == null)
                blockAtlas = Load<Texture2D>("BlockAtlas");
            return blockAtlas;
        }
    }

    /// <summary>通用同步加载（当前实现走 Resources，未来可换成 Addressables）</summary>
    public static T Load<T>(string path) where T : Object
    {
        T asset = Resources.Load<T>(path);
        if (asset == null)
            Debug.LogWarning($"[ResourceLoader] 加载失败: {path}");
        return asset;
    }

    /// <summary>清缓存（热重载/重新生成图集后调用）</summary>
    public static void ClearCache() => blockAtlas = null;
}
