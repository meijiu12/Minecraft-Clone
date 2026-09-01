using UnityEngine;

/// <summary>
/// 鼠标视角控制 —— 控制摄像机上下看 + 角色左右转 + FOV调整
/// yaw/pitch 统一挂到 CameraPivot，身体（BodyPivot）只同步 yaw
/// </summary>
[RequireComponent(typeof(Camera))]
public class MouseLook : MonoBehaviour
{
    [Header("灵敏度")]
    [SerializeField] private float mouseSensitivity = 2f;

    [Header("上下视角限制")]
    [SerializeField] private float minLookAngle = -90f;
    [SerializeField] private float maxLookAngle = 90f;

    [Header("FOV 视野")]
    [SerializeField] private float normalFOV = 70f;      // 正常视野
    [SerializeField] private float sprintFOV = 80f;      // 冲刺时视野
    [SerializeField] private float fovChangeSpeed = 5f;  // FOV变化速度

    [Header("旋转节点")]
    [SerializeField] private Transform cameraPivot;   // 相机旋转挂这里（yaw+pitch）
    [SerializeField] private Transform bodyPivot;     // 身体朝向同步（只 yaw），可空

    private float yaw;      // 累计水平角
    private float pitch;    // 累计垂直角
    private Camera cam;
    private float targetFOV;
    private FirstPersonController fpsController;
    private Vector3 cameraBasePos;
    private float bobTimer;
    private bool lookLocked;   // ★ 物品栏打开时锁定视角旋转

    /// <summary>物品栏打开时锁视角旋转（FOV 仍平滑回落，符合"松开疾跑键"）</summary>
    public void SetLookLocked(bool locked)
    {
        lookLocked = locked;
    }

    private void Start()
    {
        cameraBasePos = transform.localPosition;
        cam = GetComponent<Camera>();
        fpsController = GetComponentInParent<FirstPersonController>();  
        targetFOV = normalFOV;
        cam.fieldOfView = normalFOV;

        // 用当前 CameraPivot 朝向初始化累计角度，避免运行瞬间视角被掰回 0 度
        if (cameraPivot != null)
        {
            Vector3 euler = cameraPivot.localEulerAngles;
            yaw = euler.y;
            pitch = euler.x > 180f ? euler.x - 360f : euler.x;
        }

    }

    private void Update()
    {
        if (lookLocked)
        {
            // ★ 方案 B：锁定视角旋转，但 FOV 继续平滑回落（疾跑取消后 FOV 收回）
            HandleFOV();
            HandleBob();
            return;
        }

        HandleMouseLook();
        HandleFOV();
        HandleBob();
    }

    private void HandleBob()
    {
        if (fpsController == null) return;

        float speed = fpsController.BaseSpeedT; // 速度比例
        bool isMoving = speed > 0.01f && fpsController.IsGrounded; // 地上移动中

        if (isMoving)
        {
            bobTimer += Time.deltaTime * 8f;
            float bobY = Mathf.Sin(bobTimer) * 0.03f;
            transform.localPosition = cameraBasePos + new Vector3(0, bobY, 0);
        }
        else
        {
            bobTimer = 0;
            transform.localPosition = Vector3.Lerp(transform.localPosition, cameraBasePos, 10f * Time.deltaTime);
        }
    }

    private void HandleMouseLook()
    {
        Vector2 look = InputManager.Instance.LookAxis;
        float mouseX = look.x * mouseSensitivity;
        float mouseY = look.y * mouseSensitivity;

        yaw += mouseX;
        pitch -= mouseY;
        pitch = Mathf.Clamp(pitch, minLookAngle, maxLookAngle);

        Transform yawTarget = cameraPivot != null ? cameraPivot : transform.parent;
        yawTarget.localRotation = Quaternion.Euler(pitch, yaw, 0f);

        // 身体模型只跟着水平转向（第三人称时这里改成跟随移动方向）
        if (bodyPivot != null)
            bodyPivot.localRotation = Quaternion.Euler(0f, yaw, 0f);
    }

    /// <summary>
    /// 冲刺时FOV变大（Minecraft风格），平滑过渡
    /// </summary>
    private void HandleFOV()
    {
        float targetFOV;

        if (fpsController != null)
        {
            // 基础 FOV：只绑基础速度（后续道具提速会自动涨）
            targetFOV = Mathf.Lerp(normalFOV, sprintFOV, fpsController.BaseSpeedT);

            // 疾跑额外 FOV：独立加成，不进基础 FOV 系统
            targetFOV += fpsController.SprintFOVBonus;
        }
        else
        {
            targetFOV = InputManager.Instance.SprintHeld ? sprintFOV : normalFOV;
        }

        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFOV, fovChangeSpeed * Time.deltaTime);
    }


}
