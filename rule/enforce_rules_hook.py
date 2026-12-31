#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
毕业设计强制规则执行钩子 (Antigravity Lifecycle Hook)
存放路径:
  - 主路径: M:\\毕业设计\\rule\\enforce_rules_hook.py
  - Git 镜像: M:\\Unity\\project\\Minecrafe Clone\\rule\\enforce_rules_hook.py
"""

from __future__ import annotations

import argparse
import json
import subprocess
import sys
import tempfile
from pathlib import Path
from typing import Any, Dict, List

PRIMARY_RULE_DIR = Path(r"M:\毕业设计\rule")
FALLBACK_RULE_DIR = Path(__file__).resolve().parent
DATA_SYNC_SCRIPT = Path(r"M:\毕业设计\data\sync_daily_memory.py")
LATEST_MEMORY_FILE = Path(r"M:\毕业设计\data\LATEST_MEMORY.md")

WORD_ALLOW_KEYWORDS = ("word", ".docx", "docx", ".doc", "word文档", "word格式", "套用模板")


def emit_json(payload: Dict[str, Any]) -> None:
    sys.stdout.write(json.dumps(payload, ensure_ascii=True))
    sys.stdout.flush()


def read_stdin_json() -> Dict[str, Any]:
    try:
        raw = sys.stdin.buffer.read().decode("utf-8", errors="replace").strip()
        if not raw:
            return {}
        return json.loads(raw)
    except Exception:
        return {}


def get_active_rule_dir() -> Path:
    if PRIMARY_RULE_DIR.exists():
        return PRIMARY_RULE_DIR
    return FALLBACK_RULE_DIR


def handle_session_start(payload: Dict[str, Any]) -> None:
    conv_id = str(payload.get("conversationId") or "").strip()
    if conv_id:
        flag_file = Path(tempfile.gettempdir()) / f"agy_grad_rules_injected_{conv_id}.flag"
        if flag_file.exists():
            emit_json({})
            return
        try:
            flag_file.write_text("1", encoding="utf-8")
        except OSError:
            pass

    if DATA_SYNC_SCRIPT.exists():
        try:
            subprocess.run(
                [sys.executable, str(DATA_SYNC_SCRIPT)],
                stdout=subprocess.DEVNULL,
                stderr=subprocess.DEVNULL,
                timeout=5,
                check=False,
            )
        except Exception:
            pass

    rule_dir = get_active_rule_dir()
    rule_chunks: List[str] = []
    if rule_dir.exists():
        for md_file in sorted(rule_dir.glob("*.md")):
            try:
                txt = md_file.read_text(encoding="utf-8", errors="replace").strip()
                if txt:
                    rule_chunks.append(f"=== 强制规则文件: {md_file} ===\n{txt}")
            except OSError:
                continue

    memory_text = ""
    if LATEST_MEMORY_FILE.exists():
        try:
            memory_text = LATEST_MEMORY_FILE.read_text(encoding="utf-8", errors="replace").strip()
        except OSError:
            pass

    if not rule_chunks and not memory_text:
        emit_json({})
        return

    sections = [
        "【系统级强制规则与每日记忆自动挂载】",
        "你在本次会话中的一切对话与工程操作，必须严格遵循以下来自 M:\\毕业设计\\rule 的强制规则（特别注意：一切新增文档一律写为 .md 格式，严禁擅自生成 .docx Word 文档；开始开发前按需查阅最近一天的 daily_dialogue.md 恢复细节）：",
    ]
    if rule_chunks:
        sections.extend(rule_chunks)
    if memory_text:
        sections.append(f"=== 每日对话记忆总索引 ({LATEST_MEMORY_FILE}) ===\n{memory_text}")

    combined = "\n\n".join(sections)
    if len(combined) > 18000:
        combined = combined[:18000] + "\n...(规则/记忆过长已截断，请按需用 read_file 查看完整文件)"

    emit_json(
        {
            "injectSteps": [
                {
                    "systemMessage": {
                        "systemMessage": combined,
                    }
                }
            ]
        }
    )


def handle_pre_tool_use(payload: Dict[str, Any]) -> None:
    tool_call = payload.get("toolCall") or {}
    args = tool_call.get("args") or {}

    target_path = ""
    if isinstance(args, dict):
        for k in ("Path", "TargetFile", "path"):
            v = args.get(k)
            if isinstance(v, str) and v.strip():
                target_path = v.strip().strip('"')
                break

    lower_path = target_path.lower()
    if lower_path.endswith(".docx") or lower_path.endswith(".doc"):
        last_input = str(payload.get("lastUserInput") or "").lower()
        if not any(kw in last_input for kw in WORD_ALLOW_KEYWORDS):
            emit_json(
                {
                    "decision": "deny",
                    "reason": (
                        "【M:\\毕业设计\\rule\\RULES.md 强制规则拦截】项目规则明确规定：所有文档类内容一律写成 Markdown (.md) 格式，"
                        "不要生成 Word (.docx/.doc) 文档！请将目标文件改为 .md 格式输出。"
                    ),
                }
            )
            return

    emit_json({"decision": "allow"})


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--event", choices=["SessionStart", "PreToolUse"], required=True)
    ns = parser.parse_args()

    payload = read_stdin_json()
    if ns.event == "SessionStart":
        handle_session_start(payload)
    elif ns.event == "PreToolUse":
        handle_pre_tool_use(payload)


if __name__ == "__main__":
    main()
