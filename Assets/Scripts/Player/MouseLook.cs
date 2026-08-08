using UnityEngine;

/// <summary>
/// 鼠标视角控制 —— 控制摄像机上下看 + 角色左右转 + FOV调整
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

    private float rotationX = 0f;
    private Camera cam;
    private float targetFOV;

    private void Start()
    {
        cam = GetComponent<Camera>();
        targetFOV = normalFOV;
        cam.fieldOfView = normalFOV;

        // 隐藏鼠标并锁定在屏幕中央
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        HandleMouseLook();
        HandleFOV();
    }

    private void HandleMouseLook()
    {
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

        rotationX -= mouseY;
        rotationX = Mathf.Clamp(rotationX, minLookAngle, maxLookAngle);
        transform.localRotation = Quaternion.Euler(rotationX, 0f, 0f);

        transform.parent.Rotate(Vector3.up * mouseX);
    }

    /// <summary>
    /// 冲刺时FOV变大（Minecraft风格），平滑过渡
    /// </summary>
    private void HandleFOV()
    {
        // 按住Shift冲刺 → FOV变大
        targetFOV = Input.GetKey(KeyCode.LeftShift) ? sprintFOV : normalFOV;

        // 平滑过渡
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFOV, fovChangeSpeed * Time.deltaTime);
    }
}
