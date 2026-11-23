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
        KLabel kNote, statText;
        readonly KBox statBox = new KBox { Glyph = Th.IcoPulse, GlyphColor = Th.Green400 };
        readonly KGrid statList = new KGrid { ItemHeight = 46, Gap = 4 };
        List<PlayStat> stats = new List<PlayStat>();

        string StatSummary()
        {
            if (!Card.Present) return L.S("Plug in the card.", "Conecte o cartão.", "Conecta la tarjeta.");
            if (stats.Count == 0) return L.S("No playtime recorded on this card yet (the carousel counts it: Settings > Games > Playtime).",
                                             "Nenhum tempo de jogo registrado neste cartão ainda (o carrossel conta: Ajustes > Jogos > Tempo de jogo).",
                                             "Aún no hay tiempo de juego en esta tarjeta (el carrusel lo cuenta: Ajustes > Juegos > Tiempo de juego).");
            long total = stats.Sum(x => x.Seconds);
            var last = stats.OrderByDescending(x => x.Last).First();
            return L.S($"Total: {Stats.Time(total)} in {stats.Count} games.   Last played: {last.Name} ({Stats.Date(last)}).",
                       $"Total: {Stats.Time(total)} em {stats.Count} jogos.   Jogado por último: {last.Name} ({Stats.Date(last)}).",
                       $"Total: {Stats.Time(total)} en {stats.Count} juegos.   Jugado por última vez: {last.Name} ({Stats.Date(last)}).");
        }
        KButton syncClock;
        // RetroArch's periodic save of the game's save: off by default; when ticked, every `autoMin` minutes (30 at first)
        readonly KCheck autosave = new KCheck(() => L.S("RetroArch: also save the game's save every", "RetroArch: salvar o save do jogo também a cada",
                                                        "RetroArch: guardar también la partida cada"));
        readonly KInput autoMin = new KInput { Text = "30" };
        readonly KLabel autoUnit = new KLabel(() => L.S("minutes (off: only when the game is closed)", "minutos (desligado: só ao fechar o jogo)",
                                                        "minutos (apagado: solo al cerrar el juego)"), Th.Small, Th.G400);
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
            // play status (koukios/games.txt): total, last played, the most played; same data as the carousel's Status tab
            statBox.Title = () => L.S("Play status", "Status de jogo", "Estado de juego");
            statText = new KLabel(() => StatSummary(), Th.Body, Th.G300, true);
            statList.Count = () => Math.Min(10, stats.Count);
            statList.MultiSelect = false;
            statList.Empty = () => "";
            statList.DrawItem = (g, i, r, h, sel) =>
            {
                var p = stats[i];
                Th.Fill(g, r, 10, Th.Bg);
                Th.Text(g, (i + 1) + ".", Th.Bold, Th.Ind300, new Rectangle(r.X + 12, r.Y, 30, r.Height));
                string t = Stats.Time(p.Seconds);
                int tw = Th.Width(t, Th.Bold) + 8;
                Th.Text(g, p.Name, Th.Bold, Th.White, new Rectangle(r.X + 44, r.Y + 4, r.Width - 64 - tw, 20));
                Th.Text(g, p.Console + "  ·  " + Stats.Date(p), Th.Small, Th.G500, new Rectangle(r.X + 44, r.Y + 24, r.Width - 64 - tw, 16));
                Th.Text(g, t, Th.Bold, Th.G200, new Rectangle(r.Right - tw - 12, r.Y, tw, r.Height), TextFormatFlags.Right);
            };
            statBox.Controls.Add(statText); statBox.Controls.Add(statList);
            Add(statBox);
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
            dsEmu.Items = () => new[] { L.S("DSperate fast", "DSperate rápido", "DSperate rápido"), L.S("DSperate safe (default)", "DSperate seguro (padrão)", "DSperate seguro (predeterminado)"),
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
            syncClock = new KButton(() => L.S("Sync the time with this PC", "Sincronizar horário com o PC", "Sincronizar la hora con este PC"), Th.IcoRefresh, KStyle.Secondary);
            syncClock.Click += (s, e) =>
            {
                try
                {
                    var now = DateTimeOffset.Now;
                    string tz = Instalacao.SincronizarRelogio(Card.Root, now, TimeZoneInfo.Local);
                    Jobs.Log("clock: " + now.ToString("yyyy-MM-dd HH:mm") + (tz != null ? " " + tz : ""));
                    Dlg.Info(this, L.S("Time", "Horário", "Hora"),
                        L.S($"Saved on the card: {now:yyyy-MM-dd HH:mm}" + (tz != null ? $", time zone {tz}." : ". Your Windows time zone is not in the handheld's list: pick it in Settings > System > Time zone.") +
                                " The handheld takes this time when it is powered on (do it soon: the minutes until then are not counted).",
                            $"Gravado no cartão: {now:dd/MM/yyyy HH:mm}" + (tz != null ? $", fuso {tz}." : ". O fuso do Windows não está na lista do aparelho: escolha em Ajustes > Sistema > Fuso horário.") +
                                " O aparelho pega esta hora ao ligar (ligue logo: os minutos até lá não contam).",
                            $"Guardado en la tarjeta: {now:dd/MM/yyyy HH:mm}" + (tz != null ? $", zona {tz}." : ". La zona de Windows no está en la lista de la consola: elígela en Ajustes > Sistema > Zona horaria.") +
                                " La consola toma esta hora al encenderse (enciéndela pronto: los minutos hasta entonces no cuentan)."));
                }
                catch (Exception ex) { Dlg.Error(this, L.S("Time", "Horário", "Hora"), ex.Message); }
            };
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
                // asked every time (the factory image, not the one chosen for writing cards); starts where the last one was
                string img, last = Prefs.Get("drastic_image", "");
                using (var d = new OpenFileDialog { Filter = "*.img|*.img|*.*|*.*", Title = L.S("Your factory image (with DraStic)", "Sua imagem de fábrica (com o DraStic)", "Tu imagen de fábrica (con DraStic)") })
                {
                    if (File.Exists(last)) { d.InitialDirectory = Path.GetDirectoryName(last); d.FileName = Path.GetFileName(last); }
                    if (d.ShowDialog(this) != DialogResult.OK) return false;
                    img = d.FileName;
                }
                Prefs.Save("drastic_image", img);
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
            foreach (Control c in new Control[] { dsEmu, startWith, drastic, syncClock, autosave, autoMin, autoUnit, kNote }) kBox.Controls.Add(c);
            autosave.Changed += SaveAutosave;
            autoMin.Box.Leave += (s, e) => { if (autosave.Checked) SaveAutosave(); };
            autoMin.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; if (autosave.Checked) SaveAutosave(); } };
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

        /// <summary>Writes the choice into the card's retroarch.cfg: any whole number of minutes from 1, else 30.</summary>
        void SaveAutosave()
        {
            if (reading || Card.Root == null) return;
            if (!int.TryParse(autoMin.Text.Trim(), out int m) || m < 1) { m = 30; autoMin.Text = "30"; }
            try
            {
                Instalacao.AutosaveGravar(Card.Root, autosave.Checked ? m : 0);
                Jobs.Log("RetroArch autosave: " + (autosave.Checked ? m + " min" : L.S("off", "desligado", "apagado")));
            }
            catch (Exception ex) { Dlg.Error(this, "RetroArch", ex.Message); }
        }

        void Buttons()
        {
            optimise.Enabled = Card.Full && optList.Selected.Count > 0 && !Jobs.Busy;
            restore.Enabled = Card.Full && restList.Selected.Count > 0 && !Jobs.Busy;
            optList.Enabled = restList.Enabled = profile.Enabled = Card.Full && !Jobs.Busy;
            dsEmu.Enabled = drastic.Enabled = syncClock.Enabled = Card.HasKouki && Card.Full && !Jobs.Busy;
            startWith.Enabled = Card.Full && !Jobs.Busy;
            autosave.Enabled = autoMin.Enabled = Card.Full && !Jobs.Busy && Instalacao.AutosaveSegundos(Card.Root) >= 0;
        }

        void Load()
        {
            string u = Card.Root;
            dev = Device.Read(u);
            stats = Stats.Read(u);
            statList.Reset();
            cur = Card.Full ? Emu.Current(u) : new Dictionary<string, Profile>();
            factory = Emu.All.Where(e => !cur.ContainsKey(e.Id)).ToList();
            optimised = Emu.All.Where(e => cur.ContainsKey(e.Id)).ToList();
            optList.Reset(); restList.Reset();
            reading = true;
            if (!int.TryParse(u == null ? null : Instalacao.ConfigLer(u, "ds_emu"), out int ds)) ds = 1; // DSperate safe, the default
            dsEmu.Index = dsPrev = Math.Max(0, Math.Min(2, ds));
            startWith.Index = u != null && Instalacao.ConfigLer(u, "start_with") == "1" ? 1 : 0;
            int secs = u != null && Card.Full ? Instalacao.AutosaveSegundos(u) : 0;
            autosave.Checked = secs > 0;
            autoMin.Text = secs > 0 ? Math.Max(1, secs / 60).ToString() : "30";
            autosave.Invalidate();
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
            int sh = statText.Measure(iw), sy = statBox.HeaderHeight + 14;
            statText.SetBounds(20, sy, iw, sh); sy += sh + 10;
            int srows = Math.Min(10, stats.Count);
            statList.Visible = srows > 0;
            if (srows > 0) { statList.SetBounds(12, sy, f.W - 24, srows * 50); sy += srows * 50 + 8; }
            f.Put(statBox, sy + 12, 20);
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
            int dw = drastic.PreferredWidth, cw = syncClock.PreferredWidth;
            drastic.SetBounds(20, y, dw, 42);
            syncClock.SetBounds(20 + dw + 12, y, cw, 42); y += 54;
            int aw = Math.Min(430, iw - 220);
            autosave.SetBounds(20, y + 6, aw, 28);
            autoMin.SetBounds(20 + aw + 8, y, 70, 40);
            autoUnit.SetBounds(20 + aw + 86, y + 10, iw - aw - 86, 22); y += 52;
            int kh = kNote.Measure(iw);
            kNote.SetBounds(20, y, iw, kh); y += kh + 18;
            f.Put(kBox, y, 32);
            AutoScrollMinSize = new Size(0, f.Y - AutoScrollPosition.Y);
            Buttons();
            Invalidate(true);
        }
    }
}
