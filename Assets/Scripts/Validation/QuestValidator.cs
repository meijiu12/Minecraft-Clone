using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

/// <summary>
/// L4 规则任务校验结果扩展详情（附带单次校验耗时与四大规则分类通过标记，供 UI 可解释性面板与实验日志展示）。
/// </summary>
[Serializable]
public class QuestValidationResult
{
    /// <summary>与后端契约完全一致的标准校验报告 DTO（可直接作为 retry_feedback 回传）。</summary>
    public ValidationReportDTO report = new ValidationReportDTO();

    /// <summary>规则一：可达性校验是否通过。</summary>
    public bool reachabilityPassed = true;

    /// <summary>规则二：物品与对象合法性校验是否通过。</summary>
    public bool itemLegalityPassed = true;

    /// <summary>规则三：难度区间与能力门槛校验是否通过。</summary>
    public bool difficultyRangePassed = true;

    /// <summary>规则四：玩家当前状态一致性校验是否通过。</summary>
    public bool stateConsistencyPassed = true;

    /// <summary>本次四类规则校验耗时（毫秒）。</summary>
    public float validationCostMs = 0f;

    /// <summary>是否全部通过四类规则校验。</summary>
    public bool IsPassed => report != null && report.passed;
}

/// <summary>
/// L4 规则任务校验层核心引擎（QuestValidator，W3D1 核心交付）。
///
/// 严格实现《任务书》与《开题报告》规定的四类结构化硬规则校验：
/// 1. 可达性校验（Reachability）：目标群系合法性、目标坐标海拔 Y ∈ [5, 115] 与相对玩家水平距离上限校验；
/// 2. 物品与对象合法性校验（Item Legality）：目标类型枚举、目标物品/群系白名单、禁止破坏基岩、
///    放置类可放置属性、数量范围 [1, 64] 与奖励清单 100% 白名单及客户端实装校验；
/// 3. 难度区间与能力门槛校验（Difficulty Range）：任务难度不得高于 player_level + 1（防越级）、
///    高等级防过低难度浪费、目标物品 minLevel 与工具阶位 toolTier 门槛校验、前置技能校验；
/// 4. 玩家状态一致性校验（State Consistency）：禁止重复派发进行中同目标任务、禁止重复 quest_id、
///    背包同类物资饱和度（≥32）冲突校验、发奖背包容量预警及派发 NPC 合法性校验。
///
/// 架构解耦设计：纯静态无状态方法，不强绑定 MonoBehaviour 生命周期，既可供运行时客户端零开销
/// 调用（耗时 < 0.2ms），也可独立在 EditMode/PlayMode 自动化测试与消融实验中直接调用。
/// </summary>
public static class QuestValidator
{
    /// <summary>允许任务难度相对玩家当前等级的最大上浮容差（+1 级，超过即判定越级）。</summary>
    public const int MaxAllowedLevelDelta = 1;

    /// <summary>体素世界常规地表/矿层安全可达海拔下限（防基岩与虚空坐标）。</summary>
    public const float MinReachableY = 5f;

    /// <summary>体素世界常规地表安全可达海拔上限（Chunk.Height=128，防云巅越界坐标）。</summary>
    public const float MaxReachableY = 115f;

    /// <summary>背包同类采集物饱和阈值（与 Python L2 检索重排器保持 100% 同口径）。</summary>
    public const int InventorySaturationThreshold = 32;

    /// <summary>法定四类任务目标类型白名单。</summary>
    private static readonly HashSet<string> ValidObjectiveTypes = new HashSet<string>
    {
        "gather", "place", "explore", "deliver"
    };

    /// <summary>体素世界实际可挖掘采集的自然方块与直出矿材白名单（严禁对工具/徽章等合成品派发 gather 任务）。</summary>
    private static readonly HashSet<string> GatherableWorldResourceIds = new HashSet<string>
    {
        "blk_grass", "blk_dirt", "blk_stone", "blk_oak_log", "blk_leaves",
        "blk_sand", "blk_sandstone", "blk_oak_planks", "blk_cobblestone",
        "blk_coal_ore", "blk_iron_ore", "item_coal", "item_raw_iron"
    };

    /// <summary>关键高阶矿石/物品的最低推荐等级与工具阶位静态基线（无场景实例时亦可独立校验）。</summary>
    private static readonly Dictionary<string, (int minLevel, int toolTier)> StaticItemRequirements =
        new Dictionary<string, (int, int)>
        {
            { "blk_coal_ore", (2, 1) },
            { "blk_iron_ore", (3, 2) },
            { "item_coal", (2, 1) },
            { "item_raw_iron", (3, 2) },
            { "item_iron_ingot", (4, 2) },
            { "item_iron_pickaxe", (4, 2) },
            { "item_stone_pickaxe", (2, 1) },
            { "item_stone_sword", (2, 1) },
            { "item_gunpowder", (3, 1) }
        };

    /// <summary>
    /// 对候选动态任务执行完整的 L4 四类规则校验，返回结构化校验结果与修正建议。
    /// </summary>
    /// <param name="quest">待校验的候选任务载荷。</param>
    /// <param name="state">玩家当前实时 L1 状态快照。</param>
    /// <param name="registry">可选客户端统一内容注册表（为空时回退至静态白名单与基线表）。</param>
    public static QuestValidationResult Validate(
        QuestPayloadDTO quest,
        PlayerStateSnapshot state,
        GameContentRegistry registry = null)
    {
        Stopwatch sw = Stopwatch.StartNew();
        var result = new QuestValidationResult
        {
            report = new ValidationReportDTO { passed = true }
        };

        // 0. 基础空载荷与必填字段完备性防御检查
        if (quest == null)
        {
            AddFailure(result, "item", "RULE_NULL_QUEST",
                "候选任务对象为空，无法执行。",
                "必须生成非空的结构化任务对象，完整包含目标、对象、数量、地点、难度与奖励。");
            FinalizeResult(result, sw);
            return result;
        }

        if (string.IsNullOrWhiteSpace(quest.quest_id)
            || string.IsNullOrWhiteSpace(quest.title)
            || string.IsNullOrWhiteSpace(quest.description)
            || string.IsNullOrWhiteSpace(quest.rationale))
        {
            AddFailure(result, "state", "RULE_INCOMPLETE_FIELDS",
                "任务缺少必要基础字段（quest_id/title/description/rationale 存在空值）。",
                "请补全任务编号、标题、描述与结合玩家状态的生成理由。");
        }

        if (registry == null)
            registry = GameContentRegistry.Instance;

        // 1. 规则一：可达性校验（Reachability）
        ValidateReachability(quest, state, result);

        // 2. 规则二：物品与对象合法性校验（Item Legality）
        ValidateItemLegality(quest, registry, result);

        // 3. 规则三：难度区间与能力门槛校验（Difficulty Range）
        ValidateDifficultyAndCapabilities(quest, state, registry, result);

        // 4. 规则四：玩家状态一致性校验（State Consistency）
        ValidateStateConsistency(quest, state, result);

        FinalizeResult(result, sw);
        return result;
    }

    /// <summary>规则一：可达性校验 —— 群系合法性、目标海拔安全区间及水平可达距离。</summary>
    private static void ValidateReachability(
        QuestPayloadDTO quest, PlayerStateSnapshot state, QuestValidationResult result)
    {
        if (!GameContentRegistry.IsValidBiomeId(quest.target_biome))
        {
            AddFailure(result, "reachability", "RULE_UNREACHABLE_BIOME",
                $"目标群系「{quest.target_biome}」不存在于当前体素世界四群系注册表中。",
                "target_biome 仅允许取 bio_plains、bio_forest、bio_rocky_hills 或 bio_sandy_arid。");
        }

        // 若目标携带显式三维坐标提示（非默认原点 0,0,0），严格校验海拔高度与水平距离
        Vector3PosDTO hint = quest.target_position_hint;
        bool hasExplicitHint = hint != null
            && (Mathf.Abs(hint.x) > 0.01f || Mathf.Abs(hint.y) > 0.01f || Mathf.Abs(hint.z) > 0.01f);

        if (hasExplicitHint)
        {
            if (hint.y < MinReachableY || hint.y > MaxReachableY)
            {
                AddFailure(result, "reachability", "RULE_UNREACHABLE_HEIGHT",
                    $"目标坐标海拔 Y={hint.y:F1} 超出体素世界安全可达区间 [{MinReachableY}, {MaxReachableY}]。",
                    "请将 target_position_hint.y 修正到玩家当前地表附近的安全高度区间（20~96）。");
            }

            if (state != null && state.environment != null && state.environment.position != null)
            {
                int chunkRadius = Mathf.Max(state.environment.loaded_chunk_radius, 4);
                float maxHorizontalDist = Mathf.Max(chunkRadius * Chunk.Width * 1.5f, 128f);
                float dx = hint.x - state.environment.position.x;
                float dz = hint.z - state.environment.position.z;
                float distXZ = Mathf.Sqrt(dx * dx + dz * dz);

                if (distXZ > maxHorizontalDist)
                {
                    AddFailure(result, "reachability", "RULE_UNREACHABLE_DISTANCE",
                        $"目标坐标 ({hint.x:F0}, {hint.y:F0}, {hint.z:F0}) 距玩家水平距离 {distXZ:F0} 格，远超已加载可达范围（≤{maxHorizontalDist:F0} 格）。",
                        "请将目标位置提示收敛至玩家当前坐标周边 48 格以内的已加载区域。");
                }
            }
        }

        // 群系等级前置风险控制：Lv.1 新手且未解锁群系导航技能时，不宜直接指派高危裸岩山地深矿采集
        if (state != null && state.progression != null && state.environment != null)
        {
            int lvl = state.progression.player_level;
            string curBiome = state.environment.current_biome;
            bool hasNavSkill = state.progression.unlocked_skills != null
                && state.progression.unlocked_skills.Contains("skl_biome_navigation");

            if (lvl <= 1 && !hasNavSkill
                && quest.target_biome == "bio_rocky_hills"
                && curBiome != "bio_rocky_hills"
                && quest.objective_type != "explore")
            {
                AddFailure(result, "reachability", "RULE_BIOME_ACCESS_RISK",
                    "Lv.1 玩家当前不在裸岩山地且未解锁群系导航技能，跨群系执行高危采矿任务可达性风险过高。",
                    $"请优先基于玩家当前所处群系「{curBiome}」或相邻新手平原/森林下发基础任务。");
            }
        }
    }

    /// <summary>规则二：物品与对象合法性校验 —— 目标类型、白名单、防基岩破坏、数量与奖励实装。</summary>
    private static void ValidateItemLegality(
        QuestPayloadDTO quest, GameContentRegistry registry, QuestValidationResult result)
    {
        if (string.IsNullOrEmpty(quest.objective_type) || !ValidObjectiveTypes.Contains(quest.objective_type))
        {
            AddFailure(result, "item", "RULE_ILLEGAL_OBJECTIVE_TYPE",
                $"任务目标类型「{quest.objective_type}」非法，仅支持 gather/place/explore/deliver。",
                "将 objective_type 修正为 gather、place、explore 或 deliver 之一。");
        }

        if (quest.target_count < 1 || quest.target_count > 64)
        {
            AddFailure(result, "item", "RULE_INVALID_TARGET_COUNT",
                $"任务目标数量 target_count={quest.target_count} 超出合理区间 [1, 64]。",
                "将 target_count 调整为 1~16 之间的合理数量（探索类固定为 1）。");
        }

        if (quest.objective_type == "explore")
        {
            if (!GameContentRegistry.IsValidBiomeId(quest.target_id))
            {
                AddFailure(result, "item", "RULE_ILLEGAL_EXPLORE_TARGET",
                    $"探索任务目标「{quest.target_id}」不是合法的群系 ID。",
                    "explore 类任务的 target_id 必须是 bio_plains/bio_forest/bio_rocky_hills/bio_sandy_arid 之一。");
            }
            if (quest.target_count != 1)
            {
                AddFailure(result, "item", "RULE_INVALID_EXPLORE_COUNT",
                    $"探索任务目标数量应为 1，当前为 {quest.target_count}。",
                    "将探索任务的 target_count 修正为 1。");
            }
        }
        else
        {
            if (GameContentRegistry.IsUnbreakableBlockId(quest.target_id))
            {
                AddFailure(result, "item", "RULE_UNBREAKABLE_TARGET",
                    $"目标「{quest.target_id}」为不可破坏受保护方块（如基岩），禁止作为任务目标。",
                    "更换为可采集的合法方块（如 blk_oak_log、blk_stone、blk_cobblestone、blk_coal_ore）。");
            }
            else if (!GameContentRegistry.IsValidItemId(quest.target_id))
            {
                AddFailure(result, "item", "RULE_ILLEGAL_TARGET_ITEM",
                    $"目标物品「{quest.target_id}」不在双端 24 项注册表白名单中（疑似大模型幻觉造词）。",
                    "target_id 必须严格从统一内容注册表 24 项已实装物品/方块 ID 中选取。");
            }
            else if (quest.objective_type == "gather" && !GatherableWorldResourceIds.Contains(quest.target_id))
            {
                AddFailure(result, "item", "RULE_NON_GATHERABLE_TARGET",
                    $"采集任务（gather）目标「{quest.target_id}」属于工具或非野外可挖掘物品，玩家无法通过挖矿采集直接完成。",
                    "gather 类任务目标仅允许选用可挖掘方块或直出矿材（如 blk_oak_log/blk_stone/blk_dirt/blk_sand/blk_coal_ore/item_coal），工具仅作为奖励发放。");
            }
            else if (quest.objective_type == "place" && registry != null)
            {
                ItemDefinition def = registry.GetItemById(quest.target_id);
                if (def != null && !def.placeable)
                {
                    AddFailure(result, "item", "RULE_NON_PLACEABLE_TARGET",
                        $"建造任务（place）目标「{quest.target_id}」属于不可放置物品，无法在体素世界搭建。",
                        "place 类任务的目标必须为可放置方块（如 blk_oak_planks、blk_cobblestone、blk_sandstone）。");
                }
            }
        }

        // 校验奖励清单非空、全员在白名单且已实装
        if (quest.rewards == null || quest.rewards.Count == 0)
        {
            AddFailure(result, "item", "RULE_EMPTY_REWARDS",
                "任务奖励清单为空，玩家完成任务后无实际回报。",
                "至少提供 1 项白名单内的奖励物品（如 item_emerald_token 或对应阶位工具）。");
        }
        else
        {
            foreach (QuestRewardEntryDTO reward in quest.rewards)
            {
                if (reward == null || !GameContentRegistry.IsValidItemId(reward.item_id))
                {
                    string badId = reward != null ? reward.item_id : "null";
                    AddFailure(result, "item", "RULE_ILLEGAL_REWARD_ITEM",
                        $"奖励物品「{badId}」不在双端注册表白名单中（无法在客户端安全发奖）。",
                        "所有奖励 item_id 必须取自注册表白名单（例如 item_emerald_token、item_wooden_pickaxe、item_torch_bundle）。");
                }
                else if (reward.count < 1 || reward.count > 64)
                {
                    AddFailure(result, "item", "RULE_INVALID_REWARD_COUNT",
                        $"奖励物品「{reward.item_id}」数量 {reward.count} 超出合法堆叠范围 [1, 64]。",
                        "请将单项奖励数量控制在 1~16 之间。");
                }
            }
        }
    }

    /// <summary>规则三：难度区间与能力门槛校验 —— 等级适配、物品门槛、工具阶位与技能前置。</summary>
    private static void ValidateDifficultyAndCapabilities(
        QuestPayloadDTO quest,
        PlayerStateSnapshot state,
        GameContentRegistry registry,
        QuestValidationResult result)
    {
        if (quest.difficulty_level < 1 || quest.difficulty_level > 10)
        {
            AddFailure(result, "difficulty", "RULE_DIFFICULTY_OUT_OF_RANGE",
                $"任务难度 difficulty_level={quest.difficulty_level} 超出系统分级 [1, 10]。",
                "将 difficulty_level 修正至 1~10 的有效区间内。");
        }

        if (state == null || state.progression == null) return;

        int playerLvl = Mathf.Clamp(state.progression.player_level, 1, 10);
        int maxAllowedDiff = Mathf.Min(10, playerLvl + MaxAllowedLevelDelta);

        if (quest.difficulty_level > maxAllowedDiff)
        {
            AddFailure(result, "difficulty", "RULE_OVER_LEVEL",
                $"任务难度 Lv.{quest.difficulty_level} 明显高于玩家当前等级 Lv.{playerLvl}（允许上限 Lv.{maxAllowedDiff}），存在越级风险。",
                $"请将任务难度下调至 Lv.{playerLvl}（最高不超过 Lv.{maxAllowedDiff}），并选取匹配当前等级的常规目标。");
        }
        else if (playerLvl >= 4 && quest.difficulty_level < playerLvl - 3)
        {
            AddFailure(result, "difficulty", "RULE_UNDER_LEVEL",
                $"任务难度 Lv.{quest.difficulty_level} 过低（玩家已达 Lv.{playerLvl}），缺乏成长价值。",
                $"请将任务难度提升至 Lv.{Mathf.Max(1, playerLvl - 1)}~Lv.{maxAllowedDiff}。");
        }

        // 校验目标物品本身的等级门槛与工具阶位门槛（优先读客户端实装资产，兜底查静态基线表）
        if (quest.objective_type != "explore" && !string.IsNullOrEmpty(quest.target_id))
        {
            int itemMinLvl = 1;
            int requiredToolTier = 0;

            if (registry != null)
            {
                ItemDefinition def = registry.GetItemById(quest.target_id);
                if (def != null)
                {
                    itemMinLvl = Mathf.Max(itemMinLvl, def.minLevel);
                    if (def.placeable)
                    {
                        BlockDefinition bdef = BlockDatabase.Get(def.blockType);
                        if (bdef != null && !bdef.breakable)
                        {
                            AddFailure(result, "item", "RULE_UNBREAKABLE_TARGET",
                                $"目标方块「{quest.target_id}」在 BlockDatabase 中标记为不可破坏（breakable=false）。",
                                "请更换为可破坏采集的常规资源方块。");
                        }
                    }
                }
            }

            if (StaticItemRequirements.TryGetValue(quest.target_id, out var req))
            {
                itemMinLvl = Mathf.Max(itemMinLvl, req.minLevel);
                requiredToolTier = Mathf.Max(requiredToolTier, req.toolTier);
            }

            if (itemMinLvl > maxAllowedDiff)
            {
                AddFailure(result, "difficulty", "RULE_TARGET_MIN_LEVEL_TOO_HIGH",
                    $"目标对象「{quest.target_id}」要求最低等级 Lv.{itemMinLvl}，超过玩家当前可承接上限 Lv.{maxAllowedDiff}。",
                    $"请更换为适用等级 ≤ Lv.{maxAllowedDiff} 的基础或过渡物资。");
            }

            int equippedTier = state.inventory != null ? state.inventory.equipped_tool_tier : 0;
            if (quest.objective_type == "gather" && requiredToolTier > equippedTier + 1)
            {
                AddFailure(result, "difficulty", "RULE_INSUFFICIENT_TOOL_TIER",
                    $"采集目标「{quest.target_id}」需工具阶位 Tier {requiredToolTier}，玩家当前仅持有 Tier {equippedTier} 工具，无法直接挖掘。",
                    "请先派发基础木材/圆石筹备或工具升级前置任务，或将目标降级为当前工具可采材料。");
            }
        }

        // 校验任务声明的必需技能是否合法且已解锁
        if (quest.required_skills != null && quest.required_skills.Count > 0)
        {
            var unlocked = new HashSet<string>(state.progression.unlocked_skills ?? new List<string>());
            foreach (string skl in quest.required_skills)
            {
                if (string.IsNullOrEmpty(skl)) continue;
                if (!GameContentRegistry.IsValidSkillId(skl))
                {
                    AddFailure(result, "difficulty", "RULE_ILLEGAL_SKILL_ID",
                        $"前置技能「{skl}」不存在于技能注册表白名单中。",
                        "required_skills 仅可引用玩家已解锁的标准技能 ID。");
                }
                else if (!unlocked.Contains(skl))
                {
                    AddFailure(result, "difficulty", "RULE_MISSING_REQUIRED_SKILL",
                        $"任务要求前置技能「{skl}」，但玩家当前尚未解锁。",
                        "请改为基于玩家当前已解锁技能派发任务。");
                }
            }
        }
    }

    /// <summary>规则四：玩家状态一致性校验 —— 防重接/防重复编号、背包饱和度冲突、派发者合法性。</summary>
    private static void ValidateStateConsistency(
        QuestPayloadDTO quest, PlayerStateSnapshot state, QuestValidationResult result)
    {
        if (!GameContentRegistry.IsValidNpcId(quest.giver_npc_id))
        {
            AddFailure(result, "state", "RULE_ILLEGAL_GIVER_NPC",
                $"派发 NPC 编号「{quest.giver_npc_id}」不在村庄三名合法 NPC 白名单中。",
                "giver_npc_id 必须为 npc_chief、npc_blacksmith 或 npc_elder。");
        }

        if (state == null) return;

        // 1. 检查是否与正在进行的任务重复（同类型 + 同目标对象）
        if (state.quest_state != null && state.quest_state.active_quests != null)
        {
            foreach (ActiveQuestEntryDTO active in state.quest_state.active_quests)
            {
                if (active == null) continue;
                if (active.quest_id == quest.quest_id
                    || (active.objective_type == quest.objective_type && active.target_id == quest.target_id))
                {
                    AddFailure(result, "state", "RULE_DUPLICATE_ACTIVE_QUEST",
                        $"玩家当前已接取同目标进行中任务（{active.objective_type}:{active.target_id}），禁止重复派发。",
                        "请切换为其他尚未接取的目标材料、建造或群系勘测任务。");
                    break;
                }
            }
        }

        // 2. 检查是否与历史已完成任务 ID 冲突
        if (state.quest_state != null && state.quest_state.completed_quest_ids != null
            && state.quest_state.completed_quest_ids.Contains(quest.quest_id))
        {
            AddFailure(result, "state", "RULE_REPEATED_COMPLETED_ID",
                $"任务编号「{quest.quest_id}」已存在于历史完成记录中，不可重复下发。",
                "请分配全新的唯一 quest_id 并规划下一阶段推进任务。");
        }

        // 3. 背包同类采集物饱和度冲突校验（与 L2 检索抑制阈值 32 保持一致）
        if (quest.objective_type == "gather" && state.inventory != null && state.inventory.items != null)
        {
            int ownedCount = 0;
            foreach (ItemCountEntryDTO item in state.inventory.items)
            {
                if (item != null && item.item_id == quest.target_id)
                    ownedCount += item.count;
            }
            if (ownedCount >= InventorySaturationThreshold)
            {
                AddFailure(result, "state", "RULE_INVENTORY_SATURATED",
                    $"玩家背包已持有 {ownedCount} 个「{quest.target_id}」（≥{InventorySaturationThreshold} 饱和阈值），再派发同类纯采集任务与玩家状态冲突。",
                    "请改为派发消耗该物资的交付（deliver）、建造（place）任务，或转向玩家稀缺的下一阶资源。");
            }
        }
    }

    /// <summary>记录单条校验失败规则并同步标记所属规则大类状态。</summary>
    private static void AddFailure(
        QuestValidationResult result,
        string domain,
        string ruleCode,
        string reason,
        string suggestion)
    {
        result.report.passed = false;
        if (!result.report.hit_rules.Contains(ruleCode))
            result.report.hit_rules.Add(ruleCode);
        result.report.reject_reasons.Add(reason);
        if (!string.IsNullOrEmpty(suggestion) && !result.report.fix_suggestions.Contains(suggestion))
            result.report.fix_suggestions.Add(suggestion);

        switch (domain)
        {
            case "reachability": result.reachabilityPassed = false; break;
            case "item":         result.itemLegalityPassed = false; break;
            case "difficulty":   result.difficultyRangePassed = false; break;
            case "state":        result.stateConsistencyPassed = false; break;
        }
    }

    /// <summary>结束计时并固化本次校验毫秒耗时。</summary>
    private static void FinalizeResult(QuestValidationResult result, Stopwatch sw)
    {
        sw.Stop();
        result.validationCostMs = (float)Math.Round(sw.Elapsed.TotalMilliseconds, 3);
    }
}
