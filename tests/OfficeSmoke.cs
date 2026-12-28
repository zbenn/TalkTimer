using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.IO;

namespace TalkTimer
{
    // An explicitly requested live Office smoke test, separate from the normal fixture tests.
    // This uses only a new unsaved presentation. No macros or registered add-ins are required.
    internal static class OfficeSmoke
    {
        static void Pump(int milliseconds)
        {
            var frame=new DispatcherFrame();
            var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(milliseconds)};
            timer.Tick+=delegate{ timer.Stop();frame.Continue=false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }
        static void Require(bool condition,string message)
        {
            if(!condition) throw new InvalidOperationException(message);
        }
        static void One(Panel panel,dynamic settings,int type,bool presenter)
        {
            Console.WriteLine("Testing PowerPoint ShowType="+type+"  Presenter="+presenter);
            dynamic show=null;
            try {
                settings.ShowType=type;
                if(type==1) settings.ShowPresenterView=presenter?-1:0;
                panel.Choose(presenter?Target.Presenter:Target.Slide,"");
                show=settings.Run();
                for(int i=0;i<25;i++) {
                    Pump(200);
                    if(panel.Session.Timer.Linked && panel.Views.Any(s=>!s.Presenter && s.Visible)
                       && (!presenter || panel.Views.Any(s=>s.Presenter && s.Visible))) break;
                }
                foreach(var view in panel.Views)
                    Console.WriteLine("  "+(view.Presenter?"presenter":"slide")+" "+view.Area+" visible="+view.Visible);
                var clock=panel.Session.Timer;
                Require(clock.Active && clock.Linked && !panel.Window.IsVisible,"automatic startup failed");
                var routes=Routing.Resolve(panel.O,panel.Displays,panel.Views,true);
                Require(routes.Count==1,"expected exactly one timer target");
                Require(panel.Views.Any(s=>s.Visible && s.Presenter==presenter && s.Area.Contains(routes[0])),"wrong display target");
                long before=clock.Remaining(Desktop.GetTickCount64());
                show.View.GotoSlide(2);
                Pump(1100);
                Require(clock.Active && clock.Remaining(Desktop.GetTickCount64())<before-800,"slide transition reset the timer");
                Console.WriteLine("  automatic start, routing and slide advance passed");
            } finally {
                if(show!=null) {try {show.View.Exit();} catch(COMException) {} }
            }
            for(int i=0;i<35 && panel.Session.Present;i++) Pump(200);
            Require(!panel.Session.Timer.Active && !panel.Session.Present,"show did not end");
            Console.WriteLine("  automatic stop passed");
        }

        [STAThread]
        static int Main()
        {
            if(Process.GetProcessesByName("POWERPNT").Length>0 || Process.GetProcessesByName("TalkTimer").Length>0 || Process.GetProcessesByName("TalkTimer-WPS-1.1.0").Length>0) {
                Console.WriteLine("Skipped. Close PowerPoint and TalkTimer before running this optional test.");
                return 2;
            }
            dynamic office=null,deck=null,settings=null;
            object previous=null;
            string config=Path.GetFullPath("work/office-"+Guid.NewGuid().ToString("N")+".xml");
            try {
                var type=Type.GetTypeFromProgID("PowerPoint.Application",true);
                office=Activator.CreateInstance(type);
                Require(office.Presentations.Count==0,"PowerPoint is already in use");
                deck=office.Presentations.Add(-1);
                deck.Slides.Add(1,12);
                deck.Slides.Add(2,12);
                settings=deck.SlideShowSettings;
                previous=settings.ShowPresenterView;
                var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
                using(var panel=new Panel(config,true)) {
                    panel.Run();
                    One(panel,settings,2,false);
                    One(panel,settings,1,false);
                    One(panel,settings,3,false);
                    if(panel.Displays.Length>=2) One(panel,settings,1,true);
                    else Console.WriteLine("[SKIP] Presenter View needs extended displays.");
                    panel.Window.Close();
                }
                app.Shutdown();
                Console.WriteLine("[PASS] Live PowerPoint scenarios above");
                return 0;
            } catch(Exception ex) {
                var cause=ex.GetBaseException();
                Console.Error.WriteLine("[NOT PASSED] 0x"+cause.HResult.ToString("X8")+" "+cause.Message);return 1;
            } finally {
                try {if(settings!=null && previous!=null) {settings.ShowType=1;settings.ShowPresenterView=previous;}} catch(Exception) {}
                try {if(deck!=null) {deck.Saved=-1;deck.Close();}} catch(Exception) {}
                try {if(office!=null && deck!=null && office.Presentations.Count==0) office.Quit();} catch(Exception) {}
            }
        }
    }
}
