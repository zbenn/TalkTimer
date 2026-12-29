# 讲时 · TalkTimer

一个 Windows 桌面倒计时，适合课堂汇报、答辩和多人演讲。**同一个 `TalkTimer.exe` 可跟随 Microsoft PowerPoint 和 WPS 演示放映。** 两款软件共用一个自动计时开关，换软件时无需切换程序。也可以独立手动计时。

**[TalkTimer.exe](portable/TalkTimer.exe)**　·　[English quick start](#english-quick-start)　·　[操作说明](使用说明.txt)　·　[全屏样例](examples/放映测试.pptx)　·　[窗口样例](examples/窗口放映测试.pptx)　·　[测试记录](测试记录.md)

**中英文切换**　点面板右上角的 **English** 切换到英文，点 **中文** 切回。讲时会记住上次选择，正在计时、暂停或暂隐浮窗时都可以切换。

![讲时主界面，左侧设置时长、分段提醒与显示范围，右侧预览浮窗，底部为统一自动计时开关](docs/main.png)

## 第一次使用

1. 在 Windows 10 或 11 上运行 `portable/TalkTimer.exe`，需要 .NET Framework 4.8。确认面板左上角显示 **1.1.3 测试版**。
2. 设定每位发言人的时长。第一次测试建议选 **放映画面（观众可见）**，先点 **实屏试显 5 秒** 确认位置。
3. 保持 **跟随 PowerPoint / WPS 自动计时** 开启，点击 **隐藏到托盘**。
4. 在桌面版 PowerPoint 或 WPS 演示中开始放映。讲时会自动计时，翻页时继续计时，退出放映后自动重置。多人共用同一份文稿时，可点击 **下一位** 重新计时。

默认剩余 60 秒变黄，15 秒变红。到时可继续显示超时时长，演示不会被强制中止。单击任务栏托盘中的时钟图标可重新打开控制面板。

## English quick start

1. Run [TalkTimer.exe](portable/TalkTimer.exe) on Windows 10 or 11 with .NET Framework 4.8. Click **English** in the top right. TalkTimer remembers your choice. Click **中文** to switch back.
2. Set the talk duration. Choose **Slide show (visible to audience)** and click **Preview for 5s** to check the position. The audience can see the timer on the slide show display.
3. Leave **Auto-start with PowerPoint / WPS** on and click **Hide to tray**. Press **F5** in PowerPoint or WPS Presentation to start the show. Press **Esc** to exit and reset the timer.
4. Click the tray icon to reopen the panel. Use **Next speaker** to restart the countdown during a talk. You can change languages without interrupting the timer.

If an older version is running, finish the current talk, close the old panel with **×**, then confirm the version switch. The portable build is unsigned. Keep your Windows security settings in place if it is blocked.

<details>
<summary>View the English control panel</summary>

![TalkTimer in English with the language button in the top right](docs/main-en.png)

</details>

## 版本与兼容性

**从旧版升级时**，如果看到版本切换提示，请在原面板右上角点 **×** 退出旧版，再点提示中的 **确定**。若正在计时，可点 **取消** 保留当前计时。再次打开相同版本会唤回现有面板。1.0.0 仅支持 PowerPoint。

**自 1.1.2 起，讲时支持 PowerPoint 受保护视图下的全屏放映和读取视图。** 保留受保护视图，直接按 F5、Shift + F5 或点状态栏的书本图标即可，无需点击「启用编辑」。仅打开文稿时，讲时保持待机。

受保护视图已在 Windows 11 单屏环境用 Microsoft PowerPoint 16.0.20625.20254 实测。此前 1.1.1 还实测了同一版本的 PowerPoint 普通放映和 WPS Office 12.1.0.30321。仓库中的 EXE 未签名。若设备的安全策略阻止运行，请保留现有保护设置。

| 场景 | 当前支持范围 |
| --- | --- |
| Microsoft PowerPoint 桌面版 | 全屏、窗口放映、读取视图。仅演讲者模式需要扩展屏和独立演讲者视图 |
| WPS 演示桌面版 | 全屏、窗口放映、阅读视图。建议选择放映画面或指定屏幕，选“仅演讲者视图”时 WPS 浮窗会隐藏 |
| 其他演示软件、网页版或无 Office 环境 | 使用手动开始、暂停和结束 |

讲时通过窗口结构识别 PowerPoint 受保护视图中的放映。其他内嵌放映需要演示软件确认放映状态。若无法识别，请改用全屏放映或手动开始。默认浮窗观众可见。本次未实测扩展屏或现场投影设备，请在演讲前用实际设备排练。

### 在另一台电脑上实测

用要测试的演示软件打开 `examples/放映测试.pptx`，在讲时里设置 1 分钟。先停留在编辑界面，确认没有提前计时。按 F5 全屏放映，等 5 秒后翻页，倒计时应继续减少。按 Esc 退出，等 3 秒后再放映，倒计时应重新开始。

用同一份文稿点状态栏的书本图标可以测试阅读视图。要单独测试窗口放映，用 `examples/窗口放映测试.pptx` 按 F5 即可。测试不同模式时请先退出上一场放映。

如果 WPS 没有按预期计时，保留讲时运行，打开 **检测屏幕 → 复制 WPS 检测结果**。建议同时记录 WPS 版本、单屏或双屏以及出错的步骤。检测摘要不含窗口标题、课件内容或完整路径，不会自动发送。

## 继续开发

在 Windows PowerShell 中运行下列命令。构建脚本使用 .NET Framework 自带的 C# 编译器，无需安装 WPS、PowerPoint、Visual Studio 或下载 NuGet 包。

```powershell
git clone https://github.com/zbenn/TalkTimer.git
Set-Location TalkTimer
.\build.ps1 -Test
.\dist\app\TalkTimer.exe
```

- 修改源码后运行 `.\build.ps1` 即可编译。请先退出正在运行的讲时，再运行新版本。
- `dist/app/TalkTimer.exe` 是本地编译结果。`portable/TalkTimer.exe` 是供直接下载的测试版，普通编译不会覆盖它。
- `.\build.ps1 -Test` 在测试进程中运行回归检查，使用本地模拟窗口和独立配置，暂时注册快捷键，截图保存在 `work/wps11/`。
- `.\build.ps1 -OfficeTest` 是可选的真实 PowerPoint 测试，需要安装桌面版 PowerPoint。它会创建临时演示文稿并占用屏幕，请保存工作、退出 PowerPoint 和讲时后在空闲时运行。

| 文件 | 修改内容 |
| --- | --- |
| [src/Windows.cs](src/Windows.cs) | Windows 窗口枚举、进程识别、PowerPoint 放映及屏幕布局 |
| [src/Wps.cs](src/Wps.cs) | WPS 全屏及内嵌放映识别、检测摘要 |
| [src/RunningShows.cs](src/RunningShows.cs) | 分别向已运行的 PowerPoint、WPS 异步查询放映状态 |
| [src/App.cs](src/App.cs) | 单实例启动、托盘唤回与版本切换提示 |
| [src/Core.cs](src/Core.cs) | 计时、换场、显示范围和屏幕坐标 |
| [src/UiText.cs](src/UiText.cs) | 中英文界面文案、状态提示和菜单 |
| [src/Panel.xaml](src/Panel.xaml) 和 [src/Panel.cs](src/Panel.cs) | 控制面板、托盘、快捷键和自动检测 |
| [src/Badge.cs](src/Badge.cs) | 透明浮窗、图标和绘制 |
| [tests/](tests/) | 自动回归、原生窗口、WPS 场景和 PowerPoint 联调 |

## 本地数据

讲时使用 Windows 窗口类型、可见状态、程序路径及屏幕位置识别放映。遇到内嵌放映或需要确认的 WPS 全屏窗口时，会向已经运行的对应软件查询放映数及可用的窗口句柄。讲时不会启动 Office、读取幻灯片正文、修改课件或联网发送数据。用户偏好保存在 `%LOCALAPPDATA%\TalkTimer\preferences.xml`。
