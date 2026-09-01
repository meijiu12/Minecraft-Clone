using UnityEngine;

/// <summary>
/// 玩家出生点 —— 基于地形种子生成随机出生坐标，y 取地面高度
/// 同一种子 → 同一个出生点（确定性），不同种子 → 不同出生点
/// </summary>
public class PlayerSpawner : MonoBehaviour
{
    [Header("出生设置")]
    [SerializeField] private float spawnOffsetY = 0.5f;   // 地面上方高度
    [SerializeField] private int spawnRadius = 100;       // 原点周围 ±100 格内随机

    private void Awake()
    {
        TerrainGenerator terrain = FindObjectOfType<TerrainGenerator>();
        if (terrain == null)
        {
            Debug.LogWarning("找不到 TerrainGenerator，玩家保持 Inspector 中的位置");
            return;
        }

        // 确保种子和噪声偏移就绪（幂等，时序安全）
        terrain.InitNoiseOffsets();

        // 用地形种子生成随机出生坐标（System.Random 同种子序列确定 → 同一种子同出生点）
        System.Random rng = new System.Random(terrain.Seed);
        float x = rng.Next(-spawnRadius, spawnRadius + 1) + 0.5f;
        float z = rng.Next(-spawnRadius, spawnRadius + 1) + 0.5f;

        // y = 该坐标的地面高度，玩家站地面上方 0.5
        float groundY = terrain.GetSurfaceHeightAt(x, z);
        transform.position = new Vector3(x, groundY + spawnOffsetY, z);
    }
}
