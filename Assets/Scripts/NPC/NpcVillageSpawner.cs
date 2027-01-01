using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 新手村庄三名常驻 NPC 自动生成器（W2D6 场景集成模块）。
/// 等待 StarterVillageBuilder 落成后，在广场三座功能亭前生成：
/// - 村长·林恩 (npc_chief)
/// - 铁匠·巴隆 (npc_blacksmith)
/// - 长老·莫里斯 (npc_elder)
/// </summary>
public class NpcVillageSpawner : MonoBehaviour
{
    private readonly List<NpcInteractable> spawnedNpcs = new List<NpcInteractable>();
    private StarterVillageBuilder villageBuilder;
    private TerrainGenerator terrainGenerator;

    /// <summary>当前已生成的全部村庄 NPC 只读列表。</summary>
    public IReadOnlyList<NpcInteractable> SpawnedNpcs => spawnedNpcs;

    private void Awake()
    {
        villageBuilder = GetComponent<StarterVillageBuilder>();
        if (villageBuilder == null) villageBuilder = FindObjectOfType<StarterVillageBuilder>();
        terrainGenerator = GetComponent<TerrainGenerator>();
        if (terrainGenerator == null) terrainGenerator = FindObjectOfType<TerrainGenerator>();
    }

    private void OnEnable()
    {
        if (villageBuilder != null)
            villageBuilder.OnVillageBuilt += HandleVillageBuilt;
    }

    private void OnDisable()
    {
        if (villageBuilder != null)
            villageBuilder.OnVillageBuilt -= HandleVillageBuilt;
    }

    private void Start()
    {
        if (villageBuilder != null && villageBuilder.IsBuilt)
            SpawnAllVillageNpcs();
        else
            StartCoroutine(SpawnWhenVillageReady());
    }

    /// <summary>响应村庄落成事件：立即生成或将已生成 NPC 精准贴合广场地面高度。</summary>
    private void HandleVillageBuilt()
    {
        if (spawnedNpcs.Count == 0)
        {
            SpawnAllVillageNpcs();
            return;
        }
        float groundY = villageBuilder.PlazaCenterWorld.y;
        foreach (NpcInteractable npc in spawnedNpcs)
        {
            if (npc == null) continue;
            Vector3 p = npc.transform.position;
            npc.transform.position = new Vector3(p.x, groundY, p.z);
        }
    }

    /// <summary>等待新手村庄建造完毕后生成三名标准 NPC（确保脚底严丝合缝站在广场地砖上）。</summary>
    private IEnumerator SpawnWhenVillageReady()
    {
        float waited = 0f;
        while (villageBuilder != null && !villageBuilder.IsBuilt && waited < 16f)
        {
            waited += 0.1f;
            yield return new WaitForSeconds(0.1f);
        }
        if (spawnedNpcs.Count == 0)
            SpawnAllVillageNpcs();
    }

    /// <summary>按与 content_registry.json 对齐的 3 份档案实例化全部村庄 NPC。</summary>
    public void SpawnAllVillageNpcs()
    {
        if (spawnedNpcs.Count > 0) return;

        Vector3 center = villageBuilder != null
            ? villageBuilder.PlazaCenterWorld
            : new Vector3(0.5f, (terrainGenerator != null ? terrainGenerator.GetSurfaceHeightAt(0, 8) : 60f) + 1f, 8.5f);

        NpcProfile[] profiles = new NpcProfile[]
        {
            new NpcProfile
            {
                npcId = "npc_chief",
                displayName = "村长·林恩",
                roleTitle = "新手营地统筹者",
                defaultPrompt = "村长你好，我刚来到营地，请结合我当前状态派一个合适的新手采集或建设任务。",
                robeColor = new Color(0.20f, 0.48f, 0.78f),
                accentColor = new Color(0.95f, 0.78f, 0.25f),
                plazaOffset = new Vector2(-4f, 1f)
            },
            new NpcProfile
            {
                npcId = "npc_blacksmith",
                displayName = "铁匠·巴隆",
                roleTitle = "工坊与矿脉匠师",
                defaultPrompt = "巴隆铁匠，请看看我的装备和背包，帮我派一个采石、挖矿或工坊筹备委托吧。",
                robeColor = new Color(0.38f, 0.24f, 0.18f),
                accentColor = new Color(0.75f, 0.32f, 0.16f),
                plazaOffset = new Vector2(4f, 1f)
            },
            new NpcProfile
            {
                npcId = "npc_elder",
                displayName = "长老·莫里斯",
                roleTitle = "体素世界编年史学者",
                defaultPrompt = "长老莫里斯，我想了解附近群系的地貌生态，并接取一项适合我当前等级的勘测任务。",
                robeColor = new Color(0.45f, 0.28f, 0.65f),
                accentColor = new Color(0.88f, 0.85f, 0.96f),
                plazaOffset = new Vector2(0f, 2f)
            }
        };

        GameObject container = new GameObject("VillageNPCs");
        foreach (NpcProfile prof in profiles)
        {
            GameObject npcObj = new GameObject($"NPC_{prof.npcId}");
            npcObj.transform.SetParent(container.transform, false);
            npcObj.transform.position = new Vector3(
                center.x + prof.plazaOffset.x,
                center.y,
                center.z + prof.plazaOffset.y
            );
            // 初始面向村庄南侧入口（玩家出生点方向 -Z）
            npcObj.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            NpcInteractable npc = npcObj.AddComponent<NpcInteractable>();
            npc.Initialize(prof);
            spawnedNpcs.Add(npc);
        }

        Debug.Log($"[NpcVillageSpawner] 已在新手村庄广场生成 {spawnedNpcs.Count} 名 Layer 7 NPC（村长/铁匠/长老）。");
    }
}
