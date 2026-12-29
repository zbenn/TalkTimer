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
        internal string Kind(UiText text)
        {
            if(Embedded) return text.Pick("内嵌放映画面","Embedded slide show");
            if(ClassName==FrameClass) return text.Pick("演示编辑器","Presentation editor");
            if(ShowClass || ClassName=="QWidget") return ClassName;
            if(ClassName.StartsWith("Qt",StringComparison.OrdinalIgnoreCase))
                return ClassName.EndsWith("QWindowIcon",StringComparison.Ordinal)?"Qt…QWindowIcon":"Qt";
            return KnownClass(ClassName)?text.Pick("WPS 窗口","WPS window"):text.Pick("其他窗口","Other window");
        }
    }

    internal sealed class WpsDetector
    {
        readonly RunningShows running;
        readonly Dictionary<IntPtr,uint> live=new Dictionary<IntPtr,uint>();
        // Render the current and previous observations in the selected language on copy.
        // Retain only the allowlisted window description, never the raw class name or PID.
        sealed class ReportRow
        {
            readonly string owner,kindZh,kindEn,dimensions;
            readonly bool full,plain;
            internal bool Recognized;
            internal ReportRow(WpsWindow window,bool full,bool plain)
            {
                this.full=full;this.plain=plain;
                owner=window.Owner==Host.Wpp?"wpp.exe":"wps.exe";
                kindZh=window.Kind(UiText.Chinese);kindEn=window.Kind(UiText.English);
                dimensions=window.Area.Width+"×"+window.Area.Height;
            }
            internal string Format(UiText text)
            {
                return owner+" / "+text.Pick(kindZh,kindEn)+" / "+dimensions+" / "+
                    (full?text.Pick("全屏","Full screen"):text.Pick("非全屏","Windowed"))+" / "+
                    (plain?text.Pick("无框","Borderless"):text.Pick("普通","Framed"))+
                    (Recognized?text.Pick(" / 已识别"," / Detected"):"");
            }
        }
        sealed class Snapshot
        {
            internal readonly List<ReportRow> Rows=new List<ReportRow>();
            internal int? Count;
            internal bool Matched;
            internal string Format(UiText text)
            {
                if(Rows.Count==0) return text.Pick("未发现可见的 WPS 演示窗口","No visible WPS presentation window");
                var lines=String.Join(text.Pick("；",", "),Rows.Select(row=>row.Format(text)));
                if(!Count.HasValue) return lines;
                if(Count<0) return lines+text.Pick(" / 接口未确认放映"," / Slide show not confirmed");
                return lines+text.Pick(" / 放映数 "," / Slide shows ")+Count+
                    (Matched?text.Pick("，已匹配",", matched"):text.Pick("，未匹配",", unmatched"));
            }
        }
        Snapshot current=new Snapshot(),recent;
        Display[] screens=new Display[0];
        internal WpsDetector():this(RunningShows.ForWps()){}
        internal WpsDetector(RunningShows probe) {running=probe;}
        internal bool Tracked(IntPtr h) {return live.ContainsKey(h);}
        internal string Report {get {return ReportFor(UiText.Chinese);} }
        internal string ReportFor(UiText text)
        {
            var displays=String.Join(text.Pick("、",", "),screens.Select(d=>d.Area.Width+"×"+d.Area.Height+
                (d.Mirrored?text.Pick(" 复制"," mirrored"):"")));
            var now=current.Format(text);
            var previous=recent==null?"":recent.Format(text);
            return text.Brand+" "+typeof(WpsDetector).Assembly.GetName().Version.ToString(3)+
                text.Pick(" · WPS 放映检测\r\n屏幕　"," · WPS diagnostics\r\nDisplays  ")+displays+
                text.Pick("\r\n当前　","\r\nCurrent  ")+now+
                (previous.Length==0 || previous==now?"":text.Pick("\r\n最近一次全屏或放映窗口　","\r\nLast full-screen or slide show window  ")+previous);
        }
        internal List<Surface> Resolve(List<WpsWindow> windows,Display[] displays,long now)
        {
            screens=displays;
            var output=new List<Surface>();
            var possible=new List<WpsWindow>();
            var snapshot=new Snapshot();
            var fullscreen=new Snapshot();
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
                var line=new ReportRow(w,full,plain);
                // A PP12FrameClass editor can itself cover a monitor. It is never
                // a show. Embedded surfaces must pass the COM check even at full size.
                if(w.ClassName==WpsWindow.FrameClass) {
                    if(snapshot.Rows.Count<6) snapshot.Rows.Add(line);
                    continue;
                }
                if(!w.Embedded && (w.ShowClass || full && plain && w.Owner==Host.Wpp)) {
                    output.Add(new Surface(w.Handle,w.Area,false,true){Wps=true});
                    next[w.Handle]=w.Pid;
                    line.Recognized=true;
                } else if(full || w.Embedded) possible.Add(w);
                if(snapshot.Rows.Count<6) snapshot.Rows.Add(line);
                if((full || w.ShowClass || w.Embedded) && fullscreen.Rows.Count<4) fullscreen.Rows.Add(line);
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
            if(possible.Count>0) {
                snapshot.Count=fullscreen.Count=proof.Count;
                snapshot.Matched=fullscreen.Matched=output.Count!=0;
            }
            current=snapshot;
            if(fullscreen.Rows.Count>0) recent=fullscreen;
            return output;
        }
    }
}
