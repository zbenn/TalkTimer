namespace TalkTimer
{
    // Each panel owns its language selection. Changing the DataContext updates
    // existing WPF controls without replacing them or interrupting the timer.
    internal sealed class UiText
    {
        internal static readonly UiText Chinese=new UiText(false), English=new UiText(true);
        internal static UiText For(bool english) {return english?English:Chinese;}
        internal readonly bool IsEnglish;
        internal string Pick(string zh,string en) {return IsEnglish?en:zh;}

        internal readonly string[] Sizes;
        internal readonly string[] Styles;
        internal readonly string[] Anchors;
        internal readonly string[] Modes;
        internal readonly string[] ModeHints;
        internal readonly string[] KeyActions;
        UiText(bool english)
        {
            IsEnglish=english;
            Sizes=english ?
                new[] { "Small", "Medium", "Large", "XL" } :
                new[] { "小", "中", "大", "特大" };
            Styles=english ?
                new[] { "Dark", "Light", "No fill" } :
                new[] { "深色", "浅色", "无底" };
            Anchors=english ?
                new[] { "Top left", "Top center", "Top right", "Middle left", "Center", "Middle right", "Bottom left", "Bottom center", "Bottom right" } :
                new[] { "左上", "上中", "右上", "左中", "居中", "右中", "左下", "下中", "右下" };
            Modes=english ?
                new[] { "Slide show (visible to audience)", "Presenter View only (extended)", "Slide show and Presenter View", "All displays" } :
                new[] { "放映画面（观众可见）", "仅演讲者视图（扩展屏）", "放映与演讲者视图", "全部屏幕" };
            ModeHints=english ?
                new[] { "Follows the slide show. The audience can see the timer on a mirrored display.", "Requires PowerPoint Presenter View. For WPS, select Slide show or a specific display.", "Shows the timer to both the audience and the presenter.", "Shows the timer on every display, including desktops without slides." } :
                new[] { "跟随放映窗口。使用复制投影时，观众也能看到倒计时。", "仅支持 PowerPoint 独立演讲者视图。WPS 放映请改选放映画面或指定屏幕。", "同时跟随放映窗口和演讲者视图，观众也能看到倒计时。", "每块屏幕都显示倒计时，包括未放映的桌面。" };
            KeyActions=english ?
                new[] { "Start / Pause / Resume", "Next speaker", "Hide / Show timer", "Add 30 seconds", "Subtract 30 seconds" } :
                new[] { "开始 / 暂停 / 继续", "下一位，按设定时长重计", "暂隐 / 显示浮窗", "增加 30 秒", "减少 30 秒" };
        }

        // WPF bindings require public properties.
        public string WindowTitle {get {return Pick("讲时 · PPT 倒计时","TalkTimer · Slide Timer");} }
        public string Brand {get {return Pick("讲时","TalkTimer");} }
        public string Subtitle {get {return Pick("PPT 倒计时","Slide Timer");} }
        public string Version {get {return Pick("1.1.3 测试版","1.1.3 Beta");} }
        public string SwitchLanguage {get {return Pick("English","中文");} }
        public string SwitchHint {get {return Pick("Switch to English","切换到中文");} }
        public string Help {get {return Pick("快捷键与帮助","Shortcuts & Help");} }
        public string Minimize {get {return Pick("隐藏到系统托盘","Hide to system tray");} }
        public string QuitHint {get {return Pick("退出讲时并关闭浮窗","Quit TalkTimer and close the timer");} }
        public string Quit {get {return Pick("退出","Quit");} }
        public string Duration {get {return Pick("汇报时长","Talk duration");} }
        public string MinutesHint {get {return Pick("分钟，0 至 599","Minutes, 0–599");} }
        public string Minutes {get {return Pick("分钟","Minutes");} }
        public string MinuteUnit {get {return Pick("分","min");} }
        public string SecondsHint {get {return Pick("秒，0 至 59","Seconds, 0–59");} }
        public string Seconds {get {return Pick("秒","Seconds");} }
        public string Alerts {get {return Pick("分段提醒","Time alerts");} }
        public string Overtime {get {return Pick("到时显示超时","Show overtime");} }
        public string Remaining {get {return Pick("剩余","At");} }
        public string AlertUnit {get {return Pick("秒","s left");} }
        public string SecondUnit {get {return Pick("秒","s");} }
        public string AlertHint {get {return Pick("提前提醒，0 至 1800 秒","First alert, 0–1800 seconds remaining");} }
        public string Alert {get {return Pick("提前提醒秒数","First alert in seconds");} }
        public string UrgentHint {get {return Pick("最后提醒，设为 0 可关闭","Final alert in seconds. Set to 0 to turn off.");} }
        public string Urgent {get {return Pick("最后提醒秒数","Final alert in seconds");} }
        public string Display {get {return Pick("显示范围","Show timer on");} }
        public string InspectHint {get {return Pick("查看实时屏幕和放映状态","Check connected displays and slide shows");} }
        public string PreviewTitle {get {return Pick("浮窗预览","Timer preview");} }
        public string Drag {get {return Pick("拖动调整位置","Drag to move");} }
        public string SampleTitle {get {return Pick("年度工作汇报","Annual Report");} }
        public string SampleSubtitle {get {return Pick("ANNUAL  REPORT","YEAR IN REVIEW");} }
        public string StageHint {get {return Pick("点击或拖动，可将倒计时放在任意位置","Click or drag to position the timer");} }
        public string Size {get {return Pick("大小","Size");} }
        public string Style {get {return Pick("样式","Style");} }
        public string Opacity {get {return Pick("不透明度","Opacity");} }
        public string Auto {get {return Pick("跟随 PowerPoint / WPS 自动计时","Auto-start with PowerPoint / WPS");} }
        public string Manual {get {return Pick("手动开始","Start manually");} }
        public string Stop {get {return Pick("结束","Stop");} }
        public string Less {get {return Pick("−30 秒","−30 s");} }
        public string More {get {return Pick("+30 秒","+30 s");} }
        public string Reset {get {return Pick("下一位","Next speaker");} }
        public string ResetHint {get {return Pick("按左侧时长重新计时","Restart with the duration on the left");} }
        public string ScanTitle {get {return Pick("屏幕检测","Display check");} }
        public string ScanHint {get {return Pick("连接投影或切换显示模式后，建议试显一次。屏幕编号由 Windows 分配，可能随设备切换而改变。","Try a preview after connecting a projector or changing the display mode. Windows may reassign display numbers.");} }
        public string Rescan {get {return Pick("重新检测","Refresh");} }
        public string CopyHint {get {return Pick("仅复制窗口类型、尺寸和放映识别结果，不含文件名或课件内容。","Copies window types, sizes and detection results. File names and slide contents are excluded.");} }
        public string Done {get {return Pick("完成","Done");} }
        public string GuideTitle {get {return Pick("放映控制","Slide show controls");} }
        public string EnableKeys {get {return Pick("启用全局快捷键","Enable global shortcuts");} }
        public string KeysHint {get {return Pick("在放映中直接使用，不影响方向键、翻页笔和鼠标点击。","Use these during a talk. Slide controls work as usual.");} }
        public string DisplayGuide {get {return Pick("如果窗口放映或阅读视图未启动计时，请改用全屏放映。仅演讲者模式需要扩展屏和 PowerPoint 演讲者视图。共享单个窗口时，浮窗可能无法被捕获。","If the timer does not start in a window or Reading View, try full screen. Presenter-only mode needs an extended display and PowerPoint Presenter View. Sharing a single window may exclude the timer.");} }
        public string TrayGuide {get {return Pick("单击系统托盘图标打开面板，右键可调整计时。手动开始也可用于其他软件，未检测到放映时默认显示在主屏。","Click the tray icon to open the panel. Right-click it to adjust the timer. With other apps, start manually to show the timer on the primary display by default.");} }
        public string GuideClose {get {return Pick("知道了","Got it");} }

        // Runtime messages, menus and state changes.
        internal string HideToTray {get {return Pick("隐藏到托盘","Hide to tray");} }
        internal string HidePanel {get {return Pick("隐藏面板","Hide panel");} }
        internal string StandbyHint {get {return Pick("单击托盘图标，或再次打开讲时可返回","Click the tray icon or reopen TalkTimer to return");} }
        internal string Range {get {return Pick("时长可设为 1 秒至 599 分 59 秒，已调整。","Time adjusted to the allowed range of 0:01 to 9:59:59.");} }
        internal string AlertOrder {get {return Pick("已调整提醒时间，红色提醒不能早于黄色提醒。","Alerts adjusted. Red cannot come before yellow.");} }
        internal string SaveFailed {get {return Pick("设置未能保存，本次使用仍然有效。","Settings could not be saved. They still apply for now.");} }
        internal string Copy {get {return Pick("复制 WPS 检测结果","Copy WPS report");} }
        internal string Copied {get {return Pick("已复制检测结果","Report copied");} }
        internal string CopyFailed {get {return Pick("复制失败，点此重试","Copy failed. Retry");} }
        internal string BothApps {get {return Pick("PowerPoint 和 WPS","PowerPoint and WPS");} }
        internal string NoShow {get {return Pick("未检测到放映。","No slide show detected. ");} }
        internal string Detected {get {return Pick("已检测到 {0} 放映。","{0} slide show detected. ");} }
        internal string HiddenInfo {get {return Pick("浮窗已暂隐。","The timer is hidden.");} }
        internal string NoTarget {get {return Pick("当前没有可显示的目标。","No matching display is available.");} }
        internal string PositionInfo {get {return Pick("下方标出了当前设置对应的显示位置。","The selected displays are highlighted below.");} }
        internal string Mirrored {get {return Pick("复制输出","Mirrored");} }
        internal string Independent {get {return Pick("独立输出","Independent");} }
        internal string UnknownOutput {get {return Pick("无法核实输出方式","Display mode unknown");} }
        internal string Slide {get {return Pick("放映画面","Slide show");} }
        internal string Presenter {get {return Pick("演讲者视图","Presenter View");} }
        internal string OnDisplay {get {return Pick("显示倒计时","Show timer");} }
        internal string OffDisplay {get {return Pick("不显示","No timer");} }
        internal string Screen {get {return Pick("屏幕 ","Display ");} }
        internal string Primary {get {return Pick("主屏","Primary");} }
        internal string ScreenCount {get {return Pick("检测屏幕  ·  {0} 块  ›","Check displays ({0})  ›");} }
        internal string Disconnected {get {return Pick("指定屏幕已断开","Display disconnected");} }
        internal string MissingDisplay {get {return Pick("指定屏幕不可用，浮窗已隐藏。请重新选择屏幕。","Timer hidden. Select another display to continue.");} }
        internal string FixedDisplay {get {return Pick("固定在所选的逻辑屏幕上。重新连接或切换投影模式后，请先试显。","Stays on this display. Preview after reconnecting or changing projection modes.");} }
        internal string Paused {get {return Pick("已暂停","Paused");} }
        internal string TimeUp {get {return Pick("时间到","Time’s up");} }
        internal string Running {get {return Pick("计时中","Running");} }
        internal string Previewing {get {return Pick("正在试显","Preview");} }
        internal string Stopped {get {return Pick("本场已结束","Session ended");} }
        internal string Waiting {get {return Pick("等待放映","Waiting for slide show");} }
        internal string ManualMode {get {return Pick("手动模式","Manual mode");} }
        internal string Hidden {get {return Pick("浮窗隐藏","Timer hidden");} }
        internal string NoDisplay {get {return Pick("暂无目标屏幕","No display");} }
        internal string Resume {get {return Pick("继续","Resume");} }
        internal string Pause {get {return Pick("暂停","Pause");} }
        internal string ShowTimer {get {return Pick("显示浮窗","Show timer");} }
        internal string HideTimer {get {return Pick("暂隐浮窗","Hide timer");} }
        internal string StopPreview {get {return Pick("停止试显 {0} 秒","Stop preview ({0}s)");} }
        internal string TryPreview {get {return Pick("实屏试显 5 秒","Preview for 5s");} }
        internal string NextHint {get {return Pick("调整后点「下一位」生效","Apply with “Next speaker”");} }
        internal string EditHint {get {return Pick("点击数字可编辑","Click to edit");} }
        internal string WpsWarning {get {return Pick("WPS 请改选放映画面或指定屏幕，当前浮窗已隐藏。","For WPS, choose Slide show or a specific display.");} }
        internal string PresenterWarning {get {return Pick("未检测到独立演讲者视图，浮窗已隐藏。","Timer hidden. No separate Presenter View detected.");} }
        internal string NoOutput {get {return Pick("当前目标不可见，请检查放映窗口或显示范围。","Check the slide show window or choose another display.");} }
        internal string HiddenHint {get {return Pick("浮窗已暂时隐藏，计时状态保持不变。","Timer hidden. Timing is unchanged.");} }
        internal string WpsLive {get {return Pick("已识别 WPS 放映，退出放映后自动重置。","WPS detected. The timer resets when the show ends.");} }
        internal string OfficeLive {get {return Pick("退出放映后自动重置。下一位会从设定时长开始。","The timer resets when you exit the slide show.");} }
        internal string ManualLive {get {return Pick("手动计时独立运行，点击「结束」可停止。","Manual timer. Click Stop to end this session.");} }
        internal string StoppedHint {get {return Pick("本场已结束。下次放映将重新检测。","Session ended. Waiting for the next slide show.");} }
        internal string AutoHint {get {return Pick("支持全屏和窗口放映。放映时自动开始，退出后自动重置。","Starts with the slide show and resets when it ends.");} }
        internal string ManualHint {get {return Pick("手动开始后，可在托盘菜单中控制计时。","Start manually, then use the tray menu to control the timer.");} }
        internal string TimeLeft {get {return Pick("剩余","Time left");} }
        internal string Retry {get {return Pick("正在重试","Retrying");} }
        internal string RetryHint {get {return Pick("显示暂不可用，正在重试。","Display unavailable. Retrying. ");} }
        internal string RetryDisplays {get {return Pick("讲时 · 正在重新检测屏幕","TalkTimer · Checking displays");} }
        internal string OpenPanel {get {return Pick("打开控制面板","Open control panel");} }
        internal string Restart {get {return Pick("下一位 · 重新计时","Next speaker · Restart timer");} }
        internal string Add {get {return Pick("增加 30 秒","Add 30 seconds");} }
        internal string Subtract {get {return Pick("减少 30 秒","Subtract 30 seconds");} }
        internal string End {get {return Pick("结束本场","End session");} }
        internal string Exit {get {return Pick("退出讲时","Quit TalkTimer");} }
        internal string Unavailable {get {return Pick("不可用","Unavailable");} }
        internal string Space {get {return Pick("空格","Space");} }
        internal string KeyError {get {return Pick("部分快捷键不可用，仍可用托盘菜单控制。","Some shortcuts are unavailable. Use the tray menu.");} }
        internal string SpaceHint {get {return Pick("暂停键已改为 Ctrl + Alt + 空格，详见帮助。","Pause now uses Ctrl + Alt + Space. See Shortcuts & Help.");} }
        internal string ShiftHint {get {return Pick("部分快捷键已加 Shift，详见「快捷键与帮助」。","Some shortcuts now use Shift. See Shortcuts & Help.");} }
        internal string SwitchVersion {get {return Pick("另一个版本的讲时正在运行。\n\n要切换到 {0}，请先点原面板右上角的 × 退出，再点「确定」。\n若正在计时，请点「取消」保留原来的计时。","Another version of TalkTimer is running.\n\nTo switch to {0}, close the old panel with ×, then click OK.\nIf a timer is running, click Cancel to keep it going.");} }
        internal string SwitchTitle {get {return Pick("讲时 {0} · 版本切换","TalkTimer {0} · Switch versions");} }
        internal string StartupFailed {get {return Pick("讲时无法继续运行。请重新打开应用。","TalkTimer could not continue. Please reopen the app.");} }
    }
}
