// KoukiOS Manager: the window. Sidebar (6 tabs + language), the tab page, and the fixed status bar with the card.
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Kouki.Manager
{
    /// <summary>A tab. Pages are built once; Relayout places the controls for the current size; Shown refreshes data.</summary>
    public abstract class Page : Panel
    {
        protected Page()
        {
            BackColor = Th.Bg;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }
        public abstract void Relayout();
        public virtual void Shown() { }
        public virtual void CardChanged() { }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Relayout(); Invalidate(true); }
        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr h, string app, string id);
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); try { SetWindowTheme(Handle, "DarkMode_Explorer", null); } catch { } } // dark scrollbar
        /// <summary>Content column like the prototype's max-w-6xl p-8.</summary>
        protected Flow Column(int top = 32) { int w = Math.Min(1152, Width - 64); return new Flow((Width - w) / 2, top, w); }
        protected KLabel Title(Func<string> t) { var l = new KLabel(t, Th.H1, Th.White); Controls.Add(l); return l; }
        protected KLabel Sub(Func<string> t) { var l = new KLabel(t, Th.Body, Th.G400, true); Controls.Add(l); return l; }
        protected T Add<T>(T c) where T : Control { Controls.Add(c); return c; }
        protected static void Busy(params Control[] cs) { foreach (var c in cs) c.Enabled = !Jobs.Busy; }
    }

    public class MainForm : Form
    {
        public static string Version = "0.2.2";
        readonly Panel side = new Panel { Dock = DockStyle.Left, Width = 256, BackColor = Th.Side };
        readonly Panel content = new Panel { Dock = DockStyle.Fill, BackColor = Th.Bg };
        readonly StatusBar status = new StatusBar { Dock = DockStyle.Bottom, Height = 48 };
        readonly KNav[] nav;
        public const int NPages = 7;
        readonly Page[] pages = new Page[NPages];
        readonly Func<Page>[] makers;
        readonly KDropdown lang = new KDropdown();
        public int Current = -1;

        public MainForm()
        {
            Text = "KoukiOS Manager";
            try { Version = Instalacao.VersaoEmbutida(); } catch { }
            var wa = Screen.PrimaryScreen.WorkingArea; // fits a 1366x768 laptop
            ClientSize = new Size(Math.Min(1180, wa.Width - 40), Math.Min(780, wa.Height - 40));
            MinimumSize = new Size(Math.Min(1000, wa.Width), Math.Min(640, wa.Height));
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Th.Bg;
            Font = Th.Body;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Jobs.Ui = this;
            makers = new Func<Page>[] { () => new PageInstall(), () => new PageRoms(), () => new PageCovers(), () => new PagePorts(), () => new PageSaves(), () => new PageSettings(), () => new PageDiag() };
            var names = new Func<string>[]
            {
                () => L.S("Installation", "Instalação", "Instalación"), () => "ROMs", () => L.S("Covers", "Capas", "Carátulas"), () => "Ports",
                () => "Saves", () => L.S("Settings", "Ajustes", "Ajustes"), () => L.S("Diagnostics", "Diagnóstico", "Diagnóstico"),
            };
            var glyphs = new[] { Th.IcoDownload, Th.IcoGame, Th.IcoImage, Th.IcoArchive, Th.IcoSave, Th.IcoSettings, Th.IcoPulse };
            nav = new KNav[NPages];
            for (int i = 0; i < NPages; i++)
            {
                int k = i;
                nav[i] = new KNav(names[i], glyphs[i]);
                nav[i].SetBounds(16, 96 + i * 54, 224, 46);
                nav[i].Click += (s, e) => Show(k);
                side.Controls.Add(nav[i]);
            }
            side.Paint += PaintSide;
            lang.Caption = () => L.S("Language", "Idioma", "Idioma");
            lang.Items = () => L.Names;
            lang.Index = L.Cur;
            lang.Changed += () => L.Set(lang.Index);
            side.Controls.Add(lang);
            side.Resize += (s, e) => lang.SetBounds(16, side.Height - 80, 224, 62);
            Controls.Add(content);
            Controls.Add(side);
            Controls.Add(status);
            L.Changed += () => { lang.Index = L.Cur; Invalidate(true); foreach (var p in pages) p?.Relayout(); };
            Card.Changed += () => { if (InvokeRequired) BeginInvoke(new Action(OnCard)); else OnCard(); };
            Jobs.Changed += () => { status.Invalidate(); foreach (var p in pages) p?.Relayout(); };
            var t = new Timer { Interval = 3000 };
            t.Tick += (s, e) => { if (!Jobs.Busy) Card.Refresh(); };
            t.Start();
            Show(0);
        }

        void OnCard() { status.Invalidate(); foreach (var p in pages) p?.CardChanged(); }

        const int WM_DEVICECHANGE = 0x0219;
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WM_DEVICECHANGE && IsHandleCreated) BeginInvoke(new Action(() => Card.Refresh()));
        }

        public void Show(int i)
        {
            if (i == Current) return;
            if (pages[i] == null) { pages[i] = makers[i](); pages[i].Dock = DockStyle.Fill; content.Controls.Add(pages[i]); }
            for (int k = 0; k < NPages; k++) { nav[k].Selected = k == i; nav[k].Invalidate(); if (pages[k] != null) pages[k].Visible = k == i; }
            Current = i;
            pages[i].Relayout();
            pages[i].Shown();
        }

        public Page PageAt(int i) { Show(i); return pages[i]; }

        void PaintSide(object s, PaintEventArgs e)
        {
            var g = e.Graphics; Th.Smooth(g);
            Th.Fill(g, new RectangleF(24, 24, 36, 36), 9, Th.Ind500);
            Th.Glyph(g, Th.IcoGame, 20, Th.White, new RectangleF(24, 24, 36, 36));
            Th.Text(g, "KoukiOS", Th.Brand, Th.White, new Rectangle(72, 22, 170, 22));
            Th.Text(g, "Manager " + Version, Th.Small, Th.Ind400, new Rectangle(72, 44, 170, 18));
            using (var p = new Pen(Th.Line)) { g.DrawLine(p, 0, 80, side.Width, 80); g.DrawLine(p, side.Width - 1, 0, side.Width - 1, side.Height); }
        }
    }

    /// <summary>Fixed bottom bar: the card (pulsing dot, letter, name, size, free space; click = another card) and the job.</summary>
    public class StatusBar : KControl
    {
        readonly Timer pulse = new Timer { Interval = 60 };
        float phase;
        Rectangle chip;
        public StatusBar()
        {
            BackColor = Th.Status;
            pulse.Tick += (s, e) => { phase = (phase + 0.04f) % 1f; Invalidate(new Rectangle(14, 10, 30, 30)); };
            pulse.Start();
            Cursor = Cursors.Default;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Th.Smooth(g);
            using (var p = new Pen(Th.Hex(0x2a2a2d))) g.DrawLine(p, 0, 0, Width, 0);
            var dot = Card.Present ? Th.Green400 : Th.Red;
            float r = 6 + 6 * phase;
            using (var b = new SolidBrush(Th.A(Card.Present ? Th.Green : Th.Red, 0.6 * (1 - phase)))) g.FillEllipse(b, 30 - r, 24 - r, 2 * r, 2 * r);
            using (var b = new SolidBrush(dot)) g.FillEllipse(b, 26, 20, 8, 8);
            string st = Card.Present ? L.S("SD card: connected", "Cartão SD: conectado", "Tarjeta SD: conectada")
                                     : L.S("No SD card connected", "Nenhum cartão conectado", "Ninguna tarjeta conectada");
            Th.Text(g, st, Th.Bold, Th.G300, new Rectangle(46, 0, 260, Height));
            string ver = "KoukiOS Manager " + MainForm.Version;
            int vw = Th.Width(ver, Th.Mono) + 24;
            var vr = new Rectangle(Width - 24 - vw, 12, vw, 24);
            Th.Text(g, ver, Th.Mono, Th.G500, vr, TextFormatFlags.HorizontalCenter);
            chip = Rectangle.Empty;
            if (Card.Present)
            {
                var d = Card.Drive;
                string kind = Card.Full ? L.S("KoukiOS complete", "KoukiOS completo", "KoukiOS completo") : Card.HasKouki ? L.S("factory + KoukiOS", "fábrica + KoukiOS", "fábrica + KoukiOS") : L.S("factory", "fábrica", "fábrica");
                string c = d == null ? L.S("Test card (a folder on the PC)", "Cartão de teste (uma pasta do PC)", "Tarjeta de prueba (una carpeta del PC)") + $"  |  {kind}"
                         : $"{L.S("Drive", "Unidade", "Unidad")} {d.Name.TrimEnd('\\')}  |  {Card.Label(d)}  |  " + (Card.Total(d) < 0 ? "" : $"{Th.Bytes(Card.Total(d))} · {Th.Bytes(Card.Free(d))} {L.S("free", "livres", "libres")}  |  ") + $"{kind}" +
                           (Card.Drives.Count > 1 ? "  ▾" : "");
                int cw = Th.Width(c, Th.Mono) + 24;
                chip = new Rectangle(vr.X - 12 - cw, 12, cw, 24);
                Th.Fill(g, chip, 6, Th.Side);
                Th.Stroke(g, chip, 6, Th.Line);
                Th.Text(g, c, Th.Mono, Th.G400, chip, TextFormatFlags.HorizontalCenter);
            }
            int x0 = 310, x1 = (chip.IsEmpty ? vr.X : chip.X) - 16;
            if (Jobs.Busy && x1 - x0 > 120)
            {
                Th.Text(g, Jobs.Title, Th.Small, Th.Ind300, new Rectangle(x0, 6, x1 - x0 - 100, 16));
                Th.Fill(g, new RectangleF(x0, 28, x1 - x0, 8), 4, Th.G800);
                if (Jobs.Progress > 0) Th.Fill(g, new RectangleF(x0, 28, (float)((x1 - x0) * Math.Min(1, Jobs.Progress)), 8), 4, Th.Ind500);
            }
            else if (x1 - x0 > 60) Th.Text(g, Jobs.Message, Th.Small, Th.G500, new Rectangle(x0, 0, x1 - x0, Height));
        }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (!chip.Contains(e.Location) || Card.Drives.Count < 2) return;
            var m = new ContextMenuStrip { Renderer = new DarkMenu(), ShowImageMargin = false, BackColor = Th.Side };
            foreach (var d in Card.Drives) { var dd = d; m.Items.Add($"{d.Name}  {Card.Label(d)}", null, (s, a) => Card.Choose(dd)); }
            m.Show(this, new Point(chip.X, -m.PreferredSize.Height - 4));
        }
    }
}
