// Tab "Saves": the PC folder on one side, the card on the other. Send to the card / bring to the PC (always copies, never
// deletes), convert the format (.srm <-> .sav <-> .dsv), full backup and restore. A save replaced on the card goes to its trash.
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
    public class PageSaves : Page
    {
        readonly KLabel title, sub, hint;
        readonly KButton restore, backup, toCard, toPc, convert, pcPath;
        readonly KBox pcBox = new KBox(), cardBox = new KBox();
        readonly KGrid pcList = new KGrid { ItemHeight = 46, Gap = 4 }, cardList = new KGrid { ItemHeight = 46, Gap = 4 };
        readonly KControl middle = new KControl(), hintBox = new KControl();
        List<string> pcFiles = new List<string>();
        List<SaveInfo> cardFiles = new List<SaveInfo>();
        string pcDir;

        public PageSaves()
        {
            pcDir = TestPcDir ?? Prefs.Get("pcsaves", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "KoukiOS Saves"));
            title = Title(() => L.S("Save management", "Gerenciamento de Saves", "Gestión de partidas"));
            sub = Sub(() => L.S("Transfer, convert and back up your progress between the PC and the SD card.", "Transfira, converta e faça backup do seu progresso entre o PC e o Cartão SD.",
                                "Transfiere, convierte y respalda tu progreso entre el PC y la tarjeta SD."));
            restore = Add(new KButton(() => L.S("Restore backup", "Restaurar Backup", "Restaurar copia"), Th.IcoFolder, KStyle.Secondary));
            backup = Add(new KButton(() => L.S("Full backup", "Fazer Backup Geral", "Copia completa"), Th.IcoArchive));
            restore.Click += async (s, e) =>
            {
                using (var d = new FolderBrowserDialog { Description = L.S("Choose a KoukiOS-saves-... backup folder", "Escolha uma pasta KoukiOS-saves-... do backup", "Elige una carpeta KoukiOS-saves-... de la copia"), SelectedPath = pcDir })
                    if (d.ShowDialog(this) == DialogResult.OK) { string u = Card.Root, p = d.SelectedPath; await Jobs.Run(L.S("Restore backup", "Restaurar backup", "Restaurar copia"), tk => Saves.RestaurarBackup(u, p, Jobs.Log)); Load(); }
            };
            backup.Click += async (s, e) =>
            {
                string u = Card.Root, dir = pcDir, made = null;
                if (await Jobs.Run(L.S("Full backup", "Backup geral", "Copia completa"), tk => { Directory.CreateDirectory(dir); made = Saves.Backup(u, Saves.Listar(u), dir, Jobs.Log); }) && made != null)
                    Process.Start("explorer.exe", $"\"{made}\"");
                Load();
            };
            pcBox.Title = () => L.S("On the computer", "No Computador", "En el ordenador"); pcBox.Glyph = Th.IcoMonitor; pcBox.GlyphColor = Th.Blue;
            cardBox.Title = () => L.S("On the SD card", "No Cartão SD", "En la tarjeta SD") + (Card.HasKouki ? "  (KoukiOS)" : ""); cardBox.Glyph = Th.IcoDrive; cardBox.GlyphColor = Th.Green400;
            Add(pcBox); Add(cardBox);
            pcPath = new KButton(() => Short(pcDir), null, KStyle.Secondary);
            pcPath.Click += (s, e) =>
            {
                using (var d = new FolderBrowserDialog { SelectedPath = Directory.Exists(pcDir) ? pcDir : "" })
                    if (d.ShowDialog(this) == DialogResult.OK) { pcDir = d.SelectedPath; Prefs.Save("pcsaves", pcDir); Load(); }
            };
            pcBox.Controls.Add(pcPath);
            pcBox.Controls.Add(pcList); cardBox.Controls.Add(cardList);
            pcList.Count = () => pcFiles.Count;
            pcList.Empty = () => L.S($"No saves in this folder yet. \"Bring to the PC\" or \"Full backup\" put them here.", $"Nenhum save nesta pasta ainda. \"Trazer para o PC\" ou \"Fazer Backup Geral\" colocam aqui.",
                                     $"Todavía no hay partidas en esta carpeta. \"Traer al PC\" o \"Copia completa\" las ponen aquí.");
            pcList.DrawItem = (g, i, r, h, sel) => Row(g, r, h, sel, Path.GetFileName(pcFiles[i]), Th.Bytes(Safe(() => new FileInfo(pcFiles[i]).Length)));
            cardList.Count = () => cardFiles.Count;
            cardList.Empty = () => Card.Present ? L.S("No saves on the card yet.", "Nenhum save no cartão ainda.", "Todavía no hay partidas en la tarjeta.")
                                                : L.S("Plug in the card.", "Conecte o cartão.", "Conecta la tarjeta.");
            cardList.DrawItem = (g, i, r, h, sel) => { var c = cardFiles[i]; Row(g, r, h, sel, Path.GetFileName(c.Rel), (c.Tipo == "save" ? "" : c.Tipo + " · ") + Th.Bytes(c.Tamanho)); };
            pcList.SelectionChanged += Buttons; cardList.SelectionChanged += Buttons;
            toCard = Arrow(Th.IcoRight, () => L.S("Send to the SD card (copy, converted to the format the card uses)", "Enviar para o Cartão SD (cópia, no formato que o cartão usa)", "Enviar a la tarjeta SD (copia, en el formato que usa)"));
            toPc = Arrow(Th.IcoLeft, () => L.S("Bring to the PC (copy)", "Trazer para o PC (cópia)", "Traer al PC (copia)"));
            convert = Arrow(Th.IcoCode, () => L.S("Convert format (.sav ↔ .srm ↔ .dsv)", "Converter formato (.sav ↔ .srm ↔ .dsv)", "Convertir formato (.sav ↔ .srm ↔ .dsv)"));
            toCard.Click += async (s, e) =>
            {
                var sel = pcList.Selected.Select(i => pcFiles[i]).ToList(); string u = Card.Root;
                await Jobs.Run(L.S("Send to the card", "Enviar para o cartão", "Enviar a la tarjeta"), tk => { foreach (var f in sel) Jobs.Log(Path.GetFileName(f) + " → " + SaveConv.ToCard(u, f)); });
                Load();
            };
            toPc.Click += async (s, e) =>
            {
                var sel = cardList.Selected.Select(i => cardFiles[i]).ToList(); string u = Card.Root, dir = pcDir;
                await Jobs.Run(L.S("Bring to the PC", "Trazer para o PC", "Traer al PC"), tk =>
                {
                    Directory.CreateDirectory(dir);
                    foreach (var c in sel) File.Copy(Path.Combine(u, c.Rel.Replace('/', '\\')), SaveConv.Free(Path.Combine(dir, Path.GetFileName(c.Rel))));
                    Jobs.Log(L.S($"{sel.Count} saves copied to {dir}", $"{sel.Count} saves copiados para {dir}", $"{sel.Count} partidas copiadas a {dir}"));
                });
                Load();
            };
            convert.Click += async (s, e) =>
            {
                var sel = pcList.Selected.Select(i => pcFiles[i]).ToList();
                if (sel.Count == 0) return;
                string[] exts = { ".srm", ".sav", ".dsv" };
                int k = Dlg.Pick(this, L.S("Convert to", "Converter para", "Convertir a"),
                    L.S(".srm = RetroArch (KoukiOS). .sav = raw (DSperate, most emulators). .dsv = DraStic / DeSmuME (DS). The original file stays.",
                        ".srm = RetroArch (KoukiOS). .sav = bruto (DSperate, a maioria dos emuladores). .dsv = DraStic / DeSmuME (DS). O arquivo original fica.",
                        ".srm = RetroArch (KoukiOS). .sav = bruto (DSperate, la mayoría). .dsv = DraStic / DeSmuME (DS). El archivo original se queda."),
                    new[] { ".srm (RetroArch)", ".sav (raw / DSperate)", ".dsv (DraStic / DeSmuME)" });
                if (k < 0) return;
                await Jobs.Run(L.S("Convert saves", "Converter saves", "Convertir partidas"), tk => { foreach (var f in sel) Jobs.Log(Path.GetFileName(f) + " → " + Path.GetFileName(SaveConv.Convert(f, exts[k]))); });
                Load();
            };
            middle.Paint += (s, e) => { Th.Smooth(e.Graphics); Th.Fill(e.Graphics, new RectangleF(0, 0, middle.Width, middle.Height), 12, Th.Bg); };
            Add(middle);
            hint = new KLabel(() => L.S("Conversion tip: pick a .sav on the computer side and press Convert to make the .srm the KoukiOS uses (or the .dsv for DraStic) before sending it. \"Send to the SD card\" converts by itself.",
                                        "Dica de Conversão: selecione um .sav na lista do Computador e clique em Converter para transformá-lo em .srm (o formato do KoukiOS) ou .dsv (DraStic) antes de enviá-lo. \"Enviar para o Cartão SD\" já converte sozinho.",
                                        "Consejo: elige un .sav en el lado del ordenador y pulsa Convertir para hacer el .srm que usa KoukiOS (o el .dsv de DraStic). \"Enviar a la tarjeta SD\" convierte solo."),
                                Th.Body, Th.Hex(0xc7d2fe), true);
            hintBox.Paint += (s, e) =>
            {
                var g = e.Graphics; Th.Smooth(g); var r = new RectangleF(0, 0, hintBox.Width, hintBox.Height);
                Th.Fill(g, r, 12, Th.A(Th.Ind900, 0.25)); Th.Stroke(g, r, 12, Th.A(Th.Ind500, 0.3));
                Th.Fill(g, new RectangleF(16, (hintBox.Height - 36) / 2f, 36, 36), 8, Th.A(Th.Ind500, 0.2));
                Th.Glyph(g, Th.IcoCode, 18, Th.Ind400, new RectangleF(16, (hintBox.Height - 36) / 2f, 36, 36));
            };
            hintBox.Controls.Add(hint);
            Add(hintBox);
        }

        public static string TestPcDir; // --card: the "PC" side is the pcsaves folder next to the test card (no user paths in screenshots)
        static long Safe(Func<long> f) { try { return f(); } catch { return 0; } }
        static string Short(string p) => p.Length > 52 ? "…" + p.Substring(p.Length - 51) : p;
        readonly ToolTip tips = new ToolTip();

        KButton Arrow(string glyph, Func<string> tip)
        {
            var b = new KButton(() => "", glyph, KStyle.Secondary);
            tips.SetToolTip(b, tip());
            L.Changed += () => tips.SetToolTip(b, tip());
            middle.Controls.Add(b);
            return b;
        }

        void Row(Graphics g, Rectangle r, bool h, bool sel, string name, string info)
        {
            Th.Fill(g, r, 12, sel ? Th.A(Th.Ind600, 0.2) : h ? Th.Hover : Th.Side);
            if (sel) Th.Stroke(g, r, 12, Th.A(Th.Ind500, 0.5));
            Th.Glyph(g, Th.IcoSave, 15, sel ? Th.Ind400 : Th.G500, new RectangleF(r.X + 12, r.Y, 22, r.Height));
            int iw = Th.Width(info, Th.Small) + 8;
            Th.Text(g, name, Th.Bold, Th.G200, new Rectangle(r.X + 44, r.Y, r.Width - 56 - iw, r.Height));
            Th.Text(g, info, Th.Small, Th.G500, new Rectangle(r.Right - iw - 10, r.Y, iw, r.Height), TextFormatFlags.Right);
        }

        void Buttons()
        {
            toCard.Enabled = convert.Enabled = pcList.Selected.Count > 0 && !Jobs.Busy;
            toCard.Enabled &= Card.Present;
            toPc.Enabled = cardList.Selected.Count > 0 && !Jobs.Busy;
            restore.Enabled = backup.Enabled = Card.Present && !Jobs.Busy;
        }

        async void Load()
        {
            string dir = pcDir, root = Card.Root;
            var r = await Task.Run(() =>
            {
                var pc = Directory.Exists(dir) ? Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Where(f => Saves.Tipo(Path.GetFileName(f), out _, out var t) && t == "save")
                                                 .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase).ToList() : new List<string>();
                var card = root == null ? new List<SaveInfo>() : Saves.Listar(root).Where(x => x.Lote == null).ToList();
                return (pc, card);
            });
            pcFiles = r.pc; cardFiles = r.card;
            pcList.Reset(); cardList.Reset();
            Buttons();
            pcPath.Invalidate();
        }

        public override void Shown() => Load();
        public override void CardChanged() { if (Visible) Load(); }

        public override void Relayout()
        {
            if (hintBox == null || title == null) return;
            var f = Column();
            int bw1 = restore.PreferredWidth, bw2 = backup.PreferredWidth;
            backup.SetBounds(f.X + f.W - bw2, f.Y + 18, bw2, 42);
            restore.SetBounds(backup.Left - 12 - bw1, f.Y + 18, bw1, 42);
            title.SetBounds(f.X, f.Y, f.W - bw1 - bw2 - 40, 40);
            sub.SetBounds(f.X, f.Y + 44, f.W - bw1 - bw2 - 40, 22);
            f.Y += 96;
            int hintH = Math.Max(60, hint.Measure(f.W - 88) + 28);
            int h = Math.Max(240, Height - f.Y - hintH - 40), mw = 64, pw = (f.W - mw - 32) / 2;
            pcBox.SetBounds(f.X, f.Y, pw, h);
            middle.SetBounds(f.X + pw + 16, f.Y + h / 2 - 110, mw, 220);
            cardBox.SetBounds(f.X + pw + 16 + mw + 16, f.Y, pw, h);
            int hh = pcBox.HeaderHeight;
            pcPath.SetBounds(8, hh + 8, pw - 16, 34); // the PC folder (click to change), its own line under the title
            pcList.SetBounds(8, hh + 50, pw - 16, h - hh - 58);
            cardList.SetBounds(8, hh + 8, pw - 16, h - hh - 16);
            toCard.SetBounds(8, 12, 48, 48); toPc.SetBounds(8, 68, 48, 48); convert.SetBounds(8, 152, 48, 48);
            f.Y += h + 24;
            hintBox.SetBounds(f.X, f.Y, f.W, hintH);
            hint.SetBounds(68, 14, f.W - 88, hintH - 28);
            Buttons();
        }
    }
}
