using UnityEngine;

/// <summary>
/// 第一人称移动控制器 —— WASD 移动 + 空格跳跃 + 重力 + 惯性
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    [Header("移动速度")]
    [SerializeField] private float walkSpeed = 5f;
    [SerializeField] private float sprintSpeed = 8f;

    [Header("跳跃")]
    [SerializeField] private float jumpHeight = 2f;
    [SerializeField] private float gravity = -25f;

    [Header("惯性")]
    [SerializeField] private float groundAcceleration = 50f;   // 地面加速：达到目标速度的快慢
    [SerializeField] private float groundFriction    = 12f;   // 地面摩擦：松开按键后滑行距离，越大停得越快
    [SerializeField] private float airAcceleration   = 10f;   // 空中加速：空中对移动的控制力
    [SerializeField] private float airFriction       = 1f;    // 空中摩擦：几乎无摩擦，保留跳跃惯性

    private CharacterController controller;
    private Vector3 velocity;               // 垂直速度（y分量）
    private Vector3 horizontalVelocity;     // 水平速度（持久惯性，不每帧归零）
    private bool isGrounded;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    private void Update()
    {
        isGrounded = controller.isGrounded;

        // 在地上重置垂直速度
        if (isGrounded && velocity.y < 0)
            velocity.y = -2f;

        // 获取输入方向
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");
        Vector3 moveDir = (transform.right * h + transform.forward * v).normalized;
        float targetSpeed = Input.GetKey(KeyCode.LeftShift) ? sprintSpeed : walkSpeed;
        Vector3 targetVelocity = moveDir * targetSpeed;

        // 根据地面/空中选择不同的加速度和摩擦力
        float accel    = isGrounded ? groundAcceleration : airAcceleration;
        float friction = isGrounded ? groundFriction    : airFriction;

        if (moveDir.magnitude > 0.1f)
        {
            // 有输入 → 平滑加速到目标速度
            horizontalVelocity = Vector3.MoveTowards(
                horizontalVelocity, targetVelocity, accel * Time.deltaTime);
        }
        else
        {
            // 无输入 → 摩擦力减速（产生惯性滑动）
            horizontalVelocity = Vector3.MoveTowards(
                horizontalVelocity, Vector3.zero, friction * Time.deltaTime);
        }

        // 跳跃
        if (Input.GetButtonDown("Jump") && isGrounded)
        {
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        // 重力
        velocity.y += gravity * Time.deltaTime;

        // 合并移动（水平惯性速度 + 垂直速度）
        Vector3 totalMove = (horizontalVelocity + velocity) * Time.deltaTime;
        controller.Move(totalMove);
    }
}
