using TMPro;
using UnityEngine;

/// <summary>
/// 体素世界可交互 3D NPC 实体组件（W2D6 核心交互组件）。
///
/// 架构纪律对齐：
/// 1. 全部碰撞体与子网格置于 Layer 7 = NPC，与方块射线（BlockHighlight/BlockInteraction）严格隔离；
/// 2. 头顶 3D 中文名牌遵循 Unity optimize-text-mesh-pro 指南：世界空间使用独立 TextMeshPro
///    组件（非 Canvas TextMeshProUGUI），关闭 AutoSize 并自动复用全局 NotoSansSC SDF 中文回退字体；
/// 3. 玩家靠近时 NPC 平滑转身面朝玩家，准星聚焦时名牌高亮提示“[按 F 对话]”。
/// </summary>
public class NpcInteractable : MonoBehaviour
{
    [SerializeField] private NpcProfile profile = new NpcProfile();
    [SerializeField] private float lookAtPlayerRange = 6.5f;

    private TextMeshPro nameplateText;
    private Transform nameplateTransform;
    private Transform playerTransform;
    private Camera activeCamera;
    private bool isFocused;

    /// <summary>获取该 NPC 的标准配置档案。</summary>
    public NpcProfile Profile => profile;

    /// <summary>获取该 NPC 的双端标准 ID。</summary>
    public string NpcId => profile != null ? profile.npcId : "npc_chief";

    /// <summary>获取该 NPC 的中文名。</summary>
    public string DisplayName => profile != null ? profile.displayName : "未知村民";

    /// <summary>初始化 NPC 档案、构建体素风格 3D 造型、世界空间中文名牌并设定 Layer 7 = NPC。</summary>
    public void Initialize(NpcProfile npcProfile)
    {
        profile = npcProfile ?? new NpcProfile();
        gameObject.name = $"NPC_{profile.npcId}";

        BuildVoxelBodyVisual();
        BuildWorldspaceNameplate();
        SetupColliderAndLayer();
        RefreshNameplateVisual();
    }

    private void Start()
    {
        GameObject pObj = GameObject.FindGameObjectWithTag("Player");
        if (pObj != null) playerTransform = pObj.transform;
    }

    private void Update()
    {
        // 1. 玩家进入近距离范围时平滑转向面向玩家（仅水平 Y 轴旋转）
        if (playerTransform != null)
        {
            Vector3 toPlayer = playerTransform.position - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.05f && toPlayer.sqrMagnitude <= lookAtPlayerRange * lookAtPlayerRange)
            {
                Quaternion targetRot = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 5f);
            }
        }
    }

    private void LateUpdate()
    {
        // 2. 在 LateUpdate 中同步头顶 3D 名牌朝向与摄像机完全一致（消除单帧抖动，确保文字正向可读不镜像）
        SyncNameplateRotation();
    }

    /// <summary>将世界空间 3D 名牌旋转同步至当前摄像机旋转，保证正面（-Z）始终朝向玩家屏幕。</summary>
    private void SyncNameplateRotation()
    {
        if (activeCamera == null)
        {
            activeCamera = Camera.main;
            if (activeCamera == null) activeCamera = FindObjectOfType<Camera>();
        }
        if (nameplateTransform != null && activeCamera != null)
        {
            nameplateTransform.rotation = activeCamera.transform.rotation;
        }
    }

    /// <summary>设置玩家准星当前是否聚焦于本 NPC，实时更新名牌高亮与按键提示。</summary>
    public void SetFocused(bool focused)
    {
        if (isFocused == focused) return;
        isFocused = focused;
        RefreshNameplateVisual();
    }

    /// <summary>刷新头顶 3D 中文名牌文本内容与配色。</summary>
    private void RefreshNameplateVisual()
    {
        if (nameplateText == null) return;
        if (isFocused)
        {
            nameplateText.text = $"{profile.displayName}\n<size=75%><color=#FFD54F>[按 F 对话]</color></size>";
            nameplateText.color = Color.white;
        }
        else
        {
            nameplateText.text = $"{profile.displayName}\n<size=68%><color=#CBD5E1>{profile.roleTitle}</color></size>";
            nameplateText.color = new Color(0.95f, 0.97f, 1.0f);
        }
    }

    /// <summary>用低模体素方块拼装经典沙盒风 3D 村民外形（头、眼、袍身、双臂、双腿）。</summary>
    private void BuildVoxelBodyVisual()
    {
        Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null) litShader = Shader.Find("Standard");

        Color skinColor = new Color(0.90f, 0.76f, 0.63f);
        Color darkPants = new Color(0.24f, 0.22f, 0.20f);

        // 双腿 (Y: 0 ~ 0.65)
        CreatePart("LegL", new Vector3(-0.14f, 0.325f, 0f), new Vector3(0.22f, 0.65f, 0.24f), darkPants, litShader);
        CreatePart("LegR", new Vector3(0.14f, 0.325f, 0f), new Vector3(0.22f, 0.65f, 0.24f), darkPants, litShader);
        // 躯干与长袍 (Y: 0.65 ~ 1.35)
        CreatePart("Torso", new Vector3(0f, 1.00f, 0f), new Vector3(0.52f, 0.70f, 0.30f), profile.robeColor, litShader);
        // 腰带/领饰点缀
        CreatePart("Belt", new Vector3(0f, 0.78f, 0f), new Vector3(0.55f, 0.10f, 0.33f), profile.accentColor, litShader);
        // 双臂
        CreatePart("ArmL", new Vector3(-0.36f, 1.00f, 0f), new Vector3(0.18f, 0.62f, 0.20f), profile.robeColor, litShader);
        CreatePart("ArmR", new Vector3(0.36f, 1.00f, 0f), new Vector3(0.18f, 0.62f, 0.20f), profile.robeColor, litShader);
        // 头部 (Y: 1.35 ~ 1.83)
        CreatePart("Head", new Vector3(0f, 1.60f, 0f), new Vector3(0.46f, 0.46f, 0.46f), skinColor, litShader);
        // 双眼朝向 +Z 正面
        CreatePart("EyeL", new Vector3(-0.10f, 1.64f, 0.235f), new Vector3(0.07f, 0.07f, 0.02f), Color.black, litShader);
        CreatePart("EyeR", new Vector3(0.10f, 1.64f, 0.235f), new Vector3(0.07f, 0.07f, 0.02f), Color.black, litShader);
        // 帽檐/发冠
        CreatePart("Hat", new Vector3(0f, 1.85f, 0f), new Vector3(0.52f, 0.10f, 0.52f), profile.accentColor, litShader);
    }

    /// <summary>创建单个体素肢体方块（移除子碰撞体，统一由根节点碰撞体处理射线与阻挡）。</summary>
    private void CreatePart(string partName, Vector3 localPos, Vector3 scale, Color color, Shader shader)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = partName;
        part.transform.SetParent(transform, false);
        part.transform.localPosition = localPos;
        part.transform.localScale = scale;

        Collider c = part.GetComponent<Collider>();
        if (c != null) Destroy(c);

        MeshRenderer mr = part.GetComponent<MeshRenderer>();
        if (mr != null && shader != null)
        {
            Material mat = new Material(shader);
            mat.color = color;
            mr.material = mat;
        }
    }

    /// <summary>创建不依赖 Canvas 的轻量世界空间 TextMeshPro 中文名牌。</summary>
    private void BuildWorldspaceNameplate()
    {
        GameObject plateObj = new GameObject("Nameplate3D");
        plateObj.transform.SetParent(transform, false);

        // 注意：AddComponent<TextMeshPro>() 会将普通 Transform 替换为 RectTransform，
        // 因此必须在挂载 TMP 之后再缓存 nameplateTransform 并设置位置与朝向！
        nameplateText = plateObj.AddComponent<TextMeshPro>();
        nameplateTransform = nameplateText.rectTransform;
        nameplateTransform.localPosition = new Vector3(0f, 2.28f, 0f);

        nameplateText.alignment = TextAlignmentOptions.Center;
        nameplateText.fontSize = 2.6f;
        nameplateText.enableAutoSizing = false; // 严格遵循 optimize-text-mesh-pro 规范
        nameplateText.rectTransform.sizeDelta = new Vector2(4.2f, 1.2f);
        SyncNameplateRotation();
    }

    /// <summary>添加统一根节点胶囊碰撞体并将整个 NPC 树划归 Layer 7 = NPC。</summary>
    private void SetupColliderAndLayer()
    {
        CapsuleCollider col = gameObject.GetComponent<CapsuleCollider>();
        if (col == null) col = gameObject.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 0.95f, 0f);
        col.radius = 0.42f;
        col.height = 1.90f;

        int npcLayer = LayerMask.NameToLayer("NPC");
        if (npcLayer >= 0)
            SetLayerRecursively(gameObject, npcLayer);
    }

    /// <summary>递归为节点及其所有子物体设置物理层。</summary>
    private static void SetLayerRecursively(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform child in go.transform)
            SetLayerRecursively(child.gameObject, layer);
    }
}
