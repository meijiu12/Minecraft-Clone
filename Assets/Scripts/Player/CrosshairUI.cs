using UnityEngine;

public class CrosshairUI : MonoBehaviour
{
    [Header("准心外观")]
    [SerializeField, Range(2f, 40f)] private float size = 10f;
    [SerializeField, Range(2f, 10f)] private float thickness = 2f;
    [SerializeField] private Color crosshairColor = Color.white;

    private Texture2D whiteTexture;
    private bool show;   // ★ 用标志位控制，不用 enabled

    private void Awake()
    {
        GameManager.OnStateChanged += HandleStateChanged;   // 报名收听
    }

    private void OnDestroy()
    {
        GameManager.OnStateChanged -= HandleStateChanged;   // 退订（很重要）
    }

    private void HandleStateChanged(GameManager.GameState state)
    {
        show = (state == GameManager.GameState.Playing);   // 只有进游戏才画
    }

    private void Start()
    {
        whiteTexture = new Texture2D(1, 1);
        whiteTexture.SetPixel(0, 0, Color.white);
        whiteTexture.Apply();
    }

    private void OnGUI()
    {
        if (!show) return;   // ★ 不显示就直接返回

        int cx = Mathf.RoundToInt(Screen.width  * 0.5f);
        int cy = Mathf.RoundToInt(Screen.height * 0.5f);

        int t = Mathf.Max(2, Mathf.RoundToInt(thickness) / 2 * 2);
        int s = Mathf.Max(2, Mathf.RoundToInt(size));

        GUI.color = crosshairColor;
        GUI.DrawTexture(new Rect(cx - s, cy - t / 2f, s * 2, t), whiteTexture);
        GUI.DrawTexture(new Rect(cx - t / 2f, cy - s, t, s * 2), whiteTexture);
    }
}
