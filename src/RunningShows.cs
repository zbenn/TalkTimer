using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace TalkTimer
{
    // Each application has its own independent set of candidates and async query.
    internal sealed class ShowEvidence
    {
        internal readonly int Count;  // -1 = no accessible running object
        internal readonly IntPtr Handle;
        internal ShowEvidence(int count,IntPtr handle) { Count=count; Handle=handle; }
        internal static readonly ShowEvidence Unknown=new ShowEvidence(-1,IntPtr.Zero);
        internal bool Confirms(IntPtr h,int possibilities)
        {
            if(Count<=0) return false;
            return Handle!=IntPtr.Zero ? Handle==h : Count==1 && possibilities==1;
        }
    }

    internal sealed class RunningShows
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
        internal static ShowEvidence ReadShow(object app)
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
                    } catch(Exception) { /* Some Office versions expose Count but no HWND. */ }
                }
                return new ShowEvidence(count,h);
            } finally { Release(show);Release(windows); }
        }
        static ShowEvidence Query(params string[] programs)
        {
            // Read only registered CLSIDs. Never instantiate, launch, change or quit the application.
            foreach(string id in programs) {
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
            return ShowEvidence.Unknown;
        }
        readonly object gate=new object();
        readonly Func<ShowEvidence> query;
        long next,validUntil;
        bool busy;
        string signature="";
        int epoch;
        ShowEvidence last=ShowEvidence.Unknown;
        internal static RunningShows ForWps() {return new RunningShows(()=>Query("KWPP.Application","WPP.Application"));}
        internal static RunningShows ForPowerPoint() {return new RunningShows(()=>Query("PowerPoint.Application"));}
        internal RunningShows(Func<ShowEvidence> read) { query=read; }

        // Never block the WPF dispatcher on another application's COM server. Limit
        // pending work to one call and never reuse results for a different window set.
        internal ShowEvidence Check(string targets,long now)
        {
            lock(gate) {
                if(targets!=signature) {
                    signature=targets; epoch++;next=0;validUntil=0;last=ShowEvidence.Unknown;
                }
                if(targets.Length==0) return ShowEvidence.Unknown;
                if(!busy && now>=next) {
                    int started=epoch;
                    busy=true;next=now+550;
                    ThreadPool.QueueUserWorkItem(delegate {
                        ShowEvidence answer=ShowEvidence.Unknown;
                        try { answer=query()??ShowEvidence.Unknown; } catch(Exception) {}
                        lock(gate) {
                            busy=false;
                            if(epoch==started) { last=answer;validUntil=now+1250; }
                        }
                    });
                }
                return now<validUntil ? last : ShowEvidence.Unknown;
            }
        }
    }
}
