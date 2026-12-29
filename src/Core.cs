using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Serialization;
using System.Collections.Generic;
using R = System.Drawing.Rectangle;

namespace TalkTimer
{
    public enum Target { Slide, Presenter, Both, All, Device }
    public enum Skin { Night, Paper, Plain }
    public enum Phase { Normal, Soon, Last, Over }

    public sealed class Options
    {
        public int Duration = 600, Alert = 60, Urgent = 15;
        public bool Overtime = true, Auto = true, Keys = true;
        [System.ComponentModel.DefaultValue(false)]
        public bool English;
        public Target Output = Target.Slide;
        public string Device = "";
        public double X = 1, Y = 0;
        public int Size = 1, Opacity = 92;
        public Skin Style = Skin.Night;
        public static int Clamp(int n, int min, int max) { return Math.Max(min, Math.Min(max, n)); }
        public static double Fraction(double n) { return double.IsNaN(n) ? 0 : Math.Max(0, Math.Min(1, n)); }
        public void Normalize()
        {
            Duration = Clamp(Duration,1,35999);
            Alert = Clamp(Alert,0,1800); Urgent = Clamp(Urgent,0,Alert);
            Size = Clamp(Size,0,3); Opacity = Clamp(Opacity,40,100);
            X = Fraction(X); Y = Fraction(Y);
            if (!Enum.IsDefined(typeof(Target),Output)) Output=Target.Slide;
            if (!Enum.IsDefined(typeof(Skin),Style)) Style=Skin.Night;
            Device = Device ?? "";
        }
        public static Options Read(string path)
        {
            try {
                using (var r=XmlReader.Create(path,new XmlReaderSettings {
                    DtdProcessing=DtdProcessing.Prohibit, XmlResolver=null, MaxCharactersInDocument=65536
                })) {
                    var o=(Options)new XmlSerializer(typeof(Options)).Deserialize(r);
                    o.Normalize();
                    return o;
                }
            } catch (Exception) { return new Options(); }
        }
        public bool Write(string path)
        {
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (var file=File.Open(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    new XmlSerializer(typeof(Options)).Serialize(file,this);
                if(File.Exists(path)) File.Replace(temp,path,null);
                else File.Move(temp,path);
                return true;
            } catch (Exception) { return false; }
            finally { try { if(File.Exists(temp)) File.Delete(temp); } catch (Exception) {} }
        }
    }

    // All time arithmetic is based on a monotonic millisecond counter, never on UI ticks.
    public sealed class Clock
    {
        public bool Active { get; private set; }
        public bool Paused { get; private set; }
        public bool Hidden { get; set; }
        public bool Linked { get; private set; }
        public int Total { get; private set; }
        long since, bank;
        public void Start(long now, int duration, bool linked)
        {
            Active=true; Linked=linked; Paused=Hidden=false;
            Total=duration; since=now; bank=duration*1000L;
        }
        public void Stop() { Active=Linked=Paused=Hidden=false; }
        public long Remaining(long now) { return bank - (Paused ? 0 : Math.Max(0,now-since)); }
        public void Pause(long now)
        {
            if(!Active) return;
            bank=Remaining(now); since=now; Paused=!Paused;
        }
        public void Adjust(long now, int seconds)
        {
            if(!Active) return;
            long old=Remaining(now);
            long next=Math.Min(35999000L,Math.Max(0,old)+seconds*1000L);
            if(seconds<0 && old<=0) return;
            bank=Math.Max(0,next); since=now;
            if(old<=0) Total=Math.Max(1,(int)((bank+999)/1000));
            else Total=Options.Clamp(Total+(int)Math.Round((bank-old)/1000.0),1,35999);
            Total=Math.Max(Total,(int)((bank+999)/1000));
        }
        public Reading Read(long now, Options opt)
        {
            long ms=Active ? Remaining(now) : opt.Duration*1000L;
            int total=Active ? Total : opt.Duration;
            return new Reading(ms,total,Paused,opt);
        }
    }

    public struct Reading
    {
        public readonly string Text;
        public readonly double Ratio;
        public readonly Phase Phase;
        public readonly bool Paused;
        public Reading(long ms, int total, bool paused, Options o)
        {
            Paused=paused;
            int sec=ms<=0 ? 0 : (int)((ms+999)/1000);
            Phase = ms<=0 ? Phase.Over :
                sec<=o.Urgent ? Phase.Last : sec<=o.Alert ? Phase.Soon : Phase.Normal;
            Ratio=Options.Fraction(sec/(double)Math.Max(total,1));
            bool extra=o.Overtime && ms<=-1000;
            if(extra) sec=(int)Math.Min(3599999L, -ms/1000);
            Text=(extra?"+":"") + (sec>=3600 ? (sec/3600).ToString()+":" : "") +
                (sec/60%60).ToString("00")+":"+(sec%60).ToString("00");
        }
        public string Key { get {return Text+"/"+Phase+"/"+Paused+"/"+Ratio.ToString("F6");} }
    }

    // A minimized show is still a live session. Debounce only a lost window, never a slide change.
    public sealed class Session
    {
        public readonly Clock Timer = new Clock();
        public bool Present { get; private set; }
        public bool Blocked { get; private set; }
        public bool WaitingForReturn { get { return lost>=0; } }
        long lost=-1, protectUntil=-1;
        readonly HashSet<IntPtr> ids=new HashSet<IntPtr>();
        public void TopologyChanged(long now) { protectUntil=now+5000; }
        public bool Update(long now, List<Surface> views, Options o)
        {
            bool exists=views.Count>0;
            if(exists) {
                bool replaced=Present && ids.Count>0 && !views.Any(v=>ids.Contains(v.Handle));
                if(replaced && now>=protectUntil) {
                    Blocked=false;
                    if(Timer.Linked) Timer.Stop();
                }
                ids.Clear();
                foreach(var v in views) ids.Add(v.Handle);
            }
            if(exists) { lost=-1; Present=true; }
            else if(Present) {
                if(lost<0) lost=now;
                if(now-lost>=1400 && now>=protectUntil) {
                    Present=Blocked=false; lost=-1;
                    if(Timer.Linked) Timer.Stop();
                }
            }
            if(exists && o.Auto && !Timer.Active && !Blocked) {
                Timer.Start(now,o.Duration,true);
                return true;
            }
            return false;
        }
        public void Start(long now, Options o)
        {
            Blocked=false;
            Timer.Start(now,o.Duration,Present);
        }
        public void Stop() { Blocked=Present; Timer.Stop(); }
    }

    public sealed class Display
    {
        public string Name;
        public R Area;
        public bool Primary, Independent;
        public bool Mirrored {get;set;}
        public Display(string name, R area, bool primary, bool independent)
        { Name=name; Area=area; Primary=primary; Independent=independent; }
        public string Title {get {return Label(UiText.Chinese);} }
        internal string Label(UiText text)
        {
            return text.Screen+Name.Substring(Name.LastIndexOf('Y')+1)+
                "    "+Area.Width+" × "+Area.Height+(Primary?"  ·  "+text.Primary:"");
        }
    }
    public sealed class Surface
    {
        public R Area;
        public bool Presenter, Visible;
        public bool Wps {get; internal set;}
        public IntPtr Handle;
        public Surface(IntPtr handle, R area, bool presenter, bool visible)
        { Handle=handle; Area=area; Presenter=presenter; Visible=visible; }
    }
    public static class Routing
    {
        static long Area(R b) { return (long)b.Width*b.Height; }
        public static Display Match(R r, Display[] screens)
        {
            return screens.OrderByDescending(s=>Area(R.Intersect(r,s.Area))).FirstOrDefault();
        }
        // A strict presenter target never falls back to an audience surface or a mirrored output.
        public static List<R> Resolve(Options o, Display[] screens, List<Surface> views, bool linked)
        {
            var result=new List<R>();
            if(screens.Length==0) return result;
            if(linked && !views.Any(v=>v.Visible)) return result;
            if(o.Output==Target.Device || o.Output==Target.All) {
                foreach(var d in screens)
                    if(o.Output==Target.All || string.Equals(d.Name,o.Device,StringComparison.OrdinalIgnoreCase))
                        result.Add(d.Area);
            } else {
                foreach(var v in views.Where(v=>v.Visible)) {
                    if(o.Output==Target.Slide && v.Presenter || o.Output==Target.Presenter && !v.Presenter) continue;
                    var d=Match(v.Area,screens);
                    if(o.Output==Target.Presenter) {
                        if(v.Wps || screens.Length<2 || !d.Independent || !views.Any(a=>!a.Wps && !a.Presenter && a.Visible) ||
                           views.Any(a=>!a.Presenter && a.Visible && d.Area.IntersectsWith(a.Area))) continue;
                    }
                    R r=R.Intersect(v.Area,d.Area);
                    if(r.Width>=100 && r.Height>=55 && !result.Contains(r)) result.Add(r);
                }
                if(views.Count==0 && !linked && o.Output!=Target.Presenter)
                    result.Add((screens.FirstOrDefault(s=>s.Primary)??screens[0]).Area);
            }
            return result;
        }

        public static R Place(R area, Options o, string label)
        {
            // Fit to the shorter dimension, including tall monitors and small windowed shows.
            double scale=Math.Min(area.Width/1280.0,area.Height/720.0);
            int margin=Math.Max(2,(int)Math.Round(scale*19));
            double baseHeight=new[]{37,50,64,82}[o.Size];
            int h=(int)Math.Round(baseHeight*scale);
            double ratio=WidthRatio(label);
            int limit=Math.Min(area.Height-margin*2,(int)((area.Width-margin*2)/ratio));
            h=Math.Min(Math.Max(22,h),Math.Max(1,limit));
            int w=(int)Math.Round(ratio*h);
            int x=area.Left+margin+(int)Math.Round((area.Width-2*margin-w)*o.X);
            int y=area.Top+margin+(int)Math.Round((area.Height-2*margin-h)*o.Y);
            return new R(x,y,w,h);
        }
        public static double WidthRatio(string label)
        { return 2.88+Math.Max(0,label.Length-5)*.345; }
    }
}
