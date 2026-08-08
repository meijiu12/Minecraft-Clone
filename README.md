# 🧱 Minecraft Clone — Unity 体素世界 Demo

> **Unity 2022.3.17f1c1** | **URP 渲染管线** | **约 1300 行 C#** | **12 个脚本 + 1 个 Shader**

一个从零构建的程序化体素沙盒世界，实现了无限地形生成、第一人称交互、以及完整的区块管理系统。

---

## 🎮 功能演示

*（截图和演示视频待补充，替换下面占位）*

![截图1](https://via.placeholder.com/800x450.png?text=Minecraft+Clone+截图1)
![截图2](https://via.placeholder.com/800x450.png?text=Minecraft+Clone+截图2)

---

## ✅ 已实现功能

### 世界生成
- **Perlin 噪声 FBM 地形** — 3 倍频叠加（octave1×0.6 + octave2×0.3 + octave3×0.1），不同尺度噪声生成山脉与平原
- **幂次塑形曲线** — `shapedNoise = Sign(noise) × |noise|^flatness`，>1 压扁中间值制造更多平原
- **树木生成** — 独立 Perlin 噪声层控制森林聚团分布，两趟遍历避免树冠被地形覆写

### 无限世界
- **动态加载/卸载** — 以玩家为中心，`renderDistance=4` 加载 81 个区块，协程分帧异步创建
- **跨区块面剔除** — 通过 `World` 引用跨边界查询相邻区块方块，彻底消除区块间缝隙

### 玩家系统
- **四参数惯性系统** — 地面/空中分别控制加速度与摩擦力（`groundAcceleration=50`, `groundFriction=12`, `airAcceleration=10`, `airFriction=1`）
- **第一人称控制** — WASD 移动 + Shift 冲刺 + 空格跳跃 + CharacterController
- **FOV 动态变化** — 冲刺时平滑过渡到更大 FOV（Minecraft 风格）

### 方块交互
- **左键破坏** / **右键放置** — 射线检测 + 基岩保护 + 玩家重叠检测
- **边缘自动重建** — 在区块边缘破坏/放置方块时，自动重建相邻区块 Mesh
- **高亮线框** — 程序化生成 12 条边的立方体线框，Padding=0.005 解决 Z-Fighting

### 架构设计
- **数据驱动纹理配置表** — `BlockTextureConfig` 结构体 + 工厂方法，新增方块只需数组加一项
- **代码分层** — Block / Player / World 三层严格分离
- **协程分帧构建** — `BuildMeshAsync()` 每 16 层 Y yield 一次，128 层分 8 帧完成

---

## 🗂️ 项目结构
Assets/ ├── Editor/ │ └── TextureAtlasBuilder.cs # 编辑器工具：纹理图集自动生成 ├── Resources/ │ └── BlockAtlas.png # 纹理图集（4列×2行，8格） ├── Scenes/ │ └── SampleScene.unity # 主场景 ├── Scripts/ │ ├── Block/ │ │ ├── BlockType.cs # 7 种方块枚举 │ │ ├── BlockData.cs # 数据驱动纹理 UV 映射 │ │ └── VertexColorUnlit.shader # 无光照 Shader（Cull Off） │ ├── Player/ │ │ ├── FirstPersonController.cs # 四参数惯性移动系统 │ │ ├── MouseLook.cs # 鼠标视角 + FOV 动态 │ │ ├── BlockInteraction.cs # 方块破坏/放置 │ │ ├── BlockHighlight.cs # 高亮线框（Z-Fighting 修复） │ │ └── CrosshairUI.cs # OnGUI 十字准心 │ └── World/ │ ├── Chunk.cs # 16×128×16 方块数组存储 │ ├── ChunkRenderer.cs # 程序化 Mesh + 面剔除 + 跨区块查询 │ ├── TerrainGenerator.cs # Perlin FBM 地形 + 树木生成 │ └── World.cs # 无限世界：Dictionary 管理 + 动态加载 └── Textures/ ├── 1bedrock/bedrock.png ├── 2grass_block/dirt.png ├── 2grass_block/grass_block_side.png ├── 2grass_block/grass_block_top.png ├── 3stone/stone.png ├── 4Greenleaves/azalea_leaves.png └── 5oak/oak_log.png, oak_log_top.png

---

## 🚀 本地运行

```bash
# 1. 克隆仓库
git clone https://github.com/meijiu12/Minecraft-Clone.git

# 2. 用 Unity Hub 打开项目（需要 Unity 2022.3.17f1c1）

# 3. 打开 Assets/Scenes/SampleScene.unity

# 4. 点击 Play

⚙️ 关键参数
参数	默认值	说明
renderDistance	4	渲染半径（9×9=81 区块）
groundLevel	60	基础地面高度
noiseAmplitude	30	噪声振幅
terrainFlatness	1.8	地形塑性（>1 更多平原）
treeNoiseThreshold	0.45	树木生长阈值
walkSpeed / sprintSpeed	5 / 8	行走/冲刺速度
groundAcceleration	50	地面加速度
airAcceleration	10	空中加速度
📝 开发历程
本项目经历了 6 个开发阶段，完整的开发笔记记录了每个技术决策和 Bug 修复过程：

阶段	内容	文档
阶段 0	项目初始化	开发笔记_阶段0_项目初始化.md
阶段 1	方块系统	开发笔记_阶段1_方块系统.md
阶段 2	区块系统	开发笔记_阶段2_区块系统.md
阶段 3	世界生成	开发笔记_阶段3_世界生成.md
阶段 4	第一人称控制	开发笔记_阶段4_第一人称控制器.md
阶段 5	方块交互与优化	开发笔记_阶段5_方块交互与优化.md
详细技术总结见 项目总结2.md。

📋 待扩展
物品栏/快捷栏 UI（数字键切换方块类型）
存档/读档系统（区块数据序列化）
洞穴生成（3D Perlin 噪声）
更多方块类型（沙子重力、水体、玻璃透明）
光照系统（方块光照传播）
多线程区块生成（Job System / Task）
多人联机（Netcode / Mirror）
👤 作者
 东莞理工学院，计算机相关专业

GitHub: @meijiu12
求职方向：Unity 开发实习生
状态：2026 年秋季校招
项目持续完善中，欢迎 Star ⭐ 和 Issue 交流

