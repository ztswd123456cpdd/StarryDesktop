# -*- coding: utf-8 -*-
"""wechat-memory：每个联系人一份本地记忆库（Markdown）。

设计：
  - 每个联系人一个 Markdown 文件，放在本机 ~/.love-chat-automation/wechat-memory/contacts/
    （可用环境变量 WECHAT_MEMORY_ROOT 覆盖根目录；不随专家包分发）。
  - 固定 9 个分区：基本信息 / 喜好与忌口 / 重要日期与事件 / 待续话题与钩子 /
    她的原话摘录 / 交流信号 / 雷区与注意 / 聊天记录摘要 / 待确认/存疑。
  - 所有输出一行 JSON；退出码 0=成功，1=失败。

子命令：
  get <联系人>                         读记忆库（不存在返回 exists:false）
  init <联系人>                        建立空记忆库（已存在不覆盖）
  append <联系人> --section K --text T  在某分区追加一条带日期的记录
  set <联系人> --section K --text T     整体替换某分区内容
  summary <联系人> --title 标题 --text 内容   在「聊天记录摘要」追加一段本次聊天摘要（sessions+1）
  list                                 列出所有联系人记忆库
  search <关键词>                      跨记忆库搜索
  path <联系人>                        打印记忆文件路径
  remove <联系人> --yes                删除某人的记忆库（必须带 --yes）
"""
import argparse
import hashlib
import json
import os
import re
import sys
from datetime import datetime
from pathlib import Path

ROOT = Path(os.environ.get("WECHAT_MEMORY_ROOT") or (Path.home() / ".love-chat-automation" / "wechat-memory"))
CONTACTS_DIR = ROOT / "contacts"

SECTIONS = [
    ("basic", "一、基本信息"),
    ("likes", "二、喜好与忌口"),
    ("dates", "三、重要日期与事件"),
    ("hooks", "四、待续话题与钩子"),
    ("quotes", "五、她的原话摘录"),
    ("signals", "六、交流信号"),
    ("taboos", "七、雷区与注意"),
    ("summaries", "八、聊天记录摘要"),
    ("unsure", "九、待确认/存疑"),
]
KEY_TO_HEAD = dict(SECTIONS)
HEAD_TO_KEY = {v: k for k, v in SECTIONS}
PLACEHOLDER = "- （暂无）"
RESERVED = {"CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"}

for _s in (sys.stdout, sys.stderr):
    try:
        _s.reconfigure(encoding="utf-8")
    except Exception:
        pass


def emit(obj, code=0):
    print(json.dumps(obj, ensure_ascii=False))
    sys.exit(code)


def now_str():
    return datetime.now().strftime("%Y-%m-%d %H:%M:%S")


def today_str():
    return datetime.now().strftime("%Y-%m-%d")


def sanitize(contact):
    s = re.sub(r'[<>:"/\\|?*\x00-\x1f]', "_", (contact or "").strip())
    s = s.rstrip(". ")[:40] or "contact"
    if s.upper() in RESERVED:
        s = "_" + s
    return s


def path_for(contact):
    h = hashlib.sha1(contact.encode("utf-8")).hexdigest()[:6]
    return CONTACTS_DIR / f"{sanitize(contact)}_{h}.md"


def render(contact, created_at=None):
    ts = created_at or now_str()
    lines = [
        "---",
        f"contact: {contact}",
        "aliases: []",
        f"created_at: {ts}",
        f"updated_at: {ts}",
        "sessions: 0",
        "---",
        "",
        f"# 记忆库 · {contact}",
        "",
        "> 聊天前先读这里；聊完把新信息补进来。只记她亲口说过的或用户确认过的；推测标注 (推测) 放进「九、待确认/存疑」。",
        "> 隐私：本文件只存在本机，不随专家包分发、不外传。",
        "",
    ]
    for key, title in SECTIONS:
        lines.append(f"## {title}")
        lines.append(PLACEHOLDER)
        lines.append("")
    return "\n".join(lines)


def parse_doc(text):
    """拆成 (meta dict, head lines, blocks dict[key]=lines)。"""
    meta = {}
    lines = text.splitlines()
    i = 0
    if lines and lines[0].strip() == "---":
        j = 1
        while j < len(lines) and lines[j].strip() != "---":
            if ":" in lines[j]:
                k, v = lines[j].split(":", 1)
                meta[k.strip()] = v.strip()
            j += 1
        i = j + 1
    head = []
    blocks = {k: [] for k, _ in SECTIONS}
    cur = None
    for line in lines[i:]:
        m = re.match(r"^##\s+(.+?)\s*$", line)
        if m and m.group(1) in HEAD_TO_KEY:
            cur = HEAD_TO_KEY[m.group(1)]
            continue
        if cur is None:
            head.append(line)
        else:
            blocks[cur].append(line)
    for k in blocks:
        while blocks[k] and not blocks[k][-1].strip():
            blocks[k].pop()
        while blocks[k] and not blocks[k][0].strip():
            blocks[k].pop(0)
    return meta, head, blocks


def dump_doc(meta, head, blocks):
    out = ["---"]
    for k in ("contact", "aliases", "created_at", "updated_at", "sessions"):
        if k in meta:
            out.append(f"{k}: {meta[k]}")
    out.append("---")
    out.append("")
    while head and not head[0].strip():
        head.pop(0)
    while head and not head[-1].strip():
        head.pop()
    out.extend(head)
    out.append("")
    for key, title in SECTIONS:
        out.append(f"## {title}")
        body = blocks.get(key) or []
        if not any(x.strip() for x in body):
            body = [PLACEHOLDER]
        out.extend(body)
        out.append("")
    return "\n".join(out).rstrip() + "\n"


def load(contact):
    p = path_for(contact)
    if not p.exists():
        return None
    try:
        return parse_doc(p.read_text(encoding="utf-8"))
    except Exception:
        return None


def save(contact, meta, head, blocks):
    CONTACTS_DIR.mkdir(parents=True, exist_ok=True)
    meta["updated_at"] = now_str()
    p = path_for(contact)
    tmp = p.with_suffix(".md.tmp")
    tmp.write_text(dump_doc(meta, head, blocks), encoding="utf-8")
    os.replace(tmp, p)
    return p


def ensure(contact):
    got = load(contact)
    if got is None:
        meta = {"contact": contact, "aliases": "[]", "created_at": now_str(),
                "updated_at": now_str(), "sessions": "0"}
        _, head, blocks = parse_doc(render(contact))
        p = save(contact, meta, head, blocks)
        return meta, head, blocks, p, True
    meta, head, blocks = got
    return meta, head, blocks, path_for(contact), False


def clean_section(lines):
    return [x for x in lines if x.strip() not in (PLACEHOLDER, "（暂无）", "- (暂无)", "(暂无)")]


def cmd_init(a):
    contact = a.contact.strip()
    if not contact:
        emit({"ok": False, "error": "empty_contact"}, 1)
    p = path_for(contact)
    if p.exists():
        meta, _, _, _ = load(contact)
        emit({"ok": True, "contact": contact, "created": False, "path": str(p),
              "updated_at": meta.get("updated_at"), "note": "记忆库已存在，不覆盖。"})
    meta, _, _, p, _ = ensure(contact)
    emit({"ok": True, "contact": contact, "created": True, "path": str(p),
          "updated_at": meta.get("updated_at")})


def cmd_get(a):
    contact = a.contact.strip()
    p = path_for(contact)
    got = load(contact)
    if got is None:
        emit({"ok": True, "contact": contact, "exists": False, "path": str(p), "content": "",
              "hint": "还没有记忆库；可用 init 建立，或先聊再写。"})
    meta, _, _ = got
    emit({"ok": True, "contact": contact, "exists": True, "path": str(p),
          "updated_at": meta.get("updated_at", ""), "sessions": int(meta.get("sessions", "0") or 0),
          "content": p.read_text(encoding="utf-8")})


def cmd_append(a):
    contact = a.contact.strip()
    if a.section not in KEY_TO_HEAD:
        emit({"ok": False, "error": "bad_section", "allowed": list(KEY_TO_HEAD.keys())}, 1)
    text = (a.text or "").strip()
    if not text:
        emit({"ok": False, "error": "empty_text"}, 1)
    if a.section == "summaries":
        emit({"ok": False, "error": "use_summary_cmd",
              "hint": "聊天摘要请用 summary 子命令（--title/--text），会带日期小标题并累计 sessions。"}, 1)
    meta, head, blocks, p, created = ensure(contact)
    date = a.date or today_str()
    lines = clean_section(blocks[a.section])
    if lines and lines[-1].strip():
        lines.append("")
    parts = text.splitlines()
    lines.append(f"- [{date}] {parts[0].strip()}")
    for extra in parts[1:]:
        if extra.strip():
            lines.append(f"  {extra.strip()}")
    blocks[a.section] = lines
    save(contact, meta, head, blocks)
    emit({"ok": True, "contact": contact, "section": a.section, "created": created, "path": str(p)})


def cmd_set(a):
    contact = a.contact.strip()
    if a.section not in KEY_TO_HEAD:
        emit({"ok": False, "error": "bad_section", "allowed": list(KEY_TO_HEAD.keys())}, 1)
    text = (a.text or "").strip()
    meta, head, blocks, p, created = ensure(contact)
    blocks[a.section] = [ln.rstrip() for ln in text.splitlines()] if text else [PLACEHOLDER]
    save(contact, meta, head, blocks)
    emit({"ok": True, "contact": contact, "section": a.section, "created": created, "path": str(p)})


def cmd_summary(a):
    contact = a.contact.strip()
    title = (a.title or "").strip() or "聊天"
    text = (a.text or "").strip()
    if not text:
        emit({"ok": False, "error": "empty_text"}, 1)
    meta, head, blocks, p, created = ensure(contact)
    date = a.date or today_str()
    lines = clean_section(blocks["summaries"])
    if lines and lines[-1].strip():
        lines.append("")
    lines.append(f"### {date} · {title}")
    for ln in text.splitlines():
        if ln.strip():
            lines.append("- " + ln.strip().lstrip("-").strip())
    blocks["summaries"] = lines
    try:
        meta["sessions"] = str(int(meta.get("sessions", "0") or 0) + 1)
    except Exception:
        meta["sessions"] = "1"
    save(contact, meta, head, blocks)
    emit({"ok": True, "contact": contact, "path": str(p), "sessions": int(meta["sessions"])})


def iter_memories():
    if not CONTACTS_DIR.exists():
        return []
    out = []
    for f in sorted(CONTACTS_DIR.glob("*.md")):
        try:
            text = f.read_text(encoding="utf-8")
            meta, _, blocks = parse_doc(text)
            contact = meta.get("contact") or f.stem
            out.append({"contact": contact, "path": str(f), "updated_at": meta.get("updated_at", ""),
                        "sessions": int(meta.get("sessions", "0") or 0), "size": len(text)})
        except Exception:
            continue
    return out


def cmd_list(a):
    items = iter_memories()
    items.sort(key=lambda x: x.get("updated_at", ""), reverse=True)
    emit({"ok": True, "root": str(ROOT), "count": len(items), "memories": items})


def cmd_search(a):
    kw = (a.keyword or "").strip()
    if not kw:
        emit({"ok": False, "error": "empty_keyword"}, 1)
    hits = []
    for it in iter_memories():
        try:
            for i, line in enumerate(Path(it["path"]).read_text(encoding="utf-8").splitlines(), 1):
                if kw in line:
                    hits.append({"contact": it["contact"], "line_no": i, "line": line.strip()[:200]})
        except Exception:
            continue
    emit({"ok": True, "keyword": kw, "count": len(hits), "hits": hits[:100]})


def cmd_path(a):
    contact = a.contact.strip()
    p = path_for(contact)
    emit({"ok": True, "contact": contact, "exists": p.exists(), "path": str(p)})


def cmd_remove(a):
    contact = a.contact.strip()
    p = path_for(contact)
    if not p.exists():
        emit({"ok": False, "error": "not_found", "contact": contact, "path": str(p)}, 1)
    if not a.yes:
        emit({"ok": False, "error": "need_yes",
              "hint": "删除不可恢复：确认要删请加 --yes；否则请用户本人确认。"}, 1)
    p.unlink()
    emit({"ok": True, "contact": contact, "removed": str(p)})


def build_parser():
    p = argparse.ArgumentParser(prog="memory.py")
    sub = p.add_subparsers(dest="cmd", required=True)

    s = sub.add_parser("init"); s.add_argument("contact"); s.set_defaults(func=cmd_init)
    s = sub.add_parser("get"); s.add_argument("contact"); s.set_defaults(func=cmd_get)
    s = sub.add_parser("append")
    s.add_argument("contact"); s.add_argument("--section", required=True)
    s.add_argument("--text", required=True); s.add_argument("--date", default="")
    s.set_defaults(func=cmd_append)
    s = sub.add_parser("set")
    s.add_argument("contact"); s.add_argument("--section", required=True)
    s.add_argument("--text", required=True); s.set_defaults(func=cmd_set)
    s = sub.add_parser("summary")
    s.add_argument("contact"); s.add_argument("--title", default="")
    s.add_argument("--text", required=True); s.add_argument("--date", default="")
    s.set_defaults(func=cmd_summary)
    s = sub.add_parser("list"); s.set_defaults(func=cmd_list)
    s = sub.add_parser("search"); s.add_argument("keyword"); s.set_defaults(func=cmd_search)
    s = sub.add_parser("path"); s.add_argument("contact"); s.set_defaults(func=cmd_path)
    s = sub.add_parser("remove"); s.add_argument("contact")
    s.add_argument("--yes", action="store_true"); s.set_defaults(func=cmd_remove)
    return p


def main():
    a = build_parser().parse_args()
    a.func(a)


if __name__ == "__main__":
    main()
