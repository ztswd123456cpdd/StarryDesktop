# 私人语料库

在本机使用 Python 3.10 或更新版本，输入你本人有权使用的 CSV 文件。文件编码为 UTF-8，允许 BOM。

- 微信格式的表头为 `时间,发送人,类型,内容`，本人的发送人标记为 `我`，文字类型为 `文本`。
- QQ 格式的表头为 `时间,方向,类型,内容`，本人的方向标记为 `我`，文字类型为 `text`。
- 仅统计本人发出的文字，跳过图片、表情等占位符。候选原话按长度分组并去重，自动筛选仍可能漏掉隐私信息，请逐条复核。

## 用法

```bash
python style-corpus/scripts/style_corpus.py --selftest
python style-corpus/scripts/style_corpus.py build --from style-corpus/examples/demo_chat_wx.csv style-corpus/examples/demo_chat_qq.csv --out demo-style.md
python style-corpus/scripts/style_corpus.py check
```

用自己的文件时，将示例 CSV 路径换为实际路径。省略 `--out` 时，默认输出 `~/.love-chat-automation/style-corpus/user_style_examples.md`。`check` 检查默认位置。每次重新生成只刷新自动统计与候选区，保留手写内容。请保留所有 AUTO 标记。

建库过程在本机完成。个人语料请留在仓库外，使用 AI 时只选取需要的脱敏样例。参考[示例风格库](examples/demo_output.md)与[咨询提示词](../CHAT_GUIDE.md)。
