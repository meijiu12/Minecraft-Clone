# 🧱 Minecraft Clone — Unity 体素沙盒世界

> **Unity 2022.3.17f1c1** | **URP 渲染管线** | **34 个 C# 脚本 + 1 个 Shader** | **数据驱动架构**

一个从零构建的程序化体素沙盒世界：无限地形生成、第一人称交互、数据驱动方块系统、状态机驱动的完整游戏流程。

---

## ✨ 技术亮点

| 亮点 | 说明 |
|---|---|
| 🔧 **数据驱动方块系统** | 每种方块一个 `ScriptableObject` 资产（`BlockDefinition`），**新增方块无需改代码**：建资产 → 拖贴图 → 跑图集工具 |
| 🖼️ **纹理图集自动生成** | 编辑器工具 `TextureAtlasBuilder` 自动打包贴图并**回写所有资产索引**，支持 4 种贴图模式 |
| 🧩 **状态机 + 事件驱动** | `GameManager` 统一管理 `主菜单/游戏中/暂停/物品栏` 四种状态，通过事件广播驱动 UI 显隐 |
| 📦 **区块合并渲染** | 16×128×16 区块合并 Mesh，**渲染距离 4 时 81 个区块仅 81 个 GameObject** |
| 🚫 **跨区块面剔除** | 相邻区块间的隐藏面不生成，大幅降低三角形数量 |
| ♾️ **无限世界** | `Dictionary` 索引区块，以玩家为中心动态加载/卸载，协程分帧异步构建 |
| 🎮 **完整游戏流程** | 主菜单 → 游戏 → 暂停 → 物品栏，含 36 格背包与快捷栏 |

---

## ✅ 已实现功能

### 世界生成
- **Perlin 噪声 FBM 地形** — 3 倍频叠加，不同尺度噪声生成山脉与平原
- **幂次塑形曲线** — `shapedNoise = Sign(noise) × |noise|^flatness`，制造更多可玩平原
- **树木生成** — 独立噪声层控制森林聚团分布，两趟遍历避免树冠被地形覆写

### 无限世界
- **动态加载/卸载** — 以玩家为中心，`renderDistance=4` 加载 81 区块，协程分帧异步创建
- **跨区块面剔除** — 通过 `World` 引用跨边界查询相邻区块，彻底消除区块间缝隙

### 玩家系统
- **四参数惯性系统** — 地面/空中分别控制加速度与摩擦力，手感接近原版 MC
- **第一人称控制** — WASD 移动 + Shift 冲刺 + 空格跳跃 + CharacterController
- **FOV 动态变化** — 冲刺时平滑过渡到更大 FOV

### 方块交互
- **左键破坏 / 右键放置** — 射线检测 + 基岩保护 + 玩家重叠检测
- **边缘自动重建** — 区块边缘破坏/放置时，自动重建相邻区块 Mesh
- **高亮线框** — 程序化生成 12 条边线框，`Padding=0.005` 解决 Z-Fighting

### 物品栏系统（36 格）
- **物品堆叠** — `ItemStack` 支持数量堆叠、光标拾取物品
- **快捷栏 + 背包** — 滚轮/数字键切换，E 打开背包，拖拽整理物品
- **数据驱动物品** — `ItemDefinition`（ScriptableObject）定义物品图标与方块绑定

### UI 系统
- **抽象类 `UIPanel`** — 面板基类通过 `abstract ShouldShow()` 声明显示时机，子类各自 `override`
- **事件驱动刷新** — 状态变化自动广播，面板订阅 `OnStateChanged` 自动显隐
- **统一资源加载** — `ResourceLoader` 封装所有 `Resources.Load`，未来可无缝切 Addressables

---

## 🏗️ 架构设计

```
GameManager（状态机）
    │  事件广播 OnStateChanged
    ▼
UIPanel 抽象类 ──► HUDPanel / MainMenuPanel / PauseMenuPanel / InventoryPanelUI
                     （多态：各自 override ShouldShow）

BlockDatabase ──► BlockDefinition（ScriptableObject × N）
    │                 │ type / 贴图 / 贴图模式 / 掉落
    │                 ▼
    │            TextureAtlasBuilder（Editor 工具）
    │                 自动打包图集 + 回写索引
    ▼
ChunkRenderer（程序化 Mesh + 面剔除）──► ResourceLoader（统一资源加载）
```

**分层清晰**：`Block / World / Player / Item / UI / Game` 六层，职责分离，模块间通过事件与单例解耦。

---

## 🗂️ 项目结构

```
Assets/
├── Data/                          # ScriptableObject 数据资产
│   ├── Blocks/                    # 方块定义（Grass/Dirt/Stone/Bedrock/Oak/Leaves）
│   └── Items/                     # 物品定义
├── Editor/
│   └── TextureAtlasBuilder.cs     # 纹理图集自动生成工具
├── Resources/
│   └── BlockAtlas.png             # 自动生成的纹理图集
├── Scenes/
│   └── SampleScene.unity          # 主场景
├── Scripts/
│   ├── Block/                     # 方块：数据定义、数据库、Mesh 构建
│   ├── World/                     # 世界：区块、渲染、地形生成
│   ├── Player/                    # 玩家：控制、视角、交互、高亮
│   ├── Item/                      # 物品：定义、堆叠、实体
│   ├── UI/                        # UI：面板、背包、快捷栏、光标
│   └── Game/                      # 全局：状态机、输入、资源加载
├── models/
│   └── Creeper/                   # 苦力怕模型（glTF）
└── Textures/                      # 各方块贴图源文件
```

---

## 🚀 本地运行

```bash
# 1. 克隆仓库
git clone https://github.com/meijiu12/Minecraft-Clone.git

# 2. 用 Unity Hub 打开项目（需 Unity 2022.3.17f1c1）

# 3. 打开 Assets/Scenes/SampleScene.unity

# 4. 点击 Play
```

### 操作说明

| 操作 | 按键 |
|---|---|
| 移动 | WASD |
| 冲刺 | Shift |
| 跳跃 | 空格 |
| 破坏方块 | 鼠标左键 |
| 放置方块 | 鼠标右键 |
| 切换方块 | 滚轮 / 数字键 1~9 |
| 打开/关闭背包 | E |
| 暂停 | ESC |

---

## 📝 开发历程

项目历经 13 个开发阶段，完整记录技术决策与 Bug 修复过程：

| 阶段 | 内容 |
|---|---|
| 阶段 0~1 | 项目初始化、方块系统 |
| 阶段 2~3 | 区块系统、世界生成（Perlin FBM） |
| 阶段 4~5 | 第一人称控制、方块交互与优化 |
| 阶段 6~13 | 数据驱动方块系统（SO）、纹理图集、无限世界、物品栏、UI 状态机 |

完整笔记见 `Minecrafe_Clone_开发笔记.docx` 与 `Minecrafe_Clone_知识笔记.docx`。

---

## 🔮 待扩展

- [ ] 存档/读档系统（区块数据序列化）
- [ ] 洞穴生成（3D Perlin 噪声）
- [ ] 更多方块类型（沙子重力、水体、玻璃透明）
- [ ] 光照系统（方块光照传播）
- [ ] 多线程区块生成（Job System / Burst）
- [ ] 多人联机（Netcode for GameObjects）

---

## 👤 作者

**叶荣轩** — 东莞理工学院 · 计算机科学与技术（元宇宙方向）· 2027 届

- GitHub: [@meijiu12](https://github.com/meijiu12)
- 求职方向：**Unity 客户端开发实习生**
- 状态：2026 年秋季招聘中

项目持续完善中，欢迎 Star ⭐ 和 Issue 交流！
