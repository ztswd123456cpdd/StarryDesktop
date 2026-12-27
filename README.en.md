# <img src="assets/mark.svg" width="36" alt=""> StarryDesktop

**[Download for Windows x64](https://github.com/ztswd123456cpdd/StarryDesktop/releases/download/v7.0.0/StarryDesktop-v7.0.0-win-x64.zip)** · [Release notes and checksums](https://github.com/ztswd123456cpdd/StarryDesktop/releases/tag/v7.0.0) · [简体中文](README.md)

A floating Dock, local search, file previews and eight movable widgets for Windows. Scroll over an app to switch windows, preview a PDF with Space, or drop files on the island at the top of the screen to pick them up in another app.

![Dock magnification and volume feedback on the island](assets/motion.gif)

**Windows 11 x64 · C# / WinForms · MIT**

The application interface is in Simplified Chinese. The animation uses simulated input and an illustrated backdrop.

## Run the portable build

1. Download the ZIP from Releases. The executable is unsigned. Check the archive against the published SHA-256 before opening it.
2. Extract the entire archive to a writable folder. Close any other version and start `Summit.exe`. No administrator privileges or installer are required.
3. Right-click the Dock gear and select **星夜控制中心** to change layout, wallpaper, effects or power settings. Drag a widget to move it. Hold Ctrl and scroll to resize it.

Startup keeps the current wallpaper and does not add a login item. To reproduce the scene below, set the included `Alpine.png` as your Windows background using **Fill**. Changing wallpaper in the control center changes the system background.

![Desktop with eight widgets, sample files, tasks and performance readings](assets/preview.png)

## Try these shortcuts

| Action | Gesture |
| --- | --- |
| Search | Ctrl + Alt + J. Try `pdf:report`, `win:Code`, `app:Chrome` or `set:volume`. F5 rebuilds the index. |
| Preview | Press Space on a result. Use Up/Down for adjacent files and Left/Right for PDF pages. Office previews extract text. |
| Window overview | Ctrl + Alt + W. Scroll over an app on the Dock to cycle through its windows. |
| File shelf | Drop local files on the island. Middle-click the island to retrieve them. Removing a shelf entry keeps the original. |
| Quick controls | Ctrl + Alt + C for output devices and app volume. Scroll on volume or brightness for fine adjustments. |
| Windows taskbar | Ctrl + Alt + B temporarily returns control to Explorer. Check the context menus or `status.txt` for alternate bindings. |

The Dock hides when maximized windows are active. Move to the bottom edge to reveal it. Full-screen windows suppress edge activation. If Windows taskbar auto-hide is enabled, a companion process can temporarily hide the native taskbar. Some controls use native Windows panels.

## Exit or recover

Open PowerShell in the extracted folder and run the command you need.

| Command | Effect |
| --- | --- |
| `.\Summit.exe control` | Open the control center |
| `.\Summit.exe safety` | Stop taking over the bottom edge and return to the Windows taskbar |
| `.\Summit.exe end` | Quit and keep the current desktop icon visibility |
| `.\Summit.exe exit` | Quit and show desktop icons |

Restore any wallpaper or taskbar settings you changed manually in Windows Settings. Back up your tasks and preferences before deleting the extracted folder.

## Data and compatibility

Search reads local folders, recent items, Start menu shortcuts and window titles. Media controls use system media sessions. Settings, tasks, pinned paths, optional city, status and logs live beside the executable. Avoid sharing this directory or personal screenshots.

The default moon phase works offline. Entering a city sends it to [Open-Meteo](https://open-meteo.com/) for geocoding and requests a forecast using the returned coordinates. Clear the city to stop weather queries. Optional Clash Verge integration reads the local client configuration and cached delay data. Manual latency tests contact `www.gstatic.com/generate_204` via the client. Proxy or node controls change the corresponding settings when clicked. No client configuration is bundled.

Layout targets the primary display. Brightness, Bluetooth, app volume, previews and media controls depend on hardware, drivers and Windows support.

## Build from source

Use 64-bit Windows PowerShell, .NET Framework 4.8, and the Windows WinRT metadata and UI Automation components. No NuGet restore, Electron or Visual Studio installation is needed.

```powershell
.\Build.ps1 -Test
.\out\Summit.exe dock
```

The checks exercise search, conversions, hit targets, visibility rules and off-screen rendering in an interactive Windows session. They do not launch the desktop takeover. Run `.\Package.ps1` to build and package a portable ZIP and its checksum.

## Credits

Design references include [Flow Launcher](https://github.com/Flow-Launcher/Flow.Launcher), [QuickLook](https://github.com/QL-Win/QuickLook) and [EarTrumpet](https://github.com/File-New-Project/EarTrumpet). They are not runtime dependencies. The two mountain wallpapers were generated with OpenAI image tools. System fonts, application icons and third-party trademarks belong to their respective owners. See the [MIT license](LICENSE).
