// "Procurar/Trocar label" (aba 3): finds the right cover for ONE game and remembers the choice.
// Name search (fuzzy, with PT-BR/ES -> EN aliases), the ROM's own header (internal title/code), its CRC32 against
// the No-Intro list of libretro-database (downloaded on demand), libretro-thumbnails with a preview, or an image
// from the PC. The choice is saved in koukios\labels_manual\<system>\<rom>.png and only that system's pack is redone.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Kouki
{
    public static partial class Labels
    {
        /// <summary>Box-art names on libretro-thumbnails for the system, best first (fuzzy, aliases applied).</summary>
        public static List<string> Candidatos(string sisEs, string consulta, int max, Action<string> log)
        {
            if (!Libretro.TryGetValue(sisEs, out var lib)) return new List<string>();
            var idx = ObterIndice(lib, log);
            if (idx == null) return new List<string>();
            string n = Apelido(Normalizar(consulta + ".x"));
            return idx.PorNome.Keys.Select(k => new { k, p = Pontos(n, k) + (k.StartsWith(n) && n.Length > 2 ? 5 : 0) })
                      .Where(x => x.p > 0).OrderByDescending(x => x.p).Take(max)
                      .Select(x => idx.PorNome[x.k].OrderBy(Regiao).First()).ToList();
        }

        public class LabelCand { public string Texto, Arquivo; }

        /// <summary>Real cartridge label scans (LaunchBox "Cart - Front", the same index "Fetch all covers" uses) for one game,
        /// best match first, every region it has; empty for consoles without scans.</summary>
        public static List<LabelCand> LabelsCartucho(string sisEs, string consulta, int max)
        {
            var r = new List<LabelCand>();
            if (!Cortes.TryGetValue(sisEs, out var corte)) return r;
            var idx = ObterArt(corte.Tsv);
            string n = Apelido(Normalizar(consulta + ".x"));
            var chaves = idx.PorNome.Keys.Select(k => new { k, p = Pontos(n, k) }).Where(x => x.p >= 40 && idx.PorNome[x.k].Any(art => art.Regioes.Count > 0)).OrderByDescending(x => x.p).Take(max).Select(x => x.k);
            // the ROM's own region first, then the same order as "Fetch all covers" (AcharArt)
            string pref = Regex.IsMatch(consulta, @"\((Europe|E)\)|\(Europe") ? "Europe" : Regex.IsMatch(consulta, @"\((Japan|J)\)|\(Japan") ? "Japan"
                        : Regex.IsMatch(consulta, @"\(Brazil|PT.?BR", RegexOptions.IgnoreCase) ? "Brazil" : "North America";
            var ordem = new List<string> { pref, "North America", "United States", "World", "Europe", "Brazil", "Japan" };
            int Rank(string reg) { int i = ordem.IndexOf(reg); return i < 0 ? ordem.Count : i; }
            foreach (var k in chaves)
                foreach (var art in idx.PorNome[k])
                    foreach (var reg in art.Regioes.OrderBy(x => Rank(x.Key)))
                        if (!r.Any(x => x.Arquivo == reg.Value)) r.Add(new LabelCand { Texto = $"{art.Nome} ({reg.Key})", Arquivo = reg.Value });
            return r.Take(max).ToList();
        }

        /// <summary>Downloads one scan and returns only its label, cut where Cartouche measured it for that cartridge.</summary>
        public static Bitmap BaixarLabelCartucho(string sisEs, string arquivo)
        {
            var corte = Cortes[sisEs];
            byte[] d;
            using (var w = new WebClient()) d = w.DownloadData("https://images.launchbox-app.com/" + Uri.EscapeDataString(arquivo));
            using (var scan = new Bitmap(new MemoryStream(d)))
            {
                Rectangle r;
                if (corte.Disco) { int lado = Math.Min(scan.Width, scan.Height); r = new Rectangle((scan.Width - lado) / 2, (scan.Height - lado) / 2, lado, lado); }
                else r = Rectangle.Intersect(new Rectangle(0, 0, scan.Width, scan.Height),
                         new Rectangle((int)(corte.L * scan.Width), (int)(corte.T * scan.Height), (int)Math.Round(corte.W * scan.Width), (int)Math.Round(corte.H * scan.Height)));
                if (r.Width < 8 || r.Height < 8) throw new InvalidDataException("scan too small");
                return scan.Clone(r, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            }
        }

        /// <summary>Where a box art (a name from the index) is downloaded: the index's own base (libretro, else GitHub).</summary>
        public static string UrlCapa(string sisEs, string nome) =>
            Libretro.TryGetValue(sisEs, out var lib) ? (ObterIndice(lib, s => { })?.Url ?? "https://thumbnails.libretro.com/" + Uri.EscapeDataString(lib) + "/Named_Boxarts/") + Uri.EscapeDataString(nome) : null;

        /// <summary>The ROM's own name from its header (GBA, DS, GB/GBC, Mega Drive, SNES); null if none.</summary>
        public static string Cabecalho(string rom)
        {
            byte[] h;
            try
            {
                using (var f = File.OpenRead(rom)) { h = new byte[Math.Min(f.Length, 0x10200)]; f.Read(h, 0, h.Length); }
            }
            catch { return null; }
            string Txt(int o, int n) => o + n <= h.Length ? Regex.Replace(Encoding.ASCII.GetString(h, o, n), @"[^\x20-\x7E]", " ").Trim() : "";
            string ext = Path.GetExtension(rom).ToLowerInvariant(), t = null;
            if (ext == ".gba") t = Txt(0xA0, 12) + " (" + Txt(0xAC, 4) + ")";
            else if (ext == ".nds") t = Txt(0x00, 12) + " (" + Txt(0x0C, 4) + ")";
            else if (ext == ".gb" || ext == ".gbc") t = Txt(0x134, 15);
            else if (ext == ".md" || ext == ".gen" || ext == ".bin" || ext == ".smd") t = Txt(0x150, 48).Length > 0 ? Txt(0x150, 48) : Txt(0x120, 48);
            else if (ext == ".sfc" || ext == ".smc")
            {
                int skip = h.Length % 1024 == 512 ? 512 : 0; // copier header
                t = Txt(skip + 0x7FC0, 21);
                if (!Regex.IsMatch(t, "[A-Za-z]{3}")) t = Txt(skip + 0xFFC0, 21);
            }
            t = t == null ? null : Regex.Replace(t, @"\s+", " ").Replace("( )", "").Trim();
            return string.IsNullOrEmpty(t) || !Regex.IsMatch(t, "[A-Za-z]{2}") ? null : t;
        }

        static readonly uint[] crcTab = Enumerable.Range(0, 256).Select(i =>
        {
            uint c = (uint)i;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            return c;
        }).ToArray();

        public static uint Crc32(string arquivo)
        {
            uint c = 0xFFFFFFFF;
            var buf = new byte[1 << 20];
            using (var f = File.OpenRead(arquivo))
                for (int n; (n = f.Read(buf, 0, buf.Length)) > 0;)
                    for (int i = 0; i < n; i++) c = crcTab[(c ^ buf[i]) & 0xFF] ^ (c >> 8);
            return ~c;
        }

        /// <summary>No-Intro name of the ROM by CRC32 (libretro-database list, cached in %LOCALAPPDATA%\KoukiOS\dat); null if unknown.</summary>
        public static string NomePorCrc(string sisEs, string rom, Action<string> log)
        {
            if (!Libretro.TryGetValue(sisEs, out var lib) || Path.GetExtension(rom).ToLowerInvariant() == ".zip") return null;
            string cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KoukiOS", "dat");
            Directory.CreateDirectory(cache);
            string dat = Path.Combine(cache, lib + ".dat");
            if (!File.Exists(dat))
            {
                string url = "https://raw.githubusercontent.com/libretro/libretro-database/master/metadat/no-intro/" + Uri.EscapeDataString(lib) + ".dat";
                log("Baixando a lista No-Intro de " + lib + " (só na primeira vez)...");
                using (var w = new WebClient()) w.DownloadFile(url, dat + ".tmp");
                File.Move(dat + ".tmp", dat);
            }
            string crc = Crc32(rom).ToString("X8");
            string jogo = null;
            foreach (var l in File.ReadLines(dat))
            {
                var m = Regex.Match(l, "^\\s*name \"(.*)\"\\s*$");
                if (m.Success) jogo = m.Groups[1].Value;
                else if (jogo != null && Regex.IsMatch(l, "\\bcrc " + crc + "\\b", RegexOptions.IgnoreCase))
                    return Regex.Replace(jogo, "[&*/:`<>?\\\\|]", "_"); // libretro-thumbnails file name rule
            }
            return null;
        }

        /// <summary>Saves the chosen image as the game's own label (labels_manual) and redoes only that system's pack.</summary>
        public static void Escolher(string raiz, string sis, string rom, Image img, double ancoraY, Action<string> log)
        {
            string dir = Path.Combine(raiz, "koukios", "labels_manual", sis), sem = Path.GetFileNameWithoutExtension(rom);
            Directory.CreateDirectory(dir);
            var ap = Aproximadas(raiz); // chosen by hand: no longer approximate, and kept whatever the label/box choice
            if (ap.Remove(sis + "/" + Path.GetFileName(rom))) SalvarAproximadas(raiz, ap);
            var mao = Escolhidas(raiz);
            if (mao.Add(sis + "/" + Path.GetFileName(rom))) SalvarEscolhidas(raiz, mao);
            foreach (var x in new[] { ".png", ".jpg", ".jpeg", ".box.png" })
                if (File.Exists(Path.Combine(dir, sem + x))) File.Delete(Path.Combine(dir, sem + x));
            // the user's crop (top/centre/bottom) is kept by saving the image already cut to the label's proportion
            double prop = Proporcao(Roms.NomeEs(sis));
            int w = img.Width, h = img.Height;
            double asp = (double)w / h, keep = Math.Min(asp / prop, prop / asp);
            Rectangle r = new Rectangle(0, 0, w, h);
            if (keep >= KeepMin && asp < prop) { int nh = (int)Math.Round(w / prop); r = new Rectangle(0, (int)Math.Round((h - nh) * ancoraY), w, nh); }
            else if (keep >= KeepMin) { int nw = (int)Math.Round(h * prop); r = new Rectangle((w - nw) / 2, 0, nw, h); }
            using (var b = new Bitmap(r.Width, r.Height))
            {
                using (var g = Graphics.FromImage(b)) g.DrawImage(img, new Rectangle(0, 0, r.Width, r.Height), r, GraphicsUnit.Pixel);
                b.Save(Path.Combine(dir, sem + ".png"), System.Drawing.Imaging.ImageFormat.Png);
            }
            Gerar(raiz, false, false, log, f => { }, CancellationToken.None, sis);
            log($"Label de {sem} trocada (koukios\\labels_manual\\{sis}\\{sem}.png) e {sis}.pack refeito.");
        }

        /// <summary>How the image looks on the cartridge: the same crop/fit as the pack, at the label's proportion.</summary>
        /// <summary>Width/height of the system's label area (3D model) or card.</summary>
        public static double Proporcao(string sisEs)
        {
            CarregarMidias();
            string midia = midiaDe.TryGetValue(sisEs, out var mm) ? mm : "case_075";
            return midia.StartsWith("card:") && double.TryParse(midia.Substring(5), System.Globalization.NumberStyles.Float,
                       System.Globalization.CultureInfo.InvariantCulture, out var pl) ? pl : proporcoes.TryGetValue(midia, out var pp) ? pp : 0.75;
        }

        public static Bitmap Previa(Image img, string sisEs, double ancoraY)
        {
            double prop = Proporcao(sisEs);
            byte[] t;
            using (var b = new Bitmap(img)) t = Para565(b, prop, ancoraY);
            var tex = new Bitmap(128, 128);
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 128; x++)
                {
                    int v = t[(y * 128 + x) * 2] | t[(y * 128 + x) * 2 + 1] << 8;
                    tex.SetPixel(x, y, Color.FromArgb((v >> 11) * 255 / 31, ((v >> 5) & 63) * 255 / 63, (v & 31) * 255 / 31));
                }
            int w = prop >= 1 ? 200 : (int)(200 * prop), h = prop >= 1 ? (int)(200 / prop) : 200;
            var outp = new Bitmap(w, h);
            using (var g = Graphics.FromImage(outp)) g.DrawImage(tex, new Rectangle(0, 0, w, h));
            tex.Dispose();
            return outp;
        }
    }

    /// <summary>The "Procurar/Trocar label" window.</summary>
    public class JanelaLabel : Form
    {
        readonly string raiz;
        readonly Action<string> log;
        readonly TextBox filtro = new TextBox { Width = 300 };
        readonly ListBox jogos = new ListBox { Width = 300, Height = 430 };
        readonly TextBox busca = new TextBox { Width = 330 };
        readonly ListBox achados = new ListBox { Width = 420, Height = 150 };
        readonly PictureBox capa = new PictureBox { Width = 200, Height = 200, SizeMode = PictureBoxSizeMode.Zoom, BorderStyle = BorderStyle.FixedSingle };
        readonly PictureBox previa = new PictureBox { Width = 200, Height = 200, SizeMode = PictureBoxSizeMode.CenterImage, BorderStyle = BorderStyle.FixedSingle };
        readonly ComboBox ancora = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
        readonly Label info = new Label { AutoSize = false, Width = 420, Height = 36 };
        readonly List<(string sis, string rom)> lista = new List<(string, string)>();
        Image escolhida;

        public JanelaLabel(string raiz, Action<string> log)
        {
            this.raiz = raiz;
            this.log = log;
            Text = "Procurar/Trocar label";
            Width = 800; Height = 560;
            StartPosition = FormStartPosition.CenterParent;
            string roms = Instalacao.RaizRoms(raiz);
            var consoles = Roms.Consoles();
            foreach (var d in Directory.GetDirectories(roms).OrderBy(x => x))
            {
                string sis = Path.GetFileName(d), es = Roms.NomeEs(sis);
                if (!consoles.ContainsKey(es)) continue;
                foreach (var f in Directory.GetFiles(d).OrderBy(x => x))
                    if (consoles[es].Exts.Contains(Path.GetExtension(f).ToLowerInvariant())) lista.Add((sis, f));
            }
            ancora.Items.AddRange(new object[] { "Corte no centro", "Corte no topo", "Corte na base" });
            ancora.SelectedIndex = 0;
            var esq = new FlowLayoutPanel { Dock = DockStyle.Left, Width = 316, FlowDirection = FlowDirection.TopDown, Padding = new Padding(6) };
            esq.Controls.AddRange(new Control[] { new Label { Text = "Jogo no cartão (filtrar):", AutoSize = true }, filtro, jogos });
            var dir = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, Padding = new Padding(6), WrapContents = false };
            var bBuscar = new Button { Text = "Buscar", AutoSize = true };
            var bId = new Button { Text = "Identificar pela ROM", AutoSize = true };
            var bPc = new Button { Text = "Imagem do PC...", AutoSize = true };
            var bUsar = new Button { Text = "Usar esta", AutoSize = true, Font = new Font(Font, FontStyle.Bold) };
            dir.Controls.Add(new Label { Text = "Nome (aceita português/espanhol: \"Esmeralda\" acha \"Emerald\"):", AutoSize = true });
            dir.Controls.Add(Linha(busca, bBuscar));
            dir.Controls.Add(Linha(bId, bPc));
            dir.Controls.Add(achados);
            dir.Controls.Add(info);
            dir.Controls.Add(Linha(capa, previa));
            dir.Controls.Add(Linha(new Label { Text = "Ajuste:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) }, ancora, bUsar));
            Controls.Add(dir);
            Controls.Add(esq);

            filtro.TextChanged += (s, e) => Filtrar();
            jogos.SelectedIndexChanged += (s, e) => { if (Atual() is var a && a.rom != null) { busca.Text = Path.GetFileNameWithoutExtension(a.rom); Buscar(); } };
            bBuscar.Click += (s, e) => Buscar();
            busca.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) Buscar(); };
            achados.SelectedIndexChanged += async (s, e) => await Baixar();
            ancora.SelectedIndexChanged += (s, e) => MostrarPrevia();
            bId.Click += async (s, e) => await Identificar();
            bPc.Click += (s, e) =>
            {
                using (var d = new OpenFileDialog { Filter = "Imagens|*.png;*.jpg;*.jpeg" })
                    if (d.ShowDialog(this) == DialogResult.OK) { escolhida = Image.FromStream(new MemoryStream(File.ReadAllBytes(d.FileName))); capa.Image = escolhida; MostrarPrevia(); }
            };
            bUsar.Click += (s, e) =>
            {
                var a = Atual();
                if (a.rom == null || escolhida == null) { MessageBox.Show(this, "Escolha um jogo e uma imagem.", Text); return; }
                try { Labels.Escolher(raiz, a.sis, a.rom, escolhida, new[] { 0.5, 0.0, 1.0 }[ancora.SelectedIndex], log); info.Text = "Salvo. A label nova aparece no próximo boot do aparelho."; }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
            };
            Filtrar();
        }

        static FlowLayoutPanel Linha(params Control[] cs)
        {
            var p = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            p.Controls.AddRange(cs);
            return p;
        }

        (string sis, string rom) Atual() => jogos.SelectedItem is string t ? lista.First(x => x.sis + " / " + Path.GetFileName(x.rom) == t) : (null, null);

        void Filtrar()
        {
            string f = Labels.Normalizar(filtro.Text + ".x");
            jogos.Items.Clear();
            foreach (var x in lista)
                if (f.Length == 0 || Labels.Normalizar(x.rom).Contains(f)) jogos.Items.Add(x.sis + " / " + Path.GetFileName(x.rom));
        }

        async void Buscar()
        {
            var a = Atual();
            if (a.rom == null) return;
            string es = Roms.NomeEs(a.sis), q = busca.Text;
            info.Text = "Buscando na libretro-thumbnails...";
            var r = await Task.Run(() => Labels.Candidatos(es, q, 30, log));
            achados.Items.Clear();
            foreach (var n in r) achados.Items.Add(n);
            info.Text = r.Count == 0 ? "Nada encontrado (sem internet, ou console sem capas na libretro). Use \"Imagem do PC...\"." : $"{r.Count} capas. Clique para ver.";
        }

        async Task Identificar()
        {
            var a = Atual();
            if (a.rom == null) return;
            string es = Roms.NomeEs(a.sis), cab = Labels.Cabecalho(a.rom);
            info.Text = "Calculando o CRC32 da ROM...";
            string nome = null;
            try { nome = await Task.Run(() => Labels.NomePorCrc(es, a.rom, log)); }
            catch (Exception ex) { log("CRC: " + ex.Message); }
            if (nome != null) { busca.Text = nome; info.Text = "Identificada pelo CRC (No-Intro): " + nome; }
            else if (cab != null) { busca.Text = Regex.Replace(cab, @"\(.*\)", "").Trim(); info.Text = "CRC não está na lista (ROM traduzida/hack?). Nome no cabeçalho: " + cab; }
            else info.Text = "Não deu para identificar pela ROM: busque pelo nome.";
            Buscar();
        }

        async Task Baixar()
        {
            var a = Atual();
            if (a.rom == null || !(achados.SelectedItem is string nome)) return;
            string url = Labels.UrlCapa(Roms.NomeEs(a.sis), nome);
            info.Text = "Baixando a prévia...";
            try
            {
                byte[] d = await Task.Run(() => { using (var w = new WebClient()) return w.DownloadData(url); });
                escolhida = Image.FromStream(new MemoryStream(d));
                capa.Image = escolhida;
                info.Text = nome;
                MostrarPrevia();
            }
            catch (Exception ex) { info.Text = "Falha ao baixar: " + ex.Message; }
        }

        void MostrarPrevia()
        {
            var a = Atual();
            if (escolhida == null || a.rom == null) return;
            previa.Image = Labels.Previa(escolhida, Roms.NomeEs(a.sis), new[] { 0.5, 0.0, 1.0 }[ancora.SelectedIndex]);
        }
    }
}
