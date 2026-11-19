// Tab "ROMs": what is on the card, filtered by console; drop files (or click) to add them, each one goes to its
// console's folder by extension (a .zip or .iso asks which console). Right click: open the folder, send to the Recycle Bin.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Kouki.Manager
{
    public class RomItem { public string Folder, Es, Path, Name, Console; public long Size; }

    public static class RomScan
    {
        public static List<RomItem> Scan(string root)
        {
            var l = new List<RomItem>();
            if (root == null) return l;
            var consoles = Roms.Consoles();
            string dir = Instalacao.RaizRoms(root);
            if (!Directory.Exists(dir)) return l;
            foreach (var d in Directory.GetDirectories(dir))
            {
                string folder = System.IO.Path.GetFileName(d), es = Roms.NomeEs(folder);
                if (!consoles.TryGetValue(es, out var c)) continue;
                try
                {
                    foreach (var f in Directory.EnumerateFiles(d))
                        if (c.Exts.Contains(System.IO.Path.GetExtension(f).ToLowerInvariant()))
                            l.Add(new RomItem { Folder = folder, Es = es, Path = f, Name = System.IO.Path.GetFileName(f), Console = c.Nome, Size = new FileInfo(f).Length });
                }
                catch (IOException) { }
            }
            return l.OrderBy(r => r.Console).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        static readonly HashSet<string> Images = new HashSet<string> { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp" };

        static string Key(string s) => new string((s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

        static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>
        {
            { "supernintendo", "snes" }, { "superfamicom", "snes" }, { "sfc", "snes" }, { "nintendo", "nes" }, { "famicom", "nes" },
            { "genesis", "megadrive" }, { "sms", "mastersystem" }, { "gg", "gamegear" }, { "ps1", "psx" }, { "playstation", "psx" },
            { "playstation1", "psx" }, { "gameboy", "gb" }, { "gameboycolor", "gbc" }, { "gameboyadvance", "gba" }, { "nintendods", "nds" },
            { "ds", "nds" }, { "playstationportable", "psp" }, { "nintendo64", "n64" }, { "segacd", "segacd" }, { "megacd", "segacd" },
        };

        /// <summary>The console a folder is named after ("snes", "Super Nintendo", "gba"...), or null.</summary>
        public static string FolderConsole(string folder)
        {
            string k = Key(Path.GetFileName(folder.TrimEnd('\\', '/')));
            if (k.Length == 0) return null;
            var cs = Roms.Consoles();
            if (cs.ContainsKey(k)) return k;
            if (Aliases.TryGetValue(k, out var a) && cs.ContainsKey(a)) return a;
            return cs.Values.FirstOrDefault(c => Key(c.Nome) == k)?.Pasta;
        }

        /// <summary>
        /// Dropped files and folders (folders read with all their subfolders) -> (file, console folder). The extension decides
        /// when it is clear; a .zip/.iso/.bin takes the console its folder (or a parent up to the dropped one) is named
        /// after, else ask(folder), once per folder. Not ROMs (images, texts, xml...) are counted in skipped.
        /// </summary>
        public static List<(string, string)> Plan(IEnumerable<string> dropped, Func<string, string> ask, out int skipped)
        {
            var r = new List<(string, string)>();
            var asked = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            skipped = 0;
            foreach (var d in dropped)
            {
                bool dir = Directory.Exists(d);
                var files = dir ? Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories) : File.Exists(d) ? new[] { d } : new string[0];
                string top = dir ? d.TrimEnd('\\', '/') : System.IO.Path.GetDirectoryName(d);
                foreach (var f in files)
                {
                    string dest = Roms.Destino(f, out string why);
                    // covers and screenshots inside a dropped folder are not games (.png is also PICO-8's cart format:
                    // kept only inside a folder named after that console)
                    if (dir && dest != null && Images.Contains(System.IO.Path.GetExtension(f).ToLowerInvariant()) &&
                        FolderConsole(System.IO.Path.GetDirectoryName(f)) != dest)
                        dest = null;
                    else if (dest == null && why != null && why.Contains("vários"))
                    {
                        string folder = System.IO.Path.GetDirectoryName(f);
                        for (string p = folder; dest == null && p != null && p.Length >= top.Length; p = System.IO.Path.GetDirectoryName(p))
                            dest = FolderConsole(p);
                        if (dest == null)
                        {
                            if (!asked.TryGetValue(folder, out dest)) asked[folder] = dest = ask(folder);
                        }
                    }
                    if (dest != null) r.Add((f, dest));
                    else skipped++;
                }
            }
            return r;
        }
    }

    public class Drop : KControl
    {
        public Func<string> Line1, Line2;
        public Drop() { Cursor = Cursors.Hand; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Th.Smooth(g);
            var r = new RectangleF(1, 1, Width - 2, Height - 2);
            Th.Fill(g, r, 16, hover ? Th.A(Th.Hover, 0.8) : Th.A(Th.Side, 0.5));
            using (var p = Th.Round(r, 16)) using (var pen = new Pen(hover ? Th.Ind500 : Th.Line2, 2) { DashPattern = new[] { 4f, 3f } }) g.DrawPath(pen, p);
            Th.Glyph(g, Th.IcoUpload, 40, hover ? Th.Ind400 : Th.G500, new RectangleF(0, 20, Width, 48));
            Th.Text(g, Line1(), Th.Big, Th.G300, new Rectangle(0, 76, Width, 26), TextFormatFlags.HorizontalCenter);
            Th.Text(g, Line2(), Th.Body, Th.G400, new Rectangle(0, 104, Width, 22), TextFormatFlags.HorizontalCenter);
        }
    }

    public class PageRoms : Page
    {
        readonly KLabel title, sub;
        readonly KDropdown filter = new KDropdown();
        readonly Drop drop = new Drop();
        readonly KGrid grid = new KGrid { ItemWidth = 340, ItemHeight = 80 };
        readonly KButton testList;
        List<RomItem> all = new List<RomItem>(), shown = new List<RomItem>();
        List<string> systems = new List<string>();
        string scanned;

        public PageRoms()
        {
            title = Title(() => L.S("Manage ROMs", "Gerenciar ROMs", "Gestionar ROMs"));
            sub = Sub(() => L.S("Drag and drop your games, or organise the ones already on the card.", "Arraste e solte seus jogos ou organize os existentes.",
                                "Arrastra y suelta tus juegos u organiza los que ya están en la tarjeta."));
            filter.Caption = () => L.S("Filter by:", "Filtrar por:", "Filtrar por:");
            filter.Items = () => new[] { L.S("All", "Todos", "Todos") }.Concat(systems).ToList();
            filter.Changed += Apply;
            Add(filter);
            testList = new KButton(() => L.S("List to test", "Lista para testar", "Lista para probar"), Th.IcoCheck, KStyle.Secondary);
            testList.Click += async (s, e) =>
            {
                string u = Card.Root, md = null;
                if (await Jobs.Run(L.S("List to test", "Lista para testar", "Lista para probar"), tk => md = Roms.ListaTeste(u, Jobs.Log)) && md != null) Process.Start("explorer.exe", $"/select,\"{md}\"");
            };
            Add(testList);
            drop.Line1 = () => L.S("Drag ROM files here", "Arraste arquivos de ROM aqui", "Arrastra archivos de ROM aquí");
            drop.Line2 = () => L.S("or click to browse your computer (ZIP, SFC, GBA, NDS...)", "ou clique para procurar no seu computador (ZIP, SMC, GBA, etc)",
                                   "o haz clic para buscar en tu ordenador (ZIP, SFC, GBA, NDS...)");
            drop.Click += (s, e) =>
            {
                using (var d = new OpenFileDialog { Multiselect = true, Title = "ROMs" })
                    if (d.ShowDialog(this) == DialogResult.OK) AddFiles(d.FileNames);
            };
            Add(drop);
            grid.Count = () => shown.Count;
            grid.Empty = () => !Card.Present ? L.S("Plug in the card to see its ROMs.", "Conecte o cartão para ver as ROMs.", "Conecta la tarjeta para ver sus ROMs.")
                                             : L.S("No ROMs here yet. Drop files above.", "Nenhuma ROM aqui ainda. Solte arquivos acima.", "Todavía no hay ROMs. Suelta archivos arriba.");
            grid.DrawItem = DrawRom;
            grid.ItemClick += (i, e) => { if (e.Button == MouseButtons.Right) Menu(e.Location); };
            Add(grid);
            AllowDrop = true;
            foreach (Control c in new Control[] { this, drop, grid })
            {
                c.AllowDrop = true;
                c.DragEnter += (s, e) => e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) && Card.Present ? DragDropEffects.Copy : DragDropEffects.None;
                c.DragDrop += (s, e) => AddFiles((string[])e.Data.GetData(DataFormats.FileDrop));
            }
        }

        void DrawRom(Graphics g, int i, Rectangle r, bool h, bool sel)
        {
            var it = shown[i];
            Th.Fill(g, r, 12, sel ? Th.A(Th.Ind600, 0.20) : Th.Side);
            Th.Stroke(g, r, 12, sel ? Th.Ind500 : h ? Th.Hex(0x555555) : Th.Line);
            var ic = new RectangleF(r.X + 16, r.Y + (r.Height - 48) / 2, 48, 48);
            Th.Fill(g, ic, 6, Th.G800);
            Th.Glyph(g, Th.IcoGame, 20, Th.G500, ic);
            Th.Text(g, it.Name, Th.Bold, Th.White, new Rectangle(r.X + 80, r.Y + 18, r.Width - 92, 22));
            Th.Text(g, $"{it.Console} • {Th.Bytes(it.Size)}", Th.Small, Th.G400, new Rectangle(r.X + 80, r.Y + 42, r.Width - 92, 18));
        }

        void Menu(Point p)
        {
            var sel = grid.Selected.Select(i => shown[i]).ToList();
            if (sel.Count == 0) return;
            var m = new ContextMenuStrip { Renderer = new DarkMenu(), ShowImageMargin = false, BackColor = Th.Side };
            m.Items.Add(L.S("Open folder", "Abrir pasta", "Abrir carpeta"), null, (s, e) => Process.Start("explorer.exe", $"/select,\"{sel[0].Path}\""));
            m.Items.Add(L.S($"Send {sel.Count} to the Recycle Bin", $"Mandar {sel.Count} para a Lixeira", $"Enviar {sel.Count} a la Papelera"), null, (s, e) =>
            {
                if (!Dlg.Confirm(this, "ROMs", L.S("The files go to the Windows Recycle Bin (you can bring them back from there).",
                        "Os arquivos vão para a Lixeira do Windows (dá para trazer de volta de lá).", "Los archivos van a la Papelera de Windows (se pueden recuperar)."),
                        L.S("Send to Recycle Bin", "Mandar para a Lixeira", "Enviar a la Papelera"), true)) return;
                foreach (var r in sel)
                    try { Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(r.Path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin); }
                    catch (Exception ex) { Jobs.Log(ex.Message); }
                Rescan(true);
            });
            m.Show(grid, p);
        }

        async void AddFiles(string[] dropped)
        {
            if (!Card.Present || Jobs.Busy || dropped == null) return;
            var consoles = Roms.Consoles().Values.OrderBy(c => c.Nome).ToList();
            // a .zip/.iso/.bin whose folder does not say the console: asked once per folder, not per file
            var items = RomScan.Plan(dropped, folder =>
            {
                int k = Dlg.Pick(this, L.S("Which console?", "Qual console?", "¿Qué consola?"),
                    L.S($"Folder \"{Path.GetFileName(folder)}\": its files (.zip, .iso, .bin...) are used by several consoles. Which one are they?",
                        $"Pasta \"{Path.GetFileName(folder)}\": os arquivos dela (.zip, .iso, .bin...) servem a vários consoles. De qual são?",
                        $"Carpeta \"{Path.GetFileName(folder)}\": sus archivos (.zip, .iso, .bin...) sirven a varias consolas. ¿De cuál son?"),
                    consoles.Select(c => c.ToString()).ToList());
                return k >= 0 ? consoles[k].Pasta : null;
            }, out int skipped);
            if (skipped > 0) Jobs.Log(L.S($"{skipped} files that are not ROMs were left out (images, texts...).", $"{skipped} arquivos que não são ROMs ficaram de fora (imagens, textos...).",
                                          $"{skipped} archivos que no son ROMs se dejaron fuera (imágenes, textos...)."));
            if (items.Count == 0) return;
            string u = Card.Root;
            await Jobs.Run(L.S($"Copying {items.Count} ROMs", $"Copiando {items.Count} ROMs", $"Copiando {items.Count} ROMs"), tk => Roms.Copiar(u, items, Jobs.Log, Jobs.SetProgress, tk));
            Rescan(true);
        }

        async void Rescan(bool force = false)
        {
            string root = Card.Root;
            if (!force && root == scanned) return;
            scanned = root;
            all = await Task.Run(() => RomScan.Scan(root));
            systems = all.Select(r => r.Console).Distinct().ToList();
            if (filter.Index > systems.Count) filter.Index = 0;
            Apply();
        }

        void Apply()
        {
            string sys = filter.Index == 0 ? null : filter.Value;
            shown = sys == null ? all : all.Where(r => r.Console == sys).ToList();
            grid.Reset();
        }

        public override void Shown() => Rescan();
        public override void CardChanged() { if (Visible) Rescan(); else scanned = null; }

        public override void Relayout()
        {
            if (grid == null || title == null) return;
            var f = Column();
            int fw = 200;
            filter.SetBounds(f.X + f.W - fw, f.Y + 6, fw, 62);
            int tw = testList.PreferredWidth;
            testList.SetBounds(filter.Left - 16 - tw, f.Y + 24, tw, 42);
            testList.Enabled = Card.Present && !Jobs.Busy;
            title.SetBounds(f.X, f.Y, f.W - fw - tw - 40, 40);
            sub.SetBounds(f.X, f.Y + 44, f.W - fw - tw - 40, 22);
            f.Y += 96;
            f.Put(drop, 140, 24);
            drop.Enabled = Card.Present && !Jobs.Busy;
            grid.SetBounds(f.X, f.Y, f.W + 10, Math.Max(120, Height - f.Y - 16));
        }
    }
}
