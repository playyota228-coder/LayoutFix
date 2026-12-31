// Writes the icon file of the program: Icon.exe OUT.ico
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using LayoutFix;

static class IconFile
{
    static void Main(string[] a)
    {
        int[] sizes = { 16, 20, 24, 32, 48, 64, 128, 256 }; var parts = new List<byte[]>();
        foreach (int s in sizes) using (Bitmap b = Look.Draw(s, true)) using (var m = new MemoryStream()) { b.Save(m, ImageFormat.Png); parts.Add(m.ToArray()); }
        using (var w = new BinaryWriter(File.Create(a[0])))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length); int at = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++) { w.Write((byte)(sizes[i] % 256)); w.Write((byte)(sizes[i] % 256)); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(parts[i].Length); w.Write(at); at += parts[i].Length; }
            foreach (byte[] p in parts) w.Write(p);
        }
    }
}
