using System;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows.Controls;
using R=System.Drawing.Rectangle;

namespace TalkTimer
{
    static partial class Tests
    {
        static WpsWindow Candidate(Host program,R area,string cls="Qt5QWindowIcon",uint style=0x90000000u,int hwnd=31,bool visible=true,uint pid=17)
        {
            return new WpsWindow((IntPtr)hwnd,pid,program,cls,style,area,visible);
        }
        static List<Surface> Detect(WpsDetector detector,Display[] screens,long now,params WpsWindow[] windows)
        {
            return detector.Resolve(windows.ToList(),screens,now);
        }
        static bool Until(Func<bool> check)
        {
            var watch=Stopwatch.StartNew();
            while(!check()) { if(watch.ElapsedMilliseconds>2300) return false; Thread.Sleep(10); }
            return true;
        }
        sealed class FakeShowCollection
        {
            public int Count {get;set;}
            public object Show {get;set;}
            public object Item(int index) {
                if(index!=1) throw new ArgumentOutOfRangeException();
                return Show;
            }
        }

        static void WpsRules()
        {
            var a=new R(0,0,1920,1080);
            var b=new R(-2560,-140,2560,1440);
            var displays=new[]{new Display("DISPLAY1",a,true,true),new Display("DISPLAY2",b,false,true)};
            var options=new Options();
            var detector=new WpsDetector(new RunningShows(()=>ShowEvidence.Unknown));
            Check(Desktop.Classify("WpP.EXE")==Host.Wpp && Desktop.Classify("wPs.ExE")==Host.Wps,"WPS names");
            Check(Desktop.Classify("POWERPNT.exe")==Host.PowerPoint,"PowerPoint name");
            foreach(string s in new[]{"wpp.exe.exe","WPPHelper.exe","xwpp.exe","et.exe","wpspdf.exe","browser.exe",null})
                Check(Desktop.Classify(s)==Host.Other,"unrelated executable "+s);
            Check(WpsWindow.FullScreen(b,displays) && WpsWindow.FullScreen(R.Inflate(b,-2,-2),displays),"fullscreen DPI tolerance");
            Check(!WpsWindow.FullScreen(new R(0,0,1920,1040),displays),"work area is not full screen");
            Check(!WpsWindow.FullScreen(new R(210,20,1920,1080),displays),"offset window");
            Check(!WpsWindow.FullScreen(R.Union(a,b),displays),"span is not one monitor");
            Check(!WpsWindow.FullScreen(R.Empty,displays) && !WpsWindow.FullScreen(a,new Display[0]),"no usable geometry");
            Check(!WpsWindow.Frameless(0x10cf0000u) && !WpsWindow.Frameless(0x11000000u),"framed and maximized editors");
            Check(Detect(detector,displays,0,Candidate(Host.Other,a),Candidate(Host.PowerPoint,a)).Count==0,"Qt alone insufficient");
            Check(Detect(detector,displays,1,Candidate(Host.Wpp,a,visible:false)).Count==0,"do not start on minimized WPP");
            Check(Detect(detector,displays,2,Candidate(Host.Wpp,new R(0,0,1920,1040))).Count==0,"WPP editor rejected");
            Check(Detect(detector,displays,3,Candidate(Host.Wpp,a,style:0x11cf0000u)).Count==0,"maximized WPP not auto");
            Check(Detect(detector,displays,4,Candidate(Host.Wps,a)).Count==0,"WPS Writer / PDF fullscreen ignored without show confirmation");
            Check(Detect(detector,displays,5,Candidate(Host.Wpp,a,"PodiumParent")).Count==0,"never guess WPS presenter");
            foreach(var cls in new[]{"QWidget","Qt5QWindowIcon","Qt5152QWindowIcon","Qt6QWindowIcon","screenClass","wppScreenClass","NativePopup"}) {
                var v=Detect(detector,displays,10,Candidate(Host.Wpp,b,cls));
                Check(v.Count==1 && v[0].Wps && !v[0].Presenter && v[0].Visible,"WPP "+cls);
                Check(Routing.Resolve(options,displays,v,true).Single()==b,"right screen for "+cls);
                Check(Routing.Resolve(new Options{Output=Target.Presenter},displays,v,true).Count==0,"no presenter leak "+cls);
            }
            var views=Detect(detector,displays,12,Candidate(Host.Wpp,b),Candidate(Host.Wps,a,hwnd:56));
            Check(views.Count==1 && views[0].Handle==(IntPtr)31,"unified editor not promoted by WPP");
            var session=new Session();
            Check(session.Update(100,views,options) && session.Timer.Linked,"WPP starts");
            var hidden=Detect(detector,displays,13,Candidate(Host.Wpp,R.Empty,visible:false));
            Check(hidden.Count==1 && !hidden[0].Visible && !session.Update(200,hidden,options),"minimized WPP keeps session");
            Check(Routing.Resolve(options,displays,hidden,true).Count==0,"minimize hides overlay");
            Check(!session.Update(1200,Detect(detector,displays,1200,Candidate(Host.Wpp,b)),options) && session.Timer.Remaining(1200)==598900,"restore does not restart");
            Check(Detect(detector,displays,1300,Candidate(Host.Wpp,b,visible:false,pid:29)).Count==0,"handle reuse ignored");
            session.Update(1400,Detect(detector,displays,1400),options);
            session.Update(2800,Detect(detector,displays,2800),options);
            Check(!session.Timer.Active && !session.Present,"Esc resets WPS");
            Check(detector.ReportFor(UiText.English).Contains("Last full-screen") &&
                !detector.ReportFor(UiText.English).Contains("屏幕"),"translate the same recent show after exit");
            Check(detector.Report.Contains("最近一次") && detector.Report.Contains("wpp.exe"),"recent result after Esc");
            var anon=new WpsDetector();
            Detect(anon,displays,0,Candidate(Host.Wpp,b,"Qt_private_document_name"));
            Check(!anon.ReportFor(UiText.English).Contains("private_document"),"English report remains anonymous");
            Check(!anon.Report.Contains("private_document") && !anon.Report.Contains("PID"),"report excludes untrusted window strings and PID");

            var fake=new FakeShowCollection();
            var host=new {SlideShowWindows=fake};
            Check(RunningShows.ReadShow(host).Count==0,"running app with no slide show");
            fake.Count=1;fake.Show=new object();
            Check(RunningShows.ReadShow(host).Confirms((IntPtr)31,1),"count works without handle property");
            fake.Show=new {HWND=31};
            Check(RunningShows.ReadShow(host).Confirms((IntPtr)31,2),"read-only handle evidence");
            var privateScreens=new Options {Output=Target.Presenter};
            var mixed=new List<Surface>{new Surface((IntPtr)11,a,true,true),new Surface((IntPtr)12,b,false,true){Wps=true}};
            Check(Routing.Resolve(privateScreens,displays,mixed,true).Count==0,"WPS show cannot enable isolated PowerPoint presenter");
            Check(!WpsWindow.Frameless(0x91000000u),"maximized Qt popup still needs evidence");
            var proof=new ShowEvidence(1,(IntPtr)31);
            Check(proof.Confirms((IntPtr)31,2) && !proof.Confirms((IntPtr)32,1),"handle match required");
            Check(!new ShowEvidence(0,IntPtr.Zero).Confirms((IntPtr)31,1),"no show");
            Check(!new ShowEvidence(1,IntPtr.Zero).Confirms((IntPtr)31,2),"count alone cannot identify one of two screens");
            Check(!new ShowEvidence(2,IntPtr.Zero).Confirms((IntPtr)31,1),"multiple ambiguous shows");
            var fallback=new WpsDetector(new RunningShows(()=>new ShowEvidence(1,IntPtr.Zero)));
            var combined=Candidate(Host.Wps,a);
            Check(Until(()=>Detect(fallback,displays,3500,combined).Count==1),"WPS combined process with a confirmed show");
            Check(Detect(fallback,displays,3501,combined,Candidate(Host.Wps,b,hwnd:75)).Count==0,"changing targets invalidates positive evidence");
            var two=new WpsDetector(new RunningShows(()=>proof));
            Check(Until(()=>Detect(two,displays,4000,combined,Candidate(Host.Wps,b,hwnd:65)).Count==1),"WPS exact handle with two screens");
            Check(Detect(two,displays,4100,combined,Candidate(Host.Wps,b,hwnd:65)).Single().Area==a,"correct WPS monitor");
            int calls=0;
            var slow=new RunningShows(delegate{
                Interlocked.Increment(ref calls);
                Thread.Sleep(170);
                return proof;
            });
            var clock=Stopwatch.StartNew();
            for(int i=0;i<10;i++) Check(slow.Check("first",10+i).Count<0,"query does not block");
            Check(clock.ElapsedMilliseconds<155,"dispatcher not waiting for WPS response");
            slow.Check("",24);
            Thread.Sleep(240);
            Check(calls==1 && slow.Check("other",330).Count<0,"no late result after close or window change");
            Check(Until(()=>slow.Check("other",330).Count==1),"later valid response");
            Check(slow.Check("other",1800).Count<0,"old evidence expires");
        }

        static void WpsNative()
        {
            var screens=Desktop.Screens();var area=screens.Last().Area;
            var normal=new R(area.X+10,area.Y+20,area.Width/2,area.Height/2);
            string[] classes={"Qt5QWindowIcon","QWidget","NativeWppFixture","screenClass"};
            try {
                var q=Fixture(classes[0],normal,IntPtr.Zero);
                var detect=new WpsDetector();
                Func<List<Surface>> read=()=>Desktop.Scan(h=>mine.Contains(h)?Host.Wpp:Host.Other,detect,screens);
                Check(read().Count==0,"WPP windowed editor");
                MoveWindow(q,area.Left,area.Top,area.Width,area.Height,true);
                Check(!Desktop.Shows().Any(v=>v.Handle==q),"production rejects test process");
                Check(read().Single().Area==area && read().Single().Wps,"native Qt full screen");
                ShowWindow(q,7);
                Check(!read().Single().Visible,"WPS native minimized");
                ShowWindow(q,4);
                Check(read().Single().Visible,"WPS native restore");
                MoveWindow(q,normal.Left,normal.Top,normal.Width,normal.Height,true);
                Check(read().Count==0,"same handle returns to editor");
                var legacy=Fixture(classes[1],area,IntPtr.Zero);
                Check(read().Single().Handle==legacy,"legacy QWidget");
                ShowWindow(legacy,0);Check(read().Count==0,"hidden QWidget");
                var popup=Fixture(classes[2],area,IntPtr.Zero);
                Check(read().Single().Handle==popup,"native popup class");
                var ppt=Fixture(classes[3],normal,IntPtr.Zero);
                var both=Desktop.Scan(h=>h==ppt?Host.PowerPoint:mine.Contains(h)?Host.Wpp:Host.Other,detect,screens);
                Check(both.Count==2 && both.Any(x=>x.Wps && x.Handle==popup) && both.Any(x=>!x.Wps && x.Handle==ppt),"WPP and PowerPoint paths coexist");
            } finally {
                foreach(var id in mine) if(IsWindow(id)) DestroyWindow(id);
                mine.Clear();foreach(var c in classes) UnregisterClass(c,instance);
            }
        }

        static void WpsEmbedded()
        {
            var screens=Desktop.Screens();
            var frame=screens[0].Area;
            // WPS 12.1.0.30321: wps.exe owns PP12FrameClass and wpp.exe owns
            // MDIClient and its Qt canvas. The shell has a separate Qt window too.
            var viewport=new R(0,80,frame.Width,frame.Height-128);
            var expected=new R(frame.Left,frame.Top+80,viewport.Width,viewport.Height);
            string[] classes={"PP12FrameClass","MDIClient","mdiClass","Qt5QWindowIcon","Qt6QWindowIcon"};
            try {
                var root=Fixture(classes[0],frame,IntPtr.Zero);
                var client=Fixture(classes[1],viewport,root);
                var inner=new R(0,0,viewport.Width,viewport.Height);
                var document=Fixture(classes[2],inner,client);
                var shell=Fixture(classes[4],viewport,root);
                var countOnly=new ShowEvidence(1,IntPtr.Zero);
                var detector=new WpsDetector(new RunningShows(()=>countOnly));
                Func<IntPtr,Host> owner=h=>!mine.Contains(h)?Host.Other:h==root || h==shell?Host.Wps:Host.Wpp;
                Func<List<Surface>> scan=()=>Desktop.Scan(owner,detector,screens);
                Check(scan().Count==0 && detector.Report.Contains("演示编辑器"),"fullscreen editor and shell Qt child ignored");
                var canvas=Fixture(classes[3],inner,document);
                Check(!Desktop.Shows().Any(s=>s.Handle==canvas),"reject embedded canvas from non-WPS processes");
                Check(Until(()=>scan().Count==1),"one confirmed embedded WPP show without COM HWND");
                var view=scan().Single();
                Check(view.Wps && view.Visible && !view.Presenter && view.Handle==canvas,"identify the WPP child");
                Check(view.Area==expected && Routing.Resolve(new Options(),screens,scan(),true).Single()==expected,"exclude tabs and status bar");
                Check(Routing.Resolve(new Options{Output=Target.Presenter},screens,scan(),true).Count==0,"no WPS presenter fallback");
                Check(detector.Report.Contains("内嵌放映画面") && detector.Report.Contains("已匹配"),"diagnostic includes the confirmed embedded show");
                var clock=new Session();var opt=new Options();
                Check(clock.Update(0,scan(),opt) && clock.Timer.Linked,"embedded show starts");
                ShowWindow(root,7);
                var hidden=scan();
                Check(hidden.Count==1 && !hidden[0].Visible && Routing.Resolve(opt,screens,hidden,true).Count==0,"minimize hides timer");
                Check(!clock.Update(2000,hidden,opt) && clock.Timer.Active,"minimize retains time");
                ShowWindow(root,4);
                Check(Until(()=>scan().Any(v=>v.Visible)) && !clock.Update(3000,scan(),opt) &&
                    clock.Timer.Remaining(3000)==597000,"restore preserves the countdown");
                MoveWindow(canvas,0,0,inner.Width/2,inner.Height,true);
                Check(scan().Count==0,"partial Qt panel cannot trigger a show");
                MoveWindow(canvas,0,0,inner.Width,inner.Height,true);
                detector=new WpsDetector(new RunningShows(()=>new ShowEvidence(1,root)));
                Check(Until(()=>scan().Count==1),"match a COM root to its child canvas");
                ShowWindow(canvas,0);
                Check(scan().Count==0 && detector.Report.Contains("最近一次"),"ignore stale count on return to editor");
                clock.Update(3100,scan(),opt);clock.Update(4600,scan(),opt);
                Check(!clock.Timer.Active && !clock.Present,"exit clears the embedded show");
                var embedded=new WpsWindow(canvas,7,Host.Wpp,classes[3],0x56000000u,frame,true,root);
                foreach(var evidence in new[]{ShowEvidence.Unknown,new ShowEvidence(0,IntPtr.Zero),
                    new ShowEvidence(1,shell),new ShowEvidence(2,IntPtr.Zero)}) {
                    var probe=new RunningShows(()=>evidence);
                    var check=new WpsDetector(probe);
                    var signature="7."+root+"."+canvas;
                    Check(Until(()=>Object.ReferenceEquals(probe.Check(signature,100),evidence)) &&
                        Detect(check,screens,100,embedded).Count==0,"embedded canvas requires unambiguous confirmation");
                }
                var full=Candidate(Host.Wpp,frame);
                Check(Detect(detector,screens,101,embedded,full).Single().Handle==full.Handle,"prefer native fullscreen over embedded candidates");
            } finally {
                foreach(var id in mine) if(IsWindow(id)) DestroyWindow(id);
                mine.Clear();foreach(var c in classes) UnregisterClass(c,instance);
            }
        }

        static void WpsPanel()
        {
            string cls="Qt5152QWindowIcon";
            try {
                using(var p=new Panel("work/wps11/test-only.xml",true)) {
                    p.Scan=()=>Desktop.Scan(h=>mine.Contains(h)?Host.Wpp:Host.Other,p.Wps,p.Displays);
                    p.Window.Show();p.Poll();
                    Check(p.Get<CheckBox>("Auto").Content.ToString().Contains("WPS"),"switch describes both apps");
                    Check(!p.Session.Timer.Active,"idle before WPS");
                    var slide=Fixture(cls,p.Displays.Last().Area,IntPtr.Zero);
                    p.Poll();
                    Check(p.Session.Timer.Linked && !p.Window.IsVisible,"WPS automatic start and tray");
                    p.Reveal();p.Poll();
                    Check(p.Get<TextBlock>("Foot").Text.Contains("WPS"),"WPS source in footer");
                    Press(p,"Inspect");
                    Check(p.Get<TextBlock>("ScanStatus").Text.Contains("已检测到 WPS"),"screen detection knows WPS");
                    Check(p.Get<Button>("CopyWps").IsVisible && p.Wps.Report.Contains("已识别"),"WPS diagnostics");
                    Press(p,"ScanClose");var t=p.Session.Timer;
                    long before=t.Remaining(Desktop.GetTickCount64());
                    Press(p,"LanguageSwitch");Press(p,"Inspect");
                    Check(p.Get<TextBlock>("ScanStatus").Text.Contains("WPS slide show detected") &&
                        p.Wps.ReportFor(UiText.English).Contains("Detected"),"live WPS diagnostic translation");
                    Check(t.Active && t.Linked && t.Remaining(Desktop.GetTickCount64())<=before,"switch keeps linked show");
                    Press(p,"ScanClose");Press(p,"LanguageSwitch");
                    long first=t.Remaining(Desktop.GetTickCount64());
                    Pump(170);p.Poll();
                    Check(t.Remaining(Desktop.GetTickCount64())<first,"continuous countdown");
                    p.Choose(Target.Presenter,"");
                    Check(p.Get<TextBlock>("State").Text.Contains("隐藏"),"private view stays hidden");
                    p.Choose(Target.Slide,"");
                    Press(p,"Stop");p.Poll();
                    Check(!t.Active && p.Session.Blocked,"stop suppresses restart during show");
                    ShowWindow(slide,0);p.Poll();Pump(1480);p.Poll();
                    Check(!p.Session.Present && !p.Session.Blocked,"exit clears block");
                    p.O.Auto=false;ShowWindow(slide,4);p.Poll();
                    Check(!t.Active && p.Session.Present,"WPS honors auto off");
                    Press(p,"Manual");Check(t.Active && t.Linked,"manual inside WPS");
                    ShowWindow(slide,0);p.Poll();Pump(1480);p.Poll();
                    Check(!t.Active && !p.Session.Present,"manual initiated in WPS resets on exit");
                    p.Window.Close();
                }
            } finally {
                foreach(var id in mine) if(IsWindow(id)) DestroyWindow(id);
                mine.Clear();UnregisterClass(cls,instance);
            }
        }
    }
}
