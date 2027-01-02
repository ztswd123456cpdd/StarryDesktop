#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""style_corpus.py — 把「本人聊天导出」变成一份本机风格库（few-shot 语料），供聊天咨询时参考。

只读本地导出的 CSV（微信版 / QQ 版两种表头自动识别），只取「我」发出的文本消息，只写本机文件。

用法：
  python style_corpus.py build --from <导出.csv> [更多.csv ...] [--out <md路径>] [--per-bucket 10] [--force]
  python style_corpus.py check [--json]
  python style_corpus.py --selftest

默认输出（本机私有，不进仓库）：
  Windows: %USERPROFILE%\\.love-chat-automation\\style-corpus\\user_style_examples.md
  macOS/Linux: ~/.love-chat-automation/style-corpus/user_style_examples.md

重跑只刷新 <!-- AUTO:xxx --> 标记块，标记块以外的内容（你的手写区）原样保留。
不联网、不写联系人姓名、不产生任何外部副作用。
"""
import argparse
import csv
import datetime as _dt
import json
import re
import statistics
import sys
from pathlib import Path

if sys.stdout and hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")

TEXT_KINDS = {"文本", "text"}
STOP_CHARS = set("的了是在有和就不都也很还吗呢吧啊呀哦噢啦嗯我你他她它们这那个一上下来去说要会能对好没做给让被把到过着得地")
PARTICLES = "吗呢吧啊呀嘛哦噢啦哈呗咯诶哟喔"
SENSITIVE_RE = re.compile(r"\d{2,}|https?://|www\.|@|\.com|\.cn|微信号|\bwxid\b")
PLACEHOLDER_RE = re.compile(r"^\[[^\]]+\]|\[图片\]|\[表情|\[语音|\[视频\]|\[文件\]|\[引用\]|\[小程序\]|\[转账\]|\[合并转发\]")


def default_out() -> Path:
    return Path.home() / ".love-chat-automation" / "style-corpus" / "user_style_examples.md"


# ---------------- 读导出 CSV ----------------

def _detect_and_parse(path: Path):
    """返回 (platform, rows[list[dict]])；platform ∈ {'wechat','qq','unknown'}"""
    with open(path, "r", encoding="utf-8-sig", newline="") as fh:
        rows = list(csv.reader(fh))
    if not rows:
        return "unknown", []
    head = [c.strip() for c in rows[0]]
    if "方向" in head and "内容" in head:
        platform = "qq"
        self_key, self_val = "方向", "我"
    elif "发送人" in head and "内容" in head:
        platform = "wechat"
        self_key, self_val = "发送人", "我"
    else:
        return "unknown", []
    idx = {name: i for i, name in enumerate(head)}
    out = []
    for r in rows[1:]:
        if len(r) < len(head):
            r = r + [""] * (len(head) - len(r))
        out.append({
            "kind": r[idx.get("类型", 2)].strip(),
            "text": r[idx["内容"]].strip(),
            "is_self": r[idx[self_key]].strip() == self_val,
        })
    return platform, out


def _clean_self_texts(files):
    """筛出「我」发出的、非占位符的文本消息。"""
    msgs, sources = [], []
    for fp in files:
        p = Path(fp)
        platform, rows = _detect_and_parse(p)
        if platform == "unknown":
            raise SystemExit("识别不了导出格式（需要微信版或 QQ 版的 CSV）：%s" % p)
        n0 = len(msgs)
        for r in rows:
            if not r["is_self"]:
                continue
            if r["kind"] not in TEXT_KINDS:
                continue
            t = re.sub(r"\s+", " ", r["text"]).strip()
            if not t or PLACEHOLDER_RE.search(t):
                continue
            if t.startswith("[") and t.endswith("]"):
                continue
            msgs.append(t)
        sources.append((platform, len(msgs) - n0))
    return msgs, sources


# ---------------- 统计 ----------------

def _top_ngrams(msgs, k=2):
    from collections import Counter
    cnt = Counter()
    cjk = re.compile(r"[\u4e00-\u9fff]")
    for m in msgs:
        seen = set()
        s = "".join(ch for ch in m if cjk.match(ch) or ch == " ")
        segs = s.split()
        for seg in segs:
            for i in range(len(seg) - k + 1):
                g = seg[i:i + k]
                if any(ch in STOP_CHARS for ch in g):
                    continue
                if g not in seen:
                    seen.add(g)
        for g in seen:
            cnt[g] += 1
    return [(g, c) for g, c in cnt.most_common(16) if c >= 3]


def compute_stats(msgs):
    if not msgs:
        raise SystemExit("没有可用的本人文本消息（导出里是不是没有你发的文字？）")
    lens = [len(m) for m in msgs]
    n = len(msgs)
    st = {
        "n": n,
        "median": statistics.median(lens),
        "mean": round(sum(lens) / n, 1),
        "le15": sum(1 for x in lens if x <= 15),
        "ge20": sum(1 for x in lens if x >= 20),
        "qmark": sum(1 for m in msgs if ("？" in m or "?" in m)),
        "laugh": sum(1 for m in msgs if "哈哈" in m or "嘿嘿" in m or "嘻嘻" in m),
        "laugh_start": sum(1 for m in msgs if m.startswith("哈哈")),
        "laugh_start_rate": 0.0,
    }
    st["laugh_start_rate"] = round(st["laugh_start"] * 100.0 / n, 1)
    # 句尾语气词
    from collections import Counter
    tail = Counter()
    for m in msgs:
        t = m.rstrip("。.!！~～…?？.,，、 \t")
        if t and t[-1] in PARTICLES:
            tail[t[-1]] += 1
    st["particles"] = tail.most_common(8)
    # 语气词结尾的疑问/反问（不带问号的提问习惯）
    st["soft_q"] = sum(1 for m in msgs if m.rstrip("。.!！~～…?？.,，、 ") and m.rstrip("。.!！~～…?？.,，、 ")[-1] in "吗呢呀嘛")
    st["ngrams2"] = _top_ngrams(msgs, 2)
    st["ngrams3"] = _top_ngrams(msgs, 3)
    return st


def pick_candidates(msgs):
    """挑候选原话：去掉含数字/链接/@/手机号/过长/重复的；按长度分桶。"""
    uniq, seen = [], set()
    for m in msgs:
        if not (2 <= len(m) <= 20):
            continue
        if SENSITIVE_RE.search(m):
            continue
        if m in seen:
            continue
        seen.add(m)
        uniq.append(m)
    buckets = [("≤10 字", [m for m in uniq if len(m) <= 10]),
               ("11–15 字", [m for m in uniq if 11 <= len(m) <= 15]),
               ("16–20 字", [m for m in uniq if 16 <= len(m) <= 20])]
    return buckets


# ---------------- 渲染 md ----------------

def render_meta(sources, n_msgs, now):
    pts = [p for p, _ in sources]
    summary = " + ".join(sorted(set(pts)))
    return ("> **自动生成** · 更新于 %s · 来源：%d 个导出文件（%s）· 本人文本 %d 条\n"
            "> 本文件只存在你的电脑上，**不要提交到任何仓库、不要外发**；联系人姓名不会被写入这里。"
            % (now, len(sources), summary, n_msgs))


def render_stats(st):
    lines = []
    n = st["n"]
    pct = lambda x: ("%.0f%%" % (x * 100.0 / n))
    lines.append("- 样本：本人文本 **%d** 条" % n)
    lines.append("- 长度：中位 **%s** 字｜平均 **%s** 字｜≤15 字 **%d** 条（%s）｜≥20 字 **%d** 条（%s）"
                 % (st["median"], st["mean"], st["le15"], pct(st["le15"]), st["ge20"], pct(st["ge20"])))
    lines.append("- 标点与哈哈：带问号 **%d** 条（%s）｜带「哈哈」**%d** 条（%s）｜以「哈哈」开头 **%d** 条（%s）"
                 % (st["qmark"], pct(st["qmark"]), st["laugh"], pct(st["laugh"]), st["laugh_start"], pct(st["laugh_start"])))
    lines.append("- 不带问号的提问（句尾 吗/呢/呀/嘛）：**%d** 条（%s）" % (st["soft_q"], pct(st["soft_q"])))
    if st["particles"]:
        lines.append("- 句尾语气词：" + "、".join("%s×%d" % (k, v) for k, v in st["particles"]))
    if st["ngrams2"]:
        lines.append("- 高频二连字（口癖候选，≥3 次）：" + "、".join("%s×%d" % (g, c) for g, c in st["ngrams2"][:12]))
    if st["ngrams3"]:
        lines.append("- 高频三连字（口癖候选，≥3 次）：" + "、".join("%s×%d" % (g, c) for g, c in st["ngrams3"][:10]))
    lines.append("- （以上是**自动统计**，只描述长度/标点/用词习惯；请对着看一遍，把不像你的删掉，自己补上常用的）")
    return "\n".join(lines)


def render_candidates(buckets, per_bucket):
    out = []
    for name, arr in buckets:
        out.append("### %s（%d 条候选）" % (name, len(arr)))
        if not arr:
            out.append("（无）")
        for m in arr[:per_bucket]:
            out.append("- 「%s」" % m.replace("\n", " "))
        out.append("")
    return "\n".join(out).rstrip() + "\n"


TEMPLATE_HEAD = """# 我的聊天风格库（自动生成 · 本机私有）

> 用途：给聊天助手做 **few-shot 风格示例**——只借**句式、长度、语气词、节奏**；不编造你没说过的事实。
> 生成器：`style-corpus` 技能（`scripts/style_corpus.py`）。`<!-- AUTO -->` 标记块会被自动刷新；标记块**以外**是你自己的手写区，重跑不会动。

<!-- AUTO:meta -->
<!-- /AUTO:meta -->

## 一、硬数据（自动统计，照着这个来）

<!-- AUTO:stats -->
<!-- /AUTO:stats -->

## 二、候选原话（自动挑的 · **先过一遍，删掉不想让 AI 学的**）

<!-- AUTO:candidates -->
<!-- /AUTO:candidates -->

## 三、手写区（自己填 · 重跑不覆盖）

### 3.1 我确认过的口癖 / 常用词
- （对照上面「高频二连/三连字」「句尾语气词」，把不像你的划掉，补上你常说的）
### 3.2 翻车示例（别学）
- （AI 写过的、你觉得不像你的话，抄一句放这——教训最值钱）
### 3.3 绝对不像我的话 / 备注
- （可选，记录你想避开的表达）
"""


def _wrap(tag, body):
    return "<!-- AUTO:%s -->\n%s\n<!-- /AUTO:%s -->" % (tag, body.rstrip(), tag)


def build_markdown(msgs, sources, per_bucket, now):
    st = compute_stats(msgs)
    blocks = {
        "meta": render_meta(sources, len(msgs), now),
        "stats": render_stats(st),
        "candidates": render_candidates(pick_candidates(msgs), per_bucket),
    }
    tpl = TEMPLATE_HEAD
    for tag in ("meta", "stats", "candidates"):
        tpl = tpl.replace("<!-- AUTO:%s -->\n<!-- /AUTO:%s -->" % (tag, tag), _wrap(tag, blocks[tag]))
    return tpl


def patch_existing(text, msgs, sources, per_bucket, now):
    st = compute_stats(msgs)
    blocks = {
        "meta": render_meta(sources, len(msgs), now),
        "stats": render_stats(st),
        "candidates": render_candidates(pick_candidates(msgs), per_bucket),
    }
    new = text
    for tag in ("meta", "stats", "candidates"):
        pat = re.compile(r"<!-- AUTO:%s -->.*?<!-- /AUTO:%s -->" % (tag, tag), re.S)
        m = pat.search(new)
        if not m:
            return None
        new = new[:m.start()] + _wrap(tag, blocks[tag]) + new[m.end():]
    return new


# ---------------- 命令 ----------------

def cmd_build(a):
    files = a.files
    for f in files:
        if not Path(f).is_file():
            raise SystemExit("找不到文件：%s" % f)
    msgs, sources = _clean_self_texts(files)
    if not msgs:
        raise SystemExit("导出里没有找到「我」发的文本消息（图标/引用/图片不算）。")
    out = Path(a.out) if a.out else default_out()
    now = _dt.datetime.now().strftime("%Y-%m-%d %H:%M")
    out.parent.mkdir(parents=True, exist_ok=True)
    if out.exists() and not a.force:
        old = out.read_text(encoding="utf-8")
        new = patch_existing(old, msgs, sources, a.per_bucket, now)
        if new is None:
            raise SystemExit("现有风格库里找不到完整的 AUTO 标记块（可能被手改过）。确认要重生成模板就加 --force（会覆盖手写区）。")
    else:
        new = build_markdown(msgs, sources, a.per_bucket, now)
    out.write_text(new, encoding="utf-8", newline="\n")
    st = compute_stats(msgs)
    print(json.dumps({"ok": True, "out": str(out), "self_text_messages": st["n"],
                      "median_len": st["median"], "le15": st["le15"],
                      "files": [{"file": Path(f).name, "platform": p, "self_msgs": c} for f, (p, c) in zip(files, sources)]},
                     ensure_ascii=False))


def cmd_check(a):
    p = default_out()
    info = {"ok": True, "path": str(p), "exists": p.exists()}
    if p.exists():
        stt = p.stat()
        info["bytes"] = stt.st_size
        info["updated"] = _dt.datetime.fromtimestamp(stt.st_mtime).strftime("%Y-%m-%d %H:%M")
    if a.json:
        print(json.dumps(info, ensure_ascii=False))
    else:
        print(("风格库：%s\n状态：%s%s" % (p, "存在" if info["exists"] else "不存在（先用 build 生成）",
                                        ("｜更新于 %s｜%d 字节" % (info["updated"], info["bytes"])) if info["exists"] else "")))
    return info


def selftest():
    import tempfile
    d = Path(tempfile.mkdtemp(prefix="stylecorpus_"))
    wx = d / "demo_wx.csv"
    wx.write_text("时间,发送人,类型,内容\n"
                  "2026-01-01 10:00:00,我,文本,在忙吗\n"
                  "2026-01-01 10:01:00,示例对象,文本,不看手机\n"
                  "2026-01-01 10:02:00,我,文本,哈哈 猜到了\n"
                  "2026-01-01 10:03:00,我,图片,[图片]\n"
                  "2026-01-01 10:04:00,我,文本,我电话0000-XXXX你记一下\n", encoding="utf-8-sig")
    qq = d / "demo_qq.csv"
    qq.write_text("时间,方向,类型,内容\n"
                  "2026-01-02 09:00:00,我,text,那今天早点睡\n"
                  "2026-01-02 09:01:00,对方,text,好呀\n"
                  "2026-01-02 09:02:00,我,image,[图片]\n"
                  "2026-01-02 09:03:00,我,text,确实\n", encoding="utf-8-sig")
    msgs, src = _clean_self_texts([str(wx), str(qq)])
    assert [p for p, _ in src] == ["wechat", "qq"], src
    assert len(msgs) == 5, msgs  # wx 3 条 + qq 2 条（图片/占位符不算）
    out = d / "o" / "user_style_examples.md"
    out.parent.mkdir(parents=True, exist_ok=True)
    md = build_markdown(msgs, src, 3, "2026-01-01 12:00")
    for tag in ("meta", "stats", "candidates"):
        assert "<!-- AUTO:%s -->" % tag in md and "<!-- /AUTO:%s -->" % tag in md
    # 敏感句不进候选区
    cand_part = md.split("<!-- AUTO:candidates -->")[1].split("<!-- /AUTO:candidates -->")[0]
    assert "0000-XXXX" not in cand_part
    assert "在忙吗" in cand_part
    out.write_text(md, encoding="utf-8")
    # 手写区保留测试
    hand = "### 3.2 翻车示例\n- 我的私房笔记不要丢\n"
    out.write_text(md.replace("## 三、手写区（自己填 · 重跑不覆盖）", hand + "\n## 三、手写区"), encoding="utf-8")
    old = out.read_text(encoding="utf-8")
    new = patch_existing(old, msgs, src, 3, "2026-02-01 00:00")
    assert new and "我的私房笔记不要丢" in new, "手写区没保留"
    assert "2026-02-01 00:00" in new.split("<!-- /AUTO:meta -->")[0]
    print(json.dumps({"ok": True, "selftest": "passed", "checked": ["wx+qq 两种表头", "只取本人文本", "敏感句被过滤", "AUTO 块生成", "重跑保留手写区"]}, ensure_ascii=False))


def main():
    ap = argparse.ArgumentParser(description="本地风格语料库生成器（只读本机导出，只写本机文件）")
    sub = ap.add_subparsers(dest="cmd")
    b = sub.add_parser("build", help="从导出 CSV 生成/刷新风格库")
    b.add_argument("--from", dest="files", nargs="+", required=True, help="用户提供的微信或 QQ 格式 CSV（可多个）")
    b.add_argument("--out", default=None, help="输出 md 路径（默认 ~/.love-chat-automation/style-corpus/user_style_examples.md）")
    b.add_argument("--per-bucket", type=int, default=10, help="每个长度桶最多展示多少条候选（默认 10）")
    b.add_argument("--force", action="store_true", help="忽略现有文件、重新生成模板（会覆盖手写区）")
    b.set_defaults(func=cmd_build)
    c = sub.add_parser("check", help="查看风格库是否存在")
    c.add_argument("--json", action="store_true")
    c.set_defaults(func=cmd_check)
    ap.add_argument("--selftest", action="store_true", help="离线自测")
    a = ap.parse_args()
    if a.selftest:
        return selftest()
    if not getattr(a, "cmd", None):
        ap.print_help()
        return
    a.func(a)


if __name__ == "__main__":
    main()
