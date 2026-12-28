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
[assembly:AssemblyVersion("1.1.0.0")]
[assembly:AssemblyFileVersion("1.1.0.0")]
[assembly:TargetFramework(".NETFramework,Version=v4.8")]

namespace TalkTimer
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            try {
                bool created;
                using(var once=new Mutex(true,@"Local\TalkTimer.F5F0FAE3.1",out created))
                using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\TalkTimer.F5F0FAE3.Activate")) {
                    if(!created) { signal.Set();return; }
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
            } catch(Exception ex) {
                MessageBox.Show("讲时无法继续运行。请重新打开应用。\n"+ex.GetBaseException().Message,
                    "讲时 · PPT 倒计时",MessageBoxButton.OK,MessageBoxImage.Warning);
            }
        }
    }
}
