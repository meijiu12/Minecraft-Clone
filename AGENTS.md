# AGENTS.md — 毕业设计 Unity 客户端强制规则引导入口

> **最高优先级硬约束**：
> **`M:\毕业设计\rule\`（本仓库同步镜像为 `./rule/`）是本毕业设计项目唯一的权威规则目录**。你在对话和工作中的一切行为，**必须无条件遵循 `M:\毕业设计\rule\RULES.md`（若本地 `M:` 盘不可达则遵循 `./rule/RULES.md`）中的所有规则**。

@[毕业设计全局强制规则](rule/RULES.md)

## 核心强制红线速查

1. **规则唯一存放处**：所有项目规则统一写在 `M:\毕业设计\rule\`（`.md` 格式），修改后必须与本仓库 `./rule/RULES.md` 同步并推送 GitHub。
2. **文档全 `.md` 格式（禁止擅自生成 Word）**：一切文档类内容一律编写为 `.md` 格式，不要生成 `.docx` / `.doc` Word 文档。
3. **每日对话记忆恢复**：当本机可访问 `M:\毕业设计` 时，新会话启动先运行 `python M:\毕业设计\data\sync_daily_memory.py` 并读取 `M:\毕业设计\data\LATEST_MEMORY.md` 及最新 `daily_dialogue.md`。
4. **Unity 架构与密钥纪律**：输入统一走 `InputManager`，UI 面板继承 `UIPanel` 并订阅 `GameManager.OnStateChanged`，资源加载走 `ResourceLoader`；严禁在代码或文档中泄露 DeepSeek API Key。
