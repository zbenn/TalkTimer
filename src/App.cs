using System;
using System.IO;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

[assembly:AssemblyTitle("讲时 · PPT 倒计时")]
[assembly:AssemblyDescription("适用于 Windows 桌面版 PowerPoint 和 WPS 演示的演讲倒计时")]
[assembly:AssemblyProduct("讲时 TalkTimer")]
[assembly:AssemblyVersion("1.1.1.0")]
[assembly:AssemblyFileVersion("1.1.1.0")]
[assembly:TargetFramework(".NETFramework,Version=v4.8")]

namespace TalkTimer
{
    internal static class Program
    {
        // Keep the 1.0/1.1 activation protocol. An older build may already be
        // hidden in the tray and won't know how to detect WPS. Never kill it.
        internal static bool RunOrActivate(string scope,string version,Action<EventWaitHandle> run)
        {
            bool first;
            string marker=scope+".Version."+version;
            using(var once=new Mutex(false,scope+".1",out first))
            using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,scope+".Activate")) {
                if(first) {
                    using(var activeVersion=new EventWaitHandle(false,EventResetMode.ManualReset,marker))
                        run(signal);
                    return true;
                }
                signal.Set();
                EventWaitHandle same;
                if(!EventWaitHandle.TryOpenExisting(marker,out same)) return false;
                same.Dispose();
                return true;
            }
        }

        static void Run(EventWaitHandle signal)
        {
            var app=new Application();
            string root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            using(var panel=new Panel(Path.Combine(root,"TalkTimer","preferences.xml"),false)) {
                app.MainWindow=panel.Window;
                app.ShutdownMode=ShutdownMode.OnMainWindowClose;
                var callback=ThreadPool.RegisterWaitForSingleObject(signal,delegate {
                    if(!app.Dispatcher.HasShutdownStarted) app.Dispatcher.BeginInvoke((Action)panel.Reveal);
                },null,Timeout.Infinite,false);
                try {panel.Run();app.Run();}
                finally {callback.Unregister(null);}
            }
        }

        [STAThread]
        static void Main()
        {
            try {
                string version=typeof(Program).Assembly.GetName().Version.ToString(3);
                while(!RunOrActivate(@"Local\TalkTimer.F5F0FAE3",version,Run)) {
                    // Release our handles before retrying so the other instance can exit.
                    if(MessageBox.Show("另一个版本的讲时正在运行，可能不支持 WPS。\n\n"+
                        "要切换到 "+version+"，请先点原面板右上角的 × 退出，再点「确定」。\n"+
                        "若正在计时，请点「取消」保留原来的计时。",
                        "讲时 "+version+" · 版本切换",MessageBoxButton.OKCancel,MessageBoxImage.Information)
                        !=MessageBoxResult.OK) return;
                }
            } catch(Exception ex) {
                MessageBox.Show("讲时无法继续运行。请重新打开应用。\n"+ex.GetBaseException().Message,
                    "讲时 · PPT 倒计时",MessageBoxButton.OK,MessageBoxImage.Warning);
            }
        }
    }
}
