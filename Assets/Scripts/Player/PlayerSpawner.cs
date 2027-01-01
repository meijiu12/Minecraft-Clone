using UnityEngine;

/// <summary>
/// 玩家出生点 —— 确定性出生在新手村庄南侧入口（翠绿平原开阔无树安全区），
/// 出生即正面朝向新手村庄中央广场与 3 名村庄 NPC（距离仅约 8~10 格）。
/// </summary>
public class PlayerSpawner : MonoBehaviour
{
    [Header("出生设置（紧邻新手村庄入口）")]
    [SerializeField] private float spawnOffsetY = 0.5f;   // 地面上方高度
    [SerializeField] private Vector2 spawnXZ = new Vector2(0.5f, 0.5f); // 村庄南侧入口开阔草地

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

        // 出生在新手村南侧迎宾步道上，高度与村庄广场基准面（PlazaSurfaceY）对齐
        float plazaGroundY = Mathf.RoundToInt(terrain.GetSurfaceHeightAt(0f, 8f));
        float spawnGroundY = terrain.GetSurfaceHeightAt(spawnXZ.x, spawnXZ.y);
        float groundY = Mathf.Max(spawnGroundY, plazaGroundY);
        transform.position = new Vector3(spawnXZ.x, groundY + 1f + spawnOffsetY, spawnXZ.y);
        // 出生面向 +Z（正对新手村庄中央广场与 3 名 NPC）
        transform.rotation = Quaternion.identity;
    }
}
