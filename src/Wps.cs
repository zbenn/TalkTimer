using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using R=System.Drawing.Rectangle;

namespace TalkTimer
{
    internal enum Host { Other, PowerPoint, Wpp, Wps }
    internal static partial class Desktop
    {
        internal static Host Classify(string file)
        {
            if(String.Equals(file,"POWERPNT.EXE",StringComparison.OrdinalIgnoreCase)) return Host.PowerPoint;
            if(String.Equals(file,"wpp.exe",StringComparison.OrdinalIgnoreCase)) return Host.Wpp;
            if(String.Equals(file,"wps.exe",StringComparison.OrdinalIgnoreCase)) return Host.Wps;
            return Host.Other;
        }
    }

    // No window caption, document name, slide data or keystrokes are needed.
    internal sealed class WpsWindow
    {
        internal readonly IntPtr Handle;
        internal readonly uint Pid,Style;
        internal readonly Host Owner;
        internal readonly R Area;
        internal readonly string ClassName;
        internal readonly bool Visible;
        internal WpsWindow(IntPtr h,uint pid,Host owner,string name,uint style,R area,bool visible)
        {
            Handle=h;Pid=pid;Owner=owner;ClassName=name;Style=style;Area=area;Visible=visible;
        }
        internal static bool KnownClass(string name)
        {
            return name=="QWidget" || name.StartsWith("Qt",StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Wpp",StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("WPS",StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Kx",StringComparison.OrdinalIgnoreCase);
        }
        internal bool ShowClass {get {
            return String.Equals(ClassName,"screenClass",StringComparison.OrdinalIgnoreCase)
                || String.Equals(ClassName,"wppScreenClass",StringComparison.OrdinalIgnoreCase);
        }}
        internal static bool Frameless(uint style)
        {
            // WS_CAPTION, WS_THICKFRAME and an ordinary maximized editor are excluded.
            return (style & 0x01c40000u)==0;
        }
        internal static bool FullScreen(R a,Display[] screens)
        {
            // Compare the four client edges to ONE physical monitor, not to its work area.
            if(a.Width<200 || a.Height<100) return false;
            const int tolerance=3;
            foreach(var screen in screens) {
                R b=screen.Area;
                if(Math.Abs((long)a.Left-b.Left)<=tolerance && Math.Abs((long)a.Top-b.Top)<=tolerance &&
                    Math.Abs((long)a.Right-b.Right)<=tolerance && Math.Abs((long)a.Bottom-b.Bottom)<=tolerance)
                    return true;
            }
            return false;
        }
        internal string Kind
        {
            get {
                if(ShowClass || ClassName=="QWidget") return ClassName;
                if(ClassName.StartsWith("Qt",StringComparison.OrdinalIgnoreCase))
                    return ClassName.EndsWith("QWindowIcon",StringComparison.Ordinal)?"Qt…QWindowIcon":"Qt";
                return KnownClass(ClassName)?"WPS 窗口":"其他窗口";
            }
        }
    }

    // Unified wps.exe can also own text documents, spreadsheets and PDFs. Only accept
    // ambiguous fullscreen windows when the running presentation app confirms a show.
    internal sealed class WpsEvidence
    {
        internal readonly int Count;  // -1 = this WPS version has no accessible running object
        internal readonly IntPtr Handle;
        internal WpsEvidence(int count,IntPtr handle) { Count=count; Handle=handle; }
        internal static readonly WpsEvidence Unknown=new WpsEvidence(-1,IntPtr.Zero);
        internal bool Confirms(IntPtr h,int possibilities)
        {
            if(Count<=0) return false;
            return Handle!=IntPtr.Zero ? Handle==h : Count==1 && possibilities==1;
        }
    }

    internal sealed class WpsRunning
    {
        [DllImport("oleaut32.dll",ExactSpelling=true)]
        static extern int GetActiveObject(ref Guid clsid,IntPtr reserved,[MarshalAs(UnmanagedType.IUnknown)]out object app);
        static object Read(object instance,string property,params object[] args)
        {
            return instance.GetType().InvokeMember(property,
                BindingFlags.Public|BindingFlags.Instance|BindingFlags.GetProperty|BindingFlags.InvokeMethod,
                null,instance,args);
        }
        static void Release(object value)
        {
            if(value!=null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value);
        }
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
        internal static WpsEvidence ReadShow(object app)
        {
            object windows=null, show=null;
            try {
                windows=Read(app,"SlideShowWindows");
                int count=Convert.ToInt32(Read(windows,"Count"));
                IntPtr h=IntPtr.Zero;
                if(count==1) {
                    try {
                        show=Read(windows,"Item",1);
                        long raw=Convert.ToInt64(Read(show,"HWND"));
                        h=IntPtr.Size==4 ? new IntPtr(unchecked((int)raw)) : new IntPtr(raw);
                        if(h!=IntPtr.Zero) {
                            IntPtr top=GetAncestor(h,2); // GA_ROOT for a nested slideshow surface.
                            if(top!=IntPtr.Zero) h=top;
                        }
                    } catch(Exception) { /* Some WPS editions expose Count but not HWND. */ }
                }
                return new WpsEvidence(count,h);
            } finally { Release(show);Release(windows); }
        }
        static WpsEvidence Query()
        {
            // Read only registered CLSIDs. Never instantiate, launch, change or quit WPS.
            foreach(string id in new[]{"KWPP.Application","WPP.Application"}) {
                object app=null;
                try {
                    Guid key;
                    using(var k=Registry.ClassesRoot.OpenSubKey(id+@"\CLSID",false)) {
                        if(k==null || !Guid.TryParse(k.GetValue(null) as string,out key)) continue;
                    }
                    if(GetActiveObject(ref key,IntPtr.Zero,out app)!=0 || app==null) continue;
                    return ReadShow(app);
                } catch(Exception) { /* Unregistered, busy, or closed between calls. */ }
                finally { Release(app); }
            }
            return WpsEvidence.Unknown;
        }
        readonly object gate=new object();
        readonly Func<WpsEvidence> query;
        long next,validUntil;
        bool busy;
        string signature="";
        int epoch;
        WpsEvidence last=WpsEvidence.Unknown;
        internal WpsRunning():this(Query){}
        internal WpsRunning(Func<WpsEvidence> read) { query=read; }

        // Never block the WPF dispatcher on another application's COM server. Limit
        // pending work to one call and never reuse results for a different window set.
        internal WpsEvidence Check(string targets,long now)
        {
            lock(gate) {
                if(targets!=signature) {
                    signature=targets; epoch++;next=0;validUntil=0;last=WpsEvidence.Unknown;
                }
                if(targets.Length==0) return WpsEvidence.Unknown;
                if(!busy && now>=next) {
                    int started=epoch;
                    busy=true;next=now+550;
                    ThreadPool.QueueUserWorkItem(delegate {
                        WpsEvidence answer=WpsEvidence.Unknown;
                        try { answer=query()??WpsEvidence.Unknown; } catch(Exception) {}
                        lock(gate) {
                            busy=false;
                            if(epoch==started) { last=answer;validUntil=now+1250; }
                        }
                    });
                }
                return now<validUntil ? last : WpsEvidence.Unknown;
            }
        }
    }

    internal sealed class WpsDetector
    {
        readonly WpsRunning running;
        readonly Dictionary<IntPtr,uint> live=new Dictionary<IntPtr,uint>();
        string current="未发现 WPS 演示窗口",recent="",screens="";
        internal WpsDetector():this(new WpsRunning()){}
        internal WpsDetector(WpsRunning probe) {running=probe;}
        internal bool Tracked(IntPtr h) {return live.ContainsKey(h);}
        internal string Report {
            get {
                return "讲时 1.1.0 · WPS 放映检测\r\n屏幕　"+screens+"\r\n当前　"+current+
                    (recent.Length==0 || recent==current ? "" : "\r\n最近一次全屏或放映窗口　"+recent);
            }
        }
        internal List<Surface> Resolve(List<WpsWindow> windows,Display[] displays,long now)
        {
            screens=String.Join("、",displays.Select(d=>d.Area.Width+"×"+d.Area.Height+(d.Mirrored?" 复制":"")));
            var output=new List<Surface>();
            var possible=new List<WpsWindow>();
            var rows=new List<string>();
            var fullscreen=new List<string>();
            var next=new Dictionary<IntPtr,uint>();
            foreach(var w in windows) {
                if(w.Owner!=Host.Wpp && w.Owner!=Host.Wps) continue;
                uint previous;
                if(!w.Visible) {
                    // Minimize or switch virtual desktop: keep an existing linked clock
                    // but do not start one on a pre-existing minimized window.
                    if(live.TryGetValue(w.Handle,out previous) && previous==w.Pid) {
                        output.Add(new Surface(w.Handle,w.Area,false,false){Wps=true});
                        next[w.Handle]=w.Pid;
                    }
                    continue;
                }
                if(w.Area.Width<200 || w.Area.Height<100) continue;
                bool full=WpsWindow.FullScreen(w.Area,displays);
                bool plain=WpsWindow.Frameless(w.Style);
                if(w.ClassName=="PodiumParent" || w.ClassName=="PPTFrameClass") continue;
                string line=(w.Owner==Host.Wpp?"wpp.exe":"wps.exe")+" / "+w.Kind+" / "+
                    w.Area.Width+"×"+w.Area.Height+" / "+(full?"全屏":"非全屏")+" / "+(plain?"无框":"普通");
                if(w.ShowClass || full && plain && w.Owner==Host.Wpp) {
                    output.Add(new Surface(w.Handle,w.Area,false,true){Wps=true});
                    next[w.Handle]=w.Pid;
                    line+=" / 已识别";
                } else if(full) possible.Add(w);
                if(rows.Count<6) rows.Add(line);
                if((full || w.ShowClass) && fullscreen.Count<4) fullscreen.Add(line);
            }
            // Do not classify a simultaneous WPS editor from another WPP show's count.
            if(output.Count>0) possible.Clear();
            string signature=String.Join(",",possible.Select(w=>w.Pid+"."+w.Handle).OrderBy(x=>x));
            WpsEvidence proof=running.Check(signature,now);
            foreach(var w in possible) {
                if(!proof.Confirms(w.Handle,possible.Count)) continue;
                output.Add(new Surface(w.Handle,w.Area,false,true){Wps=true});
                next[w.Handle]=w.Pid;
            }
            live.Clear();foreach(var p in next) live[p.Key]=p.Value;
            string status=possible.Count==0?"":proof.Count<0?" / 接口未确认放映":
                " / 放映数 "+proof.Count+(output.Count!=0?"，已匹配":"，未匹配");
            current=rows.Count==0?"未发现可见的 WPS 演示窗口":String.Join("；",rows)+status;
            if(fullscreen.Count>0) recent=String.Join("；",fullscreen)+status;
            return output;
        }
    }
}
