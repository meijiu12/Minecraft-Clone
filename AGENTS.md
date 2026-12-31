# AGENTS.md — 毕业设计 Unity 客户端仓库

> 本仓库为毕业设计《基于玩家状态感知的 RAG 知识库驱动体素世界 NPC 任务生成系统设计与实现》的 Unity 客户端工程。完整项目规则见 `./rule/RULES.md`（与 `M:\毕业设计\rule\RULES.md` 同步）。

## 会话启动流程（本地环境）

当本机可访问 `M:\毕业设计` 时，每次新会话开始须按顺序执行：

1. 运行 `python M:\毕业设计\data\sync_daily_memory.py` 增量补齐未归档的对话记忆，随后读取 `M:\毕业设计\data\LATEST_MEMORY.md` 及最近活跃日期的 `daily_dialogue.md` 恢复上下文。
2. 读取 `./rule/RULES.md`（或 `M:\毕业设计\rule\RULES.md`）与 `M:\毕业设计\ai查阅文档\规则.md` 及最新一次 `对话存档.docx`。
3. 确认开发任务与已定稿指标不冲突后再修改代码。

若处于云端或无法访问 `M:\毕业设计` 的环境，直接说明本地 `M:` 盘不可达，并以本仓库内的 `./rule/RULES.md` 与 `./docs/30天成果冲刺规划与架构方案.md` 为准开展工作。

## 关键工程约束

- 所有输入读取统一走 `InputManager`，UI 面板继承 `UIPanel` 并订阅 `GameManager.OnStateChanged`，资源加载统一走 `ResourceLoader`。
- 严禁在代码、配置文件或提交记录中写入 DeepSeek API Key 等真实密钥。
- 修改 `./rule/RULES.md` 时须与 `M:\毕业设计\rule\RULES.md` 保持一致。
