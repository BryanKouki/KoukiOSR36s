// Covers for Puppy, goodluckOS's own menu: an image named like the ROM in the system folder's "icons"
// (roms/snes/super-mario.smc -> roms/snes/icons/super-mario.png, goodluckOS README), 192x128. KoukiOS puts the game's
// cartridge label there, as the carousel does (the real scan, cut to the label: Labels.LabelsCartucho), else its box
// art (libretro-thumbnails). Never stretched, with the carousel's rule: cropped to fill 192x128 when at least 70% of the
// picture stays, else whole and centred on a transparent background.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;

namespace Kouki
{
    public static class CapasPuppy
    {
        public const int W = 192, H = 128;

        /// <summary>Where Puppy looks for this ROM's cover.</summary>
        public static string Caminho(string raiz, string pasta, string rom) =>
            Path.Combine(Instalacao.RaizRoms(raiz), pasta, "icons", Path.GetFileNameWithoutExtension(rom) + ".png");

        const double KeepMin = 0.7; // the carousel's (Labels.Para565): crop only when 70% of the picture stays

        /// <summary>The picture at 192x128: cropped to fill when 70% of it stays (ancoraY: where a tall one is cut, 0 top,
        /// 0.5 centre, 1 bottom), else whole and centred, transparent around it.</summary>
        public static Bitmap Ajustar(Image src, double ancoraY = 0.5)
        {
            var b = new Bitmap(W, H, PixelFormat.Format32bppArgb);
            double asp = (double)src.Width / src.Height, alvo = (double)W / H, keep = Math.Min(asp / alvo, alvo / asp);
            var de = new Rectangle(0, 0, src.Width, src.Height);
            if (keep >= KeepMin)
            {
                if (asp > alvo) { int nw = (int)Math.Round(src.Height * alvo); de = new Rectangle((src.Width - nw) / 2, 0, nw, src.Height); }
                else { int nh = (int)Math.Round(src.Width / alvo); de = new Rectangle(0, (int)Math.Round((src.Height - nh) * ancoraY), src.Width, nh); }
            }
            double k = Math.Min((double)W / de.Width, (double)H / de.Height);
            int w = keep >= KeepMin ? W : Math.Max(1, (int)Math.Round(de.Width * k)), h = keep >= KeepMin ? H : Math.Max(1, (int)Math.Round(de.Height * k));
            using (var g = Graphics.FromImage(b))
            {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                using (var at = new ImageAttributes()) // no grey fringe from sampling outside the picture
                {
                    at.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(src, new Rectangle((W - w) / 2, (H - h) / 2, w, h), de.X, de.Y, de.Width, de.Height, GraphicsUnit.Pixel, at);
                }
            }
            return b;
        }

        public static void Salvar(string raiz, string pasta, string rom, Image img, double ancoraY = 0.5)
        {
            string f = Caminho(raiz, pasta, rom);
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            using (var b = Ajustar(img, ancoraY)) b.Save(f, ImageFormat.Png);
        }

        // label or box for Puppy, kept on the card; and which icons "Fetch all" made, of which kind (an icon made of the
        // other kind is redone when the choice changes; one chosen by hand is not in the list, so never replaced)
        static string ArqTipo(string raiz) => Path.Combine(raiz, "koukios", "puppy_type.txt");
        static string ArqAuto(string raiz) => Path.Combine(raiz, "koukios", "puppy_auto.txt");
        public static bool TipoCaixa(string raiz) => File.Exists(ArqTipo(raiz)) && File.ReadAllText(ArqTipo(raiz)).Trim() == "box";
        public static void SalvarTipo(string raiz, bool caixa)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ArqTipo(raiz)));
            File.WriteAllText(ArqTipo(raiz), caixa ? "box\n" : "label\n");
        }
        static Dictionary<string, string> Automaticas(string raiz) =>
            File.Exists(ArqAuto(raiz)) ? File.ReadAllLines(ArqAuto(raiz)).Select(l => l.Split('\t')).Where(p => p.Length == 2).GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.Last()[1])
                                       : new Dictionary<string, string>();
        static void SalvarAutomaticas(string raiz, Dictionary<string, string> a)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ArqAuto(raiz)));
            File.WriteAllText(ArqAuto(raiz), string.Concat(a.OrderBy(k => k.Key).Select(k => k.Key + "\t" + k.Value + "\n")));
        }
        /// <summary>The icon was chosen by hand (or removed): Fetch all leaves it alone from now on.</summary>
        public static void Manual(string raiz, string pasta, string rom)
        {
            var a = Automaticas(raiz);
            if (a.Remove(pasta + "/" + Path.GetFileName(rom))) SalvarAutomaticas(raiz, a);
        }

        /// <summary>Box art from libretro-thumbnails (a name from Labels.Candidatos).</summary>
        public static Image Baixar(string sisEs, string nome)
        {
            string url = Labels.UrlCapa(sisEs, nome);
            if (url == null) return null;
            using (var w = new WebClient()) return Image.FromStream(new MemoryStream(w.DownloadData(url)));
        }

        /// <summary>Every game without a Puppy cover gets the card's kind (TipoCaixa: label or box), picked the carousel's way
        /// (Labels.MelhorImagem). An icon "Fetch all" made of the other kind is redone; one chosen by hand is never touched.
        /// Returns how many were saved.</summary>
        public static int BuscarTodas(string raiz, IList<(string pasta, string es, string rom)> jogos, Action<string> log, Action<double> progresso, CancellationToken tk)
        {
            int feitas = 0, semCapa = 0;
            bool caixa = TipoCaixa(raiz);
            string tipo = caixa ? "box" : "label";
            var auto = Automaticas(raiz);
            for (int i = 0; i < jogos.Count; i++)
            {
                tk.ThrowIfCancellationRequested();
                progresso((double)i / jogos.Count);
                var (pasta, es, rom) = jogos[i];
                string chave = pasta + "/" + Path.GetFileName(rom);
                if (File.Exists(Caminho(raiz, pasta, rom)) && (!auto.TryGetValue(chave, out var t) || t == tipo)) continue;
                using (var img = Labels.MelhorImagem(es, rom, caixa, log, out string como))
                {
                    if (img == null) { semCapa++; continue; }
                    try
                    {
                        Salvar(raiz, pasta, rom, img);
                        auto[chave] = tipo;
                        feitas++;
                        log($"Puppy: {chave} <- {como}");
                    }
                    catch (Exception ex) { semCapa++; log($"Puppy: {Path.GetFileName(rom)}: {ex.Message}"); }
                }
            }
            SalvarAutomaticas(raiz, auto);
            progresso(1);
            log($"Puppy: {feitas} capas novas, {semCapa} sem capa encontrada.");
            return feitas;
        }
    }
}
