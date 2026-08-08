using UnityEngine;

/// <summary>
/// 距离雾效控制器 —— 用雾遮掩区块加载/卸载边界，避免"突然冒出区块"的突兀感。
/// 挂在 Camera 或 World 物体上即可，Awake 时自动配置全局 RenderSettings.fog。
/// </summary>
public class FogController : MonoBehaviour
{
    [Header("雾效设置")]
    [SerializeField] private float fogStart = 50f;  // 雾开始变浓的距离（方块）
    [SerializeField] private float fogEnd = 85f;    // 雾完全不透明的距离（方块）
                                                  // 应 >= 区块加载半径：(4+1)区块 * 16 = 80
    [SerializeField] private Color fogColor = new Color(0.5f, 0.7f, 1f); // 天蓝色，和天空一致

    private void Awake()
    {
        ApplyFog();
    }

    private void ApplyFog()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = fogColor;
        RenderSettings.fogStartDistance = fogStart;
        RenderSettings.fogEndDistance = fogEnd;
    }

    // 在 Inspector 改完数值后，运行时也能实时刷新（可选）
    private void OnValidate()
    {
        if (Application.isPlaying) ApplyFog();
    }
}
