using System;
using System.Drawing.Imaging;
using System.IO;
namespace TalkTimer {
    class Icons {
        public static void Main() {
            int[] sizes={16,20,24,32,40,48,64,128,256};
            using(var w=new BinaryWriter(File.Create("work/TalkTimer.ico"))) {
                w.Write((short)0);w.Write((short)1);w.Write((short)sizes.Length);
                int offset=6+16*sizes.Length;
                foreach(var size in sizes) {
                    using(var logo=Art.Logo(size))
                    using(var buf=new MemoryStream()) {
                        logo.Save(buf,ImageFormat.Png);
                        w.Write((byte)size);w.Write((byte)size);w.Write((short)0);
                        w.Write((short)1);w.Write((short)32);w.Write((int)buf.Length);w.Write(offset);
                        long index=w.BaseStream.Position;
                        w.Seek(offset,SeekOrigin.Begin);w.Write(buf.ToArray());
                        offset+=(int)buf.Length;w.Seek((int)index,SeekOrigin.Begin);
                    }
                }
            }
            foreach(var screen in Desktop.Screens()) Console.WriteLine("Screen={0} Area={1} Unique={2}",screen.Name,screen.Area,screen.Independent);
            Console.WriteLine("Visible presentation surfaces: "+Desktop.Shows().Count);
        }
    }
}
