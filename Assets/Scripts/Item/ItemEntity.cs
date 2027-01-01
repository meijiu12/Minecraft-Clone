using UnityEngine;

/// <summary>
/// 掉落物实体 —— 3D 世界中的漂浮物品，玩家走近自动拾取
/// </summary>
public class ItemEntity : MonoBehaviour
{
    [Header("拾取")]
    [SerializeField] private float pickupRadius = 1.5f;   // 拾取半径

    [Header("动画")]
    [SerializeField] private float bobHeight = 0.1f;      // 浮动高度
    [SerializeField] private float bobSpeed = 2f;         // 浮动速度
    [SerializeField] private float spinSpeed = 60f;       // 旋转速度

    private ItemStack stack;        // 掉落物携带的物品数据
    private Transform player;       // 玩家引用
    private Vector3 basePos;        // 初始位置（浮动的基准）
    private GameObject visual;      // 视觉子物体（旋转用）

    /// <summary>初始化：物品定义 + 数量</summary>
    public void Initialize(ItemDefinition def, int count)
    {
        stack = new ItemStack(def, count);
        basePos = transform.position;
        player = GameObject.FindGameObjectWithTag("Player")?.transform;
        CreateVisual(def);
    }

    private void Update()
    {
        // 1) 上下浮动
        float bob = Mathf.Sin(Time.time * bobSpeed) * bobHeight;
        transform.position = basePos + Vector3.up * bob;

        // 2) 旋转
        if (visual != null)
            visual.transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);

        // 3) 拾取检测
        if (player != null && Inventory.Instance != null)
        {
            if (Vector3.Distance(player.position, transform.position) < pickupRadius)
                TryPickup();
        }
    }

    /// <summary>
    /// 构建掉落物 3D 视觉表现：
    /// - 可放置方块（placeable=true 且非 Air）：复用共享方块图集与 BlockMeshBuilder 绘制迷你立方体；
    /// - 非放置物品（矿材/工具/消耗品）：绘制独立 Sprite 公告板，避免将整张 BlockAtlas.png 误贴在立方体上。
    /// </summary>
    private void CreateVisual(ItemDefinition def)
    {
        visual = new GameObject("ItemVisual");
        visual.transform.SetParent(transform, false);
        visual.transform.localPosition = Vector3.zero;

        if (def != null && def.placeable && def.blockType != BlockType.Air)
        {
            visual.transform.localScale = Vector3.one * 0.3f;
            var mf = visual.AddComponent<MeshFilter>();
            var mr = visual.AddComponent<MeshRenderer>();
            mr.material = Chunk.GetSharedMaterial();
            mf.mesh = BlockMeshBuilder.BuildCube(def.blockType);
            return;
        }

        // 非放置物品分支：优先用 UI 独立 Sprite 渲染，缺失图标时使用轻量纯色菱晶兜底
        if (def != null && def.icon != null)
        {
            visual.transform.localScale = Vector3.one * 0.45f;
            var sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = def.icon;
        }
        else
        {
            GameObject fallbackCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fallbackCube.name = "FallbackIcon";
            fallbackCube.transform.SetParent(visual.transform, false);
            fallbackCube.transform.localScale = new Vector3(0.24f, 0.24f, 0.08f);
            Destroy(fallbackCube.GetComponent<Collider>());
        }
    }

    private void TryPickup()
    {
        int remaining = Inventory.Instance.AddItem(stack);   // 尝试入包
        if (remaining <= 0)
            Destroy(gameObject);                             // 全装下 → 销毁
        else
            stack.count = remaining;                         // 装不下 → 剩余留在掉落物
    }
}
