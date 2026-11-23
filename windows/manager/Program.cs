// KoukiOS Manager entry point.
//   (no arguments)                 the window
//   --helper <pipe> --write|--system ...   the elevated helper (started by the window, only to write a disk)
//   --capture <folder>             draws every tab in the 3 languages to PNG files and exits (documentation, tests)
//   --measure <file>               writes the ms from process start to the first painted window, then keeps running
//   --card <folder>                use a folder as the card (tests on a PC without a card)
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace Kouki.Manager
{
    static class Program
    {
        [STAThread]
        static int Main(string[] a)
        {
            if (a.Length > 2 && a[0] == "--helper") return Helper.Run(a);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            int ci = Array.IndexOf(a, "--card");
            if (ci >= 0 && ci + 1 < a.Length)
            {
                Card.Override = Path.GetFullPath(a[ci + 1]);
                PageSaves.TestPcDir = Path.Combine(Path.GetDirectoryName(Card.Override.TrimEnd('\\')), "pcsaves");
            }
            L.Init();
            Card.Refresh(true);
            var form = new MainForm();
            int mi = Array.IndexOf(a, "--measure");
            if (mi >= 0 && mi + 1 < a.Length)
            {
                string f = a[mi + 1];
                form.Shown += (s, e) => form.BeginInvoke(new Action(() =>
                    File.WriteAllText(f, ((DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds).ToString("0"))));
            }
            int cap = Array.IndexOf(a, "--capture");
            if (cap >= 0 && cap + 1 < a.Length)
            {
                string dir = a[cap + 1];
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(0, 0);
                form.Shown += (s, e) => form.BeginInvoke(new Action(() => { Capture(form, dir); form.Close(); }));
            }
            Application.Run(form);
            return 0;
        }

        static void Shot(Form f, string file)
        {
            for (int i = 0; i < 6; i++) Application.DoEvents();
            using (var b = new Bitmap(f.ClientSize.Width, f.ClientSize.Height))
            {
                f.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height));
                // DrawToBitmap includes the title bar: keep only the client area
                var origin = f.PointToScreen(Point.Empty);
                int dx = origin.X - f.Left, dy = origin.Y - f.Top;
                using (var full = new Bitmap(f.Width, f.Height))
                {
                    f.DrawToBitmap(full, new Rectangle(0, 0, f.Width, f.Height));
                    using (var g = Graphics.FromImage(b)) g.DrawImage(full, new Rectangle(0, 0, b.Width, b.Height), new Rectangle(dx, dy, b.Width, b.Height), GraphicsUnit.Pixel);
                }
                b.Save(file, ImageFormat.Png);
            }
        }

        static void Capture(MainForm f, string dir)
        {
            Directory.CreateDirectory(dir);
            string[] names = { "1_install", "2_roms", "3_covers", "4_ports", "5_saves", "6_settings", "7_diagnostics" };
            for (int lang = 0; lang < 3; lang++)
            {
                L.Set(lang, false); // screenshots do not change the user's language
                for (int t = 0; t < MainForm.NPages; t++)
                {
                    var p = f.PageAt(t);
                    p.Shown();
                    for (int k = 0; k < 20; k++) { Application.DoEvents(); System.Threading.Thread.Sleep(15); }
                    Shot(f, Path.Combine(dir, $"{names[t]}_{L.Codes[lang]}.png"));
                }
                if (f.PageAt(0) is PageInstall pi) { pi.Choose(2); Shot(f, Path.Combine(dir, $"1_install_selected_{L.Codes[lang]}.png")); pi.Choose(-1); }
            }
        }
    }
}
