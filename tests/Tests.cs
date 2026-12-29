using System;
using System.Linq;
using System.Text;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using System.Collections.Generic;
using R=System.Drawing.Rectangle;
using System.Threading;

namespace TalkTimer
{
    static partial class Tests
    {
        static int checks,groups;
        static void Check(bool ok,string name) {
            checks++;
            if(!ok) throw new Exception("FAIL: "+name);
        }
        static void Group(string name,Action run) {
            int before=checks;
            run();groups++;
            Console.WriteLine("[PASS] "+name+" ("+(checks-before)+" checks)");
        }
        static void Timing() {
            var o=new Options();
            var t=new Clock();
            long origin=987654321000L;
            Check(!t.Active && t.Read(0,o).Text=="10:00","idle");
            t.Start(origin,600,true);
            Check(t.Read(origin+999,o).Text=="10:00","do not lose first second");
            Check(t.Read(origin+1000,o).Text=="09:59","first second");
            Check(t.Read(origin+539999,o).Phase==Phase.Normal,"before yellow");
            Check(t.Read(origin+540000,o).Phase==Phase.Soon,"yellow");
            Check(t.Read(origin+584999,o).Phase==Phase.Soon,"before red");
            Check(t.Read(origin+585000,o).Phase==Phase.Last,"red");
            Check(t.Read(origin+599999,o).Text=="00:01","last millisecond");
            Check(t.Read(origin+600000,o).Text=="00:00" && t.Read(origin+600000,o).Phase==Phase.Over,"zero");
            Check(t.Read(origin+601000,o).Text=="+00:01","overtime");
            Check(t.Read(origin+4200000,o).Text=="+1:00:00","long overtime");
            o.Overtime=false;
            Check(t.Read(origin+90199999,o).Text=="00:00","hold zero");
            t.Pause(origin+605000);t.Adjust(origin+700000,30);
            Check(t.Paused && t.Remaining(origin+9876543)==30000,"grant fresh time when over");
            t.Adjust(origin+9876543,-30);
            Check(t.Read(origin+9876543,o).Text=="00:00","less while paused");
            t.Start(origin,35999,false);
            Check(t.Read(origin,o).Text=="9:59:59" && !t.Paused && !t.Linked,"long duration");
            t.Adjust(origin,30);Check(t.Remaining(origin)==35999000,"upper bound");
            t.Pause(origin+531);
            Check(t.Remaining(origin+86400000)==35998469,"pause retains fractions");
            t.Pause(origin+86400000);
            Check(t.Remaining(origin+86400469)==35998000,"resume retains fractions");
            t.Start(0,120,true);
            t.Adjust(10000,30);
            Check(t.Total==150 && t.Remaining(10000)==140000,"added time included in total");
            t.Adjust(10000,-30);
            Check(t.Total==120 && t.Remaining(10000)==110000 && Math.Abs(t.Read(10000,o).Ratio-110.0/120)<1e-6,"symmetric ring after time edit");
            t.Hidden=true;
            Check(t.Read(92200,o).Text=="00:28","hide does not pause");
            t.Stop();Check(!t.Active && !t.Hidden && !t.Linked,"clean stop");
            t.Start(origin,3600,true);
            for(int i=0;i<=3600000;i+=3111) {
                Check(t.Remaining(origin+i)==3600000-i,"one hour with coarse scheduling");
            }
            t.Adjust(origin+3599000,30);
            Check(t.Read(origin+3599000,o).Text=="00:31","live adjustment");
            t.Adjust(origin+3599000,-500);
            Check(t.Remaining(origin+3599000)==0,"subtract saturates");
            o.Alert=o.Urgent=0;
            Check(new Reading(1,1,false,o).Phase==Phase.Normal,"disable warnings");
        }
        static Surface S(int id,R rect,bool presenter=false,bool visible=true)
        {return new Surface((IntPtr)id,rect,presenter,visible);}
        static void Sessions() {
            var s=new Session();var t=s.Timer;var o=new Options();
            var none=new List<Surface>();
            var a=new List<Surface>{S(1,new R(0,0,1200,720))};
            var b=new List<Surface>{S(2,new R(-1920,0,1920,1080))};
            Check(!s.Update(0,none,o) && !t.Active,"wait");
            Check(s.Update(10,a,o) && t.Linked,"automatic");
            Check(!s.Update(251,a,o) && t.Remaining(251)==599759,"no duplicate start");
            s.Update(300,none,o);
            Check(s.WaitingForReturn && t.Active,"grace");
            s.Update(1300,a,o);
            Check(!s.WaitingForReturn && t.Remaining(1300)==598710,"transient recovery");
            s.Update(1320,none,o);s.Update(2719,none,o);
            Check(t.Active,"delayed close");
            s.Update(2720,none,o);Check(!t.Active && !s.Present,"reset");
            Check(s.Update(2800,b,o),"next speaker");
            s.Stop();s.Update(3000,b,o);Check(!t.Active && s.Blocked,"manual stop suppresses restart");
            Check(s.Update(3050,a,o),"rapid next deck");
            s.Update(4000,none,o);Check(s.Update(4100,b,o),"distinct rapid restart");
            s.TopologyChanged(4500);
            s.Update(4600,none,o);s.Update(7500,none,o);s.Update(8800,a,o);
            Check(t.Linked && t.Remaining(8800)==595300,"projector reconnect preserved");
            var mixed=new List<Surface>{a[0],b[0]};
            Check(!s.Update(9600,mixed,o) && !s.Update(10000,b,o),"presenter change");
            s.Update(10100,none,o);s.Update(11500,none,o);
            o.Auto=false;Check(!s.Update(12000,a,o) && !t.Active,"auto disabled");
            s.Start(12300,o);Check(t.Linked,"explicit start during show");
            s.Update(13000,none,o);s.Update(14500,none,o);
            Check(!t.Active,"linked stop despite manual start");
            s.Start(15100,o);s.Update(15500,a,o);s.Update(17200,none,o);s.Update(19300,none,o);
            Check(t.Active && !t.Linked && t.Remaining(19300)==595800,"standalone independent");
        }
        static void Routes() {
            var p=new Display("A",new R(0,0,3840,2160),true,true);
            var q=new Display("B",new R(-2400,-894,2400,3840),false,true);
            var z=new Display("C",new R(200,-1080,1920,1080),false,true);
            var all=new[]{q,p,z};
            var o=new Options();
            var v=new List<Surface>{S(1,q.Area),S(2,p.Area,true)};
            Func<List<R>> resolve=()=>Routing.Resolve(o,all,v,true);
            Check(resolve().Single()==q.Area,"audience on secondary");
            o.Output=Target.Presenter;Check(resolve().Single()==p.Area,"presenter");
            v[0].Area=p.Area;v[1].Area=q.Area;
            Check(resolve().Single()==q.Area,"reversed monitors");
            q.Independent=false;Check(resolve().Count==0,"cloned or unknown source");
            q.Independent=true;
            Check(Routing.Resolve(o,new[]{q},v,true).Count==0,"single screen privacy");
            v[0].Area=q.Area;Check(resolve().Count==0,"same surface privacy");
            v[0].Area=new R(-80,120,820,490);Check(resolve().Count==0,"overlapping windows privacy");
            v[0].Area=p.Area;v[1].Visible=false;Check(resolve().Count==0,"invisible presenter");
            v[1].Visible=true;v[0].Visible=false;Check(resolve().Count==0,"missing audience");
            v[0].Visible=true;o.Output=Target.Both;
            Check(resolve().SequenceEqual(new[]{p.Area,q.Area}),"both");
            o.Output=Target.All;Check(resolve().Count==3,"all outputs");
            o.Output=Target.Device;o.Device="C";Check(resolve().Single()==z.Area,"specific monitor");
            Check(Routing.Resolve(o,new[]{p,q},v,true).Count==0,"unplug without rerouting");
            o.Output=Target.Slide;v[0].Area=new R(-180,100,950,500);
            Check(resolve().Single()==new R(0,100,770,500),"span chooses largest intersection");
            v[0].Area=new R(9000,9000,1200,800);Check(resolve().Count==0,"off-screen");
            v.Clear();Check(resolve().Count==0,"no flash on exit");
            Check(Routing.Resolve(o,all,v,false).Single()==p.Area,"manual fallback to primary");
            o.Output=Target.Presenter;Check(Routing.Resolve(o,all,v,false).Count==0,"manual privacy");
            o.Output=Target.Slide;
            Check(Routing.Resolve(o,new Display[0],v,false).Count==0,"display switch empty");
            v.Add(S(3,p.Area));v.Add(S(4,p.Area));
            Check(resolve().Count==1,"deduplicate same area");
            var mirror=new Display("A",p.Area,true,false){Mirrored=true};
            Check(Routing.Resolve(o,new[]{mirror},v,true).Count==1,"single-desktop clone");
        }
        static void Geometry() {
            var o=new Options();
            var random=new Random(2412);
            for(int i=0;i<12000;i++) {
                var rect=new R(random.Next(-7680,7680),random.Next(-4320,4320),random.Next(100,8193),random.Next(55,4321));
                o.X=random.NextDouble();o.Y=random.NextDouble();o.Size=i%4;
                string value=new[]{"00:00","+00:01","9:59:59","+999:59:59"}[i/4%4];
                var r=Routing.Place(rect,o,value);
                Check(rect.Contains(r) && r.Width>0 && r.Height>0,"randomized containment "+i);
            }
            var area=new R(-2400,-894,2400,3840);
            for(int n=0;n<9;n++) {
                o.X=n%3*.5;o.Y=n/3*.5;
                var b=Routing.Place(area,o,"05:00");
                Check(area.Contains(b) && (o.X!=1 || b.Right<area.Right) && (o.Y!=0 || b.Top>area.Top),"nine presets");
            }
        }
        static void Settings() {
            string path=Path.GetFullPath("work/PrefsTest-"+Guid.NewGuid().ToString("N")+".xml");
            try {
                var o=Options.Read(path);Check(o.Auto && o.Duration==600,"missing settings");
                o.Duration=98;o.Style=Skin.Paper;o.Output=Target.Presenter;o.X=.357;
                Check(o.Write(path),"save new");o=Options.Read(path);
                Check(o.Duration==98 && o.Style==Skin.Paper && o.Output==Target.Presenter && o.X==.357,"round trip");
                o.Urgent=9999;o.X=double.NaN;o.Y=-4;o.Size=10;o.Opacity=0;o.Duration=-4;
                Check(o.Write(path),"atomic overwrite");o=Options.Read(path);
                Check(o.Urgent==60 && o.X==0 && o.Y==0 && o.Size==3 && o.Opacity==40 && o.Duration==1,"bound invalid values");
                File.WriteAllText(path,"<Options><broken/>");Check(Options.Read(path).Duration==600,"corrupt XML");
                File.WriteAllText(path,"<!DOCTYPE Options><Options><Duration>5</Duration></Options>");
                Check(Options.Read(path).Duration==600,"DTD refused");
                Check(!o.Write(Path.Combine(path,"invalid.xml")),"unwritable preferences");
            } finally {if(File.Exists(path)) File.Delete(path);}
        }
        static void Capture(Panel panel,string file)
        {
            panel.Window.UpdateLayout();
            var d=(FrameworkElement)panel.Window.Content;
            var b=new RenderTargetBitmap((int)d.ActualWidth*2,(int)d.ActualHeight*2,192,192,PixelFormats.Pbgra32);
            b.Render(d);
            var e=new PngBitmapEncoder();
            e.Frames.Add(BitmapFrame.Create(b));
            using(var f=File.Create("work/wps11/"+file+".png")) e.Save(f);
        }
        static void Press(Panel p,string id) {p.Get<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
        static void Interface() {
            
            using(var panel=new Panel("work/empty-test-prefs.xml",true)) {
                panel.Window.Show();panel.Poll();
                Capture(panel,"idle");
                Check(panel.Get<Canvas>("Stage").ActualWidth>320,"preview stage");
                Press(panel,"Inspect");Capture(panel,"diagnosis");
                Check(panel.Get<StackPanel>("ScreenList").Children.Count==panel.Displays.Length,"diagnostics");
                Press(panel,"ScanClose");
                Press(panel,"Preview");
                Check(!panel.Session.Timer.Active && panel.Get<Button>("Preview").Content.ToString().Contains("停止"),"preview independent");
                Press(panel,"Preview");
                panel.Get<TextBox>("Minutes").Text="0";panel.Get<TextBox>("Seconds").Text="77";panel.Commit();
                Check(panel.O.Duration==77 && panel.Get<TextBox>("Seconds").Text=="17","normalize seconds");
                Press(panel,"Manual");Capture(panel,"active");
                Press(panel,"Pause");Check(panel.Session.Timer.Paused,"pause click");
                Press(panel,"More");Check(panel.Session.Timer.Remaining(Desktop.GetTickCount64())>105000,"time increase");
                Press(panel,"Less");Check(panel.Session.Timer.Remaining(Desktop.GetTickCount64())<=77000,"time decrease");
                Press(panel,"Preview");Check(panel.Session.Timer.Hidden,"hide badge");
                Press(panel,"Preview");Check(!panel.Session.Timer.Hidden,"reveal badge");
                var presets=panel.Get<UniformGrid>("Presets");
                ((Button)presets.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(panel.O.Duration==180 && panel.Session.Timer.Total==77,"next duration staged");
                Press(panel,"Reset");Check(panel.Session.Timer.Total==180 && !panel.Session.Timer.Paused,"restart");
                Press(panel,"Stop");Check(!panel.Session.Timer.Active,"stop click");
                Press(panel,"Help");Capture(panel,"guide");Press(panel,"GuideClose");
                panel.Choose(Target.Presenter,"");
                Press(panel,"Preview");
                Check(panel.Get<TextBlock>("State").Text.Contains("暂无") || panel.Views.Count>0,"strict preview when missing");
                panel.Window.Close();
            }

        }
        static double Gap(FrameworkElement left,FrameworkElement right)
        {
            return -left.TranslatePoint(new Point(left.ActualWidth,0),right).X;
        }
        static void LanguageSwitch()
        {
            string path=Path.GetFullPath("work/locale-"+Guid.NewGuid().ToString("N")+".xml");
            try {
                // A configuration written before 1.1.3 has no language element.
                File.WriteAllText(path,"<Options><Duration>600</Duration><Keys>false</Keys></Options>");
                using(var p=new Panel(path,true)) {
                    p.Scan=()=>new List<Surface>();
                    p.Window.Show();p.Poll();
                    var button=p.Get<Button>("LanguageSwitch");
                    var timer=p.Session.Timer;
                    Check(!p.O.English && p.Window.Title.Contains("讲时") && button.IsVisible,"old preferences default to Chinese");
                    Check(System.Windows.Automation.AutomationProperties.GetName(button)=="English","discoverable English button");
                    Press(p,"LanguageSwitch");Capture(p,"idle-en");
                    Check(p.O.English && p.Window.Title=="TalkTimer · Slide Timer","live English window title");
                    Check(Gap(p.Get<TextBlock>("VersionLabel"),p.Get<Border>("StateBg"))>=8,"English title fits");
                    Check(Gap(p.Get<Border>("StateBg"),button)>=5 && Gap(button,p.Get<Button>("Help"))>=2,"language button fits");
                    Check(System.Windows.Automation.AutomationProperties.GetName(button)=="中文","discoverable Chinese button");
                    Check(p.Get<TextBlock>("State").Text==UiText.English.Waiting && !timer.Active,"idle stays idle");
                    Check(p.Get<CheckBox>("Auto").Content.ToString().Contains("Auto-start"),"English auto switch");
                    Check(p.Get<TextBox>("Minutes").ToolTip.ToString().StartsWith("Minutes"),"localized field hint");
                    var presets=p.Get<UniformGrid>("Presets");
                    Check(presets.Children.Count==6 && ((Button)presets.Children[3]).Content.ToString()=="10 min","English presets");
                    var anchors=p.Get<UniformGrid>("Anchors");
                    Check(((Button)anchors.Children[2]).ToolTip.ToString()=="Top right","English position hints");
                    Press(p,"Help");Capture(p,"guide-en");
                    Check(p.Get<Button>("GuideClose").Content.ToString()=="Got it","English guide");
                    Check(((TextBlock)((Grid)p.Get<StackPanel>("Shortcuts").Children[0]).Children[0]).Text.Contains("Resume"),"English shortcuts");
                    Press(p,"GuideClose");
                    Press(p,"Inspect");Capture(p,"diagnosis-en");
                    Check(p.Get<TextBlock>("ScanStatus").Text.StartsWith("No slide show") &&
                        p.Get<Button>("CopyWps").Content.ToString()=="Copy WPS report","English diagnostics");
                    Press(p,"ScanClose");
                    p.Choose(Target.Device,p.Displays[0].Name);
                    Check(p.Get<TextBlock>("OutputLabel").Text.StartsWith("Display "),"display localized");
                    foreach(Target target in new[]{Target.Slide,Target.Presenter,Target.Both,Target.All}) {
                        p.Choose(target,"");
                        var label=p.Get<TextBlock>("OutputLabel");
                        p.Window.UpdateLayout();
                        var measure=new TextBlock {Text=label.Text, FontSize=label.FontSize, FontFamily=label.FontFamily};
                        measure.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
                        Check(label.Text==UiText.English.Modes[(int)target] && measure.DesiredSize.Width<=label.ActualWidth,
                            "English output label fits "+target);
                    }
                    p.Choose(Target.Device,p.Displays[0].Name);
                    Press(p,"Preview"); Press(p,"LanguageSwitch");
                    Check(p.Get<Button>("Preview").Content.ToString().StartsWith("停止") && !timer.Active,"switch during preview");
                    Check(p.Get<TextBlock>("OutputLabel").Text.StartsWith("屏幕 ") && p.O.Device==p.Displays[0].Name,"display identity preserved");
                    Press(p,"Preview");p.Choose(Target.Slide,"");
                    Press(p,"Manual"); Press(p,"More"); Press(p,"Pause");
                    var remaining=timer.Remaining(Desktop.GetTickCount64());
                    var total=timer.Total;
                    Press(p,"LanguageSwitch");Capture(p,"active-en");
                    Check(Gap(p.Get<TextBlock>("Foot"),p.Get<StackPanel>("Live"))>=3,"English timer controls fit");
                    Check(timer.Active && timer.Paused && remaining==timer.Remaining(Desktop.GetTickCount64()) &&
                        timer.Total==total && total==630,"paused time and adjustment unchanged");
                    Check(p.Get<Button>("Pause").Content.ToString()=="Resume" && p.Get<TextBlock>("State").Text.StartsWith("Paused"),"English paused controls");
                    Press(p,"Preview");Press(p,"LanguageSwitch");
                    Check(timer.Hidden && timer.Paused && p.Get<Button>("Preview").Content.ToString()=="显示浮窗","hidden timer preserved");
                    Press(p,"Preview");Press(p,"Pause");
                    for(int i=0;i<5;i++) Press(p,"LanguageSwitch");
                    Pump(100);p.Poll();
                    Check(!timer.Hidden && !timer.Paused && timer.Remaining(Desktop.GetTickCount64())<remaining && timer.Total==total,"running timer advances");
                    Check(presets.Children.Count==6 && anchors.Children.Count==9 && p.O.Duration==600,"no duplicate controls");
                    ((Button)presets.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(p.O.Duration==180 && timer.Total==total,"duration changes still staged");
                    Press(p,"Reset");Check(timer.Total==180,"next speaker uses staged duration");
                    Press(p,"Stop");
                    p.Get<TextBox>("Minutes").Text="599";p.Get<TextBox>("Seconds").Text="59";p.Commit();
                    Press(p,"Manual");Press(p,"Pause");Press(p,"Preview");Capture(p,"long-en");
                    Check(timer.Total==35999 && Gap(p.Get<TextBlock>("VersionLabel"),p.Get<Border>("StateBg"))>=8,
                        "long hidden English timer fits header");
                    Press(p,"Stop");
                    p.Get<TextBox>("Minutes").Text="0";p.Get<TextBox>("Seconds").Text="0";p.Commit();
                    Check(p.Get<TextBlock>("Foot").Text.Contains("Time adjusted"),"English notice");
                    Press(p,"LanguageSwitch");
                    Check(p.Get<TextBlock>("Foot").Text.Contains("已调整"),"existing notice translated");
                    p.Window.Close();
                }

                // Use a real tray and a disposable preference file, never the user's file.
                using(var p=new Panel(path,false)) {
                    p.Scan=()=>new List<Surface>();p.Run();
                    Press(p,"LanguageSwitch");
                    Check(p.TrayText.StartsWith("TalkTimer") && p.TrayItem(0)=="Open control panel" &&
                        p.TrayItem(2)=="Start manually" && p.TrayItem(9)=="Quit TalkTimer","English tray");
                    Press(p,"Standby");
                    Check(Options.Read(path).English && !p.Window.IsVisible,"language saved on hide");
                    p.Window.Close();
                }
                using(var p=new Panel(path,false)) {
                    p.Scan=()=>new List<Surface>();p.Run();
                    Check(p.O.English && p.Window.Title.StartsWith("TalkTimer") && !p.O.Keys && p.O.Duration==600,"language and preferences restored");
                    Press(p,"Manual");Press(p,"Pause");
                    Check(p.TrayItem(2)=="Resume" && p.TrayText.Contains("Pause"),"English paused tray");
                    Press(p,"LanguageSwitch");
                    Check(p.TrayItem(2)=="继续" && p.TrayText.StartsWith("讲时") && p.Session.Timer.Paused,"Chinese paused tray");
                    p.Window.Close();
                }
                Check(!Options.Read(path).English && !Options.Read(path).Keys,"save on immediate close");
            } finally {if(File.Exists(path)) File.Delete(path);}
        }
        static void Versions()
        {
            string scope=@"Local\TalkTimer.Test."+Guid.NewGuid().ToString("N");
            int starts=0;
            Action<EventWaitHandle> unexpected=s=>{throw new Exception("duplicate timer");};
            using(var legacy=new Mutex(true,scope+".1"))
            using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,scope+".Activate")) {
                Check(!Program.RunOrActivate(scope,"1.1.1",unexpected),"detect unversioned legacy tray instance");
                Check(signal.WaitOne(0),"reveal legacy panel without closing it");
            }
            Check(Program.RunOrActivate(scope,"1.1.1",signal=>{
                starts++;
                Check(Program.RunOrActivate(scope,"1.1.1",unexpected) && signal.WaitOne(0),"same version reveals existing instance");
                Check(!Program.RunOrActivate(scope,"1.1.2",unexpected) && signal.WaitOne(0),"different version requires explicit switch");
            }) && starts==1,"retry launches after legacy exit");
            Check(Program.RunOrActivate(scope,"1.1.2",s=>starts++) && starts==2,"marker released after exit");
        }
        [STAThread]
        static int Main()
        {
            Console.OutputEncoding=new UTF8Encoding(false);
            try{
                Group("Timing and thresholds",Timing);Group("Show lifecycle",Sessions);
                Group("Monitor selection and privacy",Routes);Group("Coordinates",Geometry);
                Group("Settings",Settings);Group("Native popup and slide-window fixtures",Native);
                Group("Single instance and version switch",Versions);
                Group("PowerPoint windowed shows and Reading View",PowerPointReading);
                Group("PowerPoint Protected View",PowerPointProtectedView);
                Group("WPS selection and ambiguous windows",WpsRules);
                Group("WPS native windows",WpsNative);
                Group("WPS windowed shows and Reading View",WpsEmbedded);
                Group("Layered window stress",Endurance);
                var app=new Application();app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
                Group("WPF control panel",Interface);
                Group("Chinese and English interface, timer and preferences",LanguageSwitch);
                Group("WPS integration in WPF",WpsPanel);
                Group("Live dispatcher, tray, hotkeys and automatic sessions",LoopTest);
                app.Shutdown();
                Console.WriteLine("PASS: "+groups+" suites, "+checks+" assertions");
                return 0;
            }catch(Exception ex){ Console.Error.WriteLine(ex.ToString());return 1;}
        }
    }
}
