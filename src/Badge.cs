using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using System.ComponentModel;
using System.Collections.Generic;
using Forms=System.Windows.Forms;

namespace TalkTimer
{
    internal static class Art
    {
        static Color Hex(int value) {return Color.FromArgb((value>>16)&255,(value>>8)&255,value&255);}
        static GraphicsPath Rounded(RectangleF r,float radius)
        {
            var path=new GraphicsPath();
            float d=radius*2;
            path.AddArc(r.X,r.Y,d,d,180,90);
            path.AddArc(r.Right-d,r.Y,d,d,270,90);
            path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
            path.AddArc(r.X,r.Bottom-d,d,d,90,90);
            path.CloseFigure();
            return path;
        }
        public static Bitmap Logo(int n)
        {
            var bitmap=new Bitmap(n,n,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(bitmap)) {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.ScaleTransform(n/64f,n/64f);
                using(var p=Rounded(new RectangleF(1,1,62,62),16))
                using(var b=new SolidBrush(Hex(0x10363B))) g.FillPath(b,p);
                using(var pen=new Pen(Hex(0x64F0C3),5.5f)) {
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    g.DrawArc(pen,13,13,38,38,-47,316);
                }
                using(var pen=new Pen(Color.White,5f)) {
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    g.DrawLine(pen,32,19,32,32);
                    g.DrawLine(pen,32,32,41,37);
                }
            }
            return bitmap;
        }
        public static Bitmap Draw(int width,int height,Reading read,Options o)
        {
            var bitmap=new Bitmap(width,height,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(bitmap)) {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                bool light=o.Style==Skin.Paper;
                bool plain=o.Style==Skin.Plain;
                float h=height,w=width;
                Color accent=read.Phase==Phase.Normal ? Hex(light?0x00846B:0x62ECC4) :
                    read.Phase==Phase.Soon ? Hex(light?0xB75B00:0xFFCD69) :
                    Hex(light?0xBE253E:0xFF8085);
                Color text=read.Phase==Phase.Normal ? Hex(light?0x142333:0xFFFFFF) : accent;
                Color background=light ? Hex(0xFCFDFE) : Hex(0x101E2B);
                if(read.Phase==Phase.Over && !plain) {
                    background=Hex(0xB72438); text=accent=Color.White;
                }
                float inset=Math.Max(.65f,h*.015f);
                if(!plain) {
                    using(var path=Rounded(new RectangleF(inset,inset,w-2*inset,h-2*inset),h*.286f))
                    using(var fill=new SolidBrush(Color.FromArgb(o.Opacity*255/100,background)))
                    using(var edge=new Pen(Color.FromArgb(light?45:42,light?Color.Black:Color.White),Math.Max(1,h*.016f))) {
                        g.FillPath(fill,path); g.DrawPath(edge,path);
                    }
                }
                var ring=new RectangleF(.27f*h,.30f*h,.40f*h,.40f*h);
                if(plain) {
                    using(var dark=new Pen(Color.FromArgb(200,13,28,42),h*.108f))
                        g.DrawEllipse(dark,ring);
                }
                using(var rail=new Pen(Color.FromArgb(63,plain?Color.White:text),h*.053f))
                using(var progress=new Pen(accent,h*.056f)) {
                    progress.StartCap=progress.EndCap=LineCap.Round;
                    g.DrawEllipse(rail,ring);
                    if(read.Ratio>=1) g.DrawEllipse(progress,ring);
                    else if(read.Ratio>0)
                        g.DrawArc(progress,ring,-90f,(float)Math.Max(3,360*read.Ratio));
                }
                if(read.Paused) {
                    using(var b=new SolidBrush(accent)) {
                        g.FillRectangle(b,h*.402f,h*.414f,h*.047f,h*.172f);
                        g.FillRectangle(b,h*.492f,h*.414f,h*.047f,h*.172f);
                    }
                } else if(read.Phase==Phase.Over) {
                    using(var b=new SolidBrush(accent)) g.FillRectangle(b,h*.405f,h*.435f,h*.13f,h*.13f);
                }
                using(var face=new Font("Segoe UI Semibold",h*.615f,FontStyle.Regular,GraphicsUnit.Pixel))
                using(var family=face.FontFamily)
                using(var path=new GraphicsPath())
                using(var format=(StringFormat)StringFormat.GenericTypographic.Clone()) {
                    path.AddString(read.Text,family,(int)face.Style,face.Size,new PointF(0,0),format);
                    var bounds=path.GetBounds();
                    float available=w-h*1.09f;
                    float scale=Math.Min(1,available/bounds.Width);
                    using(var mat=new Matrix(scale,0,0,scale,
                        h*.844f+(available-bounds.Width*scale)/2-bounds.Left*scale,
                        h*.5f-(bounds.Top+bounds.Height/2)*scale)) path.Transform(mat);
                    if(plain) {
                        using(var edge=new Pen(Color.FromArgb(224,12,26,39),h*.075f)) {
                            edge.LineJoin=LineJoin.Round; g.DrawPath(edge,path);
                        }
                    }
                    using(var ink=new SolidBrush(text)) g.FillPath(ink,path);
                }
            }
            return bitmap;
        }
        public static BitmapSource Source(Bitmap b)
        {
            var data=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
            try {
                var img=BitmapSource.Create(b.Width,b.Height,96,96,System.Windows.Media.PixelFormats.Pbgra32,
                    null,data.Scan0,data.Stride*b.Height,data.Stride);
                img.Freeze(); return img;
            } finally { b.UnlockBits(data); }
        }
    }

    // Using a native layered popup keeps the overlay in physical coordinates. It has no input focus.
    internal sealed class Badge : Forms.NativeWindow, IDisposable
    {
        [StructLayout(LayoutKind.Sequential,Pack=1)] struct Blend { public byte Operation,Flags,Alpha,Format; }
        [StructLayout(LayoutKind.Sequential)] struct Info
        {
            public int Header,Width,Height;
            public short Planes,Bits;
            public int Compression,Size,Xppm,Yppm,Used,Important;
        }
        [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dc,ref Point dest,ref Size size,IntPtr src,ref Point origin,int key,ref Blend blend,uint flags);
        [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int cx,int cy,uint flags);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc,ref Info header,uint usage,out IntPtr bits,IntPtr section,uint offset);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        Rectangle last;
        string lastKey;
        long shown;
        public Badge()
        {
            var cp=new Forms.CreateParams { Caption="TalkTimer.Overlay", Style=unchecked((int)0x80000000),
                ExStyle=0x08000000|0x80000|0x80|0x20|0x8, Width=1,Height=1 };
            CreateHandle(cp);
        }
        protected override void WndProc(ref Forms.Message m)
        {
            if(m.Msg==0x84) {m.Result=(IntPtr)(-1);return;} // HTTRANSPARENT
            if(m.Msg==0x21) {m.Result=(IntPtr)3;return;} // MA_NOACTIVATE
            if(m.Msg==0x2E0) return;
            base.WndProc(ref m);
        }
        void Paint(Rectangle area,Reading r,Options o)
        {
            int w=area.Width,h=area.Height;
            var info=new Info { Header=40,Width=w,Height=-h,Planes=1,Bits=32 };
            IntPtr bits;
            IntPtr dc=CreateCompatibleDC(IntPtr.Zero);
            if(dc==IntPtr.Zero) throw new Win32Exception();
            IntPtr dib=IntPtr.Zero,previous=IntPtr.Zero;
            try {
                dib=CreateDIBSection(dc,ref info,0,out bits,IntPtr.Zero,0);
                if(dib==IntPtr.Zero) throw new Win32Exception();
                previous=SelectObject(dc,dib);
                using(var b=Art.Draw(w,h,r,o)) {
                    var data=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
                    try { CopyMemory(bits,data.Scan0,(UIntPtr)(w*h*4)); }
                    finally {b.UnlockBits(data);}
                }
                var dest=area.Location; var size=area.Size; var origin=Point.Empty;
                var blend=new Blend {Alpha=(byte)(o.Style==Skin.Plain?o.Opacity*255/100:255),Format=1};
                if(!UpdateLayeredWindow(Handle,IntPtr.Zero,ref dest,ref size,dc,ref origin,0,ref blend,2))
                    throw new Win32Exception();
            } finally {
                if(previous!=IntPtr.Zero) SelectObject(dc,previous);
                if(dib!=IntPtr.Zero) DeleteObject(dib);
                DeleteDC(dc);
            }
        }
        [DllImport("kernel32.dll",EntryPoint="RtlMoveMemory")]
        static extern void CopyMemory(IntPtr dst,IntPtr src,UIntPtr count);
        public void Put(Rectangle rect, Reading r,Options o,long now)
        {
            string k=r.Key+"/"+o.Style+"/"+o.Opacity;
            bool dirty=lastKey!=k || last.Size!=rect.Size;
            if(dirty) Paint(rect,r,o);
            if(dirty || rect!=last || now-shown>=900) {
                if(!SetWindowPos(Handle,(IntPtr)(-1),rect.X,rect.Y,rect.Width,rect.Height,0x10|0x40|0x0200))
                    throw new Win32Exception();
                shown=now;
            }
            last=rect; lastKey=k;
        }
        public void Dispose() { if(Handle!=IntPtr.Zero) DestroyHandle(); }
    }
    internal sealed class Overlays : IDisposable
    {
        readonly List<Badge> list=new List<Badge>();
        public void Draw(List<Rectangle> targets, Options o, Reading r, long now)
        {
            while(list.Count>targets.Count) { list[list.Count-1].Dispose(); list.RemoveAt(list.Count-1); }
            for(int i=0;i<targets.Count;i++) {
                if(list.Count==i) list.Add(new Badge());
                list[i].Put(Routing.Place(targets[i],o,r.Text),r,o,now);
            }
        }
        public void Dispose() { foreach(var h in list) h.Dispose(); list.Clear(); }
    }
}
