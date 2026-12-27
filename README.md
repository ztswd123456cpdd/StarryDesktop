# StarryDesktop · 星夜桌面

**一条 Dock，接管你的 Windows 桌面。**

StarryDesktop 把窗口总览、聚焦搜索、文件速览、应用混音器和灵动岛装进一套会随壁纸折射的玻璃界面。鼠标一滑切窗口，空格一按看文件，拖到岛上跨应用暂存。桌面时尽情铺开，全屏时悄然退场。原生 C# 驱动，零 Electron，零额外常驻框架。

![星夜桌面 V7 的八个组件和悬浮底栏](assets/preview.png)

*V7 · Windows x64 · C# / WinForms · MIT*

预览由桌面渲染器绘制，使用示例文件、待办和性能数据。时钟、月相与屏幕比例随运行环境变化。

## 从一个动作开始

| 你想做什么 | 直接试试 |
| --- | --- |
| 找一份资料 | 按 `Ctrl + Alt + J`，输入 `pdf:设计`。也能搜拼音首字母、窗口标题和系统设置 |
| 快看文件 | 在搜索结果中按空格。上下键切换文件，左右键给 PDF 翻页。Office 文档显示文字摘录 |
| 切换窗口 | 在 Dock 上滚轮切换同一应用的窗口。右键管理固定项，中键打开新实例 |
| 收拢一批文件 | 拖到顶部灵动岛，中键打开暂存区。支持多选、复制与拖出，移出暂存会保留原文件 |
| 调音量或亮度 | 在对应图标上滚轮微调。按 `Ctrl + Alt + C` 打开快捷控制，选择音频输出或调整单个应用 |
| 留出干净的桌面 | 右键齿轮进入星夜控制中心，拖动卡片、按住 Ctrl 滚轮缩放，选好位置后锁定布局 |

文件与应用、性能、时钟、月相与天气、待办、媒体、Dock、灵动岛各有独立布局。窗口最大化时 Dock 退到屏幕边缘，全屏时暂停边缘唤出。顶部胶囊还支持 25 分钟专注计时、媒体信息和下载提醒。玻璃边缘从所选壁纸采样，节能模式会停用部分动效。

## 构建与启动

使用 Windows 11 x64、64 位 Windows PowerShell 和 .NET Framework 4.8。编译依赖 Windows 自带的 C# 编译器、WinRT 元数据及 UI Automation 组件。无需 Node.js、Electron、Visual Studio 或 NuGet 还原。

下载并解压源码，在项目根目录打开 PowerShell。确认本地脚本允许执行后运行它。

```powershell
.\Build.ps1
.\out\Summit.exe dock
```

也可以双击 `out\Summit.exe`。请将程序、两张 PNG、使用说明和许可证放在同一个可写目录中。编译不会自动启动组件，首次运行也不会添加开机项或修改 Wallpaper Engine。

- **壁纸**　首次启动保留当前系统背景。要复现预览，在 Windows 中将 `out\Alpine.png` 设为填充背景。也可在控制中心切换壁纸，切换会更新 Windows 桌面背景。
- **桌面图标**　原有桌面文件保留在原路径。若图标重叠，右键齿轮，打开「更多桌面选项与还原」切换原图标的可见性。
- **任务栏**　要让 Dock 独占底边，请先在 Windows 任务栏设置里开启「自动隐藏任务栏」。守护进程会在此模式下暂时隐藏原任务栏，访问系统托盘时交回 Explorer。原生通知、输入法等仍依赖 Windows。
- **快捷键**　`Ctrl + Alt + W` 打开窗口总览，`Ctrl + Alt + B` 临时唤回原任务栏。若组合键被占用，查看右键菜单或 `out\status.txt` 的实际绑定。

## 退出与恢复

从项目根目录按需执行其中一条命令。

| 命令 | 作用 |
| --- | --- |
| `.\out\Summit.exe control` | 打开控制中心 |
| `.\out\Summit.exe safety` | 停止接管底边，恢复 Windows 任务栏。若开启自动隐藏，请把指针移到底边 |
| `.\out\Summit.exe end` | 退出组件，保持当前桌面图标设置 |
| `.\out\Summit.exe exit` | 退出组件并显示原桌面图标 |

手动更改过的壁纸与 Windows 自动隐藏选项需在系统设置中自行改回。删除程序前先退出，备份需要保留的待办和偏好。使用多个版本时请先退出旧版本。

## 本地数据和可选联网功能

- 程序会读取本机桌面、开始菜单、最近使用的文件、窗口标题和系统媒体信息。索引范围有限，深层文件变更可按 F5 刷新。
- 运行目录保存布局、固定项、城市、待办、状态及诊断文件。桌面预览可能显示文件名、应用和媒体信息。请勿公开整个运行目录或未经检查的截图。
- 天气默认为离线月相。填写城市后，会向 [Open-Meteo](https://open-meteo.com/) 发送城市名，再用返回的坐标获取预报。清空城市可关闭后续天气查询。
- 可选的 Clash Verge 集成会读取本机客户端配置中的控制管道和端口。节点列表与已有延迟来自本机客户端。手动测速会通过客户端访问 `www.gstatic.com/generate_204`。点击代理或节点开关会改变相应设置。仓库不含客户端、订阅或节点配置。

## 开发与验证

```powershell
.\Build.ps1 -Test
```

测试在 `out\check-*` 下编译独立程序，验证搜索、单位换算、底栏点击区域、全屏判断、恢复逻辑并离屏渲染八个组件。不会启动桌面接管或更改设备设置。测试需要交互式 Windows 桌面环境。

- `src/Dock.cs`、`Effects.cs` 和 `Options.cs` 管理图层、渲染及布局。
- `src/Running.cs`、`Access.cs` 和 `Visibility.cs` 处理窗口、任务栏与快捷键。
- `src/Finder.cs`、`Unified.cs`、`QuickLook.cs` 和 `Stacks.cs` 实现文件搜索与预览。
- `src/Ribbon.cs`、`QuickSystem.cs` 和 `AudioMixer.cs` 连接系统控件。

布局以主显示器为准。不同 Windows 版本、显卡驱动和缩放比例可能影响显示。外接显示器亮度、蓝牙、媒体控制、应用音量取决于设备和应用支持。当前没有跨设备兼容性或资源用量保证。

## 致谢与许可

搜索、速览和音频控制的设计参考了 [Flow Launcher](https://github.com/Flow-Launcher/Flow.Launcher)、[QuickLook](https://github.com/QL-Win/QuickLook) 和 [EarTrumpet](https://github.com/File-New-Project/EarTrumpet)。运行时无需安装这些工具。

项目采用 [MIT License](LICENSE)。雪山壁纸使用 OpenAI 图像生成工具生成。系统字体、应用图标及第三方商标归各自权利人所有。
