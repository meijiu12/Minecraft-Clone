using UnityEngine;

/// <summary>
/// 屏幕中央十字准心 —— 使用 OnGUI 绘制
/// </summary>
public class CrosshairUI : MonoBehaviour
{
    [Header("准心外观")]
    [SerializeField] private float size = 10f;       // 十字线的半长（像素）
    [SerializeField] private float thickness = 2f;   // 线条粗细（像素）
    [SerializeField] private Color crosshairColor = Color.white;

    private Texture2D whiteTexture;

    private void Start()
    {
        // 创建一张纯白 1×1 纹理，用于 GUI 绘制
        whiteTexture = new Texture2D(1, 1);
        whiteTexture.SetPixel(0, 0, Color.white);
        whiteTexture.Apply();
    }

    private void OnGUI()
    {
        float centerX = Screen.width / 2f;
        float centerY = Screen.height / 2f;

        GUI.color = crosshairColor;

        // 水平线
        GUI.DrawTexture(
            new Rect(centerX - size, centerY - thickness / 2f, size * 2f, thickness),
            whiteTexture
        );

        // 竖直线
        GUI.DrawTexture(
            new Rect(centerX - thickness / 2f, centerY - size, thickness, size * 2f),
            whiteTexture
        );
    }
}
