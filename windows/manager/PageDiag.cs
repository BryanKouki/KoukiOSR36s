// Tab "Diagnostics": what went wrong on the handheld (from the card's logs), in plain words, with a one-click fix.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Kouki.Manager
{
    public class FindingCard : KControl
    {
        public Finding F; public KButton Action;
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Th.Smooth(g);
            var r = new RectangleF(0, 0, Width, Height);
            Color accent = F.Severe ? Th.Red : Th.Amber;
            Th.Fill(g, r, 16, F.Severe ? Th.RedBg : Th.Hex(0x29261f));
            Th.Stroke(g, r, 16, Th.A(F.Severe ? Th.Hex(0x7f1d1d) : Th.Hex(0x78350f), 0.6));
            var ic = new RectangleF(24, 24, 56, 56);
            Th.Fill(g, ic, 16, Th.A(accent, 0.2)); Th.Stroke(g, ic, 16, Th.A(accent, 0.3));
            Th.Glyph(g, Th.IcoWarn, 26, accent, ic);
            Th.Text(g, F.Title, Th.H3, Th.White, new Rectangle(100, 22, Width - 124, 28));
            int th = Th.WrapHeight(F.Text, Th.Body, Width - 124);
            Th.Wrap(g, F.Text, Th.Body, Th.G300, new Rectangle(100, 56, Width - 124, th));
            if (!string.IsNullOrEmpty(F.When)) Th.Text(g, F.When, Th.Small, Th.G500, new Rectangle(100, 62 + th, Width - 124, 18));
            if (Action != null)
            {
                var sb = new RectangleF(100, Height - 76, Width - 124, 56);
                Th.Fill(g, sb, 12, Th.A(Th.Bg, 0.8)); Th.Stroke(g, sb, 12, Th.Line);
                Th.Glyph(g, Th.IcoWrench, 16, Th.G400, new RectangleF(sb.X + 14, sb.Y, 22, sb.Height));
                Th.Text(g, L.S("Recommended fix", "Solução Recomendada", "Solución recomendada"), Th.Bold, Th.G200, new Rectangle((int)sb.X + 44, (int)sb.Y, 260, (int)sb.Height));
            }
        }
        public int Measure(int w) => 62 + Th.WrapHeight(F.Text, Th.Body, w - 124) + (string.IsNullOrEmpty(F.When) ? 8 : 26) + (Action != null ? 86 : 16);
    }

    public class PageDiag : Page
    {
        readonly KLabel title, sub, empty;
        readonly KButton reread, openLog;
        readonly List<FindingCard> cards = new List<FindingCard>();
        List<Finding> found = new List<Finding>();

        public PageDiag()
        {
            AutoScroll = true;
            title = Title(() => L.S("Diagnostics", "Diagnóstico", "Diagnóstico"));
            sub = Sub(() => L.S("A game did not open? See what happened and how to fix it, in plain words.", "Um jogo não abriu? Veja aqui o que aconteceu e como resolver de forma simples.",
                                "¿Un juego no se abrió? Mira qué pasó y cómo resolverlo, en palabras simples."));
            reread = Add(new KButton(() => L.S("Read the logs again", "Ler os registros de novo", "Leer los registros otra vez"), Th.IcoRefresh, KStyle.Secondary));
            reread.Click += (s, e) => Load();
            openLog = Add(new KButton(() => L.S("Open full log", "Abrir registro completo", "Abrir registro completo"), Th.IcoCode, KStyle.Ghost));
            openLog.Click += (s, e) => OpenLog();
            empty = Add(new KLabel(() => EmptyText(), Th.Body, Th.G400, true));
        }

        string EmptyText()
        {
            if (!Card.Present) return L.S("Plug in the card: its logs (koukios\\game.log, koukios\\koukios.log) are read here.", "Conecte o cartão: os registros dele (koukios\\game.log, koukios\\koukios.log) são lidos aqui.",
                                          "Conecta la tarjeta: aquí se leen sus registros (koukios\\game.log, koukios\\koukios.log).");
            return L.S("No problem found in the card's logs. If a game fails, play it once on the handheld and come back here.", "Nenhum problema encontrado nos registros do cartão. Se um jogo falhar, abra-o uma vez no aparelho e volte aqui.",
                       "No se encontró ningún problema en los registros. Si un juego falla, ábrelo una vez en la consola y vuelve aquí.");
        }

        void OpenLog()
        {
            if (!Card.Present) return;
            foreach (var f in new[] { "game.log", "koukios.log" })
            {
                string p = Path.Combine(Card.Root, "koukios", f);
                if (File.Exists(p)) Process.Start("notepad.exe", $"\"{p}\"");
            }
        }

        KButton ActionFor(Finding f)
        {
            Func<string> label; Action<object, EventArgs> act;
            string u = Card.Root;
            switch (f.Fix)
            {
                case Fix.SafeDs:
                    label = () => L.S("Use DSperate (safe)", "Usar DSperate (seguro)", "Usar DSperate (seguro)");
                    act = (s, e) => { Instalacao.ConfigGravar(u, "ds_emu", "1"); Jobs.Log("config.txt: ds_emu 1"); Dlg.Info(this, "DS", L.S("Done: the next DS game uses the safe build.", "Pronto: o próximo jogo de DS usa a versão segura.", "Listo: el próximo juego de DS usa la versión segura.")); };
                    break;
                case Fix.Reinstall:
                    label = () => L.S("Reinstall KoukiOS", "Reinstalar KoukiOS", "Reinstalar KoukiOS");
                    act = async (s, e) => await Jobs.Run(L.S("Reinstall KoukiOS", "Reinstalar KoukiOS", "Reinstalar KoukiOS"), tk => Instalacao.Instalar(u, Jobs.Log));
                    break;
                case Fix.Relabel:
                    label = () => L.S("Rebuild covers", "Refazer capas", "Rehacer carátulas");
                    act = async (s, e) => await Jobs.Run(L.S("Rebuild covers", "Refazer capas", "Rehacer carátulas"), tk => Labels.Gerar(u, false, false, Jobs.Log, Jobs.SetProgress, tk));
                    break;
                case Fix.SystemUpdate:
                    label = () => L.S("Update the card's system", "Atualizar o sistema do cartão", "Actualizar el sistema");
                    act = async (s, e) => await Jobs.Run(L.S("Update the card's system", "Atualizar o sistema do cartão", "Actualizar el sistema"), tk => Helper.RunElevated("--system " + u.Substring(0, 2), tk));
                    break;
                case Fix.TurnOn:
                    label = () => L.S("Turn KoukiOS on", "Ligar o KoukiOS", "Activar KoukiOS");
                    act = async (s, e) => await Jobs.Run("KoukiOS", tk => { Instalacao.Ligar(u, true, Jobs.Log); File.Delete(Path.Combine(u, "koukios", "DISABLED")); });
                    break;
                case Fix.BiosFolder:
                    label = () => L.S("Open the BIOS folder", "Abrir a pasta de BIOS", "Abrir la carpeta de BIOS");
                    act = (s, e) =>
                    {
                        string d = Card.Full ? Path.Combine(u, ".config", "retroarch", "system") : Path.Combine(u, "bios");
                        Directory.CreateDirectory(d); Process.Start("explorer.exe", $"\"{d}\"");
                    };
                    break;
                case Fix.OpenLog:
                    label = () => L.S("Open the log", "Abrir o registro", "Abrir el registro");
                    act = (s, e) => OpenLog();
                    break;
                default: return null;
            }
            var b = new KButton(label, null, KStyle.Light);
            b.Click += (s, e) => act(s, e);
            return b;
        }

        void Load()
        {
            foreach (var c in cards) { Controls.Remove(c); c.Dispose(); }
            cards.Clear();
            found = Diag.FromCard(Card.Root);
            foreach (var f in found)
            {
                var c = new FindingCard { F = f, Action = ActionFor(f) };
                if (c.Action != null) c.Controls.Add(c.Action);
                cards.Add(c);
                Controls.Add(c);
            }
            Relayout();
        }

        public override void Shown() => Load();
        public override void CardChanged() { if (Visible) Load(); }

        public override void Relayout()
        {
            if (title == null || empty == null) return;
            var f = Column(32 + AutoScrollPosition.Y);
            f.W = Math.Min(f.W, 860);
            int bw = reread.PreferredWidth, ow = openLog.PreferredWidth;
            reread.SetBounds(f.X + f.W - bw, f.Y + 18, bw, 42);
            openLog.SetBounds(reread.Left - 10 - ow, f.Y + 18, ow, 42);
            reread.Enabled = openLog.Enabled = Card.Present;
            title.SetBounds(f.X, f.Y, f.W - bw - ow - 30, 40);
            sub.SetBounds(f.X, f.Y + 44, f.W - bw - ow - 30, 40);
            f.Y += 106;
            empty.Visible = cards.Count == 0;
            if (empty.Visible) f.Put(empty, empty.Measure(f.W), 12);
            foreach (var c in cards)
            {
                int h = c.Measure(f.W);
                f.Put(c, h, 20);
                if (c.Action != null)
                {
                    int aw = c.Action.PreferredWidth;
                    c.Action.SetBounds(f.W - 24 - 14 - aw, h - 76 + 8, aw, 40);
                    c.Action.Enabled = !Jobs.Busy && Card.Present;
                }
            }
            AutoScrollMinSize = new Size(0, f.Y - AutoScrollPosition.Y);
            Invalidate(true);
        }
    }
}
