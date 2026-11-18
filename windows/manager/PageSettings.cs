// Tab "Settings": your device (from the card), each emulator classed LIGHT / MEDIUM / HEAVY for it, and two lists like the
// prototype: emulators with the factory configuration (select + profile + optimise) and the ones optimised now (select +
// restore). Below: KoukiOS's own options (DS emulator, start with, DraStic from your factory image).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Kouki.Manager
{
    public class PageSettings : Page
    {
        readonly KLabel title, sub, devText, note;
        readonly KBox devBox = new KBox { Glyph = Th.IcoCpu }, optBox = new KBox { Glyph = Th.IcoCpu }, restBox = new KBox { Glyph = Th.IcoUndo, GlyphColor = Th.Amber },
            kBox = new KBox { Glyph = Th.IcoGame };
        readonly KGrid optList = new KGrid { ItemHeight = 70, Gap = 4 }, restList = new KGrid { ItemHeight = 70, Gap = 4 };
        readonly KDropdown profile = new KDropdown(), dsEmu = new KDropdown(), startWith = new KDropdown();
        readonly KButton optimise, restore, drastic;
        KLabel kNote;
        Device dev = new Device();
        List<Emulator> factory = new List<Emulator>(), optimised = new List<Emulator>();
        Dictionary<string, Profile> cur = new Dictionary<string, Profile>();
        bool reading;

        static string WName(Weight w) => w == Weight.Light ? L.S("LIGHT", "LEVE", "LIGERO") : w == Weight.Medium ? L.S("MEDIUM", "MÉDIA", "MEDIO") : L.S("HEAVY", "PESADA", "PESADO");
        static Color WColor(Weight w) => w == Weight.Light ? Th.Green400 : w == Weight.Medium ? Th.Amber : Th.Red;
        static string PName(Profile p) => p == Profile.Smooth ? L.S("Smooth", "Fluido", "Fluido") : p == Profile.Balanced ? L.S("Balanced", "Equilibrado", "Equilibrado") : L.S("Quality", "Qualidade", "Calidad");
        static Profile Recommended(Weight w) => w == Weight.Light ? Profile.Quality : w == Weight.Medium ? Profile.Balanced : Profile.Smooth;

        public PageSettings()
        {
            AutoScroll = true;
            title = Title(() => L.S("Settings & optimisation", "Ajustes & Otimização", "Ajustes y optimización"));
            sub = Sub(() => L.S("Emulator performance estimated for your device. Optimise for speed or restore the factory configuration.",
                                "Gerencie a performance dos emuladores, estimada pelo seu aparelho. Otimize para melhor desempenho ou restaure o padrão.",
                                "Gestiona el rendimiento de los emuladores, estimado para tu consola. Optimiza o restaura la configuración de fábrica."));
            devBox.Title = () => L.S("Your device", "Seu aparelho", "Tu consola");
            devText = new KLabel(() => DevText(), Th.Body, Th.G300, true);
            devBox.Controls.Add(devText);
            Add(devBox);
            optBox.Title = () => L.S("Optimise emulators", "Otimizar Emuladores", "Optimizar emuladores");
            restBox.Title = () => L.S("Restore to original", "Restaurar para Original", "Restaurar al original");
            Add(optBox); Add(restBox);
            note = new KLabel(() => NoteText(), Th.Small, Th.Amber, true);
            optBox.Controls.Add(note);
            optList.Count = () => factory.Count;
            optList.Empty = () => L.S("All emulators are already optimised.", "Todos os emuladores já estão otimizados.", "Todos los emuladores ya están optimizados.");
            optList.DrawItem = (g, i, r, h, s) => Row(g, r, h, s, factory[i], false);
            restList.Count = () => optimised.Count;
            restList.Empty = () => L.S("No emulator changed.", "Nenhum emulador modificado.", "Ningún emulador modificado.");
            restList.DrawItem = (g, i, r, h, s) => Row(g, r, h, s, optimised[i], true);
            optBox.Controls.Add(optList); restBox.Controls.Add(restList);
            optList.SelectionChanged += Buttons; restList.SelectionChanged += Buttons;
            profile.Caption = () => L.S("Profile", "Perfil", "Perfil");
            profile.Items = () => new[] { L.S("Recommended for each", "Recomendado para cada um", "Recomendado para cada uno"), PName(Profile.Smooth) + L.S(" (FPS first)", " (FPS primeiro)", " (FPS primero)"),
                                          PName(Profile.Balanced) + L.S(" (default)", " (padrão)", " (predeterminado)"), PName(Profile.Quality) + L.S(" (best at 100%)", " (máximo a 100%)", " (máximo al 100%)") };
            optBox.Controls.Add(profile);
            optimise = new KButton(() => L.S("Optimise selected", "Otimizar selecionados", "Optimizar seleccionados"), Th.IcoPlay);
            optimise.Click += async (s, e) =>
            {
                var sel = optList.Selected.Select(i => factory[i]).ToList(); string u = Card.Root; int pi = profile.Index; var d = dev;
                await Jobs.Run(L.S("Optimise emulators", "Otimizar emuladores", "Optimizar emuladores"), tk =>
                {
                    foreach (var em in sel)
                    {
                        var w = em.Class(d);
                        var p = pi == 0 ? Recommended(w) : (Profile)(pi - 1);
                        if (w == Weight.Heavy && p != Profile.Smooth)
                        {
                            Jobs.Log(L.S($"{em.Name}: too heavy for this device, so the closest possible profile is used (Smooth).",
                                         $"{em.Name}: pesado demais para este aparelho; usado o perfil mais próximo do possível (Fluido).",
                                         $"{em.Name}: demasiado pesado para esta consola; se usa el perfil más cercano posible (Fluido)."));
                            p = Profile.Smooth;
                        }
                        Emu.Apply(u, em, p, Jobs.Log);
                    }
                });
                Load();
            };
            optBox.Controls.Add(optimise);
            restore = new KButton(() => L.S("Restore selected", "Restaurar selecionados", "Restaurar seleccionados"), Th.IcoUndo, KStyle.Secondary);
            restore.Click += async (s, e) =>
            {
                var sel = restList.Selected.Select(i => optimised[i]).ToList(); string u = Card.Root;
                await Jobs.Run(L.S("Restore emulators", "Restaurar emuladores", "Restaurar emuladores"), tk => { foreach (var em in sel) Emu.Restore(u, em, Jobs.Log); });
                Load();
            };
            restBox.Controls.Add(restore);
            // KoukiOS options (also in the carousel: Settings > System)
            kBox.Title = () => "KoukiOS";
            Add(kBox);
            dsEmu.Caption = () => L.S("DS emulator", "Emulador de DS", "Emulador de DS");
            dsEmu.Items = () => new[] { L.S("DSperate fast (default)", "DSperate rápido (padrão)", "DSperate rápido (predeterminado)"), L.S("DSperate safe (if the fast one crashes)", "DSperate seguro (se o rápido travar)", "DSperate seguro (si el rápido falla)"),
                                        HasDrastic() ? L.S("DraStic (your copy)", "DraStic (sua cópia)", "DraStic (tu copia)")
                                                     : L.S("DraStic (not on the card yet)", "DraStic (ainda não está no cartão)", "DraStic (aún no está en la tarjeta)") };
            dsEmu.Changed += async () =>
            {
                // DraStic chosen but not on the card: ds.sh would run DSperate. Import it now, or keep the previous choice
                if (dsEmu.Index == 2 && !HasDrastic() && !reading)
                {
                    int before = dsPrev;
                    if (!await ImportDrastic()) { reading = true; dsEmu.Index = before; dsEmu.Invalidate(); reading = false; return; }
                }
                dsPrev = dsEmu.Index;
                SetOpt("ds_emu", dsEmu.Index.ToString());
            };
            startWith.Caption = () => L.S("Start with", "Iniciar com", "Iniciar con");
            startWith.Items = () => new[] { L.S("KoukiOS (default)", "KoukiOS (padrão)", "KoukiOS (predeterminado)"), L.S("Puppy (classic menu)", "Puppy (menu clássico)", "Puppy (menú clásico)") };
            startWith.Changed += () => SetOpt("start_with", startWith.Index.ToString());
            drastic = new KButton(() => L.S("Import DraStic from your factory image...", "Importar DraStic da sua imagem de fábrica...", "Importar DraStic de tu imagen de fábrica..."), Th.IcoDownload, KStyle.Secondary);
            drastic.Click += async (s, e) => { await ImportDrastic(); Load(); };
            BuildNote();
        }

        int dsPrev;
        static bool HasDrastic() => Card.Present && File.Exists(Path.Combine(Card.Root, "koukios", "drastic", "drastic"));

        /// <summary>Copies DraStic from the user's factory image (after the warning); true if it is on the card now.</summary>
        async System.Threading.Tasks.Task<bool> ImportDrastic()
        {
                if (!Dlg.Confirm(this, "DraStic", L.S("DraStic is PROPRIETARY software; KoukiOS does not distribute it. This only copies the DraStic that came with YOUR handheld, from YOUR factory image, to YOUR card (koukios\\drastic). Do not share that folder.",
                                                      "O DraStic é PROPRIETÁRIO; o KoukiOS não o distribui. Isto só copia o DraStic que veio no SEU aparelho, da SUA imagem de fábrica, para o SEU cartão (koukios\\drastic). Não compartilhe essa pasta.",
                                                      "DraStic es PROPIETARIO; KoukiOS no lo distribuye. Esto solo copia el DraStic que vino con TU consola, desde TU imagen de fábrica, a TU tarjeta (koukios\\drastic). No compartas esa carpeta."),
                                 L.S("Continue", "Continuar", "Continuar"), true)) return false;
                string img = Prefs.Get("image", "");
                if (!File.Exists(img))
                    using (var d = new OpenFileDialog { Filter = "*.img|*.img|*.*|*.*" }) { if (d.ShowDialog(this) != DialogResult.OK) return false; img = d.FileName; }
                string u = Card.Root, im = img;
                bool ok = await Jobs.Run("DraStic", tk => DraStic.Importar(im, u, Jobs.Log));
                return ok && HasDrastic();
        }

        void BuildNote()
        {
            kNote = new KLabel(() => L.S("Start with Puppy: Puppy opens at power-on and its \"KoukiOS\" entry comes back. Holding B at power-on always opens Puppy; the koukios\\DISABLED file turns KoukiOS off.",
                                         "Iniciar com Puppy: ao ligar abre o Puppy, e a entrada \"KoukiOS\" do Puppy volta. Segurar B ao ligar sempre abre o Puppy; o arquivo koukios\\DISABLED desliga o KoukiOS.",
                                         "Iniciar con Puppy: al encender se abre Puppy y su entrada \"KoukiOS\" vuelve. Mantener B al encender siempre abre Puppy; el archivo koukios\\DISABLED desactiva KoukiOS."),
                                 Th.Small, Th.G400, true);
            foreach (Control c in new Control[] { dsEmu, startWith, drastic, kNote }) kBox.Controls.Add(c);
        }

        string DevText()
        {
            string src = !Card.Present ? L.S("No card connected: showing the R36S clone this KoukiOS is built for.", "Nenhum cartão conectado: mostrando o clone de R36S para o qual o KoukiOS foi feito.", "Ninguna tarjeta: se muestra el clon de R36S para el que se hizo KoukiOS.")
                       : dev.Recorded ? L.S("Recorded by KoukiOS on this card (koukios\\device.txt).", "Registrado pelo KoukiOS neste cartão (koukios\\device.txt).", "Registrado por KoukiOS en esta tarjeta (koukios\\device.txt).")
                       : L.S("Not recorded yet: power the handheld on with KoukiOS once. Until then: the R36S clone values.", "Ainda não registrado: ligue o aparelho com o KoukiOS uma vez. Até lá: os valores do clone de R36S.",
                             "Aún no registrado: enciende la consola con KoukiOS una vez. Hasta entonces: los valores del clon de R36S.");
            return $"{dev.Model}  ·  {dev.Soc}  ·  {dev.Cores}× {dev.Mhz} MHz  ·  {dev.RamMb} MB RAM  ·  {dev.Gpu}  ·  {dev.Screen}\n{src}";
        }

        string NoteText()
        {
            if (!Card.Present) return L.S("Plug in the card.", "Conecte o cartão.", "Conecta la tarjeta.");
            if (!Card.Full) return L.S("Emulator profiles need the KoukiOS complete card: on the factory system these settings live in a partition Windows cannot open.",
                                       "Os perfis de emulador precisam do cartão KoukiOS Completo: no sistema de fábrica essas configurações ficam numa partição que o Windows não abre.",
                                       "Los perfiles necesitan la tarjeta KoukiOS completo: en el sistema de fábrica esos ajustes están en una partición que Windows no abre.");
            return L.S("Estimate for your device. HEAVY ones get the closest possible profile (Smooth), with no promise of full speed. The card's files are backed up before any change.",
                       "Estimativa para o seu aparelho. Os PESADOS recebem o perfil mais próximo do possível (Fluido), sem promessa de velocidade total. Os arquivos do cartão são guardados antes de qualquer mudança.",
                       "Estimación para tu consola. Los PESADOS reciben el perfil más cercano posible (Fluido), sin prometer velocidad completa. Se guarda copia de los archivos antes de cambiar nada.");
        }

        void Row(Graphics g, Rectangle r, bool h, bool sel, Emulator e, bool done)
        {
            Th.Fill(g, r, 12, sel ? Th.A(Th.Ind600, 0.18) : h ? Th.Hover : Th.Side);
            if (sel) Th.Stroke(g, r, 12, Th.A(Th.Ind500, 0.5));
            var cb = new RectangleF(r.X + 14, r.Y + (r.Height - 18) / 2f, 18, 18);
            Th.Fill(g, cb, 5, sel ? Th.Ind600 : Th.Side); Th.Stroke(g, cb, 5, sel ? Th.Ind500 : Th.Line2);
            if (sel) Th.Glyph(g, Th.IcoCheckBox, 12, Th.White, cb);
            var ic = new RectangleF(r.X + 46, r.Y + (r.Height - 40) / 2f, 40, 40);
            Th.Fill(g, ic, 8, done ? Th.A(Th.Ind900, 0.3) : Th.G800);
            Th.Stroke(g, ic, 8, done ? Th.A(Th.Ind500, 0.3) : Th.Line2);
            Th.Glyph(g, done ? Th.IcoCheck : Th.IcoPlay, 15, done ? Th.Ind400 : Th.G300, ic);
            var w = e.Class(dev);
            string badge = WName(w);
            int bw = Th.Width(badge, Th.Upper) + 18;
            var br = new Rectangle(r.Right - bw - 14, r.Y + (r.Height - 22) / 2, bw, 22);
            Th.Fill(g, br, 11, Th.A(WColor(w), 0.15)); Th.Stroke(g, br, 11, Th.A(WColor(w), 0.5));
            Th.Text(g, badge, Th.Upper, WColor(w), br, TextFormatFlags.HorizontalCenter);
            Th.Text(g, $"{e.Name}  ·  {e.Systems}", Th.Bold, Th.White, new Rectangle(r.X + 100, r.Y + 12, r.Width - 120 - bw, 22));
            string line = done ? L.S("Running with KoukiOS optimisations: ", "Rodando com otimizações KoukiOS: ", "Con optimizaciones KoukiOS: ") + PName(cur[e.Id])
                        : w == Weight.Heavy ? L.S("Factory configuration · probably below full speed here; best possible: Smooth", "Configuração Original de Fábrica · provavelmente abaixo de 100% aqui; o melhor possível: Fluido",
                                                  "Configuración de fábrica · probablemente por debajo del 100%; lo mejor posible: Fluido")
                        : L.S("Factory configuration · recommended: ", "Configuração Original de Fábrica · recomendado: ", "Configuración de fábrica · recomendado: ") + PName(Recommended(w));
            Th.Text(g, line, Th.Small, done ? Th.Ind400 : Th.G500, new Rectangle(r.X + 100, r.Y + 36, r.Width - 120 - bw, 20));
        }

        void SetOpt(string k, string v)
        {
            if (reading || !Card.Present) return;
            try { Instalacao.ConfigGravar(Card.Root, k, v); Jobs.Log($"config.txt: {k} {v}"); } catch (Exception ex) { Jobs.Log(ex.Message); }
        }

        void Buttons()
        {
            optimise.Enabled = Card.Full && optList.Selected.Count > 0 && !Jobs.Busy;
            restore.Enabled = Card.Full && restList.Selected.Count > 0 && !Jobs.Busy;
            optList.Enabled = restList.Enabled = profile.Enabled = Card.Full && !Jobs.Busy;
            dsEmu.Enabled = drastic.Enabled = Card.HasKouki && Card.Full && !Jobs.Busy;
            startWith.Enabled = Card.Full && !Jobs.Busy;
        }

        void Load()
        {
            string u = Card.Root;
            dev = Device.Read(u);
            cur = Card.Full ? Emu.Current(u) : new Dictionary<string, Profile>();
            factory = Emu.All.Where(e => !cur.ContainsKey(e.Id)).ToList();
            optimised = Emu.All.Where(e => cur.ContainsKey(e.Id)).ToList();
            optList.Reset(); restList.Reset();
            reading = true;
            int.TryParse(u == null ? null : Instalacao.ConfigLer(u, "ds_emu"), out int ds);
            dsEmu.Index = dsPrev = Math.Max(0, Math.Min(2, ds));
            startWith.Index = u != null && Instalacao.ConfigLer(u, "start_with") == "1" ? 1 : 0;
            reading = false;
            Relayout();
        }

        public override void Shown() => Load();
        public override void CardChanged() { if (Visible) Load(); }

        public override void Relayout()
        {
            if (kBox == null || title == null || optimise == null) return;
            var f = Column(32 + AutoScrollPosition.Y);
            f.W = Math.Min(f.W, 1000);
            f.Put(title, 40, 4);
            f.Put(sub, Math.Max(22, sub.Measure(f.W)), 20);
            int iw = f.W - 40, dh = devText.Measure(iw);
            devText.SetBounds(20, devBox.HeaderHeight + 14, iw, dh);
            f.Put(devBox, devBox.HeaderHeight + dh + 28, 20);
            // optimise list
            int nh = note.Measure(iw), y = optBox.HeaderHeight + 12;
            note.SetBounds(20, y, iw, nh); y += nh + 10;
            int rows = Math.Max(1, factory.Count), lh = Math.Min(rows, 6) * 74;
            optList.SetBounds(12, y, f.W - 24, Math.Max(80, lh)); y += Math.Max(80, lh) + 12;
            int ow = optimise.PreferredWidth;
            profile.Caption = null;
            profile.SetBounds(20, y, 300, 42);
            optimise.SetBounds(f.W - 20 - ow, y, ow, 42); y += 58;
            f.Put(optBox, y, 20);
            // restore list
            y = restBox.HeaderHeight + 12;
            int lh2 = Math.Max(80, Math.Min(Math.Max(1, optimised.Count), 6) * 74);
            restList.SetBounds(12, y, f.W - 24, lh2); y += lh2 + 12;
            int rw = restore.PreferredWidth;
            restore.SetBounds(f.W - 20 - rw, y, rw, 42); y += 58;
            f.Put(restBox, y, 20);
            // KoukiOS options
            y = kBox.HeaderHeight + 16;
            int half = (iw - 20) / 2;
            dsEmu.SetBounds(20, y, half, 62);
            startWith.Visible = Card.Full || !Card.Present;
            startWith.SetBounds(40 + half, y, half, 62); y += 76;
            int dw = drastic.PreferredWidth;
            drastic.SetBounds(20, y, dw, 42); y += 54;
            int kh = kNote.Measure(iw);
            kNote.SetBounds(20, y, iw, kh); y += kh + 18;
            f.Put(kBox, y, 32);
            AutoScrollMinSize = new Size(0, f.Y - AutoScrollPosition.Y);
            Buttons();
            Invalidate(true);
        }
    }
}
