using UnityEngine;
using System.Collections.Generic;
using System.Collections;

/// <summary>
/// 区块渲染器 —— 把方块数据转换成可见的3D网格
/// 支持跨区块面剔除（与相邻区块配合）
/// </summary>
[RequireComponent(typeof(Chunk))]
public class ChunkRenderer : MonoBehaviour
{
    private Chunk chunk;
    private MeshFilter meshFilter;
    private MeshRenderer meshRenderer;

    // 跨区块查询
    private World world;
    private int chunkX, chunkZ;

    // Mesh 构建用的列表
    private List<Vector3> vertices = new List<Vector3>();
    private List<int> triangles = new List<int>();
    private List<Vector2> uvs = new List<Vector2>();

    private void Awake()
    {
        chunk = GetComponent<Chunk>();
        meshFilter = GetComponent<MeshFilter>();
        meshRenderer = GetComponent<MeshRenderer>();
    }

    /// <summary>
    /// 设置本区块在无限世界中的坐标（World 调用）
    /// </summary>
    public void SetChunkCoord(int cx, int cz)
    {
        chunkX = cx;
        chunkZ = cz;
    }

    /// <summary>
    /// 设置 World 引用，用于跨区块查询相邻方块
    /// </summary>
    public void SetWorldReference(World w)
    {
        world = w;
    }

    /// <summary>
    /// 构建整个区块的 Mesh（同步版本，兼容旧代码）
    /// </summary>
    public void BuildMesh()
    {
        BuildMeshInternal();
    }

    /// <summary>
    /// 分帧构建 Mesh（协程版本，避免卡顿）
    /// </summary>
    public IEnumerator BuildMeshAsync()
    {
        yield return StartCoroutine(BuildMeshInternalAsync());
    }

    /// <summary>
    /// 同步构建核心逻辑
    /// </summary>
    private void BuildMeshInternal()
    {
        vertices.Clear();
        triangles.Clear();
        uvs.Clear();

        for (int x = 0; x < Chunk.Width; x++)
            for (int y = 0; y < Chunk.Height; y++)
                for (int z = 0; z < Chunk.Depth; z++)
                {
                    BlockType block = chunk.GetBlock(x, y, z);
                    if (block == BlockType.Air)
                        continue;
                    AddBlockFaces(x, y, z, block);
                }

        ApplyMesh();
    }

    /// <summary>
    /// 分帧构建核心逻辑：每次 yield 处理一层 Y（128 层分 8 帧 ≈ 每帧 16 层）
    /// </summary>
    private IEnumerator BuildMeshInternalAsync()
    {
        vertices.Clear();
        triangles.Clear();
        uvs.Clear();

        int yieldInterval = 16; // 每处理 16 层 Y 就 yield 一帧

        for (int x = 0; x < Chunk.Width; x++)
        {
            for (int y = 0; y < Chunk.Height; y++)
            {
                for (int z = 0; z < Chunk.Depth; z++)
                {
                    BlockType block = chunk.GetBlock(x, y, z);
                    if (block == BlockType.Air)
                        continue;
                    AddBlockFaces(x, y, z, block);
                }

                // 每 yieldInterval 层 yield 一次
                if (y % yieldInterval == 0 && y > 0)
                {
                    yield return null;
                }
            }
        }

        ApplyMesh();
    }

    /// <summary>
    /// 将构建好的顶点/三角形/UV 写入 Mesh
    /// </summary>
    private void ApplyMesh()
    {
        Mesh mesh = new Mesh();
        mesh.name = "ChunkMesh";
        mesh.indexFormat = vertices.Count > 65535
            ? UnityEngine.Rendering.IndexFormat.UInt32
            : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.vertices = vertices.ToArray();
        mesh.triangles = triangles.ToArray();
        mesh.uv = uvs.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        meshFilter.mesh = mesh;

        MeshCollider collider = GetComponent<MeshCollider>();
        if (collider == null)
            collider = gameObject.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;
    }

    // ==================== 面剔除（支持跨区块） ====================

    private void AddBlockFaces(int x, int y, int z, BlockType blockType)
    {
        // 每个面：优先在本区块找相邻方块，若在边界则跨区块查找
        if (ShouldRenderFace(x, y, z + 1, x, y, z + 1)) AddFace(x, y, z, blockType, 0);  // +Z
        if (ShouldRenderFace(x, y, z - 1, x, y, z - 1)) AddFace(x, y, z, blockType, 1);  // -Z
        if (ShouldRenderFace(x + 1, y, z, x + 1, y, z)) AddFace(x, y, z, blockType, 2);  // +X
        if (ShouldRenderFace(x - 1, y, z, x - 1, y, z)) AddFace(x, y, z, blockType, 3);  // -X
        if (IsAir(x, y + 1, z)) AddFace(x, y, z, blockType, 4);   // +Y (Y 方向不跨区块)
        if (IsAir(x, y - 1, z)) AddFace(x, y, z, blockType, 5);   // -Y
    }

    /// <summary>
    /// 判断某个面是否需要渲染：
    /// 如果相邻坐标为同一区块内 → 直接查 chunk
    /// 如果相邻坐标跨越区块边界 → 查 world
    /// </summary>
    private bool ShouldRenderFace(int localX, int localY, int localZ, int worldRelX, int worldRelY, int worldRelZ)
    {
        // 先查本区块
        BlockType neighbor = chunk.GetBlock(localX, localY, localZ);

        // 如果是 Air（说明越界了，GetBlock 越界返回 Air），则检查是否真的越界
        if (localX < 0 || localX >= Chunk.Width ||
            localZ < 0 || localZ >= Chunk.Depth)
        {
            // 跨区块查询
            if (world != null)
            {
                int worldX = chunkX * Chunk.Width + worldRelX;
                int worldZ = chunkZ * Chunk.Depth + worldRelZ;
                Chunk neighborChunk = world.GetChunkAt(new Vector3Int(worldX, worldRelY, worldZ));
                if (neighborChunk != null)
                {
                    Vector3Int local = world.WorldToLocal(new Vector3Int(worldX, worldRelY, worldZ));
                    neighbor = neighborChunk.GetBlock(local.x, local.y, local.z);
                }
            }
        }

        return neighbor == BlockType.Air;
    }

    private void AddFace(int x, int y, int z, BlockType blockType, int faceIndex)
    {
        int startIndex = vertices.Count;

        switch (faceIndex)
        {
            case 0: // 前面 (+Z)
                vertices.Add(new Vector3(x, y, z + 1));
                vertices.Add(new Vector3(x + 1, y, z + 1));
                vertices.Add(new Vector3(x + 1, y + 1, z + 1));
                vertices.Add(new Vector3(x, y + 1, z + 1));
                break;
            case 1: // 后面 (-Z)
                vertices.Add(new Vector3(x + 1, y, z));
                vertices.Add(new Vector3(x, y, z));
                vertices.Add(new Vector3(x, y + 1, z));
                vertices.Add(new Vector3(x + 1, y + 1, z));
                break;
            case 2: // 右面 (+X)
                vertices.Add(new Vector3(x + 1, y, z + 1));
                vertices.Add(new Vector3(x + 1, y, z));
                vertices.Add(new Vector3(x + 1, y + 1, z));
                vertices.Add(new Vector3(x + 1, y + 1, z + 1));
                break;
            case 3: // 左面 (-X)
                vertices.Add(new Vector3(x, y, z));
                vertices.Add(new Vector3(x, y, z + 1));
                vertices.Add(new Vector3(x, y + 1, z + 1));
                vertices.Add(new Vector3(x, y + 1, z));
                break;
            case 4: // 顶面 (+Y)
                vertices.Add(new Vector3(x, y + 1, z + 1));
                vertices.Add(new Vector3(x + 1, y + 1, z + 1));
                vertices.Add(new Vector3(x + 1, y + 1, z));
                vertices.Add(new Vector3(x, y + 1, z));
                break;
            case 5: // 底面 (-Y)
                vertices.Add(new Vector3(x, y, z));
                vertices.Add(new Vector3(x + 1, y, z));
                vertices.Add(new Vector3(x + 1, y, z + 1));
                vertices.Add(new Vector3(x, y, z + 1));
                break;
        }

        Vector2[] faceUVs = BlockData.GetFaceUVs(blockType, faceIndex);
        uvs.Add(faceUVs[0]);
        uvs.Add(faceUVs[1]);
        uvs.Add(faceUVs[2]);
        uvs.Add(faceUVs[3]);

        triangles.Add(startIndex);
        triangles.Add(startIndex + 1);
        triangles.Add(startIndex + 2);

        triangles.Add(startIndex);
        triangles.Add(startIndex + 2);
        triangles.Add(startIndex + 3);
    }

    private bool IsAir(int x, int y, int z)
    {
        return chunk.GetBlock(x, y, z) == BlockType.Air;
    }
}
