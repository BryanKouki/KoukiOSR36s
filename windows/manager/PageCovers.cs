// Tab "Covers": every game's label as the carousel shows it (from koukios\labels\<system>.pack, or your own image in
// labels_manual), filter by console, fetch all automatically, change or remove one. Thumbnails load only when visible.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Kouki.Manager
{
    public static class Thumbs
    {
        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();
        static readonly LinkedList<string> order = new LinkedList<string>();
        static readonly Dictionary<string, Dictionary<uint, long>> packs = new Dictionary<string, Dictionary<uint, long>>();
        // null entries = games without a cover (cached too, so they are not looked up again)
        public static bool Puppy; // the covers Puppy (goodluckOS's menu) shows: roms\<system>\icons, no pack
        public static bool Caixa;  // the carousel's covers are boxes: a game's .box.png before a downloaded label
        public static HashSet<string> Mao = new HashSet<string>(); // "system/rom" covers picked by hand (kept as they are)
        public static void Clear() { foreach (var b in cache.Values) b?.Dispose(); cache.Clear(); order.Clear(); packs.Clear(); }

        public static string Manual(string root, RomItem r)
        {
            if (Puppy) { string ic = CapasPuppy.Caminho(root, r.Folder, r.Name); return File.Exists(ic) ? ic : null; }
            string dir = Path.Combine(root, "koukios", "labels_manual", r.Folder), stem = Path.GetFileNameWithoutExtension(r.Name);
            var order = Caixa && !Mao.Contains(r.Folder + "/" + r.Name) ? new[] { ".box.png", ".png", ".jpg", ".jpeg" } : new[] { ".png", ".jpg", ".jpeg", ".box.png" };
            return order.Select(x => Path.Combine(dir, stem + x)).FirstOrDefault(File.Exists);
        }

        /// <summary>The cover for a game, or null (none yet). At most 300 kept in memory (each ~128 KB).</summary>
        public static Bitmap Get(string root, RomItem r)
        {
            string key = r.Path;
            if (cache.TryGetValue(key, out var b)) return b;
            b = null;
            try
            {
                string m = Manual(root, r);
                if (m != null) using (var src = Image.FromStream(new MemoryStream(File.ReadAllBytes(m)))) b = new Bitmap(src, Fit(src.Size, 256));
                else if (!Puppy) b = FromPack(root, r);
            }
            catch { b = null; }
            cache[key] = b;
            order.AddLast(key);
            if (order.Count > 300) { var old = order.First.Value; order.RemoveFirst(); cache[old]?.Dispose(); cache.Remove(old); }
            return b;
        }

        static Size Fit(Size s, int max) { double k = Math.Min(1.0, (double)max / Math.Max(s.Width, s.Height)); return new Size(Math.Max(1, (int)(s.Width * k)), Math.Max(1, (int)(s.Height * k))); }

        /// <summary>Has a cover (its own image, or one in the console's pack)? Reads no image: fast for thousands of games.</summary>
        public static bool Has(string root, RomItem r) => Manual(root, r) != null || !Puppy && PackIndex(root, r.Folder).ContainsKey(Labels.Fnv1a(r.Name));

        static Dictionary<uint, long> PackIndex(string root, string folder)
        {
            string pack = Path.Combine(root, "koukios", "labels", folder + ".pack");
            if (!packs.TryGetValue(pack, out var idx))
            {
                idx = new Dictionary<uint, long>();
                if (File.Exists(pack))
                    using (var br = new BinaryReader(File.OpenRead(pack)))
                        if (br.BaseStream.Length > 12 && new string(br.ReadChars(4)) == "KLBL" && br.ReadUInt32() == 1)
                        {
                            uint n = br.ReadUInt32();
                            for (uint i = 0; i < n && br.BaseStream.Position + 8 <= br.BaseStream.Length; i++) { uint h = br.ReadUInt32(); idx[h] = br.ReadUInt32(); }
                        }
                packs[pack] = idx;
            }
            return idx;
        }

        static Bitmap FromPack(string root, RomItem r)
        {
            string pack = Path.Combine(root, "koukios", "labels", r.Folder + ".pack");
            if (!PackIndex(root, r.Folder).TryGetValue(Labels.Fnv1a(r.Name), out long ofs)) return null;
            var px = new byte[128 * 128 * 2];
            using (var fs = File.OpenRead(pack)) { if (ofs + px.Length > fs.Length) return null; fs.Seek(ofs, SeekOrigin.Begin); fs.Read(px, 0, px.Length); }
            var bmp = new Bitmap(128, 128, PixelFormat.Format16bppRgb565);
            var d = bmp.LockBits(new Rectangle(0, 0, 128, 128), ImageLockMode.WriteOnly, PixelFormat.Format16bppRgb565);
            for (int y = 0; y < 128; y++) Marshal.Copy(px, y * 256, d.Scan0 + y * d.Stride, 256);
            bmp.UnlockBits(d);
            // the texture is the label squeezed to a square: back to the label's own proportion
            double prop = Labels.Proporcao(r.Es);
            var o = new Bitmap(prop >= 1 ? 256 : (int)(256 * prop), prop >= 1 ? (int)(256 / prop) : 256);
            using (var g = Graphics.FromImage(o)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear; g.DrawImage(bmp, new Rectangle(0, 0, o.Width, o.Height)); }
            bmp.Dispose();
            return o;
        }
    }

    public class PageCovers : Page
    {
        readonly KLabel title, sub;
        readonly KDropdown filter = new KDropdown();
        readonly KCheckDropdown coverFilter = new KCheckDropdown(); // separate from the console: Com capa / Sem capa / Aproximada
        readonly KDropdown target = new KDropdown(); // KoukiOS complete only: the carousel's labels, or Puppy's covers
        readonly KDropdown kind = new KDropdown();   // what Fetch all downloads, per target (kept on the card): label or box
        bool Puppy => Thumbs.Puppy;
        readonly KButton fetchAll;
        readonly KGrid grid = new KGrid { ItemWidth = 190, ItemHeight = 253, Gap = 24 };
        List<RomItem> all = new List<RomItem>(), shown = new List<RomItem>();
        List<string> systems = new List<string>();
        string scanned;


        public PageCovers()
        {
            title = Title(() => L.S("Manage covers", "Gerenciar Capas", "Gestionar carátulas"));
            sub = Sub(() => Puppy ? L.S("Labels for Puppy, goodluckOS's own menu: 192x128, in roms\\<system>\\icons.", "Labels para o Puppy, o menu do goodluckOS: 192x128, em roms\\<sistema>\\icons.",
                                        "Etiquetas para Puppy, el menú de goodluckOS: 192x128, en roms\\<sistema>\\icons.")
                                  : L.S("Update your games' art for the KoukiOS carousel.", "Atualize as artes dos seus jogos para a interface do KoukiOS.",
                                        "Actualiza el arte de tus juegos para el carrusel de KoukiOS."));
            target.Caption = () => L.S("Covers for:", "Capas para:", "Carátulas para:");
            target.Items = () => new[] { L.S("KoukiOS (labels)", "KoukiOS (labels)", "KoukiOS (etiquetas)"), L.S("Puppy (192x128)", "Puppy (192x128)", "Puppy (192x128)") };
            target.Changed += () => { Thumbs.Puppy = target.Index == 1; Thumbs.Clear(); Apply(); Relayout(); };
            Add(target);
            kind.Caption = () => L.S("Download:", "Baixar:", "Descargar:");
            kind.Items = () => new[] { L.S("Label", "Label", "Etiqueta"), L.S("Box", "Caixa", "Caja") };
            kind.Changed += async () =>
            {
                string u = Card.Root;
                if (u == null || Jobs.Busy) return;
                bool box = kind.Index == 1;
                if (Puppy) CapasPuppy.SalvarTipo(u, box); else Labels.SalvarTipo(u, box);
                Jobs.Log((Puppy ? "Puppy: " : "KoukiOS: ") + (box ? L.S("boxes", "caixas", "cajas") : L.S("labels", "labels", "etiquetas")) +
                         L.S(". \"Fetch all covers\" brings the new kind; covers you picked by hand stay.", ". \"Buscar todas as capas\" traz o novo tipo; as capas que você escolheu à mão ficam.",
                             ". \"Buscar todas\" trae el nuevo tipo; las carátulas elegidas a mano se quedan."));
                // the carousel: what is already on the card shows the new kind at once (no download)
                if (!Puppy) await Jobs.Run(L.S("Rebuilding covers", "Refazendo capas", "Rehaciendo carátulas"), tk => Labels.Gerar(u, false, false, Jobs.Log, Jobs.SetProgress, tk));
                Thumbs.Clear(); Apply();
            };
            Add(kind);
            fetchAll = new KButton(() => L.S("Fetch all covers", "Buscar todas as capas", "Buscar todas"), Th.IcoSearch);
            fetchAll.Click += async (s, e) =>
            {
                string u = Card.Root;
                if (Puppy)
                {
                    var games = all.Select(r => (r.Folder, r.Es, r.Name)).ToList();
                    await Jobs.Run(L.S("Fetching Puppy covers", "Buscando capas do Puppy", "Buscando carátulas de Puppy"), tk => CapasPuppy.BuscarTodas(u, games, Jobs.Log, Jobs.SetProgress, tk));
                }
                else await Jobs.Run(L.S("Fetching covers", "Buscando capas", "Buscando carátulas"), tk => Labels.Gerar(u, true, false, Jobs.Log, Jobs.SetProgress, tk));
                Thumbs.Clear(); Apply();
            };
            Add(fetchAll);
            filter.Caption = () => L.S("Filter by:", "Filtrar por:", "Filtrar por:");
            // All, No cover, Approximate (to check), then each console
            filter.Items = () => new[] { L.S("All", "Todos", "Todos") }.Concat(systems).ToList();
            filter.Changed += Apply;
            Add(filter);
            coverFilter.Caption = () => L.S("Cover filter", "Filtro capa", "Filtro carátula");
            coverFilter.NoneText = () => L.S("All", "Todas", "Todas");
            coverFilter.Items = () => new[] { L.S("With cover", "Com capa", "Con carátula"), L.S("No cover", "Sem capa", "Sin carátula"),
                                              L.S("Approximate (check)", "Capa aproximada (conferir)", "Aproximada (revisar)") };
            coverFilter.Changed += Apply;
            Add(coverFilter);
            grid.Count = () => shown.Count;
            grid.MultiSelect = false;
            grid.Empty = () => !Card.Present ? L.S("Plug in the card to see the covers.", "Conecte o cartão para ver as capas.", "Conecta la tarjeta para ver las carátulas.")
                                             : L.S("No games yet: add ROMs first.", "Nenhum jogo ainda: adicione ROMs primeiro.", "Todavía no hay juegos: añade ROMs primero.");
            grid.DrawItem = DrawCover;
            grid.MouseMove += (s, e) => grid.Invalidate();
            grid.ItemClick += (i, e) => Clicked(i, e.Location);
            Add(grid);
        }

        static Rectangle BtnChange(Rectangle r) => new Rectangle(r.X + r.Width / 8, r.Y + r.Height / 2 - 66, r.Width * 3 / 4, 38);
        static Rectangle BtnRemove(Rectangle r) => new Rectangle(r.X + r.Width / 8, r.Y + r.Height / 2 - 21, r.Width * 3 / 4, 38);
        static Rectangle BtnOk(Rectangle r) => new Rectangle(r.X + r.Width / 8, r.Y + r.Height / 2 + 24, r.Width * 3 / 4, 38);
        HashSet<string> approx = new HashSet<string>(); // labels_manual/approx.txt: covers picked without a good match
        bool Approx(RomItem it) => approx.Contains(it.Folder + "/" + it.Name);
        readonly Dictionary<int, Rectangle> rects = new Dictionary<int, Rectangle>();

        void DrawCover(Graphics g, int i, Rectangle r, bool h, bool sel)
        {
            rects[i] = r;
            var it = shown[i];
            using (var clip = Th.Round(r, 12))
            {
                g.SetClip(clip);
                using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(r, Th.Hex(0x2a2a2d), Th.Bg, 45f)) g.FillRectangle(b, r);
                var bmp = Thumbs.Get(Card.Root, it);
                if (bmp != null)
                {
                    double k = Math.Min((double)r.Width / bmp.Width, (double)(r.Height - 34) / bmp.Height);
                    int w = (int)(bmp.Width * k), hh = (int)(bmp.Height * k);
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                    g.DrawImage(bmp, r.X + (r.Width - w) / 2, r.Y + (r.Height - 34 - hh) / 2, w, hh);
                }
                else Th.Glyph(g, Th.IcoImage, 48, Th.A(Th.G600, 0.5), new RectangleF(r.X, r.Y, r.Width, r.Height - 34));
                using (var b = new SolidBrush(Th.A(Color.Black, 0.8))) g.FillRectangle(b, r.X, r.Bottom - 34, r.Width, 34);
                Th.Text(g, Path.GetFileNameWithoutExtension(it.Name), Th.Small, Th.White, new Rectangle(r.X + 12, r.Bottom - 34, r.Width - 24, 34));
                if (h)
                {
                    using (var b = new SolidBrush(Th.A(Color.Black, 0.7))) g.FillRectangle(b, r);
                    var mp = grid.PointToClient(Cursor.Position);
                    var c1 = BtnChange(r); var c2 = BtnRemove(r);
                    Th.Fill(g, c1, 8, c1.Contains(mp) ? Th.Ind500 : Th.Ind600);
                    Th.Text(g, L.S("Change", "Alterar", "Cambiar"), Th.Bold, Th.White, c1, TextFormatFlags.HorizontalCenter);
                    bool canRemove = Thumbs.Manual(Card.Root, it) != null;
                    Th.Fill(g, c2, 8, !canRemove ? Th.G800 : c2.Contains(mp) ? Th.G600 : Th.G700);
                    Th.Text(g, L.S("Remove", "Remover", "Quitar"), Th.Bold, canRemove ? Th.White : Th.G500, c2, TextFormatFlags.HorizontalCenter);
                    if (Approx(it)) // a guessed cover: confirm it as right, off the list
                    {
                        var c3 = BtnOk(r);
                        Th.Fill(g, c3, 8, c3.Contains(mp) ? Th.Hex(0x16a34a) : Th.Hex(0x15803d));
                        Th.Text(g, L.S("It's right", "Está certa", "Está bien"), Th.Bold, Th.White, c3, TextFormatFlags.HorizontalCenter);
                    }
                }
                g.ResetClip();
            }
            Th.Stroke(g, r, 12, h ? Th.Ind500 : Th.Line);
        }

        async void Clicked(int i, Point p)
        {
            if (Jobs.Busy || !rects.TryGetValue(i, out var r)) return;
            var it = shown[i];
            string u = Card.Root;
            if (BtnChange(r).Contains(p))
            {
                bool pup = Puppy;
                using (var d = new CoverDialog(u, it, pup, kind.Index == 1))
                    if (d.ShowDialog(this) == DialogResult.OK)
                    {
                        var img = d.Chosen; double a = d.CropAnchor;
                        await Jobs.Run(L.S("Changing cover", "Trocando capa", "Cambiando carátula"), tk =>
                        {
                            if (pup) { CapasPuppy.Salvar(u, it.Folder, it.Name, img, a); CapasPuppy.Manual(u, it.Folder, it.Name); }
                            else Labels.Escolher(u, it.Folder, it.Path, img, a, Jobs.Log);
                        });
                        Thumbs.Clear(); Apply();
                    }
            }
            else if (Approx(it) && BtnOk(r).Contains(p))
            {
                approx.Remove(it.Folder + "/" + it.Name);
                Labels.SalvarAproximadas(u, approx);
                Jobs.Log(L.S("Cover confirmed: ", "Capa confirmada: ", "Carátula confirmada: ") + it.Name);
                Apply();
            }
            else if (BtnRemove(r).Contains(p))
            {
                string m = Thumbs.Manual(u, it);
                if (m == null) return;
                bool pup = Puppy;
                await Jobs.Run(L.S("Removing cover", "Removendo capa", "Quitando carátula"), tk =>
                {
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(m, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                    if (pup) { CapasPuppy.Manual(u, it.Folder, it.Name); return; } // Puppy reads the file itself: nothing to rebuild
                    var mao = Labels.Escolhidas(u);
                    if (mao.Remove(it.Folder + "/" + it.Name)) Labels.SalvarEscolhidas(u, mao);
                    var ap = Labels.Aproximadas(u); // no guessed cover left to check: it shows under "No cover" now
                    if (ap.Remove(it.Folder + "/" + it.Name)) Labels.SalvarAproximadas(u, ap);
                    Labels.Gerar(u, false, false, Jobs.Log, Jobs.SetProgress, tk, it.Folder);
                });
                Thumbs.Clear(); Apply();
            }
        }

        async void Rescan(bool force = false)
        {
            string root = Card.Root;
            if (!force && root == scanned) return;
            scanned = root;
            Thumbs.Clear();
            all = await Task.Run(() => RomScan.Scan(root));
            systems = all.Select(r => r.Console).Distinct().ToList();
            if (filter.Index > systems.Count) filter.Index = 0;
            Apply();
        }

        void Apply()
        {
            string u = Card.Root;
            if (!Card.Full && Puppy) { Thumbs.Puppy = false; target.Index = 0; Thumbs.Clear(); } // not a goodluckOS card: no Puppy
            approx = u == null || Puppy ? new HashSet<string>() : Labels.Aproximadas(u);
            Thumbs.Caixa = u != null && !Puppy && Labels.TipoCaixa(u);
            Thumbs.Mao = u == null ? new HashSet<string>() : Labels.Escolhidas(u);
            if (u != null) kind.Index = (Puppy ? CapasPuppy.TipoCaixa(u) : Thumbs.Caixa) ? 1 : 0;
            var c = coverFilter.Checked;
            bool any = c.Length == 3 && (c[0] || c[1] || c[2]);
            bool Keep(RomItem r)
            {
                if (filter.Index > 0 && r.Console != filter.Value) return false;
                if (!any) return true;
                bool ap = Approx(r), has = ap || Thumbs.Has(u, r); // ticked boxes add up: with cover (checked or found), none, approximate
                return c[0] && has && !ap || c[1] && !has || c[2] && ap;
            }
            shown = all.Where(Keep).ToList();
            rects.Clear(); grid.Reset();
        }
        public override void Shown() => Rescan();
        public override void CardChanged() { if (Visible) Rescan(); else scanned = null; }

        public override void Relayout()
        {
            if (grid == null || title == null) return;
            var f = Column();
            int fw = 170, cw = 190, kw = 130, bw = fetchAll.PreferredWidth, pw = Card.Full ? 170 : 0;
            target.Visible = Card.Full;
            filter.SetBounds(f.X + f.W - fw, f.Y + 6, fw, 62);
            coverFilter.SetBounds(filter.Left - 12 - cw, f.Y + 6, cw, 62);
            if (pw > 0) target.SetBounds(coverFilter.Left - 12 - pw, f.Y + 6, pw, 62);
            int left = pw > 0 ? target.Left : coverFilter.Left;
            kind.SetBounds(left - 12 - kw, f.Y + 6, kw, 62);
            fetchAll.SetBounds(kind.Left - 12 - bw, f.Y + 24, bw, 44);
            fetchAll.Enabled = Card.Present && !Jobs.Busy;
            int tw = fetchAll.Left - f.X - 24;
            title.SetBounds(f.X, f.Y, tw, 40);
            sub.SetBounds(f.X, f.Y + 44, tw, sub.Measure(tw));
            f.Y += Math.Max(100, 50 + sub.Measure(tw));
            grid.SetBounds(f.X, f.Y, f.W + 10, Math.Max(150, Height - f.Y - 16));
        }
    }

    /// <summary>Change one game's cover: search libretro-thumbnails (fuzzy, PT/ES aliases), identify by the ROM itself, or an image from the PC.</summary>
    public class CoverDialog : Form
    {
        readonly string root; readonly RomItem rom; readonly bool puppy, caixa; // puppy: shown at Puppy's 192x128; caixa: boxes listed first
        readonly KInput search = new KInput();
        readonly KGrid results = new KGrid { ItemHeight = 34, Gap = 4, MultiSelect = false };
        readonly KControl preview = new KControl(), label = new KControl();
        readonly KDropdown crop = new KDropdown();
        readonly KLabel info = new KLabel(() => "", Th.Small, Th.G400, true);
        readonly KButton use;
        // first the real cartridge labels (LaunchBox scans, already cut to the label), then the box covers (libretro-thumbnails)
        List<(bool label, string text, string key)> found = new List<(bool, string, string)>();
        public Image Chosen; public double CropAnchor => new[] { 0.5, 0.0, 1.0 }[crop.Index];
        Bitmap labelPreview;

        public CoverDialog(string root, RomItem rom, bool puppy = false, bool caixa = false)
        {
            this.root = root; this.rom = rom; this.puppy = puppy; this.caixa = caixa;
            Text = L.S("Change cover", "Trocar capa", "Cambiar carátula") + (puppy ? " (Puppy)" : "") + " — " + rom.Name;
            ClientSize = new Size(900, 600); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent; BackColor = Th.Bg; Font = Th.Body;
            var cap = new KLabel(() => L.S("Name (Portuguese/Spanish works too: \"Esmeralda\" finds \"Emerald\")", "Nome (aceita português/espanhol: \"Esmeralda\" acha \"Emerald\")",
                                            "Nombre (también en portugués/español: \"Esmeralda\" encuentra \"Emerald\")"), Th.Bold, Th.G300) { Bounds = new Rectangle(24, 20, 500, 20) };
            search.SetBounds(24, 46, 380, 40);
            search.Text = Path.GetFileNameWithoutExtension(rom.Name);
            search.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Find(); } };
            var bFind = new KButton(() => L.S("Search", "Buscar", "Buscar"), Th.IcoSearch) { Bounds = new Rectangle(414, 46, 110, 40) };
            bFind.Click += (s, e) => Find();
            var bId = new KButton(() => L.S("Identify by the ROM", "Identificar pela ROM", "Identificar por la ROM"), Th.IcoCpu, KStyle.Secondary) { Bounds = new Rectangle(24, 96, 248, 40) };
            bId.Click += async (s, e) => await Identify();
            var bPc = new KButton(() => L.S("Image from the PC...", "Imagem do PC...", "Imagen del PC..."), Th.IcoFolder, KStyle.Secondary) { Bounds = new Rectangle(282, 96, 242, 40) };
            bPc.Click += (s, e) =>
            {
                using (var d = new OpenFileDialog { Filter = "PNG/JPG|*.png;*.jpg;*.jpeg" })
                    if (d.ShowDialog(this) == DialogResult.OK) SetImage(Image.FromStream(new MemoryStream(File.ReadAllBytes(d.FileName))), Path.GetFileName(d.FileName));
            };
            results.SetBounds(24, 146, 500, 360);
            results.Count = () => found.Count;
            results.Empty = () => L.S("Search by name, or identify by the ROM.", "Busque pelo nome ou identifique pela ROM.", "Busca por nombre o identifica por la ROM.");
            results.DrawItem = (g, i, r, h, sel) =>
            {
                Th.Fill(g, r, 8, sel ? Th.A(Th.Ind600, 0.35) : h ? Th.Hover : Th.Side);
                string tag = found[i].label ? L.S("LABEL", "LABEL", "ETIQUETA") : L.S("BOX", "CAIXA", "CAJA");
                var tr = new Rectangle(r.X + 8, r.Y + (r.Height - 18) / 2, 62, 18);
                Th.Fill(g, tr, 9, found[i].label ? Th.A(Th.Ind500, 0.3) : Th.G800);
                Th.Text(g, tag, Th.Upper, found[i].label ? Th.Ind300 : Th.G400, tr, TextFormatFlags.HorizontalCenter);
                Th.Text(g, found[i].text, Th.Body, Th.G200, new Rectangle(r.X + 78, r.Y, r.Width - 84, r.Height));
            };
            results.ItemClick += async (i, e) => await Download(found[i]);
            info.SetBounds(24, 516, 500, 60);
            preview.SetBounds(548, 20, 160, 214);
            preview.Paint += (s, e) => PaintImg(e.Graphics, preview.ClientRectangle, Chosen);
            label.SetBounds(718, 20, 160, 214);
            label.Paint += (s, e) => PaintImg(e.Graphics, label.ClientRectangle, labelPreview);
            var capP = new KLabel(() => puppy ? L.S("Picture / in Puppy (192x128)", "Imagem / no Puppy (192x128)", "Imagen / en Puppy (192x128)")
                                              : L.S("Picture / on the cartridge", "Imagem / no cartucho", "Imagen / en el cartucho"), Th.Small, Th.G400) { Bounds = new Rectangle(548, 240, 330, 18) };
            crop.Caption = () => L.S("Crop", "Ajuste", "Recorte");
            crop.Items = () => new[] { L.S("Centre", "Centro", "Centro"), L.S("Top", "Topo", "Arriba"), L.S("Bottom", "Base", "Abajo") };
            crop.Changed += Preview;
            crop.SetBounds(548, 270, 330, 62);
            use = new KButton(() => L.S("Use this one", "Usar esta", "Usar esta"), Th.IcoCheck) { Bounds = new Rectangle(548, 520, 160, 44), Enabled = false };
            use.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
            var cancel = new KButton(() => L.S("Cancel", "Cancelar", "Cancelar"), null, KStyle.Secondary) { Bounds = new Rectangle(718, 520, 160, 44) };
            cancel.Click += (s, e) => Close();
            Controls.AddRange(new Control[] { cap, search, bFind, bId, bPc, results, info, preview, label, capP, crop, use, cancel });
            Shown += (s, e) => Find();
        }

        static void PaintImg(Graphics g, Rectangle r, Image img)
        {
            g.Clear(Th.Bg); Th.Smooth(g);
            Th.Fill(g, new RectangleF(0, 0, r.Width, r.Height), 10, Th.Side);
            if (img == null) { Th.Glyph(g, Th.IcoImage, 40, Th.G600, r); return; }
            double k = Math.Min((r.Width - 16.0) / img.Width, (r.Height - 16.0) / img.Height);
            int w = (int)(img.Width * k), h = (int)(img.Height * k);
            g.DrawImage(img, (r.Width - w) / 2, (r.Height - h) / 2, w, h);
        }

        async void Find()
        {
            string q = search.Text; info.Value = () => L.S("Searching libretro-thumbnails...", "Buscando na libretro-thumbnails...", "Buscando en libretro-thumbnails..."); info.Invalidate();
            found = await Task.Run(() =>
            {
                var l = new List<(bool, string, string)>();
                try { l.AddRange(Labels.LabelsCartucho(rom.Es, q, 20).Select(c => (true, c.Texto, c.Arquivo))); } catch (Exception ex) { Jobs.Log(ex.Message); }
                var boxes = Labels.Candidatos(rom.Es, q, 40, Jobs.Log).Select(n2 => (false, n2, n2));
                if (caixa) l.InsertRange(0, boxes); else l.AddRange(boxes);
                return l;
            });
            results.Reset();
            int n = found.Count;
            if (n > 0 && Chosen == null && (found[0].label || puppy || caixa)) { results.Selected.Add(0); await Download(found[0]); } // the best one, shown at once
            info.Value = () => n > 0 ? L.S($"{n} covers. Click one to preview.", $"{n} capas. Clique para ver.", $"{n} carátulas. Haz clic para ver.")
                                     : L.S("Nothing found (no internet, or no covers for this console). Use \"Image from the PC\".",
                                           "Nada encontrado (sem internet, ou console sem capas). Use \"Imagem do PC\".",
                                           "Nada encontrado (sin internet o consola sin carátulas). Usa \"Imagen del PC\".");
            info.Invalidate();
        }

        async Task Identify()
        {
            string hdr = Labels.Cabecalho(rom.Path), name = null;
            info.Value = () => L.S("Reading the ROM (CRC32)...", "Lendo a ROM (CRC32)...", "Leyendo la ROM (CRC32)..."); info.Invalidate();
            try { name = await Task.Run(() => Labels.NomePorCrc(rom.Es, rom.Path, Jobs.Log)); } catch (Exception ex) { Jobs.Log(ex.Message); }
            if (name != null) search.Text = name;
            else if (hdr != null) search.Text = Regex.Replace(hdr, @"\(.*\)", "").Trim();
            Find();
            string n2 = name, h2 = hdr;
            info.Value = () => n2 != null ? L.S("Identified by CRC (No-Intro): ", "Identificada pelo CRC (No-Intro): ", "Identificada por CRC (No-Intro): ") + n2
                             : h2 != null ? L.S("Not in the No-Intro list (translation/hack?). Name in the header: ", "Não está na lista No-Intro (tradução/hack?). Nome no cabeçalho: ", "No está en la lista No-Intro (¿traducción/hack?). Nombre en la cabecera: ") + h2
                             : L.S("Could not identify by the ROM: search by name.", "Não deu para identificar pela ROM: busque pelo nome.", "No se pudo identificar por la ROM: busca por nombre.");
            info.Invalidate();
        }

        async Task Download((bool label, string text, string key) c)
        {
            info.Value = () => L.S("Downloading...", "Baixando...", "Descargando..."); info.Invalidate();
            try
            {
                Image img;
                if (c.label) img = await Task.Run(() => (Image)Labels.BaixarLabelCartucho(rom.Es, c.key));
                else
                {
                    string url = Labels.UrlCapa(rom.Es, c.key);
                    if (url == null) return;
                    byte[] d = await Task.Run(() => { using (var w = new WebClient()) return w.DownloadData(url); });
                    img = Image.FromStream(new MemoryStream(d));
                }
                SetImage(img, c.text);
            }
            catch (Exception ex) { info.Value = () => ex.Message; info.Invalidate(); }
        }

        void SetImage(Image img, string what) { Chosen = img; use.Enabled = true; info.Value = () => what; info.Invalidate(); Preview(); }
        void Preview() { if (Chosen == null) return; labelPreview?.Dispose(); labelPreview = puppy ? CapasPuppy.Ajustar(Chosen, CropAnchor) : Labels.Previa(Chosen, rom.Es, CropAnchor); preview.Invalidate(); label.Invalidate(); }
    }
}
