// The icon is drawn here, for the tray and for the exe file.
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace LayoutFix
{
    public static class Look
    {
        public static Bitmap Draw(int size, bool on)
        {
            var b = new Bitmap(size, size); float s = size;
            using (Graphics g = Graphics.FromImage(b))
            using (var shape = new GraphicsPath())
            using (var fill = new LinearGradientBrush(new RectangleF(0, 0, s, s), on ? Color.FromArgb(54, 126, 255) : Color.FromArgb(140, 144, 150), on ? Color.FromArgb(22, 78, 200) : Color.FromArgb(96, 100, 106), 90f))
            using (var font = new Font("Segoe UI", s * 0.62f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var small = new Font("Segoe UI", s * 0.34f, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias; g.Clear(Color.Transparent);
                float r = s * 0.44f, e = s - 0.5f; shape.AddArc(0, 0, r, r, 180, 90); shape.AddArc(e - r, 0, r, r, 270, 90); shape.AddArc(e - r, e - r, r, r, 0, 90); shape.AddArc(0, e - r, r, r, 90, 90); shape.CloseFigure();
                g.FillPath(fill, shape);
                var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                if (size < 32) { using (var big = new Font("Segoe UI", s * 0.82f, FontStyle.Bold, GraphicsUnit.Pixel)) g.DrawString("Я", big, Brushes.White, new RectangleF(-s, -s * 0.48f, s * 3, s * 2), mid); return b; }
                using (var pale = new SolidBrush(Color.FromArgb(190, 255, 255, 255))) g.DrawString("A", small, pale, new RectangleF(-s * 0.24f, -s * 0.24f, s, s), mid);
                g.DrawString("Я", font, Brushes.White, new RectangleF(s * 0.10f, s * 0.10f, s, s), mid);
            }
            return b;
        }
    }
}
