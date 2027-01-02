using UnityEngine;

/// <summary>
/// 第一人称移动控制器 —— WASD 移动 + 空格跳跃 + 重力 + 惯性
/// 疾跑规则：W+疾跑键激活 → 松开疾跑键继续冲 → 松开W才停
/// 碰撞：纯 AABB vs 方块数据（遍历玩家包围盒覆盖的方块格子）
/// 根节点不旋转，移动方向参照 cameraPivot
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class FirstPersonController : MonoBehaviour
{
    [Header("基础移动")]
    [SerializeField] private float walkSpeed = 5f;
    [SerializeField] private float itemSpeedBonus = 0f;

    [Header("疾跑（独立加成）")]
    [SerializeField] private float sprintBonusSpeed = 3f;
    [SerializeField] private float sprintBonusFOV = 15f;

    [Header("跳跃")]
    [SerializeField] private float jumpHeight = 2f;
    [SerializeField] private float gravity = -25f;

    [Header("飞行")]
    [SerializeField] private float flySpeedMultiplier = 1.5f;   // 飞行水平速度倍数
    [SerializeField] private float flyVerticalSpeed = 8f;       // 飞行上升/下降速度
    [SerializeField] private float doubleTapWindow = 0.7f;      // 双击判定窗口（秒）

    [Header("惯性")]
    [SerializeField] private float groundAcceleration = 50f;
    [SerializeField] private float groundFriction    = 12f;
    [SerializeField] private float airAcceleration   = 10f;
    [SerializeField] private float airFriction       = 1f;
    [SerializeField] private float minAirSpeed = 1f;

    [Header("引用")]
    [SerializeField] private Transform cameraPivot;   // 移动方向参照
    [SerializeField] private World world;             // 世界引用（方块查询），不拖就自动找

    [Header("碰撞")]
    [SerializeField] private float skinWidth = 0.05f; // 贴面容差，防止浮点抖动误判

    private bool isFlying = false;              // 是否飞行中
    private float lastJumpPressTime = -999f;    // 上次按空格的时间戳

    private BoxCollider boxCollider;
    private Vector3 velocity;
    private Vector3 horizontalVelocity;
    private bool isGrounded;

    private bool isSprinting;
    private bool movementLocked;

    // ==================== 外部只读属性 ====================

    public bool IsFlying => isFlying;
    public float BaseSpeedT { get; private set; }
    public bool IsSprinting => isSprinting;
    public float SprintFOVBonus => isSprinting ? sprintBonusFOV : 0f;
    public bool IsGrounded => isGrounded;

    /// <summary>物品栏打开时锁定移动输入；true = 松键状态（不响应 WASD/跳/疾跑，但重力与惯性照常）</summary>
    public void SetMovementLocked(bool locked)
    {
        movementLocked = locked;
        if (locked)
        {
            isSprinting = false;   // ★ 立即取消疾跑，FOV 加成消失
        }
    }

    /// <summary>双击空格切换飞行状态</summary>
    private void ToggleFly()
    {
        if (isFlying) ExitFly();
        else EnterFly();
    }

    private void EnterFly()
    {  
        isFlying = true;
        velocity.y = 0f;   // 清空垂直速度，防止起跳的上升速度残留
    }

    private void ExitFly()
    {
        isFlying = false;
        velocity.y = 0f;   // 退出时清空，让重力从 0 开始接管
    }


    private void Awake()
    {
        boxCollider = GetComponent<BoxCollider>();
        if (world == null)
            world = FindFirstObjectByType<World>();   // Unity 2023.1+；旧版用 Object.FindObjectOfType<World>()
    }

    private void Update()
    {
        // ==================== 飞行状态判断 ====================
        isGrounded = CheckGrounded();
        // ★ 仅在未锁移动（Playing 态）时响应空格跳跃与双击飞行，避免在对话输入框打空格导致角色乱跳起飞
        if (!movementLocked && InputManager.Instance.JumpPressed)
        {
            float now = Time.time;
            if (now - lastJumpPressTime <= doubleTapWindow)
            {
                ToggleFly();               // 双击 → 切换
                lastJumpPressTime = -999f; // 重置，避免三击被误判成两次双击
            }
            else
            {
                lastJumpPressTime = now;   // 第一次按，只记录时间
            }
        }
        // ★ 触地退出飞行
        if (isFlying && isGrounded)
            ExitFly();

        // ==================== 疾跑状态判断 ====================
        bool wPressed = !movementLocked && InputManager.Instance.ForwardHeld;
        if (wPressed && InputManager.Instance.SprintPressed)
            isSprinting = true;
        if (movementLocked || InputManager.Instance.ForwardReleased)
            isSprinting = false;

        // ==================== 地面垂直速度 ====================
        if (!isFlying && isGrounded && velocity.y < 0)
            velocity.y = -2f;

        // ==================== 输入方向与目标速度 ====================
        // ★ 锁定时 h/v 强制为 0，等价于"松开 WASD"
        Vector2 moveAxis = InputManager.Instance.MoveAxis;
        float h = movementLocked ? 0f : moveAxis.x;
        float v = movementLocked ? 0f : moveAxis.y;
        
        Vector3 forward = cameraPivot != null ? cameraPivot.forward : transform.forward;
        Vector3 right   = cameraPivot != null ? cameraPivot.right   : transform.right;
        forward.y = 0f; forward.Normalize();
        right.y   = 0f; right.Normalize();

        Vector3 moveDir = (right * h + forward * v).normalized;

        float baseSpeed = (walkSpeed + itemSpeedBonus) * (isFlying ? flySpeedMultiplier : 1f);
        float sprintSpeedBonus = isSprinting ? sprintBonusSpeed : 0f;
        float targetSpeed = baseSpeed + sprintSpeedBonus;
        Vector3 targetVelocity = moveDir * targetSpeed;

        // 限幅单帧时间步长（<= 50ms），避免首帧加载或切屏卡顿造成高速穿地隧道效应
        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        // ==================== 水平速度（惯性系统） ====================
        if (moveDir.magnitude > 0.1f)
        {
            // 飞行时用地面的灵敏惯性（松手就停，不飘）
            if (isGrounded || isFlying)
            {
                horizontalVelocity = Vector3.MoveTowards(
                    horizontalVelocity, targetVelocity, groundAcceleration * dt);
            }
            else
            {
                float alongAmount = Vector3.Dot(horizontalVelocity, moveDir);
                Vector3 alongComponent = moveDir * alongAmount;
                Vector3 perpComponent = horizontalVelocity - alongComponent;

                alongComponent = Vector3.MoveTowards(
                    alongComponent, targetVelocity, airAcceleration * dt);

                if (alongComponent.magnitude < minAirSpeed)
                    alongComponent = moveDir * minAirSpeed;

                perpComponent = Vector3.MoveTowards(
                    perpComponent, Vector3.zero, airFriction * dt);

                horizontalVelocity = alongComponent + perpComponent;
            }
        }
        else
        {
            // ★ 锁定时 h=v=0 会走这里 → 惯性自然减速到 0
            float friction = isGrounded ? groundFriction : airFriction;
            horizontalVelocity = Vector3.MoveTowards(
                horizontalVelocity, Vector3.zero, friction * dt);
        }

        // ==================== 基础速度比值 ====================
        float currentSpeed = horizontalVelocity.magnitude;
        if (currentSpeed <= walkSpeed || baseSpeed <= walkSpeed)
            BaseSpeedT = 0f;
        else
            BaseSpeedT = Mathf.InverseLerp(walkSpeed, baseSpeed, currentSpeed);

        // ==================== 垂直速度：飞行 vs 普通 ====================
        if (isFlying)
        {
            // 飞行：无重力，锁定时悬停，未锁定时由空格/Ctrl 控制
            float flyInput = 0f;
            if (!movementLocked)
            {
                if (InputManager.Instance.JumpHeld) flyInput += 1f;     // 空格 = 上升
                if (InputManager.Instance.CrouchHeld) flyInput -= 1f;   // Ctrl = 下降
            }
            velocity.y = flyInput * flyVerticalSpeed;               // 不按 = 悬停
        }
        else
        {
            // 普通：跳跃（仅未锁移动时生效）+ 重力（锁定时重力照常保证平稳落地）
            if (!movementLocked && InputManager.Instance.JumpPressed && isGrounded)
                velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            velocity.y += gravity * dt;
        }

        // ==================== 合并移动（逐轴 AABB） ====================
        Vector3 motion = (horizontalVelocity + velocity) * dt;
        MoveWithCollision(motion);
    }

    // ==================== AABB 工具 ====================

    /// <summary>玩家世界空间 AABB（中心 + 半尺寸）</summary>
    private Bounds PlayerBounds
    {
        get
        {
            Vector3 center = transform.position + boxCollider.center;
            Vector3 half = Vector3.Scale(boxCollider.size, transform.lossyScale) * 0.5f;
            return new Bounds(center, half * 2f);
        }
    }

    /// <summary>查询世界坐标 (x,y,z) 是否实心；区块未加载视为实心（防止掉出世界）</summary>
    private bool IsSolidAt(int x, int y, int z)
    {
        if (world == null) return false;

        Chunk chunk = world.GetChunkAt(new Vector3Int(x, y, z));
        if (chunk == null) return true;   // ★ 未加载 → 当实心，宁挡勿掉

        Vector3Int local = world.WorldToLocal(new Vector3Int(x, y, z));
        return chunk.GetBlock(local.x, local.y, local.z) != BlockType.Air;
    }

    // ==================== 落地检测 ====================

    /// <summary>脚底往下探 0.05，覆盖的格子有实心方块即着地</summary>
    private bool CheckGrounded()
    {
        Bounds p = PlayerBounds;
        float footY = p.min.y - 0.05f;

        int minX = Mathf.FloorToInt(p.min.x + skinWidth);
        int maxX = Mathf.FloorToInt(p.max.x - skinWidth);
        int minZ = Mathf.FloorToInt(p.min.z + skinWidth);
        int maxZ = Mathf.FloorToInt(p.max.z - skinWidth);

        for (int x = minX; x <= maxX; x++)
        for (int z = minZ; z <= maxZ; z++)
        {
            if (IsSolidAt(x, Mathf.FloorToInt(footY), z))
                return true;
        }
        return false;
    }

    // ==================== 移动 + 碰撞解析 ====================

    private void MoveWithCollision(Vector3 motion)
    {
        MoveAxis(motion.x, Vector3.right);
        MoveAxis(motion.z, Vector3.forward);
        MoveAxis(motion.y, Vector3.up);
    }

    /// <summary>沿单轴移动，若撞到方块则贴回表面（移动 → 检测 → 贴回）</summary>
    private void MoveAxis(float amount, Vector3 axis)
    {
        if (Mathf.Approximately(amount, 0f)) return;

        transform.position += axis * amount;

        // 反复解析：墙角多面接触时一次可能推不干净，最多 4 次
        for (int iter = 0; iter < 4; iter++)
        {
            if (!TryResolveOnAxis(axis, amount))
                break;
        }
    }

    /// <summary>遍历玩家 AABB 覆盖的方块，撞到就沿当前移动轴贴回表面；返回 true 表示发生了贴回</summary>
    private bool TryResolveOnAxis(Vector3 axis, float moveAmount)
    {
        Bounds p = PlayerBounds;
        int minX = Mathf.FloorToInt(p.min.x + 0.001f);
        int maxX = Mathf.FloorToInt(p.max.x - 0.001f);
        // Y 轴向下探（覆盖脚下方块，稳定落地）
        // X/Z 轴向上缩进（避免把脚下的方块误当水平碰撞）
        int minY = axis.y != 0f
            ? Mathf.FloorToInt(p.min.y - skinWidth)
            : Mathf.FloorToInt(p.min.y + skinWidth);
        int maxY = Mathf.FloorToInt(p.max.y - 0.001f);
        int minZ = Mathf.FloorToInt(p.min.z + 0.001f);
        int maxZ = Mathf.FloorToInt(p.max.z - 0.001f);

        for (int x = minX; x <= maxX; x++)
        for (int y = minY; y <= maxY; y++)
        for (int z = minZ; z <= maxZ; z++)
        {
            if (!IsSolidAt(x, y, z)) continue;

            if (axis.x != 0f)
            {
                // X 轴：比较玩家中心与方块中心，贴到左面或右面
                float halfX = boxCollider.size.x * 0.5f;
                transform.position = new Vector3(
                    transform.position.x < x + 0.5f ? x - halfX : x + 1f + halfX,
                    transform.position.y,
                    transform.position.z);
            }
            else if (axis.z != 0f)
            {
                float halfZ = boxCollider.size.z * 0.5f;
                transform.position = new Vector3(
                    transform.position.x,
                    transform.position.y,
                    transform.position.z < z + 0.5f ? z - halfZ : z + 1f + halfZ);
            }
            else // Y 轴：按移动方向确定顶头还是落地，彻底杜绝下落穿地
            {
                if (moveAmount > 0f)
                {
                    // 向上跳跃顶头 → 头顶贴方块底面
                    transform.position = new Vector3(
                        transform.position.x,
                        y - boxCollider.size.y,
                        transform.position.z);
                    velocity.y = 0f;
                }
                else
                {
                    // 向下坠落着地 → 脚底贴方块顶面
                    transform.position = new Vector3(
                        transform.position.x,
                        y + 1f,
                        transform.position.z);
                    if (velocity.y < 0f) velocity.y = 0f;
                }
            }

            return true;   // 发生了贴回，需要重新遍历
        }
        return false;
    }
}
