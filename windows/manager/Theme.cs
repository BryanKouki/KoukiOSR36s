// KoukiOS Manager: colours, fonts, icons and drawing helpers (the prototype's dark theme, Tailwind values).
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Kouki.Manager
{
    public static class Th
    {
        public static readonly Color Bg = Hex(0x1c1c1e), Side = Hex(0x232326), Line = Hex(0x333333), Line2 = Hex(0x444444), Hover = Hex(0x2c2c30),
            Status = Hex(0x18181a), Ind600 = Hex(0x4f46e5), Ind500 = Hex(0x6366f1), Ind400 = Hex(0x818cf8), Ind300 = Hex(0xa5b4fc),
            Ind900 = Hex(0x312e81), G800 = Hex(0x1f2937), G700 = Hex(0x374151), G600 = Hex(0x4b5563), G500 = Hex(0x6b7280), G400 = Hex(0x9ca3af),
            G300 = Hex(0xd1d5db), G200 = Hex(0xe5e7eb), White = Color.White, Green = Hex(0x22c55e), Green400 = Hex(0x4ade80),
            Red = Hex(0xf87171), RedBg = Hex(0x2a2325), Amber = Hex(0xfbbf24), Blue = Hex(0x60a5fa);

        public static Color Hex(int rgb) => Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
        public static Color A(Color c, double a) => Color.FromArgb((int)(a * 255), c);

        // in pixels: the layout is in pixels too, so text and boxes keep their proportion at any Windows scaling
        static Font F(string n, float px, FontStyle s = FontStyle.Regular) => new Font(n, px, s, GraphicsUnit.Pixel);
        public static readonly Font Body = F("Segoe UI", 13), Small = F("Segoe UI", 11), Bold = F("Segoe UI", 13, FontStyle.Bold),
            H1 = F("Segoe UI", 28, FontStyle.Bold), H3 = F("Segoe UI", 17, FontStyle.Bold), Brand = F("Segoe UI", 17, FontStyle.Bold),
            Mono = F("Consolas", 11), Upper = F("Segoe UI", 10, FontStyle.Bold), Big = F("Segoe UI", 16);

        // icons: Segoe MDL2 Assets (part of Windows 10/11, nothing shipped)
        static readonly System.Collections.Generic.Dictionary<float, Font> icons = new System.Collections.Generic.Dictionary<float, Font>();
        public static Font Icon(float size)
        {
            if (!icons.TryGetValue(size, out var f)) icons[size] = f = new Font("Segoe MDL2 Assets", size, GraphicsUnit.Pixel);
            return f;
        }
        public const string IcoDownload = "", IcoGame = "", IcoImage = "", IcoSave = "", IcoSettings = "",
            IcoPulse = "", IcoChevron = "", IcoDrive = "", IcoUpload = "", IcoSearch = "", IcoRefresh = "",
            IcoCpu = "", IcoUndo = "", IcoCheck = "", IcoWarn = "", IcoPlay = "", IcoWrench = "",
            IcoMonitor = "", IcoRight = "", IcoLeft = "", IcoCode = "", IcoArchive = "", IcoFolder = "",
            IcoCheckBox = "", IcoBox = "", IcoGlobe = "", IcoTrash = "", IcoInfo = "", IcoAdd = "";

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Fill(Graphics g, RectangleF r, float rad, Color c)
        {
            using (var p = Round(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void Stroke(Graphics g, RectangleF r, float rad, Color c, float w = 1)
        {
            var q = new RectangleF(r.X + w / 2, r.Y + w / 2, r.Width - w, r.Height - w);
            using (var p = Round(q, rad)) using (var pen = new Pen(c, w)) g.DrawPath(pen, p);
        }

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        }

        /// <summary>Text with GDI (crisp ClearType); flags: left/centre, one line with ellipsis or word wrap.</summary>
        public static void Text(Graphics g, string s, Font f, Color c, Rectangle r, TextFormatFlags extra = 0)
        {
            TextRenderer.DrawText(g, s ?? "", f, r, c, TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                                                  TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | extra);
        }

        public static void Wrap(Graphics g, string s, Font f, Color c, Rectangle r)
        {
            TextRenderer.DrawText(g, s ?? "", f, r, c, TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }

        public static int WrapHeight(string s, Font f, int width) =>
            TextRenderer.MeasureText(s ?? "", f, new Size(width, 10000), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height;

        public static int Width(string s, Font f) => TextRenderer.MeasureText(s ?? "", f, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;

        public static void Glyph(Graphics g, string glyph, float size, Color c, RectangleF r)
        {
            using (var b = new SolidBrush(c))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                var old = g.TextRenderingHint;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.DrawString(glyph, Icon(size), b, r, sf);
                g.TextRenderingHint = old;
            }
        }

        public static string Bytes(long b) => b >= 1L << 30 ? $"{b / (double)(1L << 30):0.0} GB" : b >= 1 << 20 ? $"{b / (double)(1 << 20):0.0} MB" : $"{Math.Max(1, b / 1024)} KB";
    }
}
