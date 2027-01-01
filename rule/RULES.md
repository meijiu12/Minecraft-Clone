# 毕业设计全局强制规则（唯一权威规则源）

> **强制生效声明（最高优先级）**：
> 1. **`M:\毕业设计\rule\` 是本项目所有规则的唯一权威存放目录**。以后新增、补充或修改任何项目规则，一律只写在 `M:\毕业设计\rule\` 目录下的 `.md` 文件中（主规则文件为 `M:\毕业设计\rule\RULES.md`，并同步一份镜像至 Git 仓库 `M:\Unity\project\Minecrafe Clone\rule\RULES.md`）。
> 2. **AI 在本项目对话与工作中的一切行为，必须无条件遵循 `M:\毕业设计\rule\` 文件夹中的所有规则**（已通过双工作区 `AGENTS.md` 与 `.agents/hooks.json` 生命周期钩子硬编码部署强制执行）。
> 3. **版本**：v2.3（更新日期：2027-01-01）

---

## 一、文档格式铁律（全面采用 `.md`，禁止生成 Word）

1. **文档一律写成 `.md` 格式**：
   - 凡是与文档相关的一切新增或更新内容——包括但不限于**项目规则、开发计划书（如 `Process Planning\`）、架构与接口设计文档、部署说明、实验报告记录、阶段总结、对话存档**等——**一律使用 Markdown（`.md`）格式编写，不要生成 Word（`.docx` / `.doc`）格式文档**。
   - `.agents/hooks.json` 已部署 `PreToolUse` 硬拦截器：AI 调用写文件工具创建 `.docx` / `.doc` 时将被系统直接拒绝（仅当用户在当次指令中明确要求“生成 Word / `.docx` 文件”用于提交学校表格或论文终稿时才放行）。
2. **Markdown 编写规范**：
   - 使用标准 GitHub Flavored Markdown（GFM），结构清晰，善用表格、`mermaid` 流程图/时序图与代码块；
   - 引用本地文件统一使用绝对路径或可点击的 `file:///` 链接；
   - 历史已存在的学校模板文件（如已定稿的《叶荣轩-任务书.docx》《叶荣轩-开题报告.docx》等）作为历史基线保留只读，后续新文档不再产成 `.docx`。
3. **每日与每周验收文档规范（强制执行）**：
   - **唯一存放路径**：`M:\毕业设计\Process Planning\acceptance\`
   - **日报格式与命名规则**：统一采用 `.md` 格式，文件名严格按 **`YYYY-MM-DDW<周次>D<天数>_<10字以内总结>.md`** 命名（例如 Week 1 Day 1 为 `2027-01-01W1D1_双端契约与后端骨架.md`，Week 1 Day 2 为 `2027-01-01W1D2_前两类知识库与质检.md`，日期为年月日紧接 `W<周次>D<天数>`，下划线后总结部分不超过 10 个字）。
   - **周报格式与命名规则**：每周所有日报完成后，须在同目录撰写一份周验收总结，文件名严格按 **`YYYY-MM-DDW<周次>ALL.md`** 命名（例如第 1 周为 `2027-01-01W1ALL.md`，后续第 2/3/4 周依此类推）。
   - **必备验收要素**：每次完成当日/当周开发后，须在验收文档中如实记录目标完成度、新增/修改文件绝对路径清单、核心实现与契约摘要、自动化测试及接口实测原始输出、与《任务书》《开题报告》硬指标的对齐核查情况与下阶段衔接计划。
4. **每周零基础到企业级学习指南规范（强制执行）**：
   - **唯一存放路径**：`M:\毕业设计\learning\`
   - **格式与命名规则**：统一采用 `.md` 格式，每周输出一份，文件名严格按 **`Week<周次>.md`** 命名（例如第 1 周为 `Week1.md`，第 2 周为 `Week2.md`，以此类推）。
   - **内容标准**：面向零 AI 基础的开发者，达到企业级/业务级技术文档水准——用通俗类比 + 架构图 + 真实项目代码逐行拆解当周涉及的全部核心技术（AI/RAG/后端/Unity 工程原理、设计取舍、常见踩坑与答辩高频问答），同时定期核对《任务书》与《开题报告》以防进度或指标脱轨。

---

## 二、每日对话记忆铁律（每晚 00:00 自动保存 + 次日自动读取）

1. **记忆唯一存放目录**：`M:\毕业设计\data\`
   - 按北京时间（`UTC+8`）自然日存放于 `M:\毕业设计\data\YYYY-MM-DD\daily_dialogue.md` 与 `dialogue_records.jsonl`；
   - 总索引文件为 `M:\毕业设计\data\LATEST_MEMORY.md`。
2. **每晚 00:00 自动归档**：
   - 由 Windows 系统计划任务 `GraduationDesign_DailyMemorySync`（支持关机错过后开机自动补跑）与 Antigravity 内置定时任务 `daily-memory-archive` 每晚 `00:00` 自动运行 `python M:\毕业设计\data\sync_daily_memory.py`。
3. **新会话启动强制动作（已由 `SessionStart` Hook + 启动流程双重保障）**：
   - **第 1 步**：自动运行 `python M:\毕业设计\data\sync_daily_memory.py` 增量补齐未归档对话；
   - **第 2 步**：读取 `M:\毕业设计\rule\` 下全部 `.md` 规则文件；
   - **第 3 步**：读取 `M:\毕业设计\data\LATEST_MEMORY.md` 及最近一个活跃日期目录的 `daily_dialogue.md`，恢复上次开发上下文、进度与待办；
   - **第 4 步**：按规则开展本次任务；重要节点完成或提交 Git 前主动同步一次 `sync_daily_memory.py`。

---

## 三、工程目录职责与联调技术路线

1. **双核心工程目录**：
   - **Unity 客户端（Git 主仓库）**：`M:\Unity\project\Minecrafe Clone`（远端：`https://github.com/meijiu12/Minecraft-Clone.git`，Unity `2022.3.17f1c1` + URP + C#），负责体素世界、**L1 引擎数据感知层**、NPC 交互与对话 UI、任务系统、**L4 规则任务校验与 200ms 本地降级层**。
   - **Python 检索与生成服务端**：`M:\毕业设计\rag_npc_service`（Python `3.12` + FastAPI + ChromaDB + `BAAI/bge-small-zh-v1.5`），负责 **L2 知识库与条件加权检索层**、**L3 大模型叙事生成与多轮会话管理层**。
   - **进度规划目录**：`M:\毕业设计\Process Planning\`（存放各周开发计划书 `.md`）。
2. **大模型联调策略**：
   - **不部署本地大模型**；服务端通过配置化 `BaseLLMAdapter` 解耦模型调用；
   - **前期开发与异常测试**：使用 `LLM_PROVIDER=mock`（`MockLLMAdapter`，支持基于真实检索证据的正常返回与 5 类故障/幻觉注入）；
   - **后期正式联调与实验**：在本地 `.env` 填入密钥并切换 `LLM_PROVIDER=deepseek` 直连 **DeepSeek API（`deepseek-chat` 非思考模式）**，业务代码零改动。

---

## 四、已定稿硬指标与事实基线（未经用户明确指示严禁擅改）

- **课题题目**：基于玩家状态感知的 RAG 知识库驱动体素世界 NPC 任务生成系统设计与实现
- **四层架构**：引擎数据感知 → 知识库检索增强 → 大模型叙事生成 → 规则任务校验与降级（四模块解耦，任一模块可独立替换或关闭而不导致系统崩溃）
- **核心量化指标**：
  - **状态采集**：覆盖背包构成、等级技能、任务进度、所处群系 4 类维度，字段 **≥ 12 项**，JSON 输出并带版本号，随玩家行为**实时更新**，单次采集 **≤ 200 ms**；
  - **游戏知识库**：条目 **≥ 200 条**（方块与材料、生物与掉落、合成配方、地域与地貌四类各 **≥ 40 条**，每条描述 **≥ 50 字**），支持增量索引且新增条目 **≤ 5 秒**内可被检索命中；
  - **条件加权检索**：融合语义相似度、等级适配、群系匹配与任务/背包进度重排，输出 Top-5 及分数明细；基于 100 条人工标注查询集，**Top-5 召回率 ≥ 80%**；
  - **任务生成与多轮对话**：端到端响应时间 **≤ 3 秒**；单次会话多轮对话 **≥ 5 轮**且上下文不丢失；任务含目标、对象、数量、地点、难度、奖励与生成理由；
  - **规则校验与降级**：实现可达性、物品合法性、难度区间、状态一致性四类校验，状态匹配准确率 **≥ 85%**；接口超时或不可用时 **≤ 200 ms** 降级为通过规则校验的模板任务；
  - **工程与实验规范**：关键模块代码注释覆盖率 **≥ 60%**；响应时间、Top-5 召回率、匹配准确率各采集 **≥ 3 组**实测数据。
- **定稿参考文献（方案 B 共 5 篇，禁止擅自替换）**：
  1. 袁乐 等. 大语言模型检索增强生成优化技术研究综述[J]. 计算机学报, 2026, 49(2): 383-422. DOI: `10.11897/SP.J.1016.2026.00383`.
  2. 耿钰轩 等. LlaMario：基于大语言模型的可控马里奥关卡生成[J]. 图学学报, 2026, 47(3): 511-523.（注：该刊 DOI 未在国际解析系统生效，引用时**不附 DOI**）
  3. LIU X, XIE Z, JIANG S. Personalized non-player characters: a framework for character-consistent dialogue generation[J]. AI, 2025, 6(5): 93. DOI: `10.3390/ai6050093`.
  4. PARK J S, et al. Generative agents: interactive simulacra of human behavior[C]//UIST '23. New York: ACM, 2023: 1-22. DOI: `10.1145/3586183.3606763`.
  5. DORAN J, PARBERRY I. A prototype quest generator based on a structural analysis of quests from four MMORPGs[C]//PCGames '11. New York: ACM, 2011: 1-8. DOI: `10.1145/2000919.2000920`.（注意作者名拼写为 `Jonathon`）

---

## 五、密钥安全、Unity 架构纪律与 Git 维护

1. **密钥零泄露**：DeepSeek API Key 只能存放在本地 `M:\毕业设计\rag_npc_service\.env`（已被 `.gitignore` 排除），严禁写入任何代码、配置文件、`.md` 文档或提交到 GitHub。
2. **Unity 客户端代码纪律**：所有输入统一走 `InputManager`（禁止直接调用 `UnityEngine.Input`），所有 UI 面板继承 `UIPanel` 并订阅 `GameManager.OnStateChanged`，资源加载统一走 `ResourceLoader`，世界方块图集 `BlockAtlas.png` 与 UI `Sprite` 图标严格隔离。
3. **规则与 Git 同步**：每次修改 `M:\毕业设计\rule\` 下的规则文件时，必须同步更新 `M:\Unity\project\Minecrafe Clone\rule\` 并提交推送到 GitHub。
