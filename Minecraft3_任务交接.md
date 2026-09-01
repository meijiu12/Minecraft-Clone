# Minecraft3 任务交接总结

> 本文件由 Minecraft2 任务结束前生成，供新任务（Minecraft3）快速恢复上下文。
> 配套文档：`2026-8-17待做事项.txt`（权威需求清单，共 6 个大阶段）。

---

## 0. 一句话现状

项目是 Unity 里的 Minecraft 克隆。**世界渲染、玩家控制、HUD/快捷栏框架、游戏状态机都已就绪；库存系统的"数据层三件套"已写好放在磁盘上但还没接入场景；UI 显示层（大阶段二~六）全部未开始。**

---

## 1. 当前代码清单（已落地）

| 文件 | 状态 | 说明 |
|---|---|---|
| `Assets/Scripts/Item/ItemDefinition.cs` | ✅ 已写好 | ScriptableObject，`[CreateAssetMenu]` 创建资产。字段：`itemName` / `icon`(Sprite) / `maxStackSize`(默认64) / `placeable` / `blockType` |
| `Assets/Scripts/Item/ItemStack.cs` | ✅ 已写好 | `def`(ItemDefinition, null=空格) + `count`。`IsEmpty`/`IsFull`/`Add`(返剩余)/`Remove`(返实际) |
| `Assets/Scripts/UI/Inventory.cs` | ✅ 已写好 | 单例 `Inventory.Instance`；`SlotCount=36`、`HotbarStartIndex=27`；`[SerializeField] starterItem`；`OnInventoryChanged` 事件；`GetItem/SetItem/SwapItems/FirstEmptySlot/AddItem`；Awake 里 items[0] 放 64 个 starterItem |
| `Assets/GrassBlock.asset` | ⚠️ 占位存在但**未配置** | 当前 `itemName` 空、`icon` 空、`placeable=false`、`blockType=Air`。必须补：itemName="草方块"、icon（等贴图导入）、placeable=true、blockType=Grass |
| `Assets/Scripts/Block/BlockType.cs` | ✅ 已完成 | `Air=0, Grass=1, Dirt=2, Stone=3, Bedrock=4, oak=5, leaves=6` |
| `Assets/Scripts/Block/BlockData.cs` | ✅ 已完成 | 图集 UV 映射（数据驱动，4列x2行，**不要动**） |
| `Assets/Scripts/UI/HotbarSelector.cs` | ✅ 已完成 | 滚轮+数字键1~9 切换，Selector 对齐。**未接入** Inventory.selectedHotbarIndex |
| `Assets/Scripts/Player/FirstPersonController.cs` | ⚠️ 无移动锁定 | **还没有** `canMove` / `SetMovementLocked`（大阶段五要做） |
| `Assets/Scripts/Game/GameManager.cs` | ✅ 已完成 | 状态机：MainMenu/Playing/Paused |
| `Assets/Scripts/UI/UIPanel.cs` 等 | ✅ 已完成 | 面板基类，按 GameState 显隐 |

### 场景现状（SampleScene.unity）
- HUDCanvas 下已有一个空物体 **Inventory**（只有 RectTransform，**未挂 Inventory.cs 脚本**）。
- HUDCanvas 下 HotbarPanel 里有 **Slot_0 ~ Slot_8**（每个 80x80，空壳，**没有 ItemImage / CountText 子物体**）。
- Hotbar 上已有 `hotbar.png`、`hotbar_selection.png` 纹理（`Assets/UI/Textures/HUD/`，已导入）。

---

## 2. 已确认的架构决策（重要！新任务必须遵守）

1. **ItemDefinition 用 ScriptableObject**（方案 A，一步到位），BlockData/BlockType **不改**。
2. **空格子 = `def == null`**；ItemStack 用 class（引用类型），方便光标与格子交换。
3. **单一数据源**：Inventory 单例持有 items[36]，UI 只是显示层。
4. **事件驱动刷新**：`OnInventoryChanged` 事件，UI 订阅后刷新。
5. **物品图标 ≠ 静态 Sprite**：最终目标是"**可配置的显示模式**"（ItemDisplayMode 架构，尚未实现，见 §4）。
6. **世界 UV 贴图（`Textures/` + `BlockAtlas.png`）与 UI 物品图标是两套独立纹理**，不要互相改导入类型。
   - `BlockAtlas.png`（Resources 下，默认类型）负责世界方块渲染 → **不要改成 Sprite**。
   - 物品栏图标需要**另外导入**独立 PNG，设为 Sprite 类型。
7. `ItemDatabase.cs`（旧计划里的 BlockType→Sprite 映射）**已弃用**，由 `ItemDefinition.icon` 取代。

---

## 3. 需求主线（来自待做事项，已定稿）

按 E 开/关物品栏（游戏保持 Playing，玩家不能动、鼠标显形）；4x9=36 格，27~35 与快捷栏共用；开局第 0 格 64 个草方块；MC 光标交互（左键拿整叠/放整叠、右键拿一半/放1个）；关闭时光标有物品→回第一个空格子；打开物品栏 HUD 仍显示。

**堆叠上限分档（已确认）：** 方块=64、雪球=16、药水=8 → 由每个 ItemDefinition 资产的 `maxStackSize` 决定。

---

## 4. 下一步工作计划（按优先级）

### 第 1 步：补全数据层 + 场景接入（当天必做，卡在"跑不起来"）
1. 配置 `GrassBlock.asset`：itemName="草方块"、placeable=true、blockType=Grass（icon 等贴图导入后补）。
2. 场景里给 **Inventory 物体挂 `Inventory.cs`**，把 `starterItem` 拖入 `GrassBlock.asset`。
3. **导入 UI 物品贴图**：准备独立 PNG（草方块图标等），导入类型 Sprite，赋给 `GrassBlock.asset.icon`。
4. 运行验证：Inspector 确认单例生成、items[0]=64 个草方块（大阶段一验收标准）。

### 第 2 步：大阶段二（快捷栏对接）
- 新建 `HotbarSlot.cs`：挂到 Slot_0~8，每个 Slot 下建 `ItemImage`(Image) + `CountText`(Text，数量=1 时隐藏)；`Refresh(ItemStack)`；订阅 `OnInventoryChanged`。
- 改 `HotbarSelector.cs`：选中变化时同步 `Inventory.Instance.selectedHotbarIndex`。

### 第 3 步：大阶段三（物品栏 UI 4x9 + CursorItem）
- Inventory 下建 `InventoryPanel`（默认隐藏）+ `SlotContainer`（Grid Layout Group：80x80、间距4、9列）。
- 36 个 `InventorySlot_0~35`，结构与快捷栏 Slot 一致。
- 建 `CursorItem` 物体（最顶层、Raycast Target 关、默认隐藏）。

### 第 4 步：大阶段四（光标交互）
- `InventorySlot.cs`（左/右键全部规则，对照待做事项 4.2 表格）。
- `CursorItem.cs`（跟随鼠标 + SetItem/Clear）。

### 第 5 步：大阶段五（E 键开关 + 玩家锁定）
- `InventoryUI.cs`（Toggle/Open/Close）。
- `FirstPersonController` 加 `SetMovementLocked`，锁移动+视角。

### 第 6 步：大阶段六（边界 + 收尾测试）
- 数量1隐藏文字、数量0清空、满64不堆叠、空格右键无操作等。

### 后续可选项：ItemDisplayMode 架构（不影响上面主流程）
MC 物品栏图标实际是"模型+纹理"组合（方块=单面贴图+模型JSON、fire_0=垂直堆叠动画帧、sign=双面纹理）。要做的话建议在 ItemDefinition 上加一个可扩展的显示模式字段，但**当前阶段先不要做**，避免拖慢主流程。等库存交互跑通后再回来加。

---

## 5. 关键注意事项（坑）

1. `GrassBlock.asset` 现在是空壳，**不配置好运行就会空手**（Inventory.Awake 判断 `starterItem != null` 才发物品）。
2. UI 物品图标 PNG **必须单独导入**，`Textures/` 下的 UV 贴图一个都别动。
3. `Inventory` 物体建议放场景根节点（或至少不在会被隐藏的面板下），保证单例一直存活；`DontDestroyOnLoad` 未启用，换场景需注意。
4. 旧文档里的 `ItemDatabase.cs` / "贴图占位" 说法已过时，不要照抄。
5. HotbarSelector 的 `selectedIndex` 目前是私有的，联动数据时记得加公开访问或事件。

---

## 6. 遗留对话结论（设计讨论，供后续参考）

- 用户已了解：MC 中"物品栏方块是 3D 模型 + 单面纹理组合出来的"，"动画纹理是纵向帧序列"，"双面纹理（如告示牌）是 2 合 1 图"。
- 最终图标架构方向：**显示模式可配置**（普通 2D / 3D 方块模型 / 动画帧 / 双面），每个 ItemDefinition 可指定模式。**实现时机：库存核心交互完成后**。
- 用户节奏偏好：慢一点、讲清逻辑、先写代码落地、再进下一阶段。
