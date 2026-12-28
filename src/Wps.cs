using System;
using System.Collections.Generic;
using System.Linq;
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
        internal readonly IntPtr Handle,Root;
        internal readonly uint Pid,Style;
        internal readonly Host Owner;
        internal readonly R Area;
        internal readonly string ClassName;
        internal readonly bool Visible;
        internal WpsWindow(IntPtr h,uint pid,Host owner,string name,uint style,R area,bool visible,IntPtr root=default(IntPtr))
        {
            Handle=h;Pid=pid;Owner=owner;ClassName=name;Style=style;Area=area;Visible=visible;
            Root=root==IntPtr.Zero?h:root;
        }
        internal bool Embedded {get {return Root!=Handle;}}
        internal const string FrameClass="PP12FrameClass";
        internal static bool KnownClass(string name)
        {
            return name==FrameClass || name=="QWidget" || name.StartsWith("Qt",StringComparison.OrdinalIgnoreCase) ||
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
                if(Embedded) return "内嵌放映画面";
                if(ClassName==FrameClass) return "演示编辑器";
                if(ShowClass || ClassName=="QWidget") return ClassName;
                if(ClassName.StartsWith("Qt",StringComparison.OrdinalIgnoreCase))
                    return ClassName.EndsWith("QWindowIcon",StringComparison.Ordinal)?"Qt…QWindowIcon":"Qt";
                return KnownClass(ClassName)?"WPS 窗口":"其他窗口";
            }
        }
    }

    internal sealed class WpsDetector
    {
        readonly RunningShows running;
        readonly Dictionary<IntPtr,uint> live=new Dictionary<IntPtr,uint>();
        string current="未发现 WPS 演示窗口",recent="",screens="";
        internal WpsDetector():this(RunningShows.ForWps()){}
        internal WpsDetector(RunningShows probe) {running=probe;}
        internal bool Tracked(IntPtr h) {return live.ContainsKey(h);}
        internal string Report {
            get {
                return "讲时 "+typeof(WpsDetector).Assembly.GetName().Version.ToString(3)+" · WPS 放映检测\r\n屏幕　"+screens+"\r\n当前　"+current+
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
                // A PP12FrameClass editor can itself cover a monitor. It is never
                // a show. Embedded surfaces must pass the COM check even at full size.
                if(w.ClassName==WpsWindow.FrameClass) {
                    if(rows.Count<6) rows.Add(line);
                    continue;
                }
                if(!w.Embedded && (w.ShowClass || full && plain && w.Owner==Host.Wpp)) {
                    output.Add(new Surface(w.Handle,w.Area,false,true){Wps=true});
                    next[w.Handle]=w.Pid;
                    line+=" / 已识别";
                } else if(full || w.Embedded) possible.Add(w);
                if(rows.Count<6) rows.Add(line);
                if((full || w.ShowClass || w.Embedded) && fullscreen.Count<4) fullscreen.Add(line);
            }
            // Do not classify a simultaneous WPS editor from another WPP show's count.
            if(output.Count>0) possible.Clear();
            string signature=String.Join(",",possible.Select(w=>w.Pid+"."+w.Root+"."+w.Handle).OrderBy(x=>x));
            ShowEvidence proof=running.Check(signature,now);
            foreach(var w in possible) {
                if(!proof.Confirms(w.Root,possible.Count)) continue;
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
