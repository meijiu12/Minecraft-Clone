using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 方块 Mesh 工具 —— 单个方块"面"的顶点定义 + 完整方块 Mesh 生成
/// ChunkRenderer（地形）和 ItemEntity（掉落物）共用，6 面顶点只定义一份
/// </summary>
public static class BlockMeshBuilder
{
    /// <summary>
    /// 返回某个面的 4 个顶点（单位方块，左下角在 (x,y,z)）
    /// 顺序严格对应 UV 的 [左下, 右下, 右上, 左上]
    /// </summary>
    public static Vector3[] GetFaceVertices(int faceIndex, float x, float y, float z)
    {
        switch (faceIndex)
        {
            case 0: return new Vector3[] {
                new Vector3(x,     y,     z + 1),
                new Vector3(x + 1, y,     z + 1),
                new Vector3(x + 1, y + 1, z + 1),
                new Vector3(x,     y + 1, z + 1) };  // 前 +Z
            case 1: return new Vector3[] {
                new Vector3(x + 1, y,     z),
                new Vector3(x,     y,     z),
                new Vector3(x,     y + 1, z),
                new Vector3(x + 1, y + 1, z) };      // 后 -Z
            case 2: return new Vector3[] {
                new Vector3(x + 1, y,     z + 1),
                new Vector3(x + 1, y,     z),
                new Vector3(x + 1, y + 1, z),
                new Vector3(x + 1, y + 1, z + 1) };  // 右 +X
            case 3: return new Vector3[] {
                new Vector3(x,     y,     z),
                new Vector3(x,     y,     z + 1),
                new Vector3(x,     y + 1, z + 1),
                new Vector3(x,     y + 1, z) };      // 左 -X
            case 4: return new Vector3[] {
                new Vector3(x,     y + 1, z + 1),
                new Vector3(x + 1, y + 1, z + 1),
                new Vector3(x + 1, y + 1, z),
                new Vector3(x,     y + 1, z) };      // 顶 +Y
            case 5: return new Vector3[] {
                new Vector3(x,     y,     z),
                new Vector3(x + 1, y,     z),
                new Vector3(x + 1, y,     z + 1),
                new Vector3(x,     y,     z + 1) };  // 底 -Y
        }
        return null;
    }

    /// <summary>
    /// 生成一个完整方块的 6 面 Mesh（单位立方体）
    /// 顶面用 top、底面用 bottom、侧面用 side（GetFaceUVs 内部已按 faceIndex 区分）
    /// </summary>
    public static Mesh BuildCube(BlockType type)
    {
        var vertices  = new List<Vector3>(24);
        var uvs       = new List<Vector2>(24);
        var triangles = new List<int>(36);

        for (int face = 0; face < 6; face++)
        {
            int startIndex = vertices.Count;

            vertices.AddRange(GetFaceVertices(face, -0.5f, -0.5f, -0.5f));   // 顶点
            uvs.AddRange(BlockData.GetFaceUVs(type, face));      // UV（face 自动分侧/顶/底）

            triangles.Add(startIndex);
            triangles.Add(startIndex + 1);
            triangles.Add(startIndex + 2);
            triangles.Add(startIndex);
            triangles.Add(startIndex + 2);
            triangles.Add(startIndex + 3);
        }

        Mesh mesh = new Mesh();
        mesh.vertices = vertices.ToArray();
        mesh.uv = uvs.ToArray();
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateNormals();
        return mesh;
    }
}
