using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using System.Reflection;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
using R=System.Drawing.Rectangle;

namespace TalkTimer
{
    internal sealed class Panel : IDisposable
    {
        public readonly Window Window;
        internal readonly Options O;
        internal readonly Session Session=new Session();
        Clock Timer {get{return Session.Timer;}}
        internal Display[] Displays=new Display[0];
        internal List<Surface> Views=new List<Surface>();
        internal readonly WpsDetector Wps=new WpsDetector();
        readonly RunningShows powerPoint=RunningShows.ForPowerPoint();
        internal Func<List<Surface>> Scan;
        readonly Overlays overlays=new Overlays();
        readonly DispatcherTimer ticker=new DispatcherTimer(DispatcherPriority.Normal);
        readonly DispatcherTimer saveDelay=new DispatcherTimer();
        readonly string path;
        readonly bool testing;
        long previewUntil, messageUntil, refreshAt;
        bool ready, dirty, closed, dragging, fault, missing, changedDisplay;
        string lastSample="", notice="", lastMenu="", lastState="";
        Forms.NotifyIcon tray;
        Forms.ContextMenuStrip menu;
        System.Drawing.Icon icon;
        IntPtr hwnd;
        HwndSource source;
        readonly List<int> registered=new List<int>();
        readonly HashSet<int> shifted=new HashSet<int>();
        internal readonly int[] KeyErrors=new int[5];
        internal bool PauseUsesSpace {get;private set;}
        internal bool HasKey(int index) {return registered.Contains(index);}
        internal bool UsesShift(int index) {return shifted.Contains(index);}
        internal T Get<T>(string id) where T:class {return (T)Window.FindName(id);}
        Button B(string id) {return Get<Button>(id);}
        TextBlock Txt(string id) {return Get<TextBlock>(id);}
        TextBox Box(string id) {return Get<TextBox>(id);}
        CheckBox Check(string id) {return Get<CheckBox>(id);}
        void Click(string name,Action action) {B(name).Click+=delegate { action(); };}
        static long Now {get{return Desktop.GetTickCount64();}}
        static Brush ColorOf(string s) {
            var c=new SolidColorBrush((Color)ColorConverter.ConvertFromString(s)); c.Freeze(); return c;
        }
        static readonly Brush Green=ColorOf("#007862"), Mid=ColorOf("#DBF2EB"), Ink=ColorOf("#213F4B"),
           Gray=ColorOf("#F2F5F6"), Line=ColorOf("#A2D6C8"), Pale=ColorOf("#B0BFC3"),
           Yellow=ColorOf("#AB5500"), SoftYellow=ColorOf("#FFEFDB");

        internal Panel(string config, bool test)
        {
            path=config; testing=test; O=Options.Read(config);
            Scan=()=>Desktop.Scan(null,Wps,Displays,powerPoint);
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Panel.xaml"))
                Window=(Window)XamlReader.Load(stream);
            using(var b=Art.Logo(128)) { Window.Icon=Art.Source(b);Get<Image>("Logo").Source=Window.Icon; }
            Window.Width=Math.Min(862,SystemParameters.WorkArea.Width-14);
            Window.Height=Math.Min(648,SystemParameters.WorkArea.Height-14);
            Window.SourceInitialized+=delegate {
                hwnd=new WindowInteropHelper(Window).Handle;
                source=HwndSource.FromHwnd(hwnd); source.AddHook(Hook);
                SetKeys();
            };
            Window.StateChanged+=delegate {
                if(Window.WindowState==WindowState.Minimized) { Window.Hide(); Window.WindowState=WindowState.Normal; }
            };
            Window.Closed+=delegate {Dispose();};
            Window.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.Escape) {
                    if(Get<Grid>("Guide").IsVisible) Guide(false); else if(Get<Grid>("Diagnostics").IsVisible) Diagnostics(false); else if(previewUntil>0) {previewUntil=0;Redraw();}
                    else Hide();
                    e.Handled=true;
                }
                else if(e.Key==Key.Enter && e.OriginalSource is TextBox) {
                    Commit();Keyboard.ClearFocus();e.Handled=true;
                }
            };
            Get<Grid>("TitleBar").MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                if(e.LeftButton==MouseButtonState.Pressed) Window.DragMove();
            };
            Window.PreviewMouseDown+=delegate(object sender,MouseButtonEventArgs e) {
                if(Keyboard.FocusedElement is TextBox && !(e.OriginalSource is TextBox)) {
                    var d=e.OriginalSource as DependencyObject;
                    while(d is Visual && !(d is TextBox)) d=VisualTreeHelper.GetParent(d);
                    if(!(d is TextBox)) { Commit();Keyboard.ClearFocus(); }
                }
            };
            SetNumbers();
            foreach(string id in new[]{"Minutes","Seconds","Alert","Urgent"}) {
                var box=Box(id);
                InputMethod.SetIsInputMethodEnabled(box,false);
                box.GotKeyboardFocus+=delegate {box.Dispatcher.BeginInvoke((Action)box.SelectAll);};
                box.PreviewTextInput+=delegate(object sender,TextCompositionEventArgs e) {
                    e.Handled=!Regex.IsMatch(e.Text,@"^[0-9]+$");
                };
                DataObject.AddPastingHandler(box,delegate(object sender,DataObjectPastingEventArgs e) {
                    var v=e.DataObject.GetData(typeof(string)) as string;
                    if(String.IsNullOrEmpty(v) || !Regex.IsMatch(v,@"^[0-9]+$")) e.CancelCommand();
                });
                box.LostKeyboardFocus+=delegate {Commit();};
            }
            SetGroup("Presets",new[]{"3 分","5 分","8 分","10 分","15 分","20 分"},delegate(int i) {
                O.Duration=Presets[i]*60;SetNumbers();Change();
            });
            SetGroup("Sizes",new[]{"小","中","大","特大"},delegate(int i){O.Size=i;Change();});
            SetGroup("Styles",new[]{"深色","浅色","无底"},delegate(int i){O.Style=(Skin)i;Change();});
            SetGroup("Anchors",new[]{"左上","上中","右上","左中","居中","右中","左下","下中","右下"},delegate(int i){
                O.X=(i%3)*.5; O.Y=(i/3)*.5; Change();
            });
            var canvas=Get<Canvas>("Stage");
            canvas.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
                dragging=true;canvas.CaptureMouse();MoveSample(e.GetPosition(canvas));
            };
            canvas.MouseMove+=delegate(object sender,MouseEventArgs e){
                if(dragging && e.LeftButton==MouseButtonState.Pressed) MoveSample(e.GetPosition(canvas));
            };
            canvas.MouseLeftButtonUp+=delegate {dragging=false;canvas.ReleaseMouseCapture();};
            canvas.LostMouseCapture+=delegate { dragging=false; };
            canvas.SizeChanged+=delegate{lastSample="";Redraw();};
            var slider=Get<Slider>("Opacity");
            slider.Value=O.Opacity;slider.ValueChanged+=delegate {O.Opacity=(int)slider.Value;Change();};
            Check("Overtime").IsChecked=O.Overtime;
            Check("Overtime").Click+=delegate {O.Overtime=Check("Overtime").IsChecked==true;Change();};
            Check("Auto").IsChecked=O.Auto;
            Check("Auto").Click+=delegate {O.Auto=Check("Auto").IsChecked==true;Change();};
            Check("Keys").IsChecked=O.Keys;
            Check("Keys").Click+=delegate {O.Keys=Check("Keys").IsChecked==true;SetKeys();Change();};
            Click("Output",OutputMenu);
            Click("Inspect",delegate{ Diagnostics(true); });
            Click("ScanAgain",delegate{ RefreshScreens();Poll(); });
            Click("ScanClose",delegate{ Diagnostics(false); });
            Click("CopyWps",delegate{
                try {
                    Clipboard.SetText(Wps.Report);
                    B("CopyWps").Content="已复制检测结果";
                } catch(System.Runtime.InteropServices.ExternalException) {
                    B("CopyWps").Content="复制失败，点此重试";
                }
            });
            Click("Preview",Preview);
            Click("Manual",Start);
            Click("Standby",Hide);
            Click("Pause",Toggle);
            Click("Stop",Stop);
            Click("More",delegate{Adjust(30);});Click("Less",delegate{Adjust(-30);});
            Click("Reset",Start);
            Click("Hide",Hide); Click("Quit",delegate {Window.Close();});
            Click("Help",delegate{ Guide(true); }); Click("GuideClose",delegate{Guide(false);});
            Window.ContentRendered+=delegate{lastSample="";Redraw();};
            saveDelay.Interval=TimeSpan.FromMilliseconds(400);
            saveDelay.Tick+=delegate{saveDelay.Stop(); Save();};
            ticker.Tick+=delegate { Poll(); };
            if(!testing) MakeTray();
            ready=true;
            RefreshScreens();
            UpdateChoices();
            Redraw();
        }
        public void Run()
        {
            new WindowInteropHelper(Window).EnsureHandle();
            Poll();
            if(!Timer.Linked) Window.Show();
            ticker.Start();
        }
        void SetGroup(string name,string[] labels,Action<int> act)
        {
            var panel=Get<UniformGrid>(name);
            for(int i=0;i<labels.Length;i++) {
                int n=i;
                bool point=name=="Anchors";
                var b=new Button {Content=labels[i],Margin=new Thickness(name=="Presets"?3:2,0,name=="Presets"?3:2,0),
                    Height=point?23:34,Padding=new Thickness(0),FontSize=name=="Presets"?12:13 };
                if(point) {
                    b.Margin=new Thickness(1);b.ToolTip=labels[i];b.Background=Brushes.Transparent;
                    b.Content=new System.Windows.Shapes.Ellipse {Width=7,Height=7,Fill=Pale};
                }
                System.Windows.Automation.AutomationProperties.SetName(b,labels[i]);
                b.Click+=delegate {act(n);};panel.Children.Add(b);
            }
        }
        void Select(string name,int n)
        {
            int i=0;
            foreach(Button b in Get<UniformGrid>(name).Children) {
                bool selected=i++==n;
                if(name=="Anchors") {
                    var circle=(System.Windows.Shapes.Ellipse)b.Content;
                    circle.Width=circle.Height=selected?12:7; circle.Fill=selected?Green:Pale;
                } else {
                    b.Background=selected?Mid:Gray;
                    b.BorderBrush=selected?Line:Brushes.Transparent;
                    b.Foreground=selected?Green:Ink;
                    b.FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal;
                }
            }
        }
        static readonly int[] Presets={3,5,8,10,15,20};
        void UpdateChoices()
        {
            Select("Presets",O.Duration%60==0?Array.IndexOf(Presets,O.Duration/60):-1);
            Select("Sizes",O.Size); Select("Styles",(int)O.Style);
            int x=(int)Math.Round(O.X*2),y=(int)Math.Round(O.Y*2);
            Select("Anchors",Math.Abs(x*.5-O.X)<.04 && Math.Abs(y*.5-O.Y)<.04 ? y*3+x : -1);
            Txt("Percent").Text=O.Opacity+"%";
            B("Standby").Content=O.Auto ? "隐藏到托盘" : "隐藏面板";
            B("Standby").ToolTip="单击托盘图标，或再次打开讲时可返回";
            OutputText();
        }
        void SetNumbers()
        {
            Box("Minutes").Text=(O.Duration/60).ToString("00");
            Box("Seconds").Text=(O.Duration%60).ToString("00");
            Box("Alert").Text=O.Alert.ToString();Box("Urgent").Text=O.Urgent.ToString();
        }
        int Number(string id,int fallback)
        {
            int n;
            return int.TryParse(Box(id).Text,out n) ? n : fallback;
        }
        internal void Commit()
        {
            if(!ready || closed) return;
            int duration=Number("Minutes",O.Duration/60)*60+Number("Seconds",O.Duration%60);
            int alert=Number("Alert",O.Alert), urgent=Number("Urgent",O.Urgent);
            bool change=O.Duration!=duration || O.Alert!=alert || O.Urgent!=urgent;
            O.Duration=duration; O.Alert=alert; O.Urgent=urgent;
            O.Normalize();SetNumbers();
            if(O.Duration!=duration) Notify("时长可设为 1 秒至 599 分 59 秒，已调整。");
            else if(O.Alert!=alert || O.Urgent!=urgent) Notify("已调整提醒时间，红色提醒不能早于黄色提醒。");
            if(change) Change();
        }
        void Change()
        {
            if(!ready || closed) return;
            dirty=true;saveDelay.Stop();saveDelay.Start();
            UpdateChoices();Redraw();
        }
        void Save()
        {
            if(!dirty || testing) return;
            if(!O.Write(path)) Notify("设置未能保存，本次使用仍然有效。");
            else dirty=false;
        }
        void Notify(string s)
        {
            notice=s;messageUntil=Now+4200;
            Txt("Foot").Text=s;Txt("Foot").ToolTip=s;
        }
        internal void Guide(bool visible)
        {
            Get<Grid>("Guide").Visibility=visible?Visibility.Visible:Visibility.Collapsed;
            if(visible) { SetHelp(); B("GuideClose").Focus(); } else B("Help").Focus();
        }
        string lastDiagnostic;
        internal void Diagnostics(bool open)
        {
            Get<Grid>("Diagnostics").Visibility=open?Visibility.Visible:Visibility.Collapsed;
            if(open) {
                B("CopyWps").Content="复制 WPS 检测结果";
                RefreshScreens();lastDiagnostic=null;Poll();B("ScanClose").Focus();
            } else B("Inspect").Focus();
        }
        void UpdateDiagnostic()
        {
            var routes=Routing.Resolve(O,Displays,Views,Timer.Linked);
            string key=String.Join("|",Displays.Select(d=>d.Title+d.Area+d.Independent+d.Mirrored))+
                String.Join("|",Views.Select(v=>v.Area.ToString()+v.Presenter+v.Visible+v.Wps))+O.Output+O.Device+Timer.Hidden;
            if(key==lastDiagnostic) return;
            lastDiagnostic=key;
            var list=Get<StackPanel>("ScreenList");list.Children.Clear();
            string app=Views.Any(v=>v.Wps) ? (Views.Any(v=>!v.Wps)?"PowerPoint 和 WPS":"WPS") : "PowerPoint";
            Txt("ScanStatus").Text=(Views.Count==0?"未检测到放映。":"已检测到 "+app+" 放映。")+
                (Timer.Hidden?"浮窗已暂隐。":routes.Count==0?"当前没有可显示的目标。":"下方标出了当前设置对应的显示位置。");
            foreach(var d in Displays) {
                var parts=new List<string>();
                parts.Add(d.Mirrored?"复制输出":d.Independent?"独立输出":"无法核实输出方式");
                if(Views.Any(v=>!v.Presenter && v.Visible && Routing.Match(v.Area,Displays)==d)) parts.Add("放映画面");
                if(Views.Any(v=>v.Presenter && v.Visible && Routing.Match(v.Area,Displays)==d)) parts.Add("演讲者视图");
                bool on=!Timer.Hidden && routes.Any(a=>a.IntersectsWith(d.Area));
                var row=new StackPanel();
                var first=new Grid();
                first.Children.Add(new TextBlock {Text=d.Title,FontSize=14,FontWeight=FontWeights.SemiBold});
                first.Children.Add(new TextBlock {Text=on?"显示倒计时":"不显示",HorizontalAlignment=HorizontalAlignment.Right,Foreground=on?Green:Ink});
                row.Children.Add(first);
                row.Children.Add(new TextBlock {Text=String.Join("   ·   ",parts),Margin=new Thickness(0,6,0,0),Foreground=Ink,FontSize=12});
                list.Children.Add(new Border {Child=row,Padding=new Thickness(16,13,16,13),CornerRadius=new CornerRadius(9),
                    Background=on?Mid:Gray, Margin=new Thickness(0,0,0,7)});
            }
        }
        void RefreshScreens()
        {
            var next=Desktop.Screens();
            if(Displays.Length!=0 && !next.Select(d=>d.Name+d.Area+d.Independent).SequenceEqual(Displays.Select(d=>d.Name+d.Area+d.Independent)))
                Session.TopologyChanged(Now);
            Displays=next;
            changedDisplay=false;
            refreshAt=Now+5000;
            OutputText();
        }
        static readonly string[] modes={"放映画面（观众可见）","仅演讲者视图（扩展屏）","放映与演讲者视图","全部屏幕"};
        void OutputText()
        {
            var chosen=Displays.FirstOrDefault(d=>d.Name==O.Device);
            Txt("ScreenCount").Text="检测屏幕  ·  "+Displays.Length+" 块  ›";
            Txt("OutputLabel").Text=O.Output==Target.Device ? (chosen==null?"指定屏幕已断开":chosen.Title) : modes[(int)O.Output];
            Txt("OutputHint").Text=O.Output==Target.Slide ?
                "跟随放映窗口。使用复制投影时，观众也能看到倒计时。" :
                O.Output==Target.Presenter ? "仅支持 PowerPoint 独立演讲者视图。WPS 放映请改选放映画面或指定屏幕。" :
                O.Output==Target.Both ? "同时跟随放映窗口和演讲者视图，观众也能看到倒计时。" :
                O.Output==Target.All ? "每块屏幕都显示倒计时，包括未放映的桌面。" :
                (chosen==null ? "指定屏幕不可用，浮窗已隐藏。请重新选择屏幕。" :
                "固定在所选的逻辑屏幕上。重新连接或切换投影模式后，请先试显。");
        }
        internal void Choose(Target mode,string device)
        {
            O.Output=mode;O.Device=device; previewUntil=0;
            Change();
        }
        void OutputMenu()
        {
            RefreshScreens();
            var popup=new ContextMenu{PlacementTarget=B("Output"),Placement=PlacementMode.Bottom,
                MinWidth=B("Output").ActualWidth,FontFamily=Window.FontFamily,FontSize=13};
            for(int i=0;i<4;i++) {
                Target mode=(Target)i;
                var option=new MenuItem {Header=modes[i],IsChecked=mode==O.Output,Height=33};
                option.Click+=delegate {Choose(mode,"");};popup.Items.Add(option);
            }
            popup.Items.Add(new Separator());
            foreach(var d in Displays) {
                var item=new MenuItem {Header=d.Title,IsChecked=O.Output==Target.Device && O.Device==d.Name,Height=33};
                item.Click+=delegate{Choose(Target.Device,d.Name);};popup.Items.Add(item);
            }
            popup.IsOpen=true;
        }

        void MoveSample(Point p)
        {
            var stage=Get<Canvas>("Stage"); var badge=Get<Image>("Sample");
            double w=stage.ActualWidth-badge.Width-12,h=stage.ActualHeight-badge.Height-12;
            if(w<=0 || h<=0) return;
            O.X=Options.Fraction((p.X-6-badge.Width/2)/w);
            O.Y=Options.Fraction((p.Y-6-badge.Height/2)/h);
            Change();
        }
        void Sample(Reading r)
        {
            var stage=Get<Canvas>("Stage"); var sample=Get<Image>("Sample");
            if(stage.ActualWidth<1 || stage.ActualHeight<1) return;
            string key=r.Key+O.Size+O.Style+O.Opacity;
            if(lastSample!=key) {
                double h=new[]{19.0,24.0,30.0,37.0}[O.Size];
                double w=h*Routing.WidthRatio(r.Text);
                using(var b=Art.Draw((int)Math.Round(w*4),(int)(h*4),r,O)) sample.Source=Art.Source(b);
                sample.Opacity=O.Style==Skin.Plain ? O.Opacity*.01 : 1;
                sample.Width=w;sample.Height=h;lastSample=key;
            }
            Canvas.SetLeft(sample,6+O.X*(stage.ActualWidth-sample.Width-12));
            Canvas.SetTop(sample,6+O.Y*(stage.ActualHeight-sample.Height-12));
        }

        internal void Preview()
        {
            Commit();
            if(Timer.Active) { Timer.Hidden=!Timer.Hidden;Redraw();return; }
            RefreshScreens();
            previewUntil=previewUntil>Now ? 0 : Now+5000; Redraw();
        }
        internal void Start()
        {
            Commit();previewUntil=0;Session.Start(Now,O); Redraw();
        }
        internal void Toggle()
        {
            if(!Timer.Active) {Start();return;}
            Timer.Pause(Now); Redraw();
        }
        internal void Stop() { Session.Stop();previewUntil=0;Redraw(); }
        internal void Adjust(int seconds) {Timer.Adjust(Now,seconds);Redraw();}
        public void Reveal()
        {
            if(closed) return;
            if(hwnd!=IntPtr.Zero) Desktop.PositionPanel(hwnd,Displays,Views);
            Window.WindowState=WindowState.Normal; Window.Show();
            Desktop.PositionPanel(hwnd,Displays,Views);
            Window.Activate(); Redraw();
        }
        void Hide()
        {
            Commit(); Save(); Window.Hide();
            Get<Grid>("Guide").Visibility=Visibility.Collapsed;
            Get<Grid>("Diagnostics").Visibility=Visibility.Collapsed;
        }
        internal void Poll()
        {
            if(closed) return;
            try {
                long now=Now;
                bool reposition=changedDisplay;
                if(changedDisplay || now>=refreshAt) RefreshScreens();
                Views=Scan();
                if(reposition && Window.IsVisible) Desktop.PositionPanel(hwnd,Displays,Views);
                bool newShow=Views.Count>0 && !Session.Present;
                if(newShow) {Commit();RefreshScreens();}
                bool auto=Session.Update(now,Views,O);
                if(auto || newShow && Timer.Active) {
                    previewUntil=0;
                    if(Window.IsVisible) Hide();
                }
                Redraw();
            } catch(Exception ex) { Failed(ex); }
        }
        internal void Redraw()
        {
            if(closed || !ready) return;
            try {
                long now=Now;
                if(now>=previewUntil) previewUntil=0;
                bool preview=previewUntil!=0;
                var r=Timer.Read(now,O);
                var targets=(Timer.Active && !Timer.Hidden || preview)
                    ? Routing.Resolve(O,Displays,Views,Timer.Linked) : new List<R>();
                missing=targets.Count==0 && (Timer.Active && !Timer.Hidden || preview);
                if(changedDisplay) targets.Clear();
                overlays.Draw(targets,O,r,now);
                if(fault) { fault=false;lastState=""; }
                ticker.Interval=TimeSpan.FromMilliseconds(Timer.Active || preview || Session.WaitingForReturn ? 150 : 480);
                if(Window.IsVisible || testing) {
                    Sample(r);
                    if(Get<Grid>("Diagnostics").IsVisible) UpdateDiagnostic();
                    string state=Timer.Active ? (Timer.Paused?"已暂停":(r.Phase==Phase.Over?"时间到":"计时中"))+"  "+r.Text :
                        preview ? "正在试显" : Session.Blocked?"本场已结束":O.Auto?"等待放映":"手动模式";
                    bool warning=missing||Timer.Hidden;
                    if(warning) state=Timer.Active ? "浮窗隐藏  "+r.Text : "暂无目标屏幕";
                    if(lastState!=state) {
                        Txt("State").Text=state;
                        Txt("State").Foreground=warning?Yellow:Green;
                        Get<System.Windows.Shapes.Ellipse>("StateDot").Fill=warning?Yellow:Green;
                        Get<Border>("StateBg").Background=warning?SoftYellow:Mid;
                        lastState=state;
                    }
                    Get<StackPanel>("Ready").Visibility=Timer.Active?Visibility.Collapsed:Visibility.Visible;
                    Get<StackPanel>("Live").Visibility=Timer.Active?Visibility.Visible:Visibility.Collapsed;
                    B("Pause").Content=Timer.Paused?"继续":"暂停";
                    B("Preview").Content=Timer.Active ? (Timer.Hidden?"显示浮窗":"暂隐浮窗") :
                        preview ? "停止试显 "+((previewUntil-now+999)/1000)+" 秒" : "实屏试显 5 秒";
                    Txt("DurationHint").Text=Timer.Active?"调整后点「下一位」生效":"点击数字可编辑";
                    string foot=now<messageUntil ? notice :
                        missing ? (O.Output==Target.Presenter ? (Views.Any(v=>v.Wps)?"WPS 请改选放映画面或指定屏幕，当前浮窗已隐藏。":"未检测到独立演讲者视图，浮窗已隐藏。"):"当前目标不可见，请检查放映窗口或显示范围。") :
                        Timer.Hidden ? "浮窗已暂时隐藏，计时状态保持不变。" :
                        Timer.Active ? (Timer.Linked ? (Views.Any(v=>v.Wps)?"已识别 WPS 放映，退出放映后自动重置。":"退出放映后自动重置。下一位会从设定时长开始。") : "手动计时独立运行，点击「结束」可停止。") :
                        Session.Blocked ? "本场已结束。下次放映将重新检测。" :
                        O.Auto ? "支持全屏和窗口放映。放映时自动开始，退出后自动重置。" : "手动开始后，可在托盘菜单中控制计时。";
                    Txt("Foot").Text=foot;Txt("Foot").ToolTip=foot;
                }
                if(tray!=null) {
                    string status=Timer.Active ? (Timer.Paused?"暂停  ":"剩余  ")+r.Text+(missing||Timer.Hidden?"（浮窗隐藏）":"") : O.Auto?"等待放映":"手动模式";
                    if(r.Phase==Phase.Over && Timer.Active) status=status.Replace("剩余","到时");
                    tray.Text="讲时  ·  "+status;
                    UpdateTray();
                }
            } catch(Exception ex) { Failed(ex); }
        }
        void Failed(Exception ex)
        {
            overlays.Dispose();
            fault=true;
            if(testing) throw new InvalidOperationException("Rendering failed",ex);
            ticker.Interval=TimeSpan.FromMilliseconds(750);
            Txt("State").Text="正在重试";
            Notify("显示暂不可用，正在重试。"+ex.GetType().Name);
            if(tray!=null) tray.Text="讲时 · 正在重新检测屏幕";
        }
        void MakeTray()
        {
            icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            menu=new Forms.ContextMenuStrip();
            menu.Items.Add("打开控制面板",null,delegate{Reveal();});
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("开始",null,delegate{Toggle();});
            menu.Items.Add("下一位 · 重新计时",null,delegate{Start();});
            menu.Items.Add("增加 30 秒",null,delegate{Adjust(30);});
            menu.Items.Add("减少 30 秒",null,delegate{Adjust(-30);});
            menu.Items.Add("暂隐浮窗",null,delegate{Preview();});
            menu.Items.Add("结束本场",null,delegate{Stop();});
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("退出讲时",null,delegate{Window.Close();});
            tray=new Forms.NotifyIcon { Icon=icon, Text="讲时 · PPT 倒计时", ContextMenuStrip=menu,Visible=true };
            tray.MouseClick+=delegate(object s,Forms.MouseEventArgs e) {if(e.Button==Forms.MouseButtons.Left) Reveal();};
            UpdateTray();
        }
        void UpdateTray()
        {
            string key=""+Timer.Active+Timer.Paused+Timer.Hidden;
            if(key==lastMenu) return;
            lastMenu=key;
            menu.Items[2].Text=!Timer.Active?"手动开始":Timer.Paused?"继续":"暂停";
            for(int i=3;i<=7;i++) menu.Items[i].Enabled=Timer.Active;
            menu.Items[6].Text=Timer.Hidden?"显示浮窗":"暂隐浮窗";
        }
        static readonly int[] KeyCodes={0x50,0x52,0x48,0x21,0x22};
        static readonly string[] KeyNames={"P","R","H","Page Up","Page Down"};
        static readonly string[] KeyActions={"开始 / 暂停 / 继续","下一位，按设定时长重计","暂隐 / 显示浮窗","增加 30 秒","减少 30 秒"};
        void SetHelp()
        {
            var keys=Get<StackPanel>("Shortcuts");keys.Children.Clear();
            for(int i=0;i<KeyCodes.Length;i++) {
                var grid=new Grid {Height=34};
                grid.Children.Add(new TextBlock {Text=KeyActions[i],VerticalAlignment=VerticalAlignment.Center});
                bool used=O.Keys && !testing && !registered.Contains(i);
                grid.Children.Add(new TextBlock {Text=(used?"不可用   ":"")+"Ctrl + Alt + "+(shifted.Contains(i)?"Shift + ":"")+(i==0 && PauseUsesSpace?"空格":KeyNames[i]),VerticalAlignment=VerticalAlignment.Center,
                    HorizontalAlignment=HorizontalAlignment.Right,Foreground=used?Yellow:Green,FontWeight=FontWeights.SemiBold});
                keys.Children.Add(grid);
            }
        }
        void ClearKeys()
        {
            foreach(int i in registered) Desktop.UnregisterHotKey(hwnd,200+i);
            registered.Clear();shifted.Clear();PauseUsesSpace=false;Array.Clear(KeyErrors,0,KeyErrors.Length);
        }
        void SetKeys()
        {
            ClearKeys();
            if(O.Keys && !testing) {
                for(int i=0;i<KeyCodes.Length;i++) {
                    if(Desktop.RegisterHotKey(hwnd,200+i,0x4003,(uint)KeyCodes[i])) registered.Add(i);
                    else if(Desktop.RegisterHotKey(hwnd,200+i,0x4007,(uint)KeyCodes[i])) {
                        registered.Add(i); shifted.Add(i);
                    } else if(i==0 && Desktop.RegisterHotKey(hwnd,200,0x4003,0x20)) {
                        registered.Add(i);PauseUsesSpace=true;
                    } else KeyErrors[i]=System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                }
                if(registered.Count<KeyCodes.Length) Notify("部分快捷键不可用，仍可用托盘菜单控制。");
                else if(PauseUsesSpace) Notify("暂停键已改为 Ctrl + Alt + 空格，详见帮助。");
                else if(shifted.Count>0) Notify("部分快捷键已加 Shift，详见「快捷键与帮助」。");
            }
            SetHelp();
        }
        IntPtr Hook(IntPtr h,int message,IntPtr w,IntPtr l,ref bool handled)
        {
            if(message==0x312 && registered.Contains(w.ToInt32()-200)) {
                handled=true;
                switch(w.ToInt32()-200) {
                    case 0: Toggle();break;
                    case 1: Start();break;
                    case 2: if(Timer.Active) Preview();break;
                    case 3: Adjust(30);break;
                    case 4: Adjust(-30);break;
                }
            } else if(message==0x7e || message==0x218 || message==0x219) {
                if(message==0x7e || message==0x218) Session.TopologyChanged(Now);
                changedDisplay=true;refreshAt=0;
                if(O.Output==Target.Presenter || O.Output==Target.Device) overlays.Dispose();
            }
            return IntPtr.Zero;
        }
        public void Dispose()
        {
            if(closed) return;
            closed=true;
            ticker.Stop(); saveDelay.Stop();Save();ClearKeys();
            if(source!=null && !source.IsDisposed) source.RemoveHook(Hook);
            overlays.Dispose();
            if(tray!=null) {tray.Visible=false;tray.Dispose();menu.Dispose();icon.Dispose();}
        }
    }
}
