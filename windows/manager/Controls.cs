// KoukiOS Manager: owner-drawn controls in the prototype's look. Texts are functions, so a language switch is only a repaint.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Kouki.Manager
{
    /// <summary>Base: double-buffered, transparent to its parent's colour, hover tracking.</summary>
    public class KControl : Control
    {
        protected bool hover, down;
        public KControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = Th.Body;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected Color ParentColor() { for (var p = Parent; p != null; p = p.Parent) if (p.BackColor.A == 255) return p.BackColor; return Th.Bg; }
        protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(BackColor.A == 255 ? BackColor : ParentColor());
    }

    public enum KStyle { Primary, Secondary, Ghost, Light, Danger }

    public class KButton : KControl
    {
        public Func<string> Label = () => "";
        public string Glyph;
        public KStyle Style;
        public bool Big;
        public KButton(Func<string> label, string glyph = null, KStyle style = KStyle.Primary) { Label = label; Glyph = glyph; Style = style; Cursor = Cursors.Hand; Height = 40; }
        public int PreferredWidth => Th.Width(Label(), Big ? Th.Bold : Th.Body) + (Glyph != null ? 30 : 0) + (Big ? 64 : 36);
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Th.Smooth(g);
            var r = new RectangleF(0, 0, Width, Height);
            Color bg, fg = Th.White, br = Color.Empty;
            switch (Style)
            {
                case KStyle.Primary: bg = !Enabled ? Th.G800 : hover ? Th.Ind500 : Th.Ind600; fg = Enabled ? Th.White : Th.G500; break;
                case KStyle.Light: bg = !Enabled ? Th.G800 : hover ? Th.G200 : Th.White; fg = Enabled ? Color.Black : Th.G500; break;
                case KStyle.Danger: bg = hover ? Th.A(Th.Red, 0.25) : Th.A(Th.Red, 0.12); fg = Th.Red; br = Th.A(Th.Red, 0.4); break;
                case KStyle.Ghost: bg = hover && Enabled ? Th.Hover : ParentColor(); fg = Enabled ? Th.G300 : Th.G600; break;
                default: bg = hover && Enabled ? Th.Hover : Th.Side; fg = Enabled ? Th.White : Th.G600; br = Th.Line; break;
            }
            Th.Fill(g, r, Big ? 10 : 9, bg);
            if (br != Color.Empty) Th.Stroke(g, r, Big ? 10 : 9, br);
            var f = Big || Style == KStyle.Light ? Th.Bold : Th.Body;
            int tw = Th.Width(Label(), f), gw = Glyph != null ? 26 : 0, x = (Width - tw - gw) / 2;
            if (Glyph != null) Th.Glyph(g, Glyph, 16, Style == KStyle.Secondary && Enabled ? Th.G400 : fg, new RectangleF(x, 0, 20, Height));
            Th.Text(g, Label(), f, fg, new Rectangle(x + gw, 0, tw + 4, Height));
        }
    }

    /// <summary>Sidebar entry: icon + name; selected = indigo pill.</summary>
    public class KNav : KControl
    {
        public Func<string> Label; public string Glyph; public bool Selected;
        public KNav(Func<string> l, string glyph) { Label = l; Glyph = glyph; Cursor = Cursors.Hand; Height = 46; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Th.Smooth(g);
            if (Selected) Th.Fill(g, new RectangleF(0, 0, Width, Height), 12, Th.Ind600);
            else if (hover) Th.Fill(g, new RectangleF(0, 0, Width, Height), 12, Th.Hover);
            var c = Selected ? Th.White : hover ? Th.G200 : Th.G400;
            Th.Glyph(g, Glyph, 17, c, new RectangleF(14, 0, 22, Height));
            Th.Text(g, Label(), Selected ? Th.Bold : Th.Body, c, new Rectangle(48, 0, Width - 52, Height));
        }
    }

    /// <summary>Installation choice card (prototype): icon in a circle, title, text, indigo border when chosen.</summary>
    public class KChoice : KControl
    {
        public Func<string> Title, Desc, Image; public string Glyph; public Color IconBg, IconFg; public bool Selected, Ping;
        public KChoice() { Cursor = Cursors.Hand; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Th.Smooth(g);
            var r = new RectangleF(0, 0, Width, Height);
            Th.Fill(g, r, 16, Selected ? Th.A(Th.Ind500, 0.10) : Th.Side);
            Th.Stroke(g, r, 16, Selected ? Th.Ind500 : hover ? Th.G500 : Th.Line, 2);
            using (var b = new SolidBrush(IconBg)) g.FillEllipse(b, 24, 24, 48, 48);
            if (Ping) using (var b = new SolidBrush(Th.Green)) g.FillEllipse(b, 62, 22, 12, 12);
            Th.Glyph(g, Glyph, 22, IconFg, new RectangleF(24, 24, 48, 48));
            Th.Text(g, Title(), Th.H3, Th.White, new Rectangle(24, 86, Width - 48, 28));
            Th.Wrap(g, Desc(), Th.Body, Th.G400, new Rectangle(24, 118, Width - 48, 60));
            Th.Wrap(g, Image(), Th.Small, Selected ? Th.Ind300 : Th.G500, new Rectangle(24, Height - 54, Width - 48, 44));
        }
    }

    /// <summary>"Filtrar por:" dropdown: label above, a button with the value and a chevron; the list pops up below.</summary>
    public class KDropdown : KControl
    {
        public Func<string> Caption; public Func<IList<string>> Items = () => new string[0]; public int Index { get; set; }
        public event Action Changed;
        public KDropdown() { Cursor = Cursors.Hand; Height = 62; Width = 192; }
        public string Value => Items().Count > Index ? Items()[Index] : "";
        Rectangle Btn => new Rectangle(0, Caption == null ? 0 : 18, Width, 42);
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Th.Smooth(g);
            if (Caption != null) Th.Text(g, Caption().ToUpperInvariant(), Th.Upper, Th.G400, new Rectangle(0, 0, Width, 14), TextFormatFlags.Right);
            var b = Btn;
            Th.Fill(g, b, 12, hover && Enabled ? Th.Hover : Th.Side);
            Th.Stroke(g, b, 12, Th.Line);
            Th.Text(g, Value, Th.Body, Enabled ? Th.White : Th.G500, new Rectangle(b.X + 16, b.Y, b.Width - 44, b.Height));
            Th.Glyph(g, Th.IcoChevron, 11, Th.G400, new RectangleF(b.Right - 34, b.Y, 20, b.Height));
        }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (!Btn.Contains(e.Location)) return;
            var m = new ContextMenuStrip { Renderer = new DarkMenu(), ShowImageMargin = false, Font = Th.Body, BackColor = Th.Side, ForeColor = Th.G300 };
            var items = Items();
            for (int i = 0; i < items.Count; i++)
            {
                int k = i;
                var it = new ToolStripMenuItem(items[i]) { AutoSize = false, Width = Width - 2, Height = 36, ForeColor = Th.G300 };
                it.Click += (s, a) => { Index = k; Invalidate(); Changed?.Invoke(); };
                m.Items.Add(it);
            }
            m.MaximumSize = new Size(Width, 420);
            m.Show(this, new Point(Btn.Right - Width, Btn.Bottom + 6));
        }
    }

    /// <summary>Dropdown with check boxes ("Filtro capa ⌄"): several can be on; none on = no filter. The list stays open while
    /// boxes are ticked.</summary>
    public class KCheckDropdown : KDropdown
    {
        public bool[] Checked = new bool[0];
        public Func<string> NoneText = () => "";
        public KCheckDropdown()
        {
            Items = () => new string[0];
        }
        public string Summary()
        {
            var it = Items();
            if (Checked.Length != it.Count) Array.Resize(ref Checked, it.Count);
            var on = Enumerable.Range(0, it.Count).Where(i => Checked[i]).Select(i => it[i]).ToList();
            return on.Count == 0 ? NoneText() : on.Count == 1 ? on[0] : string.Join(", ", on);
        }
        public new event Action Changed;
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Th.Smooth(g);
            if (Caption != null) Th.Text(g, Caption().ToUpperInvariant(), Th.Upper, Th.G400, new Rectangle(0, 0, Width, 14), TextFormatFlags.Right);
            var b = new Rectangle(0, Caption == null ? 0 : 18, Width, 42);
            bool any = Checked.Any(x => x);
            Th.Fill(g, b, 12, hover && Enabled ? Th.Hover : Th.Side);
            Th.Stroke(g, b, 12, any ? Th.Ind500 : Th.Line);
            Th.Text(g, Summary(), Th.Body, Enabled ? Th.White : Th.G500, new Rectangle(b.X + 16, b.Y, b.Width - 44, b.Height));
            Th.Glyph(g, Th.IcoChevron, 11, Th.G400, new RectangleF(b.Right - 34, b.Y, 20, b.Height));
        }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            var b = new Rectangle(0, Caption == null ? 0 : 18, Width, 42);
            if (!b.Contains(e.Location)) return;
            var items = Items();
            if (Checked.Length != items.Count) Array.Resize(ref Checked, items.Count);
            var m = new ContextMenuStrip { Renderer = new DarkMenu(), ShowImageMargin = false, Font = Th.Body, BackColor = Th.Side, ForeColor = Th.G300 };
            for (int i = 0; i < items.Count; i++)
            {
                int k = i;
                var it = new ToolStripMenuItem((Checked[k] ? "☑  " : "☐  ") + items[k]) { AutoSize = false, Width = Math.Max(Width, 240) - 2, Height = 36 };
                it.Click += (s, a) => { Checked[k] = !Checked[k]; it.Text = (Checked[k] ? "☑  " : "☐  ") + items[k]; Invalidate(); Changed?.Invoke(); };
                m.Items.Add(it);
            }
            m.Closing += (s, a) => { if (a.CloseReason == ToolStripDropDownCloseReason.ItemClicked) a.Cancel = true; }; // stays open while ticking
            m.Show(this, new Point(b.Right - Math.Max(Width, 240), b.Bottom + 6));
        }
    }

    public class DarkMenu : ToolStripProfessionalRenderer
    {
        public DarkMenu() : base(new DarkColors()) { RoundedEdges = true; }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var r = new Rectangle(2, 0, e.Item.Width - 4, e.Item.Height);
            using (var b = new SolidBrush(e.Item.Selected ? Th.Ind600 : Th.Side)) e.Graphics.FillRectangle(b, r);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Selected ? Th.White : Th.G300;
            e.TextRectangle = new Rectangle(14, e.TextRectangle.Y, e.Item.Width - 20, e.TextRectangle.Height);
            base.OnRenderItemText(e);
        }
        class DarkColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Th.Side;
            public override Color MenuBorder => Th.Line;
            public override Color MenuItemBorder => Th.Ind600;
            public override Color MenuItemSelected => Th.Ind600;
        }
    }

    /// <summary>Rounded panel; optional header strip with an icon and a title (prototype's sections).</summary>
    public class KBox : Panel
    {
        public Func<string> Title; public string Glyph; public Color GlyphColor = Th.Ind400, Fill = Th.Side, Border = Th.Line;
        public int HeaderHeight => Title == null ? 0 : 58;
        public KBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Th.Side;
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            Color outside = Th.Bg;
            for (var p = Parent; p != null; p = p.Parent) if (p.BackColor.A == 255) { outside = p.BackColor; break; }
            g.Clear(outside);
            Th.Smooth(g);
            var r = new RectangleF(0, 0, Width, Height);
            Th.Fill(g, r, 16, Fill);
            if (Title != null)
            {
                using (var clip = Th.Round(r, 16)) { g.SetClip(clip); using (var b = new SolidBrush(Th.A(Th.Bg, 0.5))) g.FillRectangle(b, 0, 0, Width, HeaderHeight); g.ResetClip(); }
                using (var pen = new Pen(Border)) g.DrawLine(pen, 0, HeaderHeight, Width, HeaderHeight);
                Th.Glyph(g, Glyph, 18, GlyphColor, new RectangleF(18, 0, 24, HeaderHeight));
                Th.Text(g, Title(), Th.H3, Th.White, new Rectangle(52, 0, Width - 70, HeaderHeight));
            }
            Th.Stroke(g, r, 16, Border);
        }
    }

    /// <summary>Text drawn on the page: title, subtitle, wrapped paragraphs.</summary>
    public class KLabel : KControl
    {
        public Func<string> Value; public Font TextFont = Th.Body; public Color Color = Th.G400; public bool WrapText; public TextFormatFlags Align;
        public KLabel(Func<string> v, Font f = null, Color? c = null, bool wrap = false)
        {
            Value = v; TextFont = f ?? Th.Body; Color = c ?? Th.G400; WrapText = wrap;
            SetStyle(ControlStyles.Selectable, false);
        }
        public int Measure(int width) => WrapText ? Th.WrapHeight(Value(), TextFont, width) : TextFont.Height + 4;
        protected override void OnPaint(PaintEventArgs e)
        {
            if (WrapText) Th.Wrap(e.Graphics, Value(), TextFont, Color, ClientRectangle);
            else Th.Text(e.Graphics, Value(), TextFont, Color, ClientRectangle, Align);
        }
    }

    public class KProgress : KControl
    {
        public double Value; public Func<string> Caption = () => "";
        public KProgress() { Height = 40; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Th.Smooth(g);
            Th.Text(g, Caption(), Th.Body, Th.Ind300, new Rectangle(0, 0, Width - 60, 20));
            Th.Text(g, $"{Value * 100:0}%", Th.Body, Th.Ind300, new Rectangle(Width - 60, 0, 60, 20), TextFormatFlags.Right);
            Th.Fill(g, new RectangleF(0, 26, Width, 12), 6, Th.G800);
            if (Value > 0) Th.Fill(g, new RectangleF(0, 26, (float)(Width * Math.Min(1, Value)), 12), 6, Th.Ind500);
        }
    }

    /// <summary>Single-line text input in the dark theme (a borderless native TextBox inside a rounded frame).</summary>
    public class KInput : KControl
    {
        public readonly TextBox Box = new TextBox { BorderStyle = BorderStyle.None, BackColor = Th.Side, ForeColor = Th.White, Font = Th.Body };
        public KInput() { Height = 40; Controls.Add(Box); Box.GotFocus += (s, e) => Invalidate(); Box.LostFocus += (s, e) => Invalidate(); }
        public override string Text { get => Box.Text; set => Box.Text = value; }
        protected override void OnLayout(LayoutEventArgs e) { Box.SetBounds(14, (Height - Box.PreferredHeight) / 2 + 1, Width - 28, Box.PreferredHeight); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Th.Smooth(e.Graphics);
            Th.Fill(e.Graphics, new RectangleF(0, 0, Width, Height), 10, Th.Side);
            Th.Stroke(e.Graphics, new RectangleF(0, 0, Width, Height), 10, Box.Focused ? Th.Ind500 : Th.Line);
        }
    }

    public class KCheck : KControl
    {
        public bool Checked; public Func<string> Label = () => ""; public event Action Changed;
        public KCheck(Func<string> l) { Label = l; Height = 28; Cursor = Cursors.Hand; }
        protected override void OnMouseClick(MouseEventArgs e) { Checked = !Checked; Invalidate(); Changed?.Invoke(); base.OnMouseClick(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Th.Smooth(g);
            var b = new RectangleF(0, (Height - 18) / 2f, 18, 18);
            Th.Fill(g, b, 5, Checked ? Th.Ind600 : Th.Side);
            Th.Stroke(g, b, 5, Checked ? Th.Ind500 : Th.Line2);
            if (Checked) Th.Glyph(g, Th.IcoCheckBox, 12, Th.White, b);
            Th.Text(g, Label(), Th.Body, Enabled ? Th.G300 : Th.G600, new Rectangle(28, 0, Width - 28, Height));
        }
    }

    /// <summary>
    /// Virtualized grid/list: only the visible items are drawn, so thousands of ROMs, saves or covers never slow the
    /// window. Columns follow the width (ItemWidth = 0: one column). Click selects (Ctrl/Shift: several).
    /// </summary>
    public class KGrid : KControl
    {
        public Func<int> Count = () => 0;
        public Action<Graphics, int, Rectangle, bool, bool> DrawItem; // g, index, rect, hover, selected
        public int ItemWidth, ItemHeight = 72, Gap = 16;
        public bool MultiSelect = true;
        public Func<string> Empty = () => "";
        public readonly HashSet<int> Selected = new HashSet<int>();
        public event Action SelectionChanged;
        public event Action<int, MouseEventArgs> ItemClick;
        int scroll, hot = -1, anchor = -1;
        public KGrid() { SetStyle(ControlStyles.Selectable, true); }
        public int Columns => ItemWidth <= 0 ? 1 : Math.Max(1, (Width - 10 + Gap) / (ItemWidth + Gap));
        int ColWidth => ItemWidth <= 0 ? Width - 10 : (Width - 10 - Gap * (Columns - 1)) / Columns;
        int Rows => (Count() + Columns - 1) / Columns;
        int ContentHeight => Rows * (ItemHeight + Gap) - Gap;
        int MaxScroll => Math.Max(0, ContentHeight - Height);
        public void Reset() { Selected.Clear(); scroll = 0; hot = -1; Invalidate(); }
        Rectangle Rect(int i) { int c = i % Columns, rw = i / Columns; return new Rectangle(c * (ColWidth + Gap), rw * (ItemHeight + Gap) - scroll, ColWidth, ItemHeight); }
        int At(Point p)
        {
            if (p.X > Width - 10) return -1;
            int rw = (p.Y + scroll) / (ItemHeight + Gap), c = p.X / (ColWidth + Gap), i = rw * Columns + c;
            return c < Columns && i >= 0 && i < Count() && Rect(i).Contains(p) ? i : -1;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Th.Smooth(g);
            int n = Count();
            if (n == 0) { Th.Wrap(g, Empty(), Th.Body, Th.G500, new Rectangle(20, 30, Width - 40, Height - 40)); return; }
            scroll = Math.Min(scroll, MaxScroll);
            int first = scroll / (ItemHeight + Gap) * Columns, last = Math.Min(n - 1, (scroll + Height) / (ItemHeight + Gap) * Columns + Columns - 1);
            for (int i = first; i <= last; i++) DrawItem?.Invoke(g, i, Rect(i), i == hot, Selected.Contains(i));
            if (MaxScroll > 0)
            {
                float h = Math.Max(30, Height * (float)Height / ContentHeight), y = (Height - h) * scroll / MaxScroll;
                Th.Fill(g, new RectangleF(Width - 6, y, 5, h), 2.5f, Th.Line2);
            }
        }
        protected override void OnMouseWheel(MouseEventArgs e) { scroll = Math.Max(0, Math.Min(MaxScroll, scroll - e.Delta)); Invalidate(); }
        protected override void OnMouseMove(MouseEventArgs e) { int h = At(e.Location); if (h != hot) { hot = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            int i = At(e.Location);
            if (i >= 0)
            {
                if (e.Button == MouseButtons.Left || !Selected.Contains(i))
                {
                    if (MultiSelect && ModifierKeys.HasFlag(Keys.Shift) && anchor >= 0)
                        for (int k = Math.Min(anchor, i); k <= Math.Max(anchor, i); k++) Selected.Add(k);
                    else if (MultiSelect && ModifierKeys.HasFlag(Keys.Control)) { if (!Selected.Remove(i)) Selected.Add(i); anchor = i; }
                    else { Selected.Clear(); Selected.Add(i); anchor = i; }
                    SelectionChanged?.Invoke();
                }
                ItemClick?.Invoke(i, e);
            }
            Invalidate();
            base.OnMouseDown(e);
        }
        public void SelectAll() { for (int i = 0; i < Count(); i++) Selected.Add(i); SelectionChanged?.Invoke(); Invalidate(); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.Control && e.KeyCode == Keys.A) SelectAll(); base.OnKeyDown(e); }
    }

    /// <summary>Simple vertical layout helper for pages: x, y, width; each Put advances y.</summary>
    public class Flow
    {
        public int X, Y, W;
        public Flow(int x, int y, int w) { X = x; Y = y; W = w; }
        public T Put<T>(T c, int h, int gapAfter = 12) where T : Control { c.SetBounds(X, Y, W, h); Y += h + gapAfter; return c; }
    }
}
