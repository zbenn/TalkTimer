using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.IO;
using System.Linq;
using R = System.Drawing.Rectangle;

namespace TalkTimer
{
    internal static partial class Desktop
    {
        [DllImport("kernel32.dll")] public static extern long GetTickCount64();
        [DllImport("user32.dll",SetLastError=true)] public static extern bool RegisterHotKey(IntPtr h, int id, uint modifiers, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string className,string windowName);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Rect r);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Point p);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect r);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int n);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,uint id);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h,uint flags,StringBuilder name,ref int n);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attribute, out int result, int size);
        delegate bool Callback(IntPtr h,IntPtr param);
        [DllImport("user32.dll")] static extern bool EnumWindows(Callback fn,IntPtr p);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent,Callback fn,IntPtr p);
        [StructLayout(LayoutKind.Sequential)] struct Rect
        {
            public int L,T,Rt,B;
            public R Area {get{return R.FromLTRB(L,T,Rt,B);}}
        }
        [StructLayout(LayoutKind.Sequential)] struct Point {public int X,Y;}
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Monitor
        {
            public int Size;
            public Rect Bounds,Work;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string Name;
        }
        delegate bool MonitorCallback(IntPtr monitor,IntPtr dc,IntPtr rc,IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc,IntPtr clip,MonitorCallback callback,IntPtr data);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr h,ref Monitor d);
        // The public DISPLAYCONFIG structures have fixed-size fields on x86 and x64.
        [StructLayout(LayoutKind.Explicit,Size=72)] struct PathInfo
        {
            [FieldOffset(0)] public uint Low;
            [FieldOffset(4)] public int High;
            [FieldOffset(8)] public uint Id;
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct SourceName
        {
            public int Type,Size;
            public uint Low;
            public int High;
            public uint Id;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
        }
        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags,out uint paths,out uint modes);
        [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags,ref uint paths,[Out] PathInfo[] info,ref uint modes,IntPtr modeInfo,IntPtr topology);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref SourceName name);
        static Dictionary<string,int> SourceCounts()
        {
            var counts=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            uint p,m;
            const uint active=2;
            if(GetDisplayConfigBufferSizes(active,out p,out m)!=0 || p>512 || m>2048) return counts;
            var paths=new PathInfo[p];
            IntPtr modes=Marshal.AllocHGlobal(checked((int)m*64));
            try {
                if(QueryDisplayConfig(active,ref p,paths,ref m,modes,IntPtr.Zero)!=0) return counts;
                for(int i=0;i<p;i++) {
                    var s=new SourceName {Type=1,Size=Marshal.SizeOf(typeof(SourceName)),Low=paths[i].Low,High=paths[i].High,Id=paths[i].Id};
                    if(DisplayConfigGetDeviceInfo(ref s)!=0 || String.IsNullOrEmpty(s.Name)) {
                        counts.Clear(); break;
                    }
                    int n; counts.TryGetValue(s.Name,out n); counts[s.Name]=n+1;
                }
            } finally { Marshal.FreeHGlobal(modes); }
            return counts;
        }
        public static Display[] Screens()
        {
            var list=new List<Display>();
            var counts=SourceCounts();
            EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,delegate(IntPtr h,IntPtr dc,IntPtr rc,IntPtr param) {
                Monitor d=new Monitor {Size=Marshal.SizeOf(typeof(Monitor))};
                if(GetMonitorInfo(h,ref d) && d.Bounds.Area.Width>=100 && d.Bounds.Area.Height>=55) {
                    int n;
                    counts.TryGetValue(d.Name,out n);
                    list.Add(new Display(d.Name,d.Bounds.Area,(d.Flags&1)!=0,n==1){Mirrored=n>1});
                }
                return true;
            },IntPtr.Zero);
            return list.OrderByDescending(d=>d.Primary).ThenBy(d=>d.Name).ToArray();
        }
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
        public static void PositionPanel(IntPtr h, Display[] screens, List<Surface> views)
        {
            Rect native;
            if(screens.Length==0 || !GetWindowRect(h,out native)) return;
            var r=native.Area;
            var safe=Routing.Resolve(new Options { Output=Target.Presenter },screens,views,true);
            var d=Routing.Match(r,screens);
            if(safe.Count>0) d=Routing.Match(safe[0],screens);
            else {
                if(!screens.Any(m=>m.Area.IntersectsWith(r))) d=screens[0];
                Func<Display,bool> publicScreen=m=>views.Any(v=>!v.Presenter && v.Visible && v.Area.IntersectsWith(m.Area));
                if(publicScreen(d)) d=screens.FirstOrDefault(m=>m.Independent && !publicScreen(m))??d;
            }
            if(d.Area.Contains(r)) return;
            int x=d.Area.Left+Math.Max(0,(d.Area.Width-r.Width)/2);
            int y=d.Area.Top+Math.Max(0,(d.Area.Height-r.Height)/2);
            SetWindowPos(h,IntPtr.Zero,x,y,0,0,0x15);
        }
        static string WindowClass(IntPtr handle)
        {
            var buffer=new StringBuilder(80);
            GetClassName(handle,buffer,buffer.Capacity);
            return buffer.ToString();
        }
        static Host ProgramFor(uint pid)
        {
            IntPtr p=OpenProcess(0x1000,false,pid);
            if(p==IntPtr.Zero) return Host.Other;
            try {
                int n=1024;
                var buffer=new StringBuilder(n);
                if(!QueryFullProcessImageName(p,0,buffer,ref n)) return Host.Other;
                return Classify(Path.GetFileName(buffer.ToString()));
            } finally { CloseHandle(p); }
        }
        static R ClientArea(IntPtr h)
        {
            Rect r;var pt=new Point();
            if(GetClientRect(h,out r) && ClientToScreen(h,ref pt))
                return new R(pt.X,pt.Y,r.Rt,r.B);
            return GetWindowRect(h,out r)?r.Area:R.Empty;
        }
        static bool OnDesktop(IntPtr root)
        {
            int cloaked;
            return !IsIconic(root) && !(DwmGetWindowAttribute(root,14,out cloaked,4)==0 && cloaked!=0);
        }
        static void Observe(List<Surface> result,IntPtr h,IntPtr root,bool presenter)
        {
            if(!IsWindowVisible(h)) return;
            R area=ClientArea(h);
            if(h!=root && (area.Width<200 || area.Height<100)) return;
            result.Add(new Surface(h,area,presenter,OnDesktop(root) && area.Width>=100 && area.Height>=55));
        }
        [ThreadStatic] static WpsDetector snapshot;
        [ThreadStatic] static RunningShows pptSnapshot;
        public static List<Surface> Shows()
        {
            if(snapshot==null) snapshot=new WpsDetector();
            if(pptSnapshot==null) pptSnapshot=RunningShows.ForPowerPoint();
            return Scan(null,snapshot,Screens(),pptSnapshot);
        }
        // Existing PowerPoint fixtures use an explicit process predicate.
        internal static List<Surface> Scan(Func<IntPtr,bool> isSlideProcess)
        {
            return Scan(h=>isSlideProcess(h)?Host.PowerPoint:Host.Other,null,new Display[0]);
        }
        static Host WindowOwner(IntPtr h,Func<IntPtr,Host> testOwner,Dictionary<uint,Host> owners,out uint pid)
        {
            if(GetWindowThreadProcessId(h,out pid)==0 || pid==0) return Host.Other;
            if(testOwner!=null) return testOwner(h);
            Host host;
            if(!owners.TryGetValue(pid,out host)) owners[pid]=host=ProgramFor(pid);
            return host;
        }

        // WPS 12 embeds windowed shows and Reading View inside the tabbed editor.
        // Only the WPP canvas fills its MDI client; the wps.exe shell also has Qt
        // children. Keep the child HWND for positioning and the root for COM matching.
        static WpsWindow EmbeddedWps(IntPtr root,bool visible,Func<IntPtr,Host> testOwner,Dictionary<uint,Host> owners)
        {
            var clients=new List<WpsWindow>();
            var canvases=new List<WpsWindow>();
            EnumChildWindows(root,delegate(IntPtr child,IntPtr unused) {
                if(!IsWindowVisible(child)) return true;
                string name=WindowClass(child);
                bool mdi=name=="MDIClient";
                if(!mdi && name!="QWidget" && !(name.StartsWith("Qt",StringComparison.Ordinal) &&
                    name.EndsWith("QWindowIcon",StringComparison.Ordinal))) return true;
                uint pid;
                if(WindowOwner(child,testOwner,owners,out pid)!=Host.Wpp) return true;
                var area=ClientArea(child);
                if(visible && (area.Width<200 || area.Height<100)) return true;
                (mdi?clients:canvases).Add(new WpsWindow(child,pid,Host.Wpp,name,WindowStyle(child,-16),area,visible,root));
                return true;
            },IntPtr.Zero);
            return canvases.FirstOrDefault(w=>clients.Any(m=>m.Pid==w.Pid && m.Area==w.Area));
        }
        // Protected View hosts another PowerPoint frame inside the Office previewer.
        // The outer application's SlideShowWindows.Count stays zero in Reading View.
        // Check the whole visible viewport chain, without asking for document access.
        static readonly string[] protectedViewport={
            "OPH Previewer Parent Window","OPH Previewer Window","PPTFrameClass","MDIClient","mdiClass"
        };
        static bool ProtectedReading(IntPtr document,R area,Func<IntPtr,Host> testOwner,Dictionary<uint,Host> owners)
        {
            IntPtr current=document;
            foreach(string name in protectedViewport) {
                current=FindWindowEx(current,IntPtr.Zero,name,null);
                if(current==IntPtr.Zero || !IsWindowVisible(current) || ClientArea(current)!=area) return false;
                if(name=="PPTFrameClass") {
                    uint pid;
                    if(WindowOwner(current,testOwner,owners,out pid)!=Host.PowerPoint) return false;
                }
            }
            return true;
        }
        // A regular ribbonless MDI document still needs confirmation from PowerPoint.
        static void PowerPointFrame(IntPtr root,uint pid,List<Surface> result,Dictionary<IntPtr,Surface> reading,
            Func<IntPtr,Host> testOwner,Dictionary<uint,Host> owners)
        {
            var frame=ClientArea(root);
            EnumChildWindows(root,delegate(IntPtr child,IntPtr unused) {
                if(!IsWindowVisible(child)) return true;
                string name=WindowClass(child);
                if(name=="screenClass") Observe(result,child,root,false);
                if(reading==null || name!="mdiClass") return true;
                uint owner;
                GetWindowThreadProcessId(child,out owner);
                if(owner!=pid) return true;
                var area=ClientArea(child);
                if(area.Width<200 || area.Height<100 || area.Location!=frame.Location || area.Width!=frame.Width) return true;
                IntPtr client=GetParent(child);
                if(WindowClass(client)!="MDIClient" || ClientArea(client)!=area) return true;
                var view=new Surface(child,area,false,OnDesktop(root));
                if(GetParent(client)==root && area.Height<frame.Height && ProtectedReading(child,area,testOwner,owners))
                    result.Add(view);
                else reading[root]=view;
                return true;
            },IntPtr.Zero);
        }
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern uint WindowStyle(IntPtr h,int index);
        internal static List<Surface> Scan(Func<IntPtr,Host> testOwner,WpsDetector detector,Display[] displays,RunningShows powerPoint=null)
        {
            var result=new List<Surface>();
            var candidates=new List<WpsWindow>();
            var reading=powerPoint==null?null:new Dictionary<IntPtr,Surface>();
            var owners=new Dictionary<uint,Host>();
            EnumWindows(delegate(IntPtr h,IntPtr p) {
                if(!IsWindowVisible(h)) return true;
                string c=WindowClass(h);
                bool protectedScreen=c=="protectedViewScreenClass";
                bool ppt=c=="screenClass" || protectedScreen || c=="PodiumParent" || c=="PPTFrameClass";
                bool wpsClass=detector!=null && WpsWindow.KnownClass(c);
                uint style=WindowStyle(h,-16);
                R area=R.Empty;
                if(!ppt && !wpsClass) {
                    // Other WPP versions can use a borderless native popup instead of Qt.
                    if(detector==null || !WpsWindow.Frameless(style)) return true;
                    area=ClientArea(h);
                    if(!WpsWindow.FullScreen(area,displays) && !detector.Tracked(h)) return true;
                }
                uint pid;
                Host host=WindowOwner(h,testOwner,owners,out pid);
                if(host==Host.PowerPoint && ppt) {
                    if(c=="PPTFrameClass" || protectedScreen) {
                        // Protected View reparents the original screenClass into a new
                        // host during startup. Keep its HWND so the clock does not reset.
                        int before=result.Count;
                        PowerPointFrame(h,pid,result,protectedScreen?null:reading,testOwner,owners);
                        if(protectedScreen && result.Count==before) Observe(result,h,h,false);
                    } else Observe(result,h,h,c=="PodiumParent");
                } else if(detector!=null && (host==Host.Wpp || host==Host.Wps)) {
                    bool visible=OnDesktop(h);
                    if(c==WpsWindow.FrameClass) {
                        var embedded=EmbeddedWps(h,visible,testOwner,owners);
                        if(embedded!=null) {
                            candidates.Add(embedded);
                            return true;
                        }
                    }
                    if(area.IsEmpty) area=ClientArea(h);
                    candidates.Add(new WpsWindow(h,pid,host,c,style,area,visible));
                }
                return true;
            },IntPtr.Zero);
            long now=GetTickCount64();
            if(powerPoint!=null) {
                // A separate slideshow can account for the entire COM count.
                if(result.Any(s=>!s.Presenter)) reading.Clear();
                string signature=String.Join(",",reading.Select(p=>p.Key+"."+p.Value.Handle).OrderBy(x=>x));
                var evidence=powerPoint.Check(signature,now);
                foreach(var p in reading)
                    if(evidence.Confirms(p.Key,reading.Count)) result.Add(p.Value);
            }
            if(detector!=null) result.AddRange(detector.Resolve(candidates,displays,now));
            return result;
        }
    }
}
