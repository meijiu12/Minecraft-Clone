using UnityEngine;

/// <summary>
/// 全局输入统一入口。
/// 所有脚本一律通过本类读输入，禁止直接调用 UnityEngine.Input。
/// 将来切 Unity 新 Input System 时，只改本文件内部实现。
/// </summary>
public class InputManager : MonoBehaviour
{
    public static InputManager Instance { get; private set; }

    [Header("键位（将来做设置界面就集中改这里）")]
    [SerializeField] private KeyCode sprintKey      = KeyCode.LeftShift;
    [SerializeField] private KeyCode forwardKey     = KeyCode.W;
    [SerializeField] private KeyCode inventoryKey   = KeyCode.E;
    [SerializeField] private KeyCode pauseKey       = KeyCode.Escape;
    [SerializeField] private KeyCode toggleGizmosKey = KeyCode.PageUp;
    [SerializeField] private KeyCode interactKey    = KeyCode.F;
    [SerializeField] private KeyCode ragSmokeTestKey = KeyCode.F9;

    private void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
    }

    // ===== 轴 =====
    /// <summary>移动轴（WASD / 摇杆），返回 -1..1 二维向量</summary>
    public Vector2 MoveAxis => new Vector2(
        Input.GetAxisRaw("Horizontal"),
        Input.GetAxisRaw("Vertical"));

    /// <summary>鼠标视角增量（每帧位移）</summary>
    public Vector2 LookAxis => new Vector2(
        Input.GetAxis("Mouse X"),
        Input.GetAxis("Mouse Y"));

    /// <summary>滚轮：>0 上滚，<0 下滚，0 无</summary>
    public float Scroll => Input.GetAxis("Mouse ScrollWheel");

    /// <summary>鼠标屏幕坐标（像素），大阶段四光标物品跟随要用</summary>
    public Vector3 MousePosition => Input.mousePosition;

    // ===== 按键（边沿触发：只在变化那一帧 true）=====
    public bool JumpPressed        => Input.GetButtonDown("Jump");
    public bool SprintPressed      => Input.GetKeyDown(sprintKey);
    public bool InventoryPressed   => Input.GetKeyDown(inventoryKey);
    public bool PausePressed       => Input.GetKeyDown(pauseKey);
    public bool ToggleGizmosPressed => Input.GetKeyDown(toggleGizmosKey);
    /// <summary>NPC 交互快捷键（默认 F 键，预留给第二周 NPC 对话系统）</summary>
    public bool InteractPressed    => Input.GetKeyDown(interactKey);
    /// <summary>RAG 联调热键（默认 F9，触发实时状态采集并请求 Python 服务端）</summary>
    public bool RagSmokeTestPressed => Input.GetKeyDown(ragSmokeTestKey);

    // ===== 按键（电平触发：持续 true）=====
    public bool ForwardHeld        => Input.GetKey(forwardKey);
    public bool ForwardReleased    => Input.GetKeyUp(forwardKey);   // 边沿，但语义属于"松键事件"
    public bool SprintHeld      => Input.GetKey(sprintKey);   // ← 补上这一行
    public bool JumpHeld           => Input.GetButton("Jump");            // 按住空格（飞行上升）
    public bool CrouchHeld         => Input.GetKey(KeyCode.LeftControl);  // 按住左 Ctrl（飞行下降）

    // ===== 鼠标 =====
    public bool BreakPressed => Input.GetMouseButtonDown(0);  // 左键
    public bool PlacePressed => Input.GetMouseButtonDown(1);  // 右键

    // ===== 数字键 =====
    /// <summary>数字键 1~count：按了返回 0~count-1，没按返回 -1</summary>
    public int NumberKeyPressed(int count)
    {
        for (int i = 0; i < count; i++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + i)) return i;
        return -1;
    }
}
