using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 玩家等级、经验与技能成长管理器（L1 状态感知层维度 2：等级与技能）。
/// 订阅 BlockInteraction.OnBlockMined 实时统计累计挖掘方块数并累计经验，
/// 任何数值变动立即触发 OnProgressionChanged 事件供 PlayerStateCollector 实时更新快照。
/// </summary>
public class PlayerProgression : MonoBehaviour
{
    public static PlayerProgression Instance { get; private set; }

    [Header("成长数值")]
    [SerializeField] private int playerLevel = 1;
    [SerializeField] private int playerExp = 0;
    [SerializeField] private int totalBlocksMined = 0;
    [SerializeField] private List<string> unlockedSkills = new List<string>
    {
        "skl_basic_gathering",
        "skl_woodcutting"
    };

    /// <summary>玩家等级、经验、技能或挖掘计数变化时广播。</summary>
    public event Action OnProgressionChanged;

    /// <summary>玩家当前等级（1~10）。</summary>
    public int PlayerLevel => playerLevel;

    /// <summary>玩家当前累计经验值。</summary>
    public int PlayerExp => playerExp;

    /// <summary>玩家累计挖掘破坏方块总数。</summary>
    public int TotalBlocksMined => totalBlocksMined;

    /// <summary>玩家当前已解锁技能标准 ID 列表（只读视图）。</summary>
    public IReadOnlyList<string> UnlockedSkills => unlockedSkills;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        EnsureLevelSkillsUnlocked();
    }

    private void OnEnable()
    {
        BlockInteraction.OnBlockMined += HandleBlockMined;
    }

    private void OnDisable()
    {
        BlockInteraction.OnBlockMined -= HandleBlockMined;
    }

    /// <summary>响应方块破坏事件：累加挖掘统计并按方块稀有度发放经验。</summary>
    private void HandleBlockMined(BlockType minedType, Vector3Int pos)
    {
        totalBlocksMined++;
        int expGain = (minedType == BlockType.CoalOre || minedType == BlockType.IronOre) ? 15 : 5;
        AddExperience(expGain);
    }

    /// <summary>增加玩家经验值并自动检查升级与技能解锁。</summary>
    public void AddExperience(int amount)
    {
        if (amount <= 0)
        {
            OnProgressionChanged?.Invoke();
            return;
        }

        playerExp += amount;
        while (playerLevel < 10 && playerExp >= playerLevel * 100)
        {
            playerLevel++;
            EnsureLevelSkillsUnlocked();
            Debug.Log($"[PlayerProgression] 恭喜升级至 Lv.{playerLevel}！当前技能数: {unlockedSkills.Count}");
        }
        OnProgressionChanged?.Invoke();
    }

    /// <summary>直接设定测试等级（供联调与实验脚本模拟不同等级画像）。</summary>
    public void SetLevelForTesting(int targetLevel)
    {
        playerLevel = Mathf.Clamp(targetLevel, 1, 10);
        playerExp = Mathf.Max(playerExp, (playerLevel - 1) * 100);
        EnsureLevelSkillsUnlocked();
        OnProgressionChanged?.Invoke();
    }

    /// <summary>根据 content_registry.json 规则自动补齐当前等级应解锁的标准技能 ID。</summary>
    private void EnsureLevelSkillsUnlocked()
    {
        AddSkillIfMissing("skl_basic_gathering");
        AddSkillIfMissing("skl_woodcutting");
        if (playerLevel >= 2)
        {
            AddSkillIfMissing("skl_stone_mining");
            AddSkillIfMissing("skl_basic_crafting");
        }
        if (playerLevel >= 3)
        {
            AddSkillIfMissing("skl_deep_ore_mining");
            AddSkillIfMissing("skl_biome_navigation");
        }
    }

    /// <summary>安全添加未解锁的技能 ID。</summary>
    private void AddSkillIfMissing(string skillId)
    {
        if (!unlockedSkills.Contains(skillId))
            unlockedSkills.Add(skillId);
    }

    /// <summary>Inspector 快捷测试：增加 100 经验并立即升级。</summary>
    [ContextMenu("测试：增加 100 经验并升级")]
    private void DebugAdd100Exp()
    {
        AddExperience(100);
    }
}
