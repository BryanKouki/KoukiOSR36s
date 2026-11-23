// Tab "Ports": the ports on a KoukiOS complete (goodluckOS) card, as Puppy and the carousel's Ports platform show
// them. Add a port's .zip (button or drag), remove one (to the Recycle Bin). Logic in app/Ports.cs.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualBasic.FileIO;

namespace Kouki.Manager
{
    public class PagePorts : Page
    {
        readonly KLabel title, sub;
        readonly KButton add;
        readonly KGrid grid = new KGrid { ItemWidth = 200, ItemHeight = 236, Gap = 24, MultiSelect = false };
        readonly Dictionary<int, Rectangle> rects = new Dictionary<int, Rectangle>();
        readonly Dictionary<string, Bitmap> icons = new Dictionary<string, Bitmap>();
        List<Ports.Port> ports = new List<Ports.Port>();
        bool love;

        public PagePorts()
        {
            title = Title(() => "Ports");
            sub = Sub(() => L.S("Games made for goodluckOS (ports/ on the card). KoukiOS shows them as the Ports platform; drop a port's .zip here to add it.",
                                "Jogos feitos para o goodluckOS (ports/ no cartão). O KoukiOS mostra eles na plataforma Ports; solte o .zip de um port aqui para adicionar.",
                                "Juegos hechos para goodluckOS (ports/ en la tarjeta). KoukiOS los muestra en la plataforma Ports; suelta el .zip de un port aquí para añadirlo."));
            add = new KButton(() => L.S("Add port (.zip)...", "Adicionar port (.zip)...", "Añadir port (.zip)..."), Th.IcoDownload);
            add.Click += (s, e) =>
            {
                using (var d = new OpenFileDialog { Filter = "Port (.zip)|*.zip", Multiselect = true })
                    if (d.ShowDialog(this) == DialogResult.OK) AddZips(d.FileNames);
            };
            Add(add);
            grid.Count = () => ports.Count;
            grid.Empty = () => !Card.Present ? L.S("Plug in the card to see its ports.", "Conecte o cartão para ver os ports.", "Conecta la tarjeta para ver sus ports.")
                             : !Card.Full ? L.S("Ports are for KoukiOS complete cards (goodluckOS).", "Ports são para cartões KoukiOS completo (goodluckOS).", "Los ports son para tarjetas KoukiOS completo (goodluckOS).")
                             : L.S("No ports yet: drop a port's .zip here.", "Nenhum port ainda: solte o .zip de um port aqui.", "Todavía no hay ports: suelta el .zip de un port aquí.");
            grid.DrawItem = DrawPort;
            grid.MouseMove += (s, e) => grid.Invalidate();
            grid.ItemClick += (i, e) => Clicked(i, e.Location);
            Add(grid);
            foreach (Control c in new Control[] { this, grid })
            {
                c.AllowDrop = true;
                c.DragEnter += (s, e) => e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) && Card.Full ? DragDropEffects.Copy : DragDropEffects.None;
                c.DragDrop += (s, e) => AddZips(((string[])e.Data.GetData(DataFormats.FileDrop)).Where(f => f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)).ToArray());
            }
        }

        async void AddZips(string[] zips)
        {
            if (zips.Length == 0 || !Card.Full || Jobs.Busy) return;
            string u = Card.Root;
            await Jobs.Run(L.S("Adding port", "Adicionando port", "Añadiendo port"), tk => { foreach (var z in zips) Ports.Instalar(u, z, Jobs.Log); });
            Reload();
        }

        static Rectangle BtnRemove(Rectangle r) => new Rectangle(r.X + r.Width / 8, r.Y + r.Height / 2 - 19, r.Width * 3 / 4, 38);

        void DrawPort(Graphics g, int i, Rectangle r, bool h, bool sel)
        {
            rects[i] = r;
            var p = ports[i];
            using (var clip = Th.Round(r, 12))
            {
                g.SetClip(clip);
                using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(r, Th.Hex(0x2a2a2d), Th.Bg, 45f)) g.FillRectangle(b, r);
                var bmp = Icon(p);
                var area = new Rectangle(r.X + 24, r.Y + 20, r.Width - 48, r.Height - 96);
                if (bmp != null)
                {
                    double k = Math.Min((double)area.Width / bmp.Width, (double)area.Height / bmp.Height);
                    int w = (int)(bmp.Width * k), hh = (int)(bmp.Height * k);
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.DrawImage(bmp, area.X + (area.Width - w) / 2, area.Y + (area.Height - hh) / 2, w, hh);
                }
                else Th.Glyph(g, Th.IcoGame, 48, Th.A(Th.G600, 0.5), area);
                Th.Text(g, p.Name, Th.Bold, Th.White, new Rectangle(r.X + 12, r.Bottom - 70, r.Width - 24, 26));
                string info = p.Love && !love ? L.S("LÖVE port: needs a LÖVE runtime in ports/", "Port LÖVE: precisa de um runtime LÖVE em ports/", "Port LÖVE: necesita un runtime LÖVE en ports/")
                                              : p.Folder != null ? "ports\\" + Path.GetFileName(p.Folder) : Path.GetFileName(p.Entry);
                Th.Wrap(g, info, Th.Small, p.Love && !love ? Th.Amber : Th.G400, new Rectangle(r.X + 12, r.Bottom - 44, r.Width - 24, 40));
                if (h)
                {
                    using (var b = new SolidBrush(Th.A(Color.Black, 0.7))) g.FillRectangle(b, r);
                    var c = BtnRemove(r);
                    Th.Fill(g, c, 8, c.Contains(grid.PointToClient(Cursor.Position)) ? Th.G600 : Th.G700);
                    Th.Text(g, L.S("Remove", "Remover", "Quitar"), Th.Bold, Th.White, c, TextFormatFlags.HorizontalCenter);
                }
                g.ResetClip();
            }
            Th.Stroke(g, r, 12, h ? Th.Ind500 : Th.Line);
        }

        Bitmap Icon(Ports.Port p)
        {
            if (p.Icon == null) return null;
            if (!icons.TryGetValue(p.Icon, out var b))
            {
                try { b = File.Exists(p.Icon) ? new Bitmap(new MemoryStream(File.ReadAllBytes(p.Icon))) : null; } catch { b = null; }
                icons[p.Icon] = b;
            }
            return b;
        }

        async void Clicked(int i, Point pt)
        {
            if (Jobs.Busy || !rects.TryGetValue(i, out var r) || !BtnRemove(r).Contains(pt)) return;
            var p = ports[i];
            if (!Dlg.Confirm(this, "Ports", L.S($"Send \"{p.Name}\" to the Recycle Bin (its folder, entry and icon)?",
                                                $"Mandar \"{p.Name}\" para a Lixeira (pasta, entrada e ícone)?",
                                                $"¿Enviar \"{p.Name}\" a la Papelera (carpeta, entrada e icono)?"), L.S("Remove", "Remover", "Quitar"), true)) return;
            string u = Card.Root;
            await Jobs.Run(L.S("Removing port", "Removendo port", "Quitando port"), tk => Ports.Remover(u, p, f =>
            {
                if (Directory.Exists(f)) FileSystem.DeleteDirectory(f, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                else FileSystem.DeleteFile(f, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
            }, Jobs.Log));
            Reload();
        }

        async void Reload()
        {
            string u = Card.Root;
            foreach (var b in icons.Values) b?.Dispose();
            icons.Clear();
            var l = Card.Full ? await Task.Run(() => Ports.Listar(u)) : new List<Ports.Port>();
            love = Card.Full && await Task.Run(() => Ports.TemLove(u));
            ports = l;
            rects.Clear(); grid.Reset();
        }

        public override void Shown() => Reload();
        public override void CardChanged() { if (Visible) Reload(); }

        public override void Relayout()
        {
            if (grid == null || title == null) return;
            var f = Column();
            int bw = add.PreferredWidth;
            add.SetBounds(f.X + f.W - bw, f.Y + 24, bw, 44);
            add.Enabled = Card.Full && !Jobs.Busy;
            int tw = f.W - bw - 24;
            title.SetBounds(f.X, f.Y, tw, 40);
            sub.SetBounds(f.X, f.Y + 44, tw, sub.Measure(tw));
            f.Y += Math.Max(100, 50 + sub.Measure(tw));
            grid.SetBounds(f.X, f.Y, f.W + 10, Math.Max(150, Height - f.Y - 16));
        }
    }
}
