using UnityEngine;

/// <summary>
/// 方块边缘高亮 —— 射线检测命中的方块，在其12条边上绘制线框
/// </summary>
[RequireComponent(typeof(Camera))]
public class BlockHighlight : MonoBehaviour
{
    [Header("射线设置")]
    [SerializeField] private float maxDistance = 8f;

    [Header("高亮外观")]
    [SerializeField] private Color highlightColor = Color.white;

    private GameObject wireframeObject;
    private MeshRenderer wireframeRenderer;
    private Vector3Int? currentBlockPos;
    private Camera cam;

    private void Start()
    {
        cam = GetComponent<Camera>();
        CreateWireframeObject();
    }

    /// <summary>
    /// 创建线框立方体 GameObject（只做一次）
    /// </summary>
    private void CreateWireframeObject()
    {
        wireframeObject = new GameObject("BlockHighlightWireframe");


        var meshFilter = wireframeObject.AddComponent<MeshFilter>();
        wireframeRenderer = wireframeObject.AddComponent<MeshRenderer>();

        // 生成立方体12条边的线框 Mesh
        meshFilter.mesh = CreateWireframeCubeMesh();

        // 材质（使用 Unlit/Color 确保线条纯色无光照影响）
        var shader = Shader.Find("Unlit/Color");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        var mat = new Material(shader);
        mat.color = highlightColor;
        wireframeRenderer.material = mat;

        wireframeObject.SetActive(false);
    }

    /// <summary>
    /// 生成单位立方体（0,0,0 → 1,1,1）12条边的线框 Mesh
    /// 使用 MeshTopology.Lines，每条边2个顶点，共24个顶点
    /// </summary>
    private Mesh CreateWireframeCubeMesh()
    {
        // 8个角点
        Vector3[] corners = new Vector3[]
        {
            new Vector3(0, 0, 0), // 0
            new Vector3(1, 0, 0), // 1
            new Vector3(1, 1, 0), // 2
            new Vector3(0, 1, 0), // 3
            new Vector3(0, 0, 1), // 4
            new Vector3(1, 0, 1), // 5
            new Vector3(1, 1, 1), // 6
            new Vector3(0, 1, 1), // 7
        };

        // 12条边 = (起始角点, 结束角点)
        int[][] edges = new int[][]
        {
            new int[] {0, 1}, // 底面
            new int[] {1, 2},
            new int[] {2, 3},
            new int[] {3, 0},
            new int[] {4, 5}, // 顶面
            new int[] {5, 6},
            new int[] {6, 7},
            new int[] {7, 4},
            new int[] {0, 4}, // 竖直棱
            new int[] {1, 5},
            new int[] {2, 6},
            new int[] {3, 7},
        };

        Vector3[] vertices = new Vector3[24];
        int[] indices = new int[24];

        for (int i = 0; i < 12; i++)
        {
            vertices[i * 2]     = corners[edges[i][0]];
            vertices[i * 2 + 1] = corners[edges[i][1]];
            indices[i * 2]      = i * 2;
            indices[i * 2 + 1]  = i * 2 + 1;
        }

        Mesh mesh = new Mesh();
        mesh.name = "WireframeCube";
        mesh.vertices = vertices;
        mesh.SetIndices(indices, MeshTopology.Lines, 0);
        return mesh;
    }

    private void Update()
    {
        // 非游戏态或准星正聚焦于 NPC 时隐藏方块高亮线框，防止穿透 NPC 误高亮其身后建筑方块
        bool blockedByState = GameManager.Instance != null
            && GameManager.Instance.State != GameManager.GameState.Playing;
        bool focusingNpc = NpcInteractionController.Instance != null
            && NpcInteractionController.Instance.FocusedNpc != null;
        if (blockedByState || focusingNpc)
        {
            if (wireframeObject != null && wireframeObject.activeSelf)
            {
                currentBlockPos = null;
                wireframeObject.SetActive(false);
            }
            return;
        }

        // 从屏幕中心发射射线
        Ray ray = new Ray(cam.transform.position, cam.transform.forward);

        int layerMask = ~LayerMask.GetMask("Player", "NPC");  // 忽略 Player 与 NPC 层，避免对着 NPC 绘制方块线框
        if (Physics.Raycast(ray, out RaycastHit hit, maxDistance,layerMask))
        {
            // 从命中点沿法线方向稍微后退，得到方块内部坐标
            Vector3 innerPoint = hit.point - hit.normal * 0.01f;
            Vector3Int blockPos = new Vector3Int(
                Mathf.FloorToInt(innerPoint.x),
                Mathf.FloorToInt(innerPoint.y),
                Mathf.FloorToInt(innerPoint.z)
            );

            if (currentBlockPos != blockPos)
            {
                currentBlockPos = blockPos;
                
                // ✅ 关键修改：将线框微微扩大 + 居中偏移
                float padding = 0.005f;
                wireframeObject.transform.position = (Vector3)blockPos - Vector3.one * padding;
                wireframeObject.transform.localScale = Vector3.one * (1f + 2f * padding);

                wireframeObject.SetActive(true);
            }
        }
        else
        {
            if (currentBlockPos.HasValue)
            {
                currentBlockPos = null;
                wireframeObject.SetActive(false);
            }
        }
    }
}
