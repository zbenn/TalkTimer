using System;
using System.Text;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Threading;

namespace TalkTimer
{
    // Test windows are local to this process. Production detection must reject them.
    static partial class Tests
    {
        delegate IntPtr WinProc(IntPtr h, uint m, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Wc
        {
            public uint Style;
            public WinProc Proc;
            public int ClassBytes,WindowBytes;
            public IntPtr Instance,Icon,Cursor,Background;
            public string Menu,Name;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Bounds { public int X,Y,Right,Bottom; }
        [DllImport("user32",CharSet=CharSet.Unicode,SetLastError=true)] static extern ushort RegisterClass(ref Wc c);
        [DllImport("user32",CharSet=CharSet.Unicode)] static extern bool UnregisterClass(string name,IntPtr inst);
        [DllImport("user32",CharSet=CharSet.Unicode)] static extern IntPtr DefWindowProc(IntPtr h,uint m,IntPtr w,IntPtr l);
        [DllImport("user32",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CreateWindowEx(int ex,string cls,string name,uint style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr inst,IntPtr p);
        [DllImport("user32")] static extern bool GetWindowRect(IntPtr h,out Bounds r);
        [DllImport("user32")] static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32")] static extern bool ShowWindow(IntPtr h,int command);
        [DllImport("user32")] static extern bool MoveWindow(IntPtr h,int x,int y,int w,int height,bool repaint);
        [DllImport("user32")] static extern IntPtr SetParent(IntPtr child,IntPtr parent);
        [DllImport("user32")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32")] static extern IntPtr GetActiveWindow();
        [DllImport("user32")] static extern IntPtr SetActiveWindow(IntPtr h);
        [DllImport("user32")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32")] static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int w,int h,uint flags);
        [DllImport("user32")] static extern int GetWindowLong(IntPtr h,int index);
        [DllImport("user32")] static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
        [DllImport("user32")] static extern int GetGuiResources(IntPtr h, int kind);
        [DllImport("kernel32",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string s);
        static readonly WinProc proc=DefWindowProc;
        static readonly IntPtr instance=GetModuleHandle(null);
        static readonly HashSet<IntPtr> mine=new HashSet<IntPtr>();
        static Rectangle Position(IntPtr h)
        {
            Bounds b;
            Check(GetWindowRect(h,out b),"window rect");
            return Rectangle.FromLTRB(b.X,b.Y,b.Right,b.Bottom);
        }
        static IntPtr Fixture(string cls,Rectangle r,IntPtr parent)
        {
            var c=new Wc {Name=cls,Proc=proc,Instance=instance};
            if(RegisterClass(ref c)==0) throw new Win32Exception();
            return CreateFixture(cls,r,parent);
        }
        static IntPtr CreateFixture(string cls,Rectangle r,IntPtr parent)
        {
            var h=CreateWindowEx(0x80,cls,"TalkTimer local fixture",parent==IntPtr.Zero?0x80000000u:0x40000000u,
                r.X,r.Y,r.Width,r.Height,parent,IntPtr.Zero,instance,IntPtr.Zero);
            if(h==IntPtr.Zero) throw new Win32Exception();
            mine.Add(h);ShowWindow(h,4);
            return h;
        }
        static List<Surface> Observe() {return Desktop.Scan(mine.Contains);}
        static void Native()
        {
            var screens=Desktop.Screens();
            Check(screens.Length>=1,"one screen required");
            foreach(var d in screens) Console.WriteLine("  device "+d.Name+" "+d.Area+" independent="+d.Independent);
            var opt=new Options();
            var sess=new Session();
            var primary=screens[0].Area;
            var other=screens[screens.Length-1].Area;
            var modes=new[]{"screenClass","PodiumParent","PPTFrameClass"};
            try {
                IntPtr slide=Fixture(modes[0],other,IntPtr.Zero);
                IntPtr podium=Fixture(modes[1],primary,IntPtr.Zero);
                Check(!Desktop.Shows().Any(v=>mine.Contains(v.Handle)),"wrong executable rejected");
                var views=Observe();
                Check(views.Count==2 && views.Any(v=>v.Presenter) && views.Any(v=>!v.Presenter),"two native windows detected");
                Check(views.All(v=>v.Visible),"real window visibility");
                Check(sess.Update(10,views,opt),"auto on real windows");
                Check(Routing.Resolve(opt,screens,views,true).Single()==other,"native fullscreen route");
                opt.Output=Target.Presenter;
                int count=screens.Length>1 && screens[0].Independent ? 1:0;
                var privateTargets=Routing.Resolve(opt,screens,views,true);
                Check(privateTargets.Count==count && (count==0 || privateTargets[0]==primary),"native presenter route");
                if(screens.Length>1) {
                    MoveWindow(slide,primary.X,primary.Y,primary.Width,primary.Height,true);
                    MoveWindow(podium,other.X,other.Y,other.Width,other.Height,true);
                    views=Observe();
                    Check(!sess.Update(3600,views,opt) && sess.Timer.Remaining(3600)==596410,"swap keeps time");
                    if(screens[screens.Length-1].Independent)
                        Check(Routing.Resolve(opt,screens,views,true).Single()==other,"presenter follows swap");
                    Console.WriteLine("  exchanged physical monitors including non-primary origin");
                }
                ShowWindow(podium,0);
                var frame=new Rectangle(primary.X+40,primary.Y+70,Math.Min(690,primary.Width-60),Math.Min(420,primary.Height-90));
                MoveWindow(slide,frame.X,frame.Y,frame.Width,frame.Height,true);
                views=Observe();
                Check(views.Count==1 && !views[0].Presenter && views[0].Area==frame,"windowed client geometry");
                Check(Routing.Resolve(opt,screens,views,true).Count==0,"no presenter fallback");
                opt.Output=Target.Slide;
                Check(Routing.Resolve(opt,screens,views,true).Single()==frame,"window target");
                ShowWindow(slide,7);
                views=Observe();
                Check(views.Count==1 && !views[0].Visible,"minimized retained");
                Check(!sess.Update(5100,views,opt) && sess.Timer.Active && Routing.Resolve(opt,screens,views,true).Count==0,"no overlay while minimized");
                ShowWindow(slide,4);
                Check(Observe().Single().Visible,"restored");
                SetActiveWindow(slide);
                IntPtr active=GetActiveWindow(), fg=Desktop.GetForegroundWindow(), badgeId;
                Check(active==slide,"fixture active before overlay");
                using(var badge=new Badge()) {
                    badgeId=badge.Handle;
                    var rd=sess.Timer.Read(6600,opt);
                    var pos=Routing.Place(frame,opt,rd.Text);
                    var hitPoint=new Point(pos.X+pos.Width/2,pos.Y+pos.Height/2);
                    // A separate window may already cover the test point on a busy desktop.
                    // Check the real hit target on both sides of showing the badge.
                    if(WindowFromPoint(hitPoint)!=slide)
                        SetWindowPos(slide,(IntPtr)(-1),0,0,0,0,0x0013); // no move, resize or activation
                    Check(WindowFromPoint(hitPoint)==slide,"fixture reachable before overlay");
                    badge.Put(pos,rd,opt,6600);
                    Check(IsWindowVisible(badgeId) && Position(badgeId)==pos,"native overlay position");
                    int styles=GetWindowLong(badgeId,-20);
                    const int expect=0x80000|0x20|0x8|0x80|0x08000000;
                    Check((styles&expect)==expect,"layered transparent no-activate topmost tool window");
                    Check(GetActiveWindow()==active && fg==Desktop.GetForegroundWindow(),"no focus change");
                    Check(SendMessage(badgeId,0x84,IntPtr.Zero,IntPtr.Zero)==(IntPtr)(-1),"transparent hit test");
                    Check(SendMessage(badgeId,0x21,IntPtr.Zero,IntPtr.Zero)==(IntPtr)3,"no mouse activation");
                    var target=WindowFromPoint(hitPoint);
                    Check(target==slide,"native hit test goes to slide under badge");
                    Console.WriteLine("  hit target is underlying fixture="+(target==slide)+"; foreground preserved; active-window sample="+(active!=IntPtr.Zero));
                    for(int k=0;k<2;k++) foreach(var d in screens) for(int i=0;i<9;i++) {
                        opt.X=i%3*.5;opt.Y=i/3*.5;opt.Size=i%4;
                        var rr=new Reading(k==0?59500:-102000,k==0?600:120,false,opt);
                        var rc=Routing.Place(d.Area,opt,rr.Text);
                        badge.Put(rc,rr,opt,7000+i+k*1000);
                        Check(Position(badgeId)==rc,"DPI-aware overlay placement on "+d.Name);
                        Check(d.Area.Contains(rc),"in monitor bounds");
                    }
                    Check(GetActiveWindow()==active,"move overlay keeps activation");
                }
                Check(!IsWindow(badgeId),"overlay destroyed");
                ShowWindow(slide,0);
                Check(Observe().Count==0,"exit detected");
                sess.Update(11100,Observe(),opt);
                sess.Update(12500,Observe(),opt);
                Check(!sess.Timer.Active,"linked reset");
                DestroyWindow(slide);mine.Remove(slide);UnregisterClass(modes[0],instance);
                IntPtr parent=Fixture(modes[2],frame,IntPtr.Zero);
                Check(Observe().Count==0,"editor ignored");
                var child=Fixture(modes[0],new Rectangle(11,16,400,225),parent);
                views=Observe();
                Check(views.Count==1 && views[0].Handle==child && views[0].Area==new Rectangle(frame.X+11,frame.Y+16,400,225),"embedded slide viewport found");
            } finally {
                foreach(var id in mine) if(IsWindow(id)) DestroyWindow(id);
                mine.Clear();
                foreach(string name in modes) UnregisterClass(name,instance);
            }
        }
        static void PowerPointReading()
        {
            var screens=Desktop.Screens();
            var frame=screens[0].Area;
            var viewport=new Rectangle(0,0,frame.Width,frame.Height-44);
            var expected=new Rectangle(frame.Location,viewport.Size);
            string[] classes={"PPTFrameClass","MDIClient","mdiClass","screenClass"};
            try {
                var root=Fixture(classes[0],frame,IntPtr.Zero);
                var client=Fixture(classes[1],new Rectangle(0,80,frame.Width,frame.Height-124),root);
                var slide=Fixture(classes[2],viewport,client);
                int calls=0;
                var countOnly=new RunningShows(delegate{Interlocked.Increment(ref calls);return new ShowEvidence(1,IntPtr.Zero);});
                var probe=countOnly;
                Func<IntPtr,Host> owner=h=>mine.Contains(h)?Host.PowerPoint:Host.Other;
                Func<List<Surface>> scan=()=>Desktop.Scan(owner,null,screens,probe);
                Check(scan().Count==0 && calls==0,"editor below ribbon is not an embedded show");
                MoveWindow(client,0,0,viewport.Width,viewport.Height,true);
                Check(Until(()=>scan().Any()),"single PowerPoint view confirmed by count");
                var views=scan();
                var view=views.Single();
                Check(view.Handle==slide && view.Visible && !view.Wps && !view.Presenter,"PowerPoint MDI surface identity");
                Check(view.Area==expected && Routing.Resolve(new Options(),screens,views,true).Single()==expected,"exclude status bar");
                Check(!Desktop.Shows().Any(s=>s.Handle==slide),"reject non-Office executable");
                Check(Routing.Resolve(new Options{Output=Target.Presenter},screens,views,true).Count==0,"keep presenter mode private");
                var session=new Session();var opt=new Options();
                Check(session.Update(0,views,opt) && session.Timer.Linked,"PowerPoint reading starts");
                Check(!session.Update(2300,scan(),opt) && session.Timer.Remaining(2300)==597700,"same slide viewport keeps time");
                MoveWindow(client,0,80,viewport.Width,viewport.Height,true);
                Check(scan().Count==0,"same HWND in the editor invalidates previous evidence");
                session.Update(2400,scan(),opt);
                session.Update(3900,scan(),opt);
                Check(!session.Timer.Active && !session.Present,"PowerPoint reading exit resets");
                MoveWindow(client,0,0,viewport.Width,viewport.Height,true);
                foreach(var proof in new[]{ShowEvidence.Unknown,new ShowEvidence(0,IntPtr.Zero),
                    new ShowEvidence(1,client),new ShowEvidence(2,IntPtr.Zero)}) {
                    probe=new RunningShows(()=>proof);
                    string signature=root+"."+slide;
                    Check(Until(()=>Object.ReferenceEquals(probe.Check(signature,Desktop.GetTickCount64()),proof)) &&
                          scan().Count==0,"unconfirmed or mismatched PowerPoint view");
                }
                probe=countOnly;
                var full=Fixture(classes[3],frame,IntPtr.Zero);
                Check(scan().Single().Handle==full,"a full-screen show cannot activate the editor");
                ShowWindow(full,0);
                Check(Until(()=>scan().Count==1),"reading resumes after dedicated show");
                MoveWindow(slide,0,0,viewport.Width/2,viewport.Height,true);
                Check(scan().Count==0,"partial MDI document ignored");
            } finally {
                foreach(var id in mine) if(IsWindow(id)) DestroyWindow(id);
                mine.Clear();foreach(var c in classes) UnregisterClass(c,instance);
            }
        }
        static void PowerPointProtectedView()
        {
            var screens=Desktop.Screens();var frame=screens[0].Area;
            var options=new Options();var session=new Session();
            string[] classes={"screenClass","protectedViewScreenClass","PPTFrameClass","MDIClient","mdiClass",
                "OPH Previewer Parent Window","OPH Previewer Window"};
            var zero=new RunningShows(()=>new ShowEvidence(0,IntPtr.Zero));
            IntPtr unrelated=IntPtr.Zero;
            Func<IntPtr,Host> owner=h=>mine.Contains(h) && h!=unrelated?Host.PowerPoint:Host.Other;
            Func<List<Surface>> scan=()=>Desktop.Scan(owner,null,screens,zero);
            try {
                // In a protected F5 show the top-level slide becomes a child of a new host.
                var slide=Fixture(classes[0],frame,IntPtr.Zero);
                Check(session.Update(0,scan(),options),"F5 starts before the protected host appears");
                var host=Fixture(classes[1],frame,IntPtr.Zero);
                Check(Routing.Resolve(options,screens,scan(),true).Count==1,"no duplicate badge during handoff");
                SetParent(slide,host);
                MoveWindow(slide,0,0,frame.Width,frame.Height,true);
                var view=scan().Single();
                Check(view.Handle==slide && view.Visible && !view.Wps && !view.Presenter,"retain the original protected slide");
                Check(!session.Update(2000,scan(),options) && session.Timer.Remaining(2000)==598000,"no reset when reparented");
                Check(!Desktop.Shows().Any(v=>mine.Contains(v.Handle)),"wrong process rejected");
                ShowWindow(slide,0);
                Check(scan().Single().Handle==host,"protected host also works without a visible child");
                Check(Routing.Resolve(new Options{Output=Target.Presenter},screens,scan(),true).Count==0,"no private fallback");
                unrelated=host;
                Check(scan().Count==0,"class alone cannot identify PowerPoint");
                unrelated=IntPtr.Zero;
                ShowWindow(host,7);
                Check(!scan().Single().Visible,"minimized protected host hides the timer");
                ShowWindow(host,0);
                session.Update(2500,scan(),options);session.Update(3900,scan(),options);
                Check(!session.Timer.Active && !session.Present,"Esc ends protected F5 show");

                var area=new Rectangle(0,0,frame.Width,frame.Height-44);
                var root=Fixture(classes[2],frame,IntPtr.Zero);
                var client=Fixture(classes[3],area,root);
                var document=Fixture(classes[4],area,client);
                var parent=Fixture(classes[5],area,document);
                var preview=Fixture(classes[6],area,parent);
                var inner=CreateFixture(classes[2],area,preview);
                var innerClient=CreateFixture(classes[3],area,inner);
                Check(scan().Count==0,"incomplete preview is not a reading show");
                var canvas=CreateFixture(classes[4],area,innerClient);
                var read=scan().Single();
                Check(read.Handle==document && read.Area==new Rectangle(frame.Location,area.Size),"protected reading without COM count");
                Check(session.Update(5000,scan(),options),"protected reading starts");
                unrelated=inner;
                Check(scan().Count==0,"foreign preview frame rejected");
                unrelated=IntPtr.Zero;
                MoveWindow(canvas,0,0,area.Width/2,area.Height,true);
                Check(scan().Count==0,"partial preview canvas rejected");
                MoveWindow(canvas,0,0,area.Width,area.Height,true);
                ShowWindow(preview,0);
                Check(scan().Count==0,"hidden preview rejected");
                ShowWindow(preview,4);
                Check(!session.Update(6500,scan(),options) && session.Timer.Remaining(6500)==598500,"reading continues");
                MoveWindow(client,0,80,area.Width,area.Height,true);
                Check(scan().Count==0,"protected editor with ribbon is not a show");
                session.Update(7100,scan(),options);session.Update(8500,scan(),options);
                Check(!session.Timer.Active && !session.Present,"protected reading exits");
            } finally {
                foreach(var id in mine) if(IsWindow(id)) DestroyWindow(id);
                mine.Clear();foreach(var c in classes) UnregisterClass(c,instance);
            }
        }
        static void Pump(int ms)
        {
            var frame=new System.Windows.Threading.DispatcherFrame();
            var end=new System.Windows.Threading.DispatcherTimer();
            end.Interval=TimeSpan.FromMilliseconds(ms);
            end.Tick+=delegate{ end.Stop();frame.Continue=false; };
            end.Start();
            System.Windows.Threading.Dispatcher.PushFrame(frame);
        }
        static void LoopTest()
        {
            var config=Path.GetFullPath("work/loop-"+Guid.NewGuid().ToString("N")+".xml");
            string cls="screenClass";
            var screens=Desktop.Screens();
            var box=screens[screens.Length-1].Area;
            var opts=new Options {Duration=3,Alert=2,Urgent=1};
            Check(opts.Write(config),"prepare loop settings");
            try {
                using(var p=new Panel(config,false)) {
                    p.Scan=Observe;p.Run();Pump(160);
                    Check(p.Window.IsVisible && !p.Session.Timer.Active,"idle visible");
                    Press(p,"Standby");
                    Check(!p.Window.IsVisible,"standby hides panel");
                    var slide=Fixture(cls,box,IntPtr.Zero);
                    Pump(720);
                    var timer=p.Session.Timer;
                    Check(timer.Active && timer.Linked && !p.Window.IsVisible,"auto start in tray");
                    Check(timer.Remaining(Desktop.GetTickCount64())>2000,"first second retained");
                    var hwnd=new System.Windows.Interop.WindowInteropHelper(p.Window).Handle;
                    Console.WriteLine("  shortcut registration: "+String.Join(", ",Enumerable.Range(0,5).Select(i=>p.HasKey(i)?p.UsesShift(i)?"SHIFT":i==0 && p.PauseUsesSpace?"SPACE":"OK":"Win32 "+p.KeyErrors[i])));
                    SendMessage(hwnd,0x312,(IntPtr)200,(IntPtr)(p.PauseUsesSpace?0x00200003:0x00500003));
                    Check(timer.Paused==p.HasKey(0),"only registered shortcut is processed");
                    if(timer.Paused) {
                        long frozen=timer.Remaining(Desktop.GetTickCount64());
                        Pump(380);
                        Check(timer.Remaining(Desktop.GetTickCount64())==frozen,"registered WM_HOTKEY pause");
                        SendMessage(hwnd,0x312,(IntPtr)200,IntPtr.Zero);
                        Check(!timer.Paused,"registered WM_HOTKEY resume");
                        Console.WriteLine("  pause/resume dispatched via WM_HOTKEY");
                    } else Console.WriteLine("  system denied shortcut, ignored unregistered WM_HOTKEY");
                    if(p.HasKey(2)) {
                        SendMessage(hwnd,0x312,(IntPtr)202,(IntPtr)0x00480003);
                        Check(timer.Hidden,"hotkey hide");
                        SendMessage(hwnd,0x312,(IntPtr)202,(IntPtr)0x00480003);
                        Check(!timer.Hidden,"hotkey unhide");
                    }
                    Pump(3200);
                    Check(timer.Read(Desktop.GetTickCount64(),opts).Phase==Phase.Over,"live expiry");
                    p.Reveal();Pump(100);
                    Check(p.Window.IsVisible && p.Get<System.Windows.Controls.TextBlock>("State").Text.Contains("时间到"),"reopen with live state");
                    Press(p,"Reset");Check(timer.Remaining(Desktop.GetTickCount64())>2500,"repeat speaker");
                    ShowWindow(slide,0);Pump(1850);
                    Check(!timer.Active && !p.Session.Present,"automatic stop");
                    ShowWindow(slide,4);Pump(680);
                    Check(timer.Active && !p.Window.IsVisible,"auto hide on next presentation");
                    p.Window.Close();
                }
                using(var p=new Panel(config,false)) {
                    p.Scan=Observe;p.Run();Pump(180);
                    Check(p.Session.Timer.Linked && !p.Window.IsVisible,"startup during show is silent");
                    p.Reveal();Pump(120);
                    Check(p.Window.IsVisible,"hidden startup remains recoverable");
                    p.Window.Close();
                }
                Console.WriteLine("  main window hidden and reopened, repeated show and mid-show startup verified");
            } finally {
                foreach(var id in mine) if(IsWindow(id)) DestroyWindow(id);
                mine.Clear(); UnregisterClass(cls,instance);
                if(File.Exists(config)) File.Delete(config);
            }
        }
        static void Endurance()
        {
            var opt=new Options();
            var r=new Rectangle(0,0,1280,720);
            var sw=Stopwatch.StartNew();
            using(var self=Process.GetCurrentProcess()) using(var layers=new Overlays()) {
                var t=new List<Rectangle> {r,new Rectangle(0,0,960,540)};
                for(int i=0;i<64;i++) {opt.Style=(Skin)(i%3);opt.Size=i%4; layers.Draw(t,opt,new Reading(32000-i*1000,32,false,opt),i*1000); }
                int gdi=GetGuiResources(self.Handle,0),user=GetGuiResources(self.Handle,1);
                int midGdi=0,midUser=0;
                for(int i=0;i<1200;i++) {
                    if(i==600) {midGdi=GetGuiResources(self.Handle,0);midUser=GetGuiResources(self.Handle,1);}
                    opt.Style=(Skin)(i%3);opt.Opacity=40+i%61;
                    opt.X=i%5/4.0;opt.Y=i%7/6.0;opt.Size=i%4;
                    if(i%12==0) layers.Draw(new List<Rectangle>(),opt,default(Reading),24000+i*1000L);
                    layers.Draw(t,opt,new Reading(900000L-i*1000,900,i%5==0,opt),24000+i*1000L);
                }
                var change=GetGuiResources(self.Handle,0)-gdi;
                var windows=GetGuiResources(self.Handle,1)-user;
                Console.WriteLine("  2400 layered updates, 100 recreation cycles, GDI delta="+change+", USER delta="+windows+", "+sw.ElapsedMilliseconds+" ms");
                Console.WriteLine("  GDI at start, middle, end: "+gdi+", "+midGdi+", "+(gdi+change)+"; USER: "+user+", "+midUser+", "+(user+windows));
                Check(change<=4 && windows<=4,"bounded GUI handles");
            }
        }
    }
}
