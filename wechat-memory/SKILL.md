# 联系人记忆库（wechat-memory）

给**每个指定联系人**单独建一份本地 Markdown 记忆库：聊天前先读，聊完写回。越聊越懂她，不靠临场硬猜。

## 数据位置（本机私有，不随包分发）

- 根目录：`~\.love-chat-automation\wechat-memory\`（可用环境变量 `WECHAT_MEMORY_ROOT` 覆盖）
- 每个联系人一个文件：`contacts\<名字>_<hash6>.md`
- 本地脚本只写本机文件。分享时请排除真实档案。
- 文件是纯 Markdown，用户本人可以直接打开看、手动改。

## 文件结构（固定 9 个分区，`--section` 用左边的 key）

| key | 分区 | 写什么（详细版） |
|---|---|---|
| `basic` | 一、基本信息 | 称呼/备注、怎么认识的（时间/渠道）、专业年级、身份、常出没地点；只写她本人说过或用户确认的 |
| `likes` | 二、喜好与忌口 | 爱吃的窗口/菜、饮品、忌口、爱好、喜欢的店/活动、讨厌什么 |
| `dates` | 三、重要日期与事件 | 生日、考试/答辩等关键时间、她提到的重要安排（带她说的日期） |
| `hooks` | 四、待续话题与钩子 | 聊到一半没聊完的、答应她的事（欠的“汇报/答案”）、下次可自然接的话头；带日期和状态 |
| `quotes` | 五、她的原话摘录 | 她说过、值得记住的原话（短句为主，加日期）；敏感隐私只概括不抄原话 |
| `signals` | 六、交流信号 | 回复速度、字数长短、是否连发/笑、有没有主动反问、情绪变化——按日期记一句，不要写“结论式差评” |
| `taboos` | 七、雷区与注意 | 她明确说过不喜欢/别问的话题、踩过的坑、要避开的称呼或玩笑 |
| `summaries` | 八、聊天记录摘要 | 每段聊天一条 `### 日期 · 标题`：聊了什么、她透露了什么、结尾/停在哪、下一步钩子 |
| `unsure` | 九、待确认/存疑 | AI 的推测（标 `(推测)`）、听出来但没确认的信息、需要之后核实的点——**不要混进事实分区** |

## 命令（Python 3.10 或更新版本，输出一行 JSON）

```bash
python "wechat-memory/scripts/memory.py" get "联系人A"                       # 读（不存在返回 exists:false）
python "wechat-memory/scripts/memory.py" init "联系人A"                      # 建档（已存在不覆盖）
python "wechat-memory/scripts/memory.py" append "联系人A" --section likes --text "推荐食堂三号窗口的鸡腿饭"
python "wechat-memory/scripts/memory.py" append "联系人A" --section hooks --text "答应去三号窗口验货，回头汇报成绩"
python "wechat-memory/scripts/memory.py" append "联系人A" --section quotes --text "「鸡腿饭」"
python "wechat-memory/scripts/memory.py" append "联系人A" --section signals --text "回复快（1 分钟内）、会连发、句子短、未主动反问"
python "wechat-memory/scripts/memory.py" summary "联系人A" --title "首次破冰" --text $'开场问食堂窗口\n她说三号窗口鸡腿饭\n互道午安收尾'
python "wechat-memory/scripts/memory.py" set "联系人A" --section unsure --text "- [2026-12-16] (推测) 午饭时间看心情和课表"
python "wechat-memory/scripts/memory.py" list
python "wechat-memory/scripts/memory.py" search "鸡腿"
python "wechat-memory/scripts/memory.py" remove "联系人A" --yes              # 删除（必须用户明确要求）
```

- `append`：在分区末尾追加 `- [日期] …`；多行第二行起缩进；`--date YYYY-MM-DD` 可指定日期（默认今天）。
- `set`：整体替换某分区（用于整理/改写；没东西就变回 `- （暂无）`）。
- `summary`：在「八、聊天记录摘要」追加 `### 日期 · 标题` + 逐行 `- `，并把 frontmatter 的 `sessions` +1。
- `summaries` 分区不要用 `append`（会被拒绝并提示用 `summary`）。

## 手动咨询

先核对事实，必要时把不确定的信息记入待确认区。只向 AI 提供经过筛选的脱敏片段。具体咨询方式见[提示词](../CHAT_GUIDE.md)。
