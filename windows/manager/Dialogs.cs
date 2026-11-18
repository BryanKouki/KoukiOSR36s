// KoukiOS Manager: dark dialogs (message, yes/no, typed confirmation, pick one from a list).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Kouki.Manager
{
    public static class Dlg
    {
        class Win : Form
        {
            public Win(string title, int w, int h)
            {
                Text = title; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
                StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(w, h); BackColor = Th.Bg; ForeColor = Th.G200; Font = Th.Body;
                KeyPreview = true;
            }
            protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } base.OnKeyDown(e); }
        }

        static KLabel Text(Form f, string glyph, Color gc, string title, string msg, int w, out int y)
        {
            var box = new KControlHost(glyph, gc) { Bounds = new Rectangle(24, 24, 48, 48) };
            f.Controls.Add(box);
            var t = new KLabel(() => title, Th.H3, Th.White) { Bounds = new Rectangle(88, 24, w - 112, 28) };
            f.Controls.Add(t);
            int h = Th.WrapHeight(msg, Th.Body, w - 112);
            var m = new KLabel(() => msg, Th.Body, Th.G300, true) { Bounds = new Rectangle(88, 58, w - 112, h + 4) };
            f.Controls.Add(m);
            y = Math.Max(90, 58 + h + 18);
            return m;
        }

        class KControlHost : KControl
        {
            readonly string glyph; readonly Color c;
            public KControlHost(string g, Color col) { glyph = g; c = col; }
            protected override void OnPaint(PaintEventArgs e)
            {
                Th.Smooth(e.Graphics);
                Th.Fill(e.Graphics, new RectangleF(0, 0, Width, Height), 14, Th.A(c, 0.18));
                Th.Glyph(e.Graphics, glyph, 24, c, new RectangleF(0, 0, Width, Height));
            }
        }

        static KButton Btn(Form f, Func<string> l, KStyle s, DialogResult r, int x, int y)
        {
            var b = new KButton(l, null, s);
            b.SetBounds(x, y, Math.Max(110, b.PreferredWidth), 40);
            b.Click += (o, e) => { f.DialogResult = r; f.Close(); };
            f.Controls.Add(b);
            return b;
        }

        public static void Error(IWin32Window owner, string title, string msg) => Show(owner, title, msg, Th.IcoWarn, Th.Red);
        public static void Info(IWin32Window owner, string title, string msg) => Show(owner, title, msg, Th.IcoInfo, Th.Ind400);

        public static void Show(IWin32Window owner, string title, string msg, string glyph, Color c)
        {
            using (var f = new Win(title, 560, 200))
            {
                Text(f, glyph, c, title, msg, 560, out int y);
                f.ClientSize = new Size(560, y + 64);
                Btn(f, () => "OK", KStyle.Primary, DialogResult.OK, 560 - 134, y + 4);
                f.ShowDialog(owner);
            }
        }

        public static bool Confirm(IWin32Window owner, string title, string msg, string yes, bool danger = false)
        {
            using (var f = new Win(title, 580, 200))
            {
                Text(f, danger ? Th.IcoWarn : Th.IcoInfo, danger ? Th.Amber : Th.Ind400, title, msg, 580, out int y);
                f.ClientSize = new Size(580, y + 64);
                var ok = Btn(f, () => yes, danger ? KStyle.Danger : KStyle.Primary, DialogResult.OK, 0, y + 4);
                ok.Left = 580 - 24 - ok.Width;
                var no = Btn(f, () => L.S("Cancel", "Cancelar", "Cancelar"), KStyle.Secondary, DialogResult.Cancel, 0, y + 4);
                no.Left = ok.Left - 12 - no.Width;
                return f.ShowDialog(owner) == DialogResult.OK;
            }
        }

        /// <summary>Before erasing a card: the summary, then the user types the card's name exactly.</summary>
        public static bool TypeToConfirm(IWin32Window owner, string title, string msg, string mustType)
        {
            using (var f = new Win(title, 620, 300))
            {
                Text(f, Th.IcoWarn, Th.Amber, title, msg, 620, out int y);
                var hint = new KLabel(() => L.S("To confirm, type the card's name: ", "Para confirmar, digite o nome do cartão: ", "Para confirmar, escribe el nombre de la tarjeta: ") + mustType,
                                      Th.Bold, Th.Amber, true) { Bounds = new Rectangle(88, y, 620 - 112, 40) };
                f.Controls.Add(hint);
                var input = new KInput { Bounds = new Rectangle(88, y + 44, 620 - 112, 40) };
                f.Controls.Add(input);
                f.ClientSize = new Size(620, y + 44 + 40 + 76);
                var ok = Btn(f, () => L.S("Erase and write", "Apagar e gravar", "Borrar y grabar"), KStyle.Danger, DialogResult.OK, 0, y + 100);
                ok.Left = 620 - 24 - ok.Width;
                ok.Enabled = false;
                input.Box.TextChanged += (s, e) => ok.Enabled = string.Equals(input.Text.Trim(), mustType.Trim(), StringComparison.OrdinalIgnoreCase);
                var no = Btn(f, () => L.S("Cancel", "Cancelar", "Cancelar"), KStyle.Secondary, DialogResult.Cancel, 0, y + 100);
                no.Left = ok.Left - 12 - no.Width;
                f.Shown += (s, e) => input.Box.Focus();
                return f.ShowDialog(owner) == DialogResult.OK;
            }
        }

        /// <summary>Pick one of items (e.g. the console for a .zip); -1 = cancelled.</summary>
        public static int Pick(IWin32Window owner, string title, string msg, IList<string> items)
        {
            using (var f = new Win(title, 560, 520))
            {
                Text(f, Th.IcoGame, Th.Ind400, title, msg, 560, out int y);
                int chosen = -1;
                var grid = new KGrid { Bounds = new Rectangle(24, y, 512, 520 - y - 80), ItemHeight = 38, Gap = 4, MultiSelect = false, Count = () => items.Count };
                grid.DrawItem = (g, i, r, h, s) =>
                {
                    Th.Fill(g, r, 8, s ? Th.A(Th.Ind600, 0.35) : h ? Th.Hover : Th.Side);
                    Th.Text(g, items[i], Th.Body, Th.G200, new Rectangle(r.X + 14, r.Y, r.Width - 20, r.Height));
                };
                grid.ItemClick += (i, e) => { chosen = i; if (e.Clicks > 1) { f.DialogResult = DialogResult.OK; f.Close(); } };
                f.Controls.Add(grid);
                var ok = Btn(f, () => "OK", KStyle.Primary, DialogResult.OK, 560 - 134, 520 - 60);
                var no = Btn(f, () => L.S("Cancel", "Cancelar", "Cancelar"), KStyle.Secondary, DialogResult.Cancel, 0, 520 - 60);
                no.Left = ok.Left - 12 - no.Width;
                return f.ShowDialog(owner) == DialogResult.OK ? chosen : -1;
            }
        }
    }
}
