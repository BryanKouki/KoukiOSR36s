// Labels dos cartuchos: baixa capas da libretro-thumbnails (busca de nomes do R36S Studio) e gera
// ROMS/koukios/labels/<sistema>.pack (mesmo formato de tools/pack_labels.py e do frontend).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Kouki
{
    public static partial class Labels
    {
        // pasta do ES -> sistema na libretro-thumbnails (tabela do R36S Studio)
        static readonly Dictionary<string, string> Libretro = new Dictionary<string, string>
        {
            { "nes", "Nintendo - Nintendo Entertainment System" }, { "famicom", "Nintendo - Nintendo Entertainment System" },
            { "fds", "Nintendo - Family Computer Disk System" }, { "snes", "Nintendo - Super Nintendo Entertainment System" },
            { "sfc", "Nintendo - Super Nintendo Entertainment System" }, { "n64", "Nintendo - Nintendo 64" },
            { "gb", "Nintendo - Game Boy" }, { "gbc", "Nintendo - Game Boy Color" }, { "gba", "Nintendo - Game Boy Advance" },
            { "nds", "Nintendo - Nintendo DS" }, { "virtualboy", "Nintendo - Virtual Boy" }, { "pokemini", "Nintendo - Pokemon Mini" },
            { "mastersystem", "Sega - Master System - Mark III" }, { "megadrive", "Sega - Mega Drive - Genesis" },
            { "genesis", "Sega - Mega Drive - Genesis" }, { "megadrive-japan", "Sega - Mega Drive - Genesis" },
            { "segacd", "Sega - Mega-CD - Sega CD" }, { "sega32x", "Sega - 32X" }, { "saturn", "Sega - Saturn" },
            { "dreamcast", "Sega - Dreamcast" }, { "gamegear", "Sega - Game Gear" }, { "sg-1000", "Sega - SG-1000" },
            { "psx", "Sony - PlayStation" }, { "psp", "Sony - PlayStation Portable" },
            { "pcengine", "NEC - PC Engine - TurboGrafx 16" }, { "tg16", "NEC - PC Engine - TurboGrafx 16" },
            { "pcenginecd", "NEC - PC Engine CD - TurboGrafx-CD" }, { "tg16cd", "NEC - PC Engine CD - TurboGrafx-CD" },
            { "supergrafx", "NEC - PC Engine SuperGrafx" }, { "atari2600", "Atari - 2600" }, { "atari5200", "Atari - 5200" },
            { "atari7800", "Atari - 7800" }, { "atarilynx", "Atari - Lynx" }, { "atarijaguar", "Atari - Jaguar" },
            { "ngp", "SNK - Neo Geo Pocket" }, { "ngpc", "SNK - Neo Geo Pocket Color" }, { "neocd", "SNK - Neo Geo CD" },
            { "wonderswan", "Bandai - WonderSwan" }, { "wonderswancolor", "Bandai - WonderSwan Color" }, { "3do", "The 3DO Company - 3DO" },
        };

        static readonly string[] Apelidos =
        {
            "pokemon esmeralda=pokemon emerald", "pokemon rubi=pokemon ruby", "pokemon safira=pokemon sapphire",
            "pokemon vermelho fogo=pokemon firered", "pokemon verde folha=pokemon leafgreen", "pokemon ouro=pokemon gold",
            "pokemon prata=pokemon silver", "pokemon cristal=pokemon crystal", "pokemon vermelho=pokemon red",
            "pokemon azul=pokemon blue", "pokemon amarelo=pokemon yellow", "super mario avancado=super mario advance",
            "a lenda de zelda=legend of zelda", "o chapeu magico=minish cap",
            "dragon ball z o legado de goku=dragon ball z legacy of goku", "sonic avancado=sonic advance",
        };

        // ---------- busca de nomes (Norm-Name / Match-Score / Region-Rank do Studio) ----------
        public static string Normalizar(string s)
        {
            int barra = Math.Max(s.LastIndexOf('/'), s.LastIndexOf('\\')), ponto = s.LastIndexOf('.');
            if (ponto > barra && s.Length - ponto <= 6) s = s.Substring(0, ponto); // sem Path.*: nomes do LaunchBox têm < " | etc.
            s = s.Substring(barra + 1).ToLowerInvariant().Normalize(NormalizationForm.FormD);
            s = Regex.Replace(s, @"\p{Mn}", "");
            s = Regex.Replace(s, @"\.(nes|sfc|smc|gba|gbc|gb|nds|n64|z64|md|gen|sms|gg|pce|iso|cue|bin)$", "");
            s = Regex.Replace(s, @"\(.*?\)|\[.*?\]", " ");
            s = Regex.Replace(s, @"[^a-z0-9.]+", " ");
            s = Regex.Replace(s, @"\b(pt ?br|ptbr|pt|br|traduzido|traducao|portugues|brasil|brazil|dublado|legendado|translated|traduccion|hack|by [a-z0-9]+)\b", " ");
            s = Regex.Replace(s, @"\bv\d+(\.\d+)+[a-z]?\b", " ");
            s = Regex.Replace(s, @"[^a-z0-9]+", " ");
            return s.Trim();
        }

        static int Pontos(string a, string b)
        {
            if (a.Length == 0 || b.Length == 0) return 0;
            if (a == b) return 100;
            string ca = a.Replace(" ", ""), cb = b.Replace(" ", "");
            if (ca == cb) return 98;
            if (ca.Length >= 4 && cb.Length >= 4 && (ca.Contains(cb) || cb.Contains(ca)))
                return (int)(60 + 35.0 * Math.Min(ca.Length, cb.Length) / Math.Max(ca.Length, cb.Length));
            var ta = a.Split(' ').Where(t => t.Length > 1).Distinct().ToList();
            var tb = b.Split(' ').Where(t => t.Length > 1).Distinct().ToList();
            if (ta.Count == 0 || tb.Count == 0) return 0;
            int inter = ta.Count(tb.Contains);
            return (int)(90.0 * inter / ta.Union(tb).Count());
        }

        static int Regiao(string n)
        {
            int r = n.Contains("(USA") ? 0 : n.Contains("(World") ? 1 : n.Contains("(Brazil") ? 2 : n.Contains("(Europe") ? 3 : n.Contains("(Japan") ? 5 : 4;
            if (Regex.IsMatch(n, @"\((Demo|Beta|Proto|Sample|Unl)")) r += 10;
            if (n.Contains("[b]")) r += 10;
            return r;
        }

        class Indice
        {
            public string Url;
            public Dictionary<string, List<string>> PorNome = new Dictionary<string, List<string>>();
            public Dictionary<string, List<string>> PorPalavra = new Dictionary<string, List<string>>();
        }

        static readonly Dictionary<string, Indice> indices = new Dictionary<string, Indice>();
        static Dictionary<string, string> apelidos;

        static string Apelido(string n)
        {
            if (apelidos == null)
            {
                apelidos = new Dictionary<string, string>();
                var linhas = new List<string>(Apelidos);
                string arq = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "apelidos_capas.txt");
                if (File.Exists(arq)) linhas.AddRange(File.ReadAllLines(arq, Encoding.UTF8).Where(l => !l.Trim().StartsWith("#") && l.Contains("=")));
                foreach (var l in linhas)
                {
                    var p = l.Split(new[] { '=' }, 2);
                    string k = Normalizar(p[0] + ".x"), v = Normalizar(p[1] + ".x");
                    if (k.Length > 0 && v.Length > 0) apelidos[k] = v;
                }
            }
            foreach (var kv in apelidos)
                n = Regex.Replace(n, @"\b" + Regex.Escape(kv.Key) + @"\b", kv.Value);
            return n;
        }

        static Indice ObterIndice(string sistemaLibretro, Action<string> log)
        {
            if (indices.TryGetValue(sistemaLibretro, out var ja)) return ja;
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var idx = new Indice { Url = "https://thumbnails.libretro.com/" + Uri.EscapeDataString(sistemaLibretro) + "/Named_Boxarts/" };
            try
            {
                List<string> nomes;
                try
                {
                    string html;
                    using (var w = new WebClient { Encoding = Encoding.UTF8 }) html = w.DownloadString(idx.Url);
                    nomes = Regex.Matches(html, "href=\"([^\"]+\\.png)\"").Cast<Match>().Select(m => Uri.UnescapeDataString(WebUtility.HtmlDecode(m.Groups[1].Value))).ToList();
                }
                catch (WebException ex)
                {
                    // thumbnails.libretro.com answers 404 for everything at times (seen 2026-11-23); the same files are the
                    // libretro-thumbnails repositories on GitHub: their list from the API, the images from raw
                    log($"  thumbnails.libretro.com: {ex.Message}; usando o GitHub (libretro-thumbnails)");
                    string repo = sistemaLibretro.Replace(' ', '_');
                    idx.Url = "https://raw.githubusercontent.com/libretro-thumbnails/" + Uri.EscapeDataString(repo) + "/master/Named_Boxarts/";
                    nomes = ListaGitHub(repo);
                }
                foreach (string nome in nomes)
                {
                    string n = Normalizar(nome);
                    if (!idx.PorNome.TryGetValue(n, out var l))
                    {
                        idx.PorNome[n] = l = new List<string>();
                        foreach (var t in n.Split(' ').Where(t => t.Length > 2).Distinct())
                        {
                            if (!idx.PorPalavra.TryGetValue(t, out var lt)) idx.PorPalavra[t] = lt = new List<string>();
                            lt.Add(n);
                        }
                    }
                    l.Add(nome);
                }
                log($"  capas disponíveis para {sistemaLibretro}: {idx.PorNome.Count}");
            }
            catch (Exception ex) { log($"  sem lista de capas de {sistemaLibretro}: {ex.Message}"); idx = null; }
            indices[sistemaLibretro] = idx;
            return idx;
        }

        /// <summary>Box art file names of a libretro-thumbnails repository (GitHub's tree API: one request; kept 7 days in
        /// %LOCALAPPDATA%\KoukiOS, as the API allows 60 requests an hour without an account).</summary>
        static List<string> ListaGitHub(string repo)
        {
            string cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KoukiOS", "thumbs_" + repo + ".txt");
            if (File.Exists(cache) && DateTime.Now - File.GetLastWriteTime(cache) < TimeSpan.FromDays(7))
                return File.ReadAllLines(cache).Where(l => l.Length > 0).ToList();
            string Api(string path)
            {
                using (var w = new WebClient { Encoding = Encoding.UTF8 })
                {
                    w.Headers["User-Agent"] = "KoukiOS-Manager"; // the API refuses requests without one
                    return w.DownloadString("https://api.github.com/repos/libretro-thumbnails/" + Uri.EscapeDataString(repo) + "/git/trees/" + path);
                }
            }
            // the root, then only Named_Boxarts: a recursive tree of a big repository (Nintendo DS) fails with 500
            var pasta = Regex.Match(Api("master"), "\"path\":\"Named_Boxarts\",\"mode\":\"[0-9]+\",\"type\":\"tree\",\"sha\":\"([0-9a-f]+)\"");
            if (!pasta.Success) throw new InvalidDataException(repo + ": sem Named_Boxarts");
            var nomes = Regex.Matches(Api(pasta.Groups[1].Value), "\"path\":\"([^\"]+\\.png)\"").Cast<Match>()
                             .Select(m => Regex.Unescape(m.Groups[1].Value)).ToList();
            Directory.CreateDirectory(Path.GetDirectoryName(cache));
            File.WriteAllLines(cache, nomes);
            return nomes;
        }

        static string Achar(Indice idx, string rom)
        {
            string n = Apelido(Normalizar(rom)), chave = null;
            if (idx.PorNome.ContainsKey(n)) chave = n;
            else
            {
                var cand = new HashSet<string>();
                foreach (var t in n.Split(' ').Where(t => t.Length > 2).Distinct())
                    if (idx.PorPalavra.TryGetValue(t, out var l) && l.Count <= 400) cand.UnionWith(l);
                int melhor = 0;
                foreach (var c in cand) { int p = Pontos(n, c); if (p > melhor) { melhor = p; chave = c; } }
                if (melhor < 72) return null;
            }
            return idx.PorNome[chave].OrderBy(Regiao).First();
        }

        // ---------- LaunchBox, como o Cartouche: foto "Cart - Front" (ou scan do disco) e a label recortada dela ----------
        // índices: Cartouche app/data/art/<plataforma>.tsv (nome, nomes alternativos, Região=arquivo;...)
        // cortes: Cartouche app/data/platforms/profiles.json, "art.fronts.<mídia>.label" (frações da frente do cartucho)
        class Corte { public string Tsv; public double L, T, W, H; public bool Disco; }

        static Corte C(string tsv, double l, double t, double w, double h) => new Corte { Tsv = tsv, L = l, T = t, W = w, H = h };

        static readonly Dictionary<string, Corte> Cortes = new Dictionary<string, Corte>
        {
            { "gb", C("gb", 0.124, 0.285, 0.752, 0.577) }, { "gbh", C("gb", 0.124, 0.285, 0.752, 0.577) },
            { "gbc", C("gbc", 0.124, 0.285, 0.752, 0.577) }, { "gbch", C("gbc", 0.124, 0.285, 0.752, 0.577) },
            { "gba", C("gba", 0.147, 0.218, 0.706, 0.628) }, { "gbah", C("gba", 0.147, 0.218, 0.706, 0.628) },
            { "nes", C("nes", 0.397, 0.0, 0.472, 0.68) }, { "nesh", C("nes", 0.397, 0.0, 0.472, 0.68) },
            { "famicom", C("nes", 0.074, 0.104, 0.852, 0.634) }, { "fds", C("nes", 0.074, 0.104, 0.852, 0.634) },
            { "snes", C("snes", 0.177, 0.017, 0.647, 0.432) }, { "snesh", C("snes", 0.177, 0.017, 0.647, 0.432) },
            { "snesmsu1", C("snes", 0.177, 0.017, 0.647, 0.432) }, { "sfc", C("snes", 0.09, 0.06, 0.82, 0.4) },
            { "n64", C("n64", 0.249, 0.089, 0.503, 0.841) },
            { "psx", new Corte { Tsv = "psx", Disco = true } },
        };

        class Art { public string Nome; public Dictionary<string, string> Regioes = new Dictionary<string, string>(); }

        class IndiceArt
        {
            public Dictionary<string, List<Art>> PorNome = new Dictionary<string, List<Art>>();
            public Dictionary<string, List<string>> PorPalavra = new Dictionary<string, List<string>>();
        }

        static readonly Dictionary<string, IndiceArt> indicesArt = new Dictionary<string, IndiceArt>();

        static IndiceArt ObterArt(string tsv)
        {
            if (indicesArt.TryGetValue(tsv, out var ja)) return ja;
            var idx = new IndiceArt();
            var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("art/" + tsv + ".tsv");
            if (s != null)
                using (var r = new StreamReader(s, Encoding.UTF8))
                    for (string l; (l = r.ReadLine()) != null;)
                    {
                        if (l.StartsWith("#")) continue;
                        var c = l.Split('\t');
                        if (c.Length < 3) continue;
                        var art = new Art { Nome = c[0] };
                        foreach (var par in c[2].Split(';'))
                        {
                            int i = par.IndexOf('=');
                            if (i > 0) art.Regioes[par.Substring(0, i)] = par.Substring(i + 1);
                        }
                        var nomes = new List<string> { c[0] };
                        nomes.AddRange(c[1].Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries));
                        foreach (var nome in nomes)
                        {
                            string n = Normalizar(nome + ".x");
                            if (n.Length == 0) continue;
                            if (!idx.PorNome.TryGetValue(n, out var lst))
                            {
                                idx.PorNome[n] = lst = new List<Art>();
                                foreach (var t in n.Split(' ').Where(t => t.Length > 2).Distinct())
                                {
                                    if (!idx.PorPalavra.TryGetValue(t, out var lt)) idx.PorPalavra[t] = lt = new List<string>();
                                    lt.Add(n);
                                }
                            }
                            lst.Add(art);
                        }
                    }
            indicesArt[tsv] = idx;
            return idx;
        }

        /// <summary>Arquivo da imagem no LaunchBox para a ROM, na região dela primeiro (como o Cartouche); null se não achar.</summary>
        static string AcharArt(IndiceArt idx, string rom)
        {
            string n = Apelido(Normalizar(rom)), chave = null;
            // only names that have a scan compete: "Pokemon LeafGreen" tied with "Pokemon LeafGreen Regrown" (a hack with
            // no scan) and lost its label to it
            bool TemArte(string k) => idx.PorNome[k].Any(a => a.Regioes.Count > 0);
            if (idx.PorNome.ContainsKey(n) && TemArte(n)) chave = n;
            // the game itself is in the index with no scan: a title that only contains its name (a hack such as "A Link
            // to the Past: Parallel Worlds", a sequel) must not stand in for it; its box is used instead
            else if (idx.PorNome.ContainsKey(n)) return null;
            else
            {
                var cand = new HashSet<string>();
                foreach (var t in n.Split(' ').Where(t => t.Length > 2).Distinct())
                    if (idx.PorPalavra.TryGetValue(t, out var l) && l.Count <= 400) cand.UnionWith(l);
                int melhor = 0;
                foreach (var c in cand.Where(TemArte)) { int p = Pontos(n, c); if (p > melhor || p == melhor && chave != null && c.Length < chave.Length) { melhor = p; chave = c; } }
                if (melhor < 72) return null;
            }
            string pref = Regex.IsMatch(rom, @"\((Europe|E)\)|\(Europe") ? "Europe"
                        : Regex.IsMatch(rom, @"\((Japan|J)\)|\(Japan") ? "Japan"
                        : Regex.IsMatch(rom, @"\(Brazil|PT.?BR", RegexOptions.IgnoreCase) ? "Brazil" : "North America";
            foreach (var art in idx.PorNome[chave])
                foreach (var r in new[] { pref, "North America", "United States", "World", "Europe", "Brazil", "Japan" })
                    if (art.Regioes.TryGetValue(r, out var f)) return f;
            return idx.PorNome[chave].SelectMany(a => a.Regioes.Values).FirstOrDefault();
        }

        /// <summary>Baixa o scan e grava só a label (recortada como no Cartouche) em destino. true se gravou.</summary>
        static bool BaixarLabelLaunchBox(Corte corte, string rom, string destino, Action<string> log)
        {
            string arq = AcharArt(ObterArt(corte.Tsv), rom);
            if (arq == null) return false;
            string tmp = Path.GetTempFileName();
            try
            {
                using (var w = new WebClient()) w.DownloadFile("https://images.launchbox-app.com/" + Uri.EscapeDataString(arq), tmp);
                using (var scan = new Bitmap(tmp))
                {
                    Rectangle r;
                    if (corte.Disco)
                    {
                        int lado = Math.Min(scan.Width, scan.Height);
                        r = new Rectangle((scan.Width - lado) / 2, (scan.Height - lado) / 2, lado, lado);
                    }
                    else
                        r = Rectangle.Intersect(new Rectangle(0, 0, scan.Width, scan.Height),
                            new Rectangle((int)(corte.L * scan.Width), (int)(corte.T * scan.Height),
                                          (int)Math.Round(corte.W * scan.Width), (int)Math.Round(corte.H * scan.Height)));
                    if (r.Width < 8 || r.Height < 8) return false;
                    Directory.CreateDirectory(Path.GetDirectoryName(destino));
                    using (var label = scan.Clone(r, PixelFormat.Format24bppRgb)) label.Save(destino, ImageFormat.Png);
                }
                return true;
            }
            catch (Exception ex) { log($"  {rom}: falha ao baixar o scan ({ex.Message})"); return false; }
            finally { try { File.Delete(tmp); } catch { } }
        }

        // ---------- conversão para a textura (128x128 RGB565, proporção da label da mídia) ----------
        // crop only if >= 70% of the image stays; else the whole cover fits on its border colour, never stretched
        // (a portrait Genesis/Master System box on a wide label keeps its title). Same rule as tools/pack_labels.py
        const double KeepMin = 0.7;

        public static byte[] Para565(string arquivo, double proporcao, double ancoraY)
        {
            using (var orig = new Bitmap(arquivo)) return Para565(orig, proporcao, ancoraY);
        }

        public static byte[] Para565(Bitmap orig, double proporcao, double ancoraY)
        {
            using (var dst = new Bitmap(128, 128, PixelFormat.Format24bppRgb))
            {
                int w = orig.Width, h = orig.Height;
                double asp = (double)w / h, keep = Math.Min(asp / proporcao, proporcao / asp);
                using (var g = Graphics.FromImage(dst))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    if (keep >= KeepMin)
                    {
                        Rectangle r;
                        if (asp > proporcao) { int nw = (int)Math.Round(h * proporcao); r = new Rectangle((w - nw) / 2, 0, nw, h); }
                        else
                        {
                            int nh = (int)Math.Round(w / proporcao);
                            int y = (int)Math.Round((h - nh) * ancoraY);
                            r = new Rectangle(0, Math.Max(0, Math.Min(h - nh, y)), w, nh);
                        }
                        g.DrawImage(orig, new Rectangle(0, 0, 128, 128), r, GraphicsUnit.Pixel);
                    }
                    else
                    {
                        long sr = 0, sg = 0, sb = 0, n = 0;
                        for (int i = 0; i < 16; i++)
                            foreach (var p in new[] { orig.GetPixel(i * (w - 1) / 15, 0), orig.GetPixel(i * (w - 1) / 15, h - 1),
                                                      orig.GetPixel(0, i * (h - 1) / 15), orig.GetPixel(w - 1, i * (h - 1) / 15) })
                            { sr += p.R; sg += p.G; sb += p.B; n++; }
                        g.Clear(Color.FromArgb((int)(sr / n), (int)(sg / n), (int)(sb / n)));
                        // label space = (128*proporcao) x 128; the texture squeezes x by the proportion
                        double s = Math.Min(128.0 * proporcao / w, 128.0 / h);
                        float tw = (float)(w * s / proporcao), th = (float)(h * s);
                        g.DrawImage(orig, new RectangleF((128 - tw) / 2, (128 - th) / 2, tw, th), new RectangleF(0, 0, w, h), GraphicsUnit.Pixel);
                    }
                }
                var bd = dst.LockBits(new Rectangle(0, 0, 128, 128), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                var linha = new byte[bd.Stride * 128];
                Marshal.Copy(bd.Scan0, linha, 0, linha.Length);
                dst.UnlockBits(bd);
                var o = new byte[128 * 128 * 2];
                for (int y = 0; y < 128; y++)
                    for (int x = 0; x < 128; x++)
                    {
                        int p = y * bd.Stride + x * 3; // BGR
                        int v = ((linha[p + 2] >> 3) << 11) | ((linha[p + 1] >> 2) << 5) | (linha[p] >> 3);
                        o[(y * 128 + x) * 2] = (byte)v;
                        o[(y * 128 + x) * 2 + 1] = (byte)(v >> 8);
                    }
                return o;
            }
        }

        public static uint Fnv1a(string s)
        {
            uint h = 2166136261;
            foreach (byte b in Encoding.UTF8.GetBytes(s)) { h ^= b; h *= 16777619; }
            return h;
        }

        // proporção da label de cada mídia, lida das malhas do pacote embutido
        static Dictionary<string, double> proporcoes;
        static Dictionary<string, string> midiaDe;

        static void CarregarMidias()
        {
            if (proporcoes != null) return;
            proporcoes = new Dictionary<string, double>();
            midiaDe = new Dictionary<string, string>();
            using (var z = new ZipArchive(Instalacao.Recurso("card.zip"), ZipArchiveMode.Read))
                foreach (var e in z.Entries)
                {
                    using (var s = e.Open())
                    using (var m = new MemoryStream())
                    {
                        s.CopyTo(m);
                        var d = m.ToArray();
                        if (e.FullName.EndsWith(".mesh"))
                        {
                            int nvc = BitConverter.ToUInt16(d, 8), nic = BitConverter.ToUInt16(d, 10), nvl = BitConverter.ToUInt16(d, 12);
                            float mx = BitConverter.ToSingle(d, 28), my = BitConverter.ToSingle(d, 32);
                            int o = 56 + nvc * 12 + nic * 2;
                            double x0 = 1e9, x1 = -1e9, y0 = 1e9, y1 = -1e9;
                            for (int i = 0; i < nvl; i++)
                            {
                                double x = BitConverter.ToInt16(d, o + i * 12) * mx / 32767, y = BitConverter.ToInt16(d, o + i * 12 + 2) * my / 32767;
                                x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
                            }
                            proporcoes[Path.GetFileNameWithoutExtension(e.Name)] = (x1 - x0) / (y1 - y0);
                        }
                        else if (e.Name == "systems.txt")
                            foreach (var l in Encoding.UTF8.GetString(d).Split('\n'))
                            {
                                var p = l.Trim().Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                                if (p.Length == 2 && !l.StartsWith("#")) midiaDe[p[0]] = p[1];
                            }
                    }
                }
        }

        static string Tag(string bloco, string nome)
        {
            var m = Regex.Match(bloco, $"<{nome}>\\s*(.*?)\\s*</{nome}>", RegexOptions.Singleline);
            return m.Success ? WebUtility.HtmlDecode(m.Groups[1].Value) : null;
        }

        /// <summary>Covers "Fetch all" picked without a good match ("system/rom file" per line): the Covers tab lists them.</summary>
        public static HashSet<string> Aproximadas(string raiz)
        {
            string f = Path.Combine(raiz, "koukios", "labels_manual", "approx.txt");
            return new HashSet<string>(File.Exists(f) ? File.ReadAllLines(f).Where(l => l.Length > 0 && !l.StartsWith("#")) : new string[0], StringComparer.Ordinal);
        }

        public static void SalvarAproximadas(string raiz, HashSet<string> a)
        {
            string f = Path.Combine(raiz, "koukios", "labels_manual", "approx.txt");
            if (a.Count == 0) { if (File.Exists(f)) File.Delete(f); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            File.WriteAllText(f, "# KoukiOS Manager: covers chosen without a good match (check them in the Covers tab)\n" + string.Join("\n", a.OrderBy(x => x)) + "\n");
        }

        /// <summary>A KLBL pack (what the carousel reads): 128x128 RGB565 textures by FNV-1a of the game's file name. No
        /// entries: the file is removed. false when empty.</summary>
        public static bool EscreverPack(string pack, SortedDictionary<uint, byte[]> entradas)
        {
            if (entradas.Count == 0) { if (File.Exists(pack)) File.Delete(pack); return false; }
            Directory.CreateDirectory(Path.GetDirectoryName(pack));
            using (var o = new BinaryWriter(File.Create(pack)))
            {
                o.Write(Encoding.ASCII.GetBytes("KLBL"));
                o.Write(1u);
                o.Write((uint)entradas.Count);
                uint ofs = 12 + 8 * (uint)entradas.Count, k = 0;
                foreach (var h in entradas.Keys) { o.Write(h); o.Write(ofs + k++ * 32768); }
                foreach (var d in entradas.Values) o.Write(d);
            }
            return true;
        }

        // ---------- label or box: the user's choice for the carousel, kept on the card ----------
        static string ArqTipo(string raiz) => Path.Combine(raiz, "koukios", "labels_manual", "type.txt");
        /// <summary>true: the carousel's covers are the box art; false (default): the cartridge label where there are scans.</summary>
        public static bool TipoCaixa(string raiz) => File.Exists(ArqTipo(raiz)) && File.ReadAllText(ArqTipo(raiz)).Trim() == "box";
        public static void SalvarTipo(string raiz, bool caixa)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ArqTipo(raiz)));
            File.WriteAllText(ArqTipo(raiz), caixa ? "box\n" : "label\n");
        }

        /// <summary>Covers picked by hand ("system/rom file" per line): kept whatever the label/box choice.</summary>
        public static HashSet<string> Escolhidas(string raiz)
        {
            string f = Path.Combine(raiz, "koukios", "labels_manual", "chosen.txt");
            return new HashSet<string>(File.Exists(f) ? File.ReadAllLines(f).Where(l => l.Length > 0 && !l.StartsWith("#")) : new string[0], StringComparer.Ordinal);
        }

        public static void SalvarEscolhidas(string raiz, HashSet<string> a)
        {
            string f = Path.Combine(raiz, "koukios", "labels_manual", "chosen.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            File.WriteAllText(f, "# KoukiOS Manager: covers chosen by hand (never replaced by Fetch all)\n" + string.Join("\n", a.OrderBy(x => x)) + "\n");
        }

        static Bitmap Carregar(byte[] d) { using (var ms = new MemoryStream(d)) using (var b = new Bitmap(ms)) return new Bitmap(b); }

        /// <summary>The picture "Fetch all" picks for one game, the carousel's way: the preferred kind (label or box) matched
        /// strictly, then the other kind, then the first result of the Change cover search (como ends in "aproximada").
        /// null when nothing at all. como: "label", "caixa", plus " aproximada".</summary>
        public static Bitmap MelhorImagem(string es, string rom, bool caixa, Action<string> log, out string como)
        {
            Bitmap Label()
            {
                if (!Cortes.TryGetValue(es, out var c)) return null;
                string tmp = Path.GetTempFileName();
                try { return BaixarLabelLaunchBox(c, rom, tmp, log) ? Carregar(File.ReadAllBytes(tmp)) : null; }
                finally { try { File.Delete(tmp); } catch { } }
            }
            Bitmap Caixa()
            {
                if (!Libretro.TryGetValue(es, out var lib)) return null;
                var idx = ObterIndice(lib, log);
                string n = idx == null ? null : Achar(idx, rom);
                if (n == null) return null;
                using (var w = new WebClient()) return Carregar(w.DownloadData(idx.Url + Uri.EscapeDataString(n)));
            }
            Bitmap LabelAprox()
            {
                var l = Cortes.ContainsKey(es) ? LabelsCartucho(es, Path.GetFileNameWithoutExtension(rom), 1) : new List<LabelCand>();
                return l.Count > 0 ? BaixarLabelCartucho(es, l[0].Arquivo) : null;
            }
            Bitmap CaixaAprox()
            {
                var c = Candidatos(es, Path.GetFileNameWithoutExtension(rom), 1, log);
                if (c.Count == 0) return null;
                using (var w = new WebClient()) return Carregar(w.DownloadData(UrlCapa(es, c[0])));
            }
            var ordem = caixa ? new (Func<Bitmap>, string)[] { (Caixa, "caixa"), (Label, "label"), (CaixaAprox, "caixa aproximada"), (LabelAprox, "label aproximada") }
                              : new (Func<Bitmap>, string)[] { (Label, "label"), (Caixa, "caixa"), (LabelAprox, "label aproximada"), (CaixaAprox, "caixa aproximada") };
            foreach (var (f, nome) in ordem)
                try { var b = f(); if (b != null) { como = nome; return b; } }
                catch (Exception ex) { log($"  {Path.GetFileName(rom)}: {nome}: {ex.Message}"); }
            como = null;
            return null;
        }

        /// <summary>Gera os .pack de todos os sistemas do cartão. baixar: busca capas na internet para quem não tem.
        /// Label or box: the card's choice (TipoCaixa); covers picked by hand are kept either way.</summary>
        public static void Gerar(string raiz, bool baixar, bool refazerCapas, Action<string> log, Action<double> progresso, CancellationToken cancelar,
                                 string soSistema = null)
        {
            CarregarMidias();
            // covers downloaded by older versions (Portuguese folder name): moved once, nothing lost
            string oldDir = Path.Combine(raiz, "koukios", "labels_manuais"), newDir = Path.Combine(raiz, "koukios", "labels_manual");
            if (Directory.Exists(oldDir) && !Directory.Exists(newDir)) Directory.Move(oldDir, newDir);
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12 | (SecurityProtocolType)12288; // TLS 1.3
            var consoles = Roms.Consoles();
            string roms = Instalacao.RaizRoms(raiz);
            var pastas = Directory.GetDirectories(roms).Select(Path.GetFileName)
                .Where(p => (soSistema == null || p == soSistema) && consoles.ContainsKey(Roms.NomeEs(p)) && (!midiaDe.TryGetValue(Roms.NomeEs(p), out var md) || md != "-")).OrderBy(p => p).ToList();
            string saida = Path.Combine(raiz, "koukios", "labels");
            Directory.CreateDirectory(saida);
            int totalLabels = 0, baixadas = 0;
            var aprox = Aproximadas(raiz);
            var mao = Escolhidas(raiz);
            bool caixa = TipoCaixa(raiz);
            for (int si = 0; si < pastas.Count; si++)
            {
                cancelar.ThrowIfCancellationRequested();
                // sis: nome da pasta no cartão (nome do .pack, lido pelo carrossel); es: nome das tabelas
                string sis = pastas[si], es = Roms.NomeEs(sis), dir = Path.Combine(roms, sis);
                // sem modelo 3D: "card:<largura/altura>" (cartão com a capa de frente); padrão como em biblioteca.c
                string midia = midiaDe.TryGetValue(es, out var mm) ? mm : "case_075";
                double prop = midia.StartsWith("card:") && double.TryParse(midia.Substring(5), System.Globalization.NumberStyles.Float,
                                  System.Globalization.CultureInfo.InvariantCulture, out var pl) ? pl
                            : proporcoes.TryGetValue(midia, out var pp) ? pp : 0.75;
                // jogos: gamelist (com imagens) + arquivos da pasta com extensão do console
                var jogos = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                string gl = Path.Combine(dir, "gamelist.xml");
                if (File.Exists(gl))
                    foreach (Match g in Regex.Matches(File.ReadAllText(gl, Encoding.UTF8), "<game\\b.*?</game>", RegexOptions.Singleline))
                    {
                        string path = Tag(g.Value, "path");
                        if (path == null) continue;
                        // entradas fantasma: o gamelist de fábrica lista jogos que não estão no cartão (lynx, dreamcast...)
                        string rel = path.StartsWith("./") ? path.Substring(2) : Path.GetFileName(path.Replace('/', '\\'));
                        if (!File.Exists(Path.Combine(dir, rel.Replace('/', '\\')))) continue;
                        var imgs = new List<string>();
                        foreach (var t in new[] { "thumbnail", "image" })
                        {
                            string i = Tag(g.Value, t);
                            if (i != null) imgs.Add(Path.Combine(dir, i.StartsWith("./") ? i.Substring(2) : i));
                        }
                        jogos[Path.GetFileName(path.Replace('/', '\\'))] = imgs;
                    }
                foreach (var f in Directory.GetFiles(dir))
                    if (consoles[es].Exts.Contains(Path.GetExtension(f).ToLowerInvariant()) && !jogos.ContainsKey(Path.GetFileName(f)))
                        jogos[Path.GetFileName(f)] = new List<string>();
                if (jogos.Count == 0) continue;

                string manuais = Path.Combine(raiz, "koukios", "labels_manual", sis);
                Indice idx = null;
                var entradas = new SortedDictionary<uint, byte[]>();
                foreach (var kv in jogos)
                {
                    cancelar.ThrowIfCancellationRequested();
                    string semExt = Path.GetFileNameWithoutExtension(kv.Key);
                    // <rom>.png/.jpg: sua imagem ou a label do LaunchBox (já recortada); <rom>.box.png: capa da libretro
                    string manual = new[] { ".png", ".jpg", ".jpeg" }.Select(x => Path.Combine(manuais, semExt + x)).FirstOrDefault(File.Exists);
                    // labels (the default): the label first; the box (<rom>.box.png) only for a game with no label scan.
                    // Boxes: the box wins over a downloaded label, never over a hand-picked one
                    bool doUsuario = mao.Contains(sis + "/" + kv.Key);
                    string capa = Path.Combine(manuais, semExt + ".box.png");
                    if (capa != null && !File.Exists(capa)) capa = null;
                    if (!caixa && (manual == null || refazerCapas) && baixar && Cortes.TryGetValue(es, out var corte))
                    {
                        string alvo = Path.Combine(manuais, semExt + ".png");
                        if (BaixarLabelLaunchBox(corte, kv.Key, alvo, log)) { manual = alvo; baixadas++; }
                    }
                    if ((caixa ? !doUsuario : manual == null) && (capa == null || refazerCapas) && baixar && Libretro.TryGetValue(es, out var lib))
                    {
                        idx = idx ?? ObterIndice(lib, log);
                        string nome = idx == null ? null : Achar(idx, kv.Key);
                        if (nome != null)
                            try
                            {
                                Directory.CreateDirectory(manuais);
                                string alvo = Path.Combine(manuais, semExt + ".box.png");
                                using (var w = new WebClient()) w.DownloadFile(idx.Url + Uri.EscapeDataString(nome), alvo);
                                capa = alvo;
                                baixadas++;
                            }
                            catch (Exception ex) { log($"  {sis}/{kv.Key}: falha ao baixar a capa ({ex.Message})"); }
                    }
                    // boxes chosen but this game has none: its label, as the label mode would
                    if (caixa && manual == null && capa == null && baixar && Cortes.TryGetValue(es, out var corte2))
                    {
                        string alvo = Path.Combine(manuais, semExt + ".png");
                        if (BaixarLabelLaunchBox(corte2, kv.Key, alvo, log)) { manual = alvo; baixadas++; }
                    }
                    string chaveAprox = sis + "/" + kv.Key;
                    if (baixar && (manual != null || capa != null) && aprox.Remove(chaveAprox)) { } // found for real now
                    // nothing matched well: the first result of the same search the "Change cover" window shows (a label
                    // first, else a box), marked as approximate so the Covers tab can list it for checking
                    if (baixar && manual == null && capa == null && !kv.Value.Any(File.Exists))
                        try
                        {
                            Directory.CreateDirectory(manuais);
                            string alvo = Path.Combine(manuais, semExt + ".png");
                            var lab = Cortes.ContainsKey(es) ? LabelsCartucho(es, semExt, 1) : new List<LabelCand>();
                            var box = Candidatos(es, semExt, 1, log);
                            if (lab.Count > 0 && (!caixa || box.Count == 0)) using (var b = BaixarLabelCartucho(es, lab[0].Arquivo)) b.Save(alvo, ImageFormat.Png);
                            else if (box.Count > 0) using (var w = new WebClient()) w.DownloadFile(UrlCapa(es, box[0]), alvo);
                            if (File.Exists(alvo)) { manual = alvo; baixadas++; aprox.Add(chaveAprox); log($"  {sis}/{kv.Key}: capa aproximada (confira na aba Capas)"); }
                        }
                        catch (Exception ex) { log($"  {sis}/{kv.Key}: sem capa ({ex.Message})"); }
                    // label (sua ou do LaunchBox): centro; capa da libretro: ancorada no alto, onde fica o logo
                    string fonte = (caixa && !doUsuario ? capa ?? manual : manual ?? capa) ?? kv.Value.FirstOrDefault(File.Exists);
                    if (fonte == null) continue;
                    try { entradas[Fnv1a(kv.Key)] = Para565(fonte, prop, fonte == capa ? 0.3 : 0.5); }
                    catch (Exception ex) { log($"  {sis}/{kv.Key}: imagem ilegível ({ex.Message})"); }
                }
                if (!EscreverPack(Path.Combine(saida, sis + ".pack"), entradas)) continue;
                totalLabels += entradas.Count;
                log($"{sis,-16} {entradas.Count,5} labels de {jogos.Count} jogos ({midia})");
                progresso((si + 1.0) / pastas.Count);
            }
            SalvarAproximadas(raiz, aprox);
            if (soSistema == null || soSistema == "ports") Ports.GerarPack(raiz, log); // the ports' icons (not under roms\)
            progresso(1);
            log($"Pronto: {totalLabels} labels" + (baixar ? $", {baixadas} capas baixadas para koukios\\labels_manual" : "") + ".");
        }
    }
}
