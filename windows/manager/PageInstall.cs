// Tab "Installation": the three card types (which image each one uses), the image and the target card, the typed
// confirmation, the elevated helper writing it; and below, KoukiOS on the card that is plugged in.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Kouki.Manager
{
    public class PageInstall : Page
    {
        readonly KLabel title, sub;
        readonly KChoice[] cards = new KChoice[3];
        readonly string[] modes = { "original", "hybrid", "full" };
        int mode = -1;
        readonly KBox writeBox = new KBox();
        readonly KLabel imgCap, imgInfo, diskCap;
        readonly KInput img = new KInput();
        readonly KButton pick, refresh, go;
        readonly KDropdown disks = new KDropdown();
        readonly KCheck cat, factoryRoms;
        readonly KProgress prog = new KProgress();
        List<Disco> diskList = new List<Disco>();
        bool imgGoodluck, imgOk;
        // KoukiOS on the connected card
        readonly KBox cardBox = new KBox { Title = () => L.S("KoukiOS on this card", "KoukiOS neste cartão", "KoukiOS en esta tarjeta"), Glyph = Th.IcoGame };
        readonly KLabel cardState;
        readonly KButton bInstall, bOnOff, bSystem, bLog, bUninstall, bRemove;

        public PageInstall()
        {
            AutoScroll = true;
            title = Title(() => L.S("Prepare SD card", "Preparar Cartão SD", "Preparar tarjeta SD"));
            sub = Sub(() => L.S("Choose the kind of installation to write to the connected card.", "Selecione o tipo de instalação que deseja realizar no cartão conectado.",
                                "Elige el tipo de instalación que quieres grabar en la tarjeta conectada."));
            cards[0] = new KChoice
            {
                Glyph = Th.IcoDownload, IconBg = Th.G800, IconFg = Th.G300,
                Title = () => L.S("Original system", "Sistema Original", "Sistema original"),
                Desc = () => L.S("Only the clean factory system. For starting from scratch.", "Apenas o sistema de fábrica limpo. Ideal para quem quer começar do zero.",
                                 "Solo el sistema de fábrica limpio. Ideal para empezar de cero."),
                Image = () => L.S("Image: your factory backup of the R36S card (e.g. r36s.img)", "Imagem: o backup de fábrica do cartão do R36S (ex.: r36s.img)",
                                  "Imagen: tu copia de fábrica de la tarjeta del R36S (p. ej. r36s.img)"),
            };
            cards[1] = new KChoice
            {
                Glyph = Th.IcoRefresh, IconBg = Th.A(Th.Ind900, 0.5), IconFg = Th.Ind400,
                Title = () => L.S("Original + KoukiOS", "Original + KoukiOS", "Original + KoukiOS"),
                Desc = () => L.S("Keeps the original base and adds the KoukiOS carousel before EmulationStation.", "Mantém a base original, mas adiciona a interface e melhorias do KoukiOS.",
                                 "Mantiene la base original y añade la interfaz y mejoras de KoukiOS."),
                Image = () => L.S("Image: the same factory backup; KoukiOS goes on the ROMS partition", "Imagem: o mesmo backup de fábrica; o KoukiOS vai na partição ROMS",
                                  "Imagen: la misma copia de fábrica; KoukiOS va en la partición ROMS"),
            };
            cards[2] = new KChoice
            {
                Glyph = Th.IcoGame, IconBg = Th.A(Th.Hex(0x14532d), 0.5), IconFg = Th.Green400, Ping = true,
                Title = () => L.S("KoukiOS complete", "KoukiOS Completo", "KoukiOS completo"),
                Desc = () => L.S("The full experience: its own system, built for this handheld.", "A experiência definitiva. Substitui tudo pelo sistema KoukiOS otimizado.",
                                 "La experiencia completa: sistema propio, optimizado para esta consola."),
                Image = () => L.S("Image: goodluckOS 0.0.1 Rhododendron (GA36-MB A33); it becomes KoukiOS while written",
                                  "Imagem: goodluckOS 0.0.1 Rhododendron (GA36-MB A33); vira KoukiOS na gravação",
                                  "Imagen: goodluckOS 0.0.1 Rhododendron (GA36-MB A33); se convierte en KoukiOS al grabar"),
            };
            for (int i = 0; i < 3; i++) { int k = i; cards[i].Click += (s, e) => Choose(k); Add(cards[i]); }
            Add(writeBox);
            imgCap = new KLabel(() => L.S("Image (.img)", "Imagem (.img)", "Imagen (.img)"), Th.Bold, Th.G300);
            imgInfo = new KLabel(() => ImageText(), Th.Small, Th.G400, true);
            diskCap = new KLabel(() => L.S("Target card (EVERYTHING on it will be erased)", "Cartão de destino (TUDO nele será apagado)", "Tarjeta de destino (TODO se borrará)"), Th.Bold, Th.G300);
            img.Text = Prefs.Get("image", "");
            img.Box.TextChanged += (s, e) => CheckImage();
            pick = new KButton(() => L.S("Choose...", "Escolher...", "Elegir..."), Th.IcoFolder, KStyle.Secondary);
            pick.Click += (s, e) =>
            {
                using (var d = new OpenFileDialog { Filter = L.S("Card images", "Imagens de cartão", "Imágenes de tarjeta") + " (*.img)|*.img|*.*|*.*" })
                    if (d.ShowDialog(this) == DialogResult.OK) img.Text = d.FileName;
            };
            disks.Items = () => diskList.Count == 0 ? new[] { L.S("No card found", "Nenhum cartão encontrado", "No se encontró ninguna tarjeta") }
                                                    : diskList.Select(d => $"{d.Nome} — {d.Tamanho / 1e9:0.0} GB ({d.Barramento}){(d.SomenteLeitura ? " [RO]" : "")}").ToList();
            refresh = new KButton(() => L.S("Refresh", "Atualizar", "Actualizar"), Th.IcoRefresh, KStyle.Secondary);
            refresh.Click += (s, e) => ListDisks();
            cat = new KCheck(() => L.S("KoukiOS cat on the boot screen (only bootlogo.bmp changes)", "Gato do KoukiOS na tela de abertura (troca só o bootlogo.bmp)",
                                       "Gato de KoukiOS en la pantalla de inicio (solo cambia bootlogo.bmp)")) { Checked = true };
            factoryRoms = new KCheck(() => L.S("Also copy the factory ROMs (needs space)", "Copiar também as ROMs que vieram de fábrica (precisa de espaço)",
                                               "Copiar también las ROMs de fábrica (necesita espacio)"));
            go = new KButton(() => L.S("Prepare card", "Preparar Cartão", "Preparar tarjeta"), Th.IcoDrive) { Big = true, Height = 48 };
            go.Click += async (s, e) => await Write();
            foreach (Control c in new Control[] { imgCap, img, pick, imgInfo, diskCap, disks, refresh, cat, factoryRoms, go, prog }) writeBox.Controls.Add(c);
            prog.Caption = () => Jobs.Title;
            Add(cardBox);
            cardState = new KLabel(() => CardText(), Th.Body, Th.G300, true);
            bInstall = new KButton(() => Card.HasKouki ? L.S("Update KoukiOS", "Atualizar KoukiOS", "Actualizar KoukiOS") : L.S("Install KoukiOS", "Instalar KoukiOS", "Instalar KoukiOS"), Th.IcoDownload);
            bInstall.Click += async (s, e) => { string u = Card.Root; await Jobs.Run(L.S("Install KoukiOS", "Instalar KoukiOS", "Instalar KoukiOS"), tk => { Instalacao.Instalar(u, Jobs.Log); Labels.Gerar(u, false, false, Jobs.Log, Jobs.SetProgress, tk); }); };
            bOnOff = new KButton(() => Off() ? L.S("Turn on", "Ligar", "Activar") : L.S("Turn off", "Desligar", "Desactivar"), Th.IcoPlay, KStyle.Secondary);
            bOnOff.Click += async (s, e) => { string u = Card.Root; bool on = Off(); await Jobs.Run("KoukiOS", tk => { Instalacao.Ligar(u, on, Jobs.Log); if (on) File.Delete(Path.Combine(u, "koukios", "DISABLED")); }); };
            bSystem = new KButton(() => L.S("Update the card's system", "Atualizar o sistema do cartão", "Actualizar el sistema de la tarjeta"), Th.IcoWrench, KStyle.Secondary);
            bSystem.Click += async (s, e) =>
            {
                string letter = Card.Root.Substring(0, 2);
                if (!Dlg.Confirm(this, L.S("Update the card's system", "Atualizar o sistema do cartão", "Actualizar el sistema"),
                        L.S("Changes only the system files KoukiOS needs (volume keys, clock, power key, charger) and puts the KoukiOS cat on the boot screen, checking each one first. Nothing is erased (the original boot picture is kept in koukios\\original). Windows will ask for administrator.",
                            "Troca só os arquivos do sistema que o KoukiOS precisa (teclas de volume, relógio, botão de ligar, carregador) e coloca o gato do KoukiOS na tela de abertura, conferindo cada um antes. Nada é apagado (a imagem de abertura original fica em koukios\\original). O Windows vai pedir administrador.",
                            "Cambia solo los archivos del sistema que KoukiOS necesita (teclas de volumen, reloj, botón de encendido, cargador) y pone el gato de KoukiOS en la pantalla de inicio, comprobando cada uno. No se borra nada (la imagen de inicio original queda en koukios\\original). Windows pedirá administrador."),
                        L.S("Update", "Atualizar", "Actualizar"))) return;
                await Jobs.Run(L.S("Update the card's system", "Atualizar o sistema do cartão", "Actualizar el sistema"), tk => Helper.RunElevated("--system " + letter, tk));
            };
            bLog = new KButton(() => L.S("Device log", "Log do aparelho", "Registro del equipo"), Th.IcoPulse, KStyle.Secondary);
            bLog.Click += (s, e) => { string f = Path.Combine(Card.Root, "koukios", "koukios.log"); if (File.Exists(f)) Process.Start("notepad.exe", $"\"{f}\""); };
            bUninstall = new KButton(() => L.S("Uninstall", "Desinstalar", "Desinstalar"), Th.IcoUndo, KStyle.Ghost);
            bUninstall.Click += async (s, e) =>
            {
                if (!Dlg.Confirm(this, L.S("Uninstall", "Desinstalar", "Desinstalar"),
                        L.S("The original menu comes back at the next power-on. ROMs, saves and covers stay. Then use \"Remove files\" to delete the koukios folder.",
                            "O menu original volta no próximo boot. ROMs, saves e capas ficam. Depois use \"Remover arquivos\" para apagar a pasta koukios.",
                            "El menú original vuelve en el próximo arranque. ROMs, partidas y carátulas se quedan. Después usa \"Quitar archivos\"."),
                        L.S("Uninstall", "Desinstalar", "Desinstalar"), true)) return;
                string u = Card.Root;
                await Jobs.Run(L.S("Uninstall", "Desinstalar", "Desinstalar"), tk => Instalacao.Desinstalar(u, Jobs.Log));
            };
            bRemove = new KButton(() => L.S("Remove files", "Remover arquivos", "Quitar archivos"), Th.IcoTrash, KStyle.Ghost);
            bRemove.Click += async (s, e) =>
            {
                if (!Dlg.Confirm(this, L.S("Remove files", "Remover arquivos", "Quitar archivos"),
                        L.S("Deletes the koukios folder. Downloaded covers (labels_manual) are kept.", "Apaga a pasta koukios. As capas baixadas (labels_manual) são mantidas.",
                            "Borra la carpeta koukios. Las carátulas descargadas (labels_manual) se conservan."), L.S("Remove", "Remover", "Quitar"), true)) return;
                string u = Card.Root;
                await Jobs.Run(L.S("Remove files", "Remover arquivos", "Quitar archivos"), tk => Instalacao.RemoverArquivos(u, true, Jobs.Log));
            };
            foreach (Control c in new Control[] { cardState, bInstall, bOnOff, bSystem, bLog, bUninstall, bRemove }) cardBox.Controls.Add(c);
            ListDisks();
            CheckImage();
        }

        static bool Off() => Card.Present && (File.Exists(Path.Combine(Card.Root, "koukios", "DESLIGAR")) || File.Exists(Path.Combine(Card.Root, "koukios", "DISABLED")));

        public void Choose(int k) { mode = k; for (int i = 0; i < 3; i++) { cards[i].Selected = i == k; cards[i].Invalidate(); } Relayout(); }

        void ListDisks()
        {
            try { diskList = Cartao.ListarCartoes(); } catch (Exception ex) { diskList = new List<Disco>(); Jobs.Log(ex.Message); }
            disks.Index = 0;
            Relayout();
        }

        /// <summary>Reads only the partition table: which image is this (factory or goodluckOS)?</summary>
        int imgCheck; // the latest check wins (typing a path starts one per key)

        /// <summary>Recognises the image in the background: a big image takes seconds to read and must not hold the window.</summary>
        async void CheckImage()
        {
            int me = ++imgCheck;
            imgOk = false;
            string p = img.Text.Trim('"', ' ');
            bool ok = false, gl = false;
            if (File.Exists(p))
                await System.Threading.Tasks.Task.Run(() =>
                {
                    try { gl = Cartao.Planejar(p, new Disco { Numero = -1, Nome = "?", Tamanho = 64L << 30 }).Goodluck; ok = true; } catch { }
                });
            if (me != imgCheck) return;
            imgOk = ok; imgGoodluck = gl;
            if (ok) Prefs.Save("image", p);
            Relayout();
        }

        string ImageText()
        {
            string p = img.Text.Trim('"', ' ');
            if (p.Length == 0) return L.S("Choose the image for the selected card type.", "Escolha a imagem do tipo de cartão escolhido.", "Elige la imagen del tipo de tarjeta elegido.");
            if (!imgOk) return L.S("This file is not a card image KoukiOS knows.", "Este arquivo não é uma imagem de cartão que o KoukiOS conheça.", "Este archivo no es una imagen de tarjeta conocida.");
            string kind = imgGoodluck ? L.S("goodluckOS image (for KoukiOS complete)", "imagem do goodluckOS (para o KoukiOS Completo)", "imagen de goodluckOS (para KoukiOS completo)")
                                      : L.S("factory image (for Original or Original + KoukiOS)", "imagem de fábrica (para Original ou Original + KoukiOS)", "imagen de fábrica (para Original u Original + KoukiOS)");
            bool match = mode < 0 || (mode == 2) == imgGoodluck;
            return L.S("Recognised: ", "Reconhecida: ", "Reconocida: ") + kind + (match ? "" : L.S("  — it does NOT match the chosen card type.", "  — NÃO combina com o tipo escolhido.", "  — NO coincide con el tipo elegido."));
        }

        string CardText()
        {
            if (!Card.Present) return L.S("Plug in the card: its ROMS (factory) or KOUKIOS (complete) partition appears here.", "Conecte o cartão: a partição ROMS (fábrica) ou KOUKIOS (completo) aparece aqui.",
                                          "Conecta la tarjeta: aquí aparece su partición ROMS (fábrica) o KOUKIOS (completo).");
            var s = Instalacao.Situacao(Card.Root, out string v, out bool off);
            string t;
            switch (s)
            {
                case Instalacao.Sit.Ausente: t = L.S("KoukiOS is not on this card.", "O KoukiOS não está neste cartão.", "KoukiOS no está en esta tarjeta."); break;
                case Instalacao.Sit.Ativo: t = L.S($"KoukiOS {v} installed and active.", $"KoukiOS {v} instalado e ativo.", $"KoukiOS {v} instalado y activo."); break;
                case Instalacao.Sit.AtivacaoPendente: t = L.S($"KoukiOS {v} copied. Power on, wait for the menu, power off and on again to activate it.", $"KoukiOS {v} copiado. Ligue, espere o menu, desligue e ligue de novo para ativar.", $"KoukiOS {v} copiado. Enciende, espera el menú, apaga y enciende de nuevo para activarlo."); break;
                case Instalacao.Sit.DesinstalacaoPendente: t = L.S("Uninstall pending: power the handheld on once.", "Desinstalação pendente: ligue o aparelho uma vez.", "Desinstalación pendiente: enciende la consola una vez."); break;
                case Instalacao.Sit.Desativado: t = L.S("KoukiOS is uninstalled on the system.", "O KoukiOS está desinstalado no sistema.", "KoukiOS está desinstalado en el sistema."); break;
                default: t = L.S($"KoukiOS {v} needs \"Update KoukiOS\" to be active again.", $"O KoukiOS {v} precisa de \"Atualizar KoukiOS\" para voltar a ficar ativo.", $"KoukiOS {v} necesita \"Actualizar KoukiOS\" para volver a estar activo."); break;
            }
            if (off) t += L.S(" Switched OFF (the original menu opens).", " DESLIGADO (abre o menu original).", " DESACTIVADO (se abre el menú original).");
            return t;
        }

        async System.Threading.Tasks.Task Write()
        {
            if (mode < 0 || !imgOk || diskList.Count == 0) return;
            var d = diskList[Math.Min(disks.Index, diskList.Count - 1)];
            if ((mode == 2) != imgGoodluck) { Dlg.Error(this, L.S("Wrong image", "Imagem errada", "Imagen equivocada"), ImageText()); return; }
            string image = img.Text.Trim('"', ' ');
            var plan = Cartao.Planejar(image, d);
            string what = mode == 0 ? L.S("Factory system only", "Só o sistema de fábrica", "Solo el sistema de fábrica")
                        : mode == 1 ? L.S("Factory system + KoukiOS", "Sistema de fábrica + KoukiOS", "Sistema de fábrica + KoukiOS")
                                    : L.S("KoukiOS complete (from goodluckOS)", "KoukiOS completo (a partir do goodluckOS)", "KoukiOS completo (a partir de goodluckOS)");
            string msg = $"{what}\n{L.S("Image", "Imagem", "Imagen")}: {Path.GetFileName(image)}\n{L.S("Card", "Cartão", "Tarjeta")}: {d.Nome} — {d.Tamanho / 1e9:0.0} GB\n" +
                         $"{L.S("Partition", "Partição", "Partición")} {plan.Rotulo}: {plan.NovoTamanhoRoms * 512 / 1e9:0.0} GB FAT32\n\n" +
                         L.S("EVERYTHING on this card will be erased. Windows will ask for administrator only for writing.",
                             "TUDO neste cartão será apagado. O Windows vai pedir administrador só para gravar.",
                             "TODO en esta tarjeta se borrará. Windows pedirá administrador solo para grabar.");
            if (!Dlg.TypeToConfirm(this, L.S("Confirm writing", "Confirmar gravação", "Confirmar grabación"), msg, d.Nome)) { Jobs.Log(L.S("Cancelled. Nothing was changed.", "Cancelado. Nada foi alterado.", "Cancelado. No se cambió nada.")); return; }
            string args = $"--write \"{image}\" {d.Numero} {modes[mode]} {(cat.Checked && mode >= 1 ? 1 : 0)} {(factoryRoms.Checked && mode < 2 ? 1 : 0)}";
            string letter = null;
            if (await Jobs.Run(L.S("Writing the card", "Gravando o cartão", "Grabando la tarjeta"), tk => letter = Helper.RunElevated(args, tk)))
                Dlg.Info(this, L.S("Card ready", "Cartão pronto", "Tarjeta lista"),
                    L.S($"Card written ({letter}). Copy ROMs in the ROMs tab, fetch covers in Covers, then eject safely.\nIf Windows offers to format other drives of this card, click Cancel.",
                        $"Cartão gravado ({letter}). Copie as ROMs na aba ROMs, busque as capas em Capas e ejete com segurança.\nSe o Windows oferecer formatar outras unidades deste cartão, clique em Cancelar.",
                        $"Tarjeta grabada ({letter}). Copia las ROMs en la pestaña ROMs, busca las carátulas en Carátulas y expúlsala con seguridad.\nSi Windows ofrece formatear otras unidades de esta tarjeta, pulsa Cancelar."));
        }

        public override void CardChanged() => Relayout();
        public override void Shown() => Relayout();

        public override void Relayout()
        {
            if (cards[0] == null) return;
            var f = Column(32 + AutoScrollPosition.Y);
            f.Put(title, 40, 4);
            f.Put(sub, 22, 24);
            int cw = (f.W - 48) / 3;
            for (int i = 0; i < 3; i++) cards[i].SetBounds(f.X + i * (cw + 24), f.Y, cw, 236);
            f.Y += 236 + 24;
            // write box
            int bw = f.W, x = 24, y = 22, iw = bw - 48;
            imgCap.SetBounds(x, y, iw, 20); y += 26;
            pick.SetBounds(x + iw - 130, y, 130, 40);
            img.SetBounds(x, y, iw - 142, 40); y += 46;
            imgInfo.SetBounds(x, y, iw, 20); imgInfo.Color = imgOk && (mode < 0 || (mode == 2) == imgGoodluck) ? Th.G400 : Th.Amber; y += 30;
            diskCap.SetBounds(x, y, iw, 20); y += 26;
            refresh.SetBounds(x + iw - 130, y, 130, 40);
            disks.Caption = null; disks.SetBounds(x, y, iw - 142, 42); y += 52;
            cat.Visible = mode >= 1; factoryRoms.Visible = mode >= 0 && mode < 2;
            if (cat.Visible) { cat.SetBounds(x, y, iw, 28); y += 32; }
            if (factoryRoms.Visible) { factoryRoms.SetBounds(x, y, iw, 28); y += 32; }
            y += 8;
            go.Visible = !Jobs.Busy; prog.Visible = Jobs.Busy;
            go.Enabled = mode >= 0 && imgOk && (mode == 2) == imgGoodluck && diskList.Count > 0;
            int gw = go.PreferredWidth;
            go.SetBounds(x + (iw - gw) / 2, y, gw, 48);
            prog.Value = Math.Max(0, Jobs.Progress);
            prog.SetBounds(x + (iw - 460) / 2, y + 4, 460, 40);
            y += 66;
            f.Put(writeBox, y, 24);
            foreach (var b in new Control[] { pick, refresh, disks }) b.Enabled = !Jobs.Busy;
            // card box
            int cy = cardBox.HeaderHeight + 18, ch = cardState.Measure(iw);
            cardState.SetBounds(x, cy, iw, ch); cy += ch + 16;
            int bx = x;
            var list = new List<KButton> { bInstall };
            if (Card.HasKouki) list.Add(bOnOff);
            if (Card.Full || Card.HasKouki) list.Add(bSystem); // the factory system + KoukiOS: only the boot cat
            if (Card.HasKouki) { list.Add(bLog); list.Add(bUninstall); list.Add(bRemove); }
            foreach (var b in new[] { bInstall, bOnOff, bSystem, bLog, bUninstall, bRemove }) b.Visible = list.Contains(b);
            foreach (var b in list)
            {
                int w = b.PreferredWidth;
                if (bx + w > x + iw) { bx = x; cy += 50; }
                b.SetBounds(bx, cy, w, 40); bx += w + 10;
                b.Enabled = Card.Present && !Jobs.Busy;
            }
            cy += 40 + 22;
            f.Put(cardBox, cy, 32);
            AutoScrollMinSize = new Size(0, f.Y - AutoScrollPosition.Y);
            Invalidate(true);
        }
    }
}
