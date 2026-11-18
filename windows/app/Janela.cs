// KoukiOS Studio: janela única. Aba 1 grava o cartão (pede administrador só nessa hora); as outras trabalham
// na partição ROMS já montada no Windows, sem administrador (arrastar e soltar funciona).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Kouki
{
    public class Janela : Form
    {
        readonly TabControl abas = new TabControl { Dock = DockStyle.Fill };
        readonly ComboBox cmbUnidade = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 420 };
        readonly TextBox txtLog = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Font = new Font("Consolas", 9f) };
        readonly ProgressBar barra = new ProgressBar { Dock = DockStyle.Fill, Maximum = 1000 };
        readonly Button btnCancelar = new Button { Text = "Cancelar", Enabled = false, Dock = DockStyle.Right, Width = 100 };
        CancellationTokenSource cancelar;
        readonly List<Control> travaveis = new List<Control>();
        readonly List<Control> precisamCartao = new List<Control>(); // only enabled with a card (ROMS/HOME partition) present
        readonly Label lblCartao = new Label { AutoSize = true, Padding = new Padding(8, 6, 0, 0), Font = new Font(SystemFonts.DefaultFont, FontStyle.Bold) };
        bool ocupado;
        string assinatura = "";
        // aba 2: opções gravadas no koukios/config.txt do cartão (o carrossel lê ao abrir)
        readonly ComboBox cmbDs = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
        readonly ComboBox cmbInicio = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
        bool lendoOpcoes;

        // aba 1
        readonly TextBox txtImagem = new TextBox { Width = 520 };
        readonly ComboBox cmbDisco = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 520 };
        readonly CheckBox chkEstrutura = new CheckBox { Text = "Recolocar a estrutura de fábrica (pastas, temas, BIOS, gamelists) — recomendado", Checked = true, AutoSize = true };
        readonly CheckBox chkRomsFabrica = new CheckBox { Text = "Copiar também as ROMs que vieram de fábrica (precisa de espaço)", AutoSize = true };
        readonly CheckBox chkKouki = new CheckBox { Text = "Instalar o KoukiOS", Checked = true, AutoSize = true };
        readonly CheckBox chkGato = new CheckBox { Text = "Gato do KoukiOS na tela de abertura (troca só o bootlogo.bmp)", Checked = true, AutoSize = true };
        // aba 2
        readonly Label lblEstado = new Label { AutoSize = false, Width = 820, Height = 70, Font = new Font(SystemFonts.DefaultFont.FontFamily, 10f) };
        // aba 3
        readonly CheckBox chkBaixar = new CheckBox { Text = "Baixar capas da internet (libretro-thumbnails) para os jogos sem capa", Checked = true, AutoSize = true };
        readonly CheckBox chkRefazer = new CheckBox { Text = "Baixar de novo mesmo para quem já tem capa", AutoSize = true };
        // aba 4
        readonly ListView lstRoms = new ListView { View = View.Details, FullRowSelect = true, Width = 820, Height = 220, AllowDrop = true };
        readonly ComboBox cmbConsole = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 330 };
        // aba 5
        readonly ListView lstSaves = new ListView { View = View.Details, FullRowSelect = true, Width = 820, Height = 250 };

        public Janela(string[] args)
        {
            Text = "KoukiOS Studio " + Instalacao.VersaoEmbutida();
            Width = 900;
            Height = 720;
            StartPosition = FormStartPosition.CenterScreen;

            var topo = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, Padding = new Padding(6) };
            var btnUnid = new Button { Text = "Atualizar", AutoSize = true };
            btnUnid.Click += (s, e) => PreencherUnidades();
            topo.Controls.AddRange(new Control[] { new Label { Text = "Cartão (partição ROMS):", AutoSize = true, Padding = new Padding(0, 6, 0, 0) }, cmbUnidade, btnUnid, lblCartao });
            // a card put in or taken out: Windows sends WM_DEVICECHANGE (WndProc); the timer covers readers that do not
            var relogio = new System.Windows.Forms.Timer { Interval = 3000 };
            relogio.Tick += (s, e) => { if (!ocupado && AssinaturaUnidades() != assinatura) PreencherUnidades(); };
            relogio.Start();
            cmbUnidade.SelectedIndexChanged += (s, e) => AtualizarEstado();
            cmbUnidade.FormattingEnabled = true;
            cmbUnidade.Format += (s, e) =>
            {
                if (e.ListItem is DriveInfo d) e.Value = $"{d.Name}  {d.VolumeLabel}  ({d.TotalSize / 1e9:0.0} GB, {d.AvailableFreeSpace / 1e9:0.0} GB livres)";
            };

            var baixo = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 200, ColumnCount = 1, RowCount = 2 };
            baixo.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            baixo.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var linhaBarra = new Panel { Dock = DockStyle.Fill };
            linhaBarra.Controls.Add(barra);
            linhaBarra.Controls.Add(btnCancelar);
            btnCancelar.Click += (s, e) => cancelar?.Cancel();
            baixo.Controls.Add(linhaBarra, 0, 0);
            baixo.Controls.Add(txtLog, 0, 1);

            abas.TabPages.Add(AbaCriar());
            abas.TabPages.Add(AbaKouki());
            abas.TabPages.Add(AbaLabels());
            abas.TabPages.Add(AbaRoms());
            abas.TabPages.Add(AbaSaves());
            abas.SelectedIndexChanged += (s, e) => { if (abas.SelectedIndex == 4) ListarSaves(); };
            Controls.Add(abas);
            Controls.Add(topo);
            Controls.Add(baixo);

            AllowDrop = true;
            DragEnter += Arrastar;
            DragDrop += Soltar;
            Load += (s, e) =>
            {
                PreencherUnidades();
                PreencherDiscos();
                // reaberto como administrador para gravar: volta na aba 1 com a imagem escolhida
                int i = Array.IndexOf(args, "--criar");
                if (i >= 0 && i + 1 < args.Length) { txtImagem.Text = args[i + 1]; abas.SelectedIndex = 0; }
                Log("KoukiOS Studio pronto. " + (Cartao.EhAdmin() ? "(administrador)" : ""));
                int si = Array.IndexOf(args, "--sistema"); // reopened as administrator for "Atualizar o sistema do cartão"
                if (si >= 0 && si + 1 < args.Length && Cartao.EhAdmin())
                {
                    abas.SelectedIndex = 1;
                    string letra = args[si + 1];
                    BeginInvoke(new Action(async () => await Executar("Atualizar o sistema do cartão", tk => Cartao.AtualizarSistema(letra, Log))));
                }
            };
        }

        public void Capturar(string pasta)
        {
            Directory.CreateDirectory(pasta);
            for (int i = 0; i < abas.TabCount; i++)
            {
                abas.SelectedIndex = i;
                Application.DoEvents();
                using (var b = new Bitmap(Width, Height))
                {
                    DrawToBitmap(b, new Rectangle(0, 0, Width, Height));
                    b.Save(Path.Combine(pasta, $"aba{i + 1}.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
            }
        }

        // ---------- utilidades da janela ----------
        void Log(string t)
        {
            if (InvokeRequired) { BeginInvoke(new Action(() => Log(t))); return; }
            txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {t}\r\n");
        }

        void Progresso(double f)
        {
            if (InvokeRequired) { BeginInvoke(new Action(() => Progresso(f))); return; }
            barra.Value = (int)(Math.Max(0, Math.Min(1, f)) * 1000);
        }

        static Label Texto(string t, int largura = 820) => new Label { Text = t, AutoSize = false, Width = largura, Height = 44 };

        static FlowLayoutPanel Pagina() => new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(10), AutoScroll = true };

        Button Botao(string t, EventHandler acao, bool destaque = false, bool cartao = true)
        {
            var b = new Button { Text = t, AutoSize = true, Padding = new Padding(8, 3, 8, 3) };
            if (destaque) b.Font = new Font(b.Font, FontStyle.Bold);
            b.Click += acao;
            travaveis.Add(b);
            if (cartao) precisamCartao.Add(b);
            return b;
        }

        const int WM_DEVICECHANGE = 0x0219;
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WM_DEVICECHANGE && !ocupado) BeginInvoke(new Action(PreencherUnidades));
        }

        static string AssinaturaUnidades() =>
            string.Join("|", DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Removable && d.IsReady).Select(d => d.Name + d.VolumeLabel));

        /// <summary>Card actions on only with a card; none while a job runs.</summary>
        void AtualizarBotoes()
        {
            bool tem = cmbUnidade.SelectedItem is DriveInfo;
            foreach (var c in travaveis) c.Enabled = !ocupado && (tem || !precisamCartao.Contains(c));
            cmbDs.Enabled = cmbInicio.Enabled = !ocupado && tem;
            lblCartao.Text = cmbUnidade.SelectedItem is DriveInfo d ? $"Cartão conectado: {d.Name.TrimEnd('\\')} ({d.VolumeLabel})" : "Nenhum cartão conectado";
            lblCartao.ForeColor = tem ? Color.DarkGreen : Color.Firebrick;
        }

        static FlowLayoutPanel Linha(params Control[] cs)
        {
            var p = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            p.Controls.AddRange(cs);
            return p;
        }

        string Unidade()
        {
            if (cmbUnidade.SelectedItem is DriveInfo d) return d.RootDirectory.FullName;
            MessageBox.Show(this, "Escolha a partição ROMS do cartão no alto da janela.", "KoukiOS", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return null;
        }

        /// <summary>Roda um trabalho longo fora da janela, com progresso, cancelamento e erros no log.</summary>
        async Task Executar(string titulo, Action<CancellationToken> trabalho)
        {
            ocupado = true;
            AtualizarBotoes();
            btnCancelar.Enabled = true;
            cancelar = new CancellationTokenSource();
            Progresso(0);
            Log("== " + titulo);
            try
            {
                var tk = cancelar.Token;
                await Task.Run(() => trabalho(tk));
            }
            catch (OperationCanceledException) { Log("Cancelado."); }
            catch (Exception ex)
            {
                Log("ERRO: " + ex.Message);
                MessageBox.Show(this, ex.Message, "KoukiOS — " + titulo, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                ocupado = false;
                btnCancelar.Enabled = false;
                AtualizarEstado();
            }
        }

        void PreencherUnidades()
        {
            var antes = cmbUnidade.SelectedItem as DriveInfo;
            cmbUnidade.Items.Clear();
            foreach (var d in DriveInfo.GetDrives())
                if (d.IsReady && d.DriveType == DriveType.Removable) cmbUnidade.Items.Add(d);
            int sel = -1;
            for (int i = 0; i < cmbUnidade.Items.Count; i++)
            {
                var d = (DriveInfo)cmbUnidade.Items[i];
                if (antes != null && d.Name == antes.Name) sel = i;
                else if (sel < 0 && (Directory.Exists(Path.Combine(d.Name, "koukios")) || d.VolumeLabel.ToUpperInvariant().Contains("ROMS"))) sel = i;
            }
            if (sel < 0 && cmbUnidade.Items.Count > 0) sel = 0;
            cmbUnidade.SelectedIndex = sel;
            assinatura = AssinaturaUnidades();
            AtualizarEstado();
        }

        void PreencherDiscos()
        {
            cmbDisco.Items.Clear();
            try { foreach (var d in Cartao.ListarCartoes()) cmbDisco.Items.Add(d); }
            catch (Exception ex) { Log("Não consegui listar os cartões: " + ex.Message); }
            if (cmbDisco.Items.Count > 0) cmbDisco.SelectedIndex = 0;
        }

        void AtualizarEstado()
        {
            if (InvokeRequired) { BeginInvoke(new Action(AtualizarEstado)); return; }
            lblEstado.Text = cmbUnidade.SelectedItem is DriveInfo d ? Instalacao.Estado(d.RootDirectory.FullName) : "Nenhum cartão conectado.";
            LerOpcoes();
            AtualizarBotoes();
        }

        void GravarOpcao(string chave, string valor)
        {
            if (lendoOpcoes || !(cmbUnidade.SelectedItem is DriveInfo d)) return;
            try { Instalacao.ConfigGravar(d.RootDirectory.FullName, chave, valor); Log($"config.txt: {chave} {valor}"); }
            catch (Exception ex) { Log("Não consegui gravar o config.txt: " + ex.Message); }
        }

        void LerOpcoes()
        {
            lendoOpcoes = true;
            string u = cmbUnidade.SelectedItem is DriveInfo d ? d.RootDirectory.FullName : null;
            int.TryParse(u == null ? null : Instalacao.ConfigLer(u, "ds_emu"), out int ds);
            cmbDs.SelectedIndex = Math.Max(0, Math.Min(2, ds));
            cmbInicio.SelectedIndex = u != null && Instalacao.ConfigLer(u, "start_with") == "1" ? 1 : 0;
            cmbInicio.Visible = u == null || Instalacao.Goodluck(u); // Puppy only exists on the full KoukiOS
            lendoOpcoes = false;
        }

        // ---------- aba 1: criar cartão ----------
        TabPage AbaCriar()
        {
            var t = new TabPage("1. Criar cartão");
            var p = Pagina();
            p.Controls.Add(Texto("Grava o KoukiOS (sistema completo; escolha a imagem-base goodluckOS-...img) ou o sistema de fábrica do R36S (r36s.img), num cartão de QUALQUER tamanho, " +
                                 "confere tudo por SHA-256 e aumenta a partição de dados (FAT32; no máximo 32 GB, limite do Windows). O arquivo .img nunca é alterado."));
            var btnImg = Botao("Escolher...", (s, e) =>
            {
                using (var d = new OpenFileDialog { Title = "Imagem de FÁBRICA do cartão (.img)", Filter = "Imagens (*.img)|*.img|Todos (*.*)|*.*" })
                    if (d.ShowDialog(this) == DialogResult.OK) txtImagem.Text = d.FileName;
            }, false, false);
            p.Controls.Add(new Label { Text = "Imagem de fábrica:", AutoSize = true });
            p.Controls.Add(Linha(txtImagem, btnImg));
            p.Controls.Add(new Label { Text = "Cartão de destino (TUDO nele será apagado):", AutoSize = true });
            p.Controls.Add(Linha(cmbDisco, Botao("Atualizar", (s, e) => PreencherDiscos(), false, false)));
            p.Controls.Add(chkEstrutura);
            p.Controls.Add(chkRomsFabrica);
            p.Controls.Add(chkKouki);
            p.Controls.Add(chkGato);
            p.Controls.Add(Botao("Criar cartão", async (s, e) => await Criar(), true, false));
            t.Controls.Add(p);
            return t;
        }

        async Task Criar()
        {
            if (!File.Exists(txtImagem.Text)) { MessageBox.Show(this, "Escolha a imagem de fábrica (.img).", "KoukiOS"); return; }
            if (!(cmbDisco.SelectedItem is Disco disco)) { MessageBox.Show(this, "Conecte o cartão e clique em Atualizar.", "KoukiOS"); return; }
            if (disco.SomenteLeitura)
                Log("Aviso: o Windows marca este cartão como somente leitura. Vou tentar tirar a proteção; se for a trava do adaptador, ela precisa ser destravada à mão.");
            if (!Cartao.EhAdmin())
            {
                if (MessageBox.Show(this, "Gravar o cartão precisa de administrador. O KoukiOS Studio vai reabrir como administrador.", "KoukiOS",
                        MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return;
                try
                {
                    Process.Start(new ProcessStartInfo(Application.ExecutablePath, $"--criar \"{txtImagem.Text}\"") { Verb = "runas", UseShellExecute = true });
                    Close();
                }
                catch { Log("Administrador recusado."); }
                return;
            }
            PlanoGravacao plano;
            try { plano = Cartao.Planejar(txtImagem.Text, disco); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "KoukiOS", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
            if (chkGato.Checked && plano.Bootlogo != null)
                using (var m = new MemoryStream())
                {
                    Instalacao.Recurso("bootlogo.bmp").CopyTo(m);
                    if (m.Length == Cartao.TAM_BOOTLOGO) plano.NovoBootlogo = m.ToArray();
                }
            string resumo = $"Imagem: {plano.Imagem}{(plano.Goodluck ? " (KoukiOS)" : "")}\nDestino: {disco}\n\n" +
                            (plano.Goodluck ? (plano.Marca != null ? "Sistema com nome, logos e USB do KoukiOS\n" : $"Marca KoukiOS NÃO aplicada: {plano.MarcaMotivo}\n") : "") +
                            $"Sistema: {plano.BytesSistema / 1e9:0.00} GB (boot, kernel, sistema, configurações)\n" +
                            (plano.NovoBootlogo != null ? "Tela de abertura: gato do KoukiOS\n" : "") +
                            $"Partição {plano.Rotulo}: {plano.NovoTamanhoRoms * 512 / 1e9:0.0} GB, FAT32" +
                            (plano.RomsLimitadaA32GB ? "\n(cartão maior que 34 GB: ROMS limitada a 32 GB, o resto fica sem uso)" : "") +
                            $"\n\nTUDO NO DISCO {disco.Numero} SERÁ APAGADO.\nPara confirmar, digite: GRAVAR {disco.Numero}";
            if (Pergunta("Confirmar gravação", resumo) != $"GRAVAR {disco.Numero}") { Log("Cancelado. Nada foi alterado."); return; }
            // goodluckOS: a HOME tem o launcher e as configs; sem a estrutura o aparelho não teria o que abrir
            bool estrutura = chkEstrutura.Checked || plano.Goodluck, romsFab = chkRomsFabrica.Checked, kouki = chkKouki.Checked;
            string letra = null;
            await Executar("Criar cartão", tk =>
            {
                letra = Cartao.Gravar(plano, Log, Progresso, tk);
                if (estrutura) { Progresso(0); Log("Copiando a estrutura de fábrica..."); Cartao.CopiarEstrutura(plano.Imagem, letra, romsFab, Log, Progresso, tk); }
                if (kouki) Instalacao.Instalar(letra, Log);
                Progresso(1);
            });
            if (letra != null)
            {
                PreencherUnidades();
                MessageBox.Show(this, $"Cartão criado ({letra}).\n\n1. Copie as ROMs (aba 4) e gere as labels (aba 3).\n2. Ejete com segurança.\n" +
                                      (plano.Goodluck ? "3. No aparelho: ligue. O KoukiOS abre direto (START volta ao Puppy).\n\n"
                                                      : "3. No aparelho: ligue, espere o EmulationStation, desligue e ligue de novo.\n\n") +
                                      "Se o Windows oferecer formatar outras unidades desse cartão, clique em Cancelar.", "KoukiOS",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        string Pergunta(string titulo, string texto)
        {
            using (var f = new Form { Text = titulo, Width = 560, Height = 360, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false })
            {
                var l = new Label { Text = texto, Left = 12, Top = 12, Width = 520, Height = 220 };
                var tb = new TextBox { Left = 12, Top = 240, Width = 300 };
                var ok = new Button { Text = "Confirmar", Left = 320, Top = 238, DialogResult = DialogResult.OK };
                var no = new Button { Text = "Cancelar", Left = 420, Top = 238, DialogResult = DialogResult.Cancel };
                f.Controls.AddRange(new Control[] { l, tb, ok, no });
                f.AcceptButton = ok;
                f.CancelButton = no;
                return f.ShowDialog(this) == DialogResult.OK ? tb.Text.Trim() : null;
            }
        }

        // ---------- aba 2: KoukiOS no cartão ----------
        TabPage AbaKouki()
        {
            var t = new TabPage("2. KoukiOS no cartão");
            var p = Pagina();
            p.Controls.Add(Texto("Instala ou atualiza o KoukiOS na partição ROMS escolhida no alto. Ele roda antes do EmulationStation; " +
                                 "segurar B ao ligar pula direto para o ES. Nada do sistema, das ROMs, saves ou BIOS é alterado."));
            p.Controls.Add(lblEstado);
            p.Controls.Add(Linha(
                Botao("Instalar / Atualizar", async (s, e) =>
                {
                    var u = Unidade();
                    if (u == null) return;
                    // as labels são refeitas sem internet (capas já baixadas): uma mídia nova nunca deixa capa esticada
                    await Executar("Instalar", tk => { Instalacao.Instalar(u, Log); Log("Refazendo as labels..."); Labels.Gerar(u, false, false, Log, Progresso, tk); });
                }, true),
                Botao("Ligar", async (s, e) => { var u = Unidade(); if (u != null) await Executar("Ligar", tk => Instalacao.Ligar(u, true, Log)); }),
                Botao("Desligar", async (s, e) => { var u = Unidade(); if (u != null) await Executar("Desligar", tk => Instalacao.Ligar(u, false, Log)); })));
            p.Controls.Add(Linha(
                Botao("Ver log do aparelho", (s, e) =>
                {
                    var u = Unidade();
                    if (u == null) return;
                    string f = Path.Combine(u, "koukios", "koukios.log");
                    if (File.Exists(f)) Process.Start("notepad.exe", $"\"{f}\""); else Log("Ainda não há log: o KoukiOS não rodou no aparelho.");
                }),
                Botao("Abrir pasta", (s, e) => { var u = Unidade(); if (u != null) Process.Start("explorer.exe", $"\"{u}\""); })));
            // options the carousel also has (Settings > System); written in koukios/config.txt, read when it opens
            cmbDs.Items.AddRange(new object[] { "DSperate rápido (padrão)", "DSperate seguro (se o rápido travar)", "DraStic (sua cópia, importada abaixo)" });
            cmbInicio.Items.AddRange(new object[] { "KoukiOS (padrão)", "Puppy (menu clássico)" });
            cmbDs.SelectedIndexChanged += (s, e) => GravarOpcao("ds_emu", cmbDs.SelectedIndex.ToString());
            cmbInicio.SelectedIndexChanged += (s, e) => GravarOpcao("start_with", cmbInicio.SelectedIndex.ToString());
            p.Controls.Add(Linha(new Label { Text = "Emulador de DS:", AutoSize = true, Width = 120, Padding = new Padding(0, 6, 0, 0) }, cmbDs));
            p.Controls.Add(Linha(new Label { Text = "Iniciar com:", AutoSize = true, Width = 120, Padding = new Padding(0, 6, 0, 0) }, cmbInicio));
            p.Controls.Add(Texto("Iniciar com Puppy: ao ligar abre o Puppy; a entrada \"KoukiOS\" do Puppy volta ao carrossel. " +
                                 "Segurar B ao ligar sempre abre o Puppy, e o arquivo koukios\\DISABLED desliga o KoukiOS (para recuperar).", 820));
            p.Controls.Add(Texto("KoukiOS completo: teclas de volume (mudo de verdade, volume lembrado) e relógio precisam do sistema " +
                                 "atualizado. Isto troca só esses arquivos do sistema no cartão, sem apagar nada (pede administrador).", 820));
            p.Controls.Add(Botao("Atualizar o sistema do cartão", async (s, e) =>
            {
                var u = Unidade();
                if (u == null) return;
                if (!Instalacao.Goodluck(u)) { Log("Só o cartão do KoukiOS completo (goodluckOS) tem esse sistema."); return; }
                if (Cartao.EhAdmin()) { await Executar("Atualizar o sistema do cartão", tk => Cartao.AtualizarSistema(u, Log)); return; }
                try { Process.Start(new ProcessStartInfo(Application.ExecutablePath, $"--sistema {u.Substring(0, 2)}") { Verb = "runas", UseShellExecute = true }); }
                catch (Exception ex) { Log("Sem permissão de administrador: " + ex.Message); }
            }));
            p.Controls.Add(Botao("Importar DraStic da sua imagem de fábrica...", async (s, e) =>
            {
                var u = Unidade();
                if (u == null) return;
                if (MessageBox.Show(this, DraStic.Aviso, "DraStic", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                string img = txtImagem.Text;
                if (!File.Exists(img))
                    using (var d = new OpenFileDialog { Title = "SUA imagem de fábrica do R36S (.img)", Filter = "Imagens (*.img)|*.img|Todos (*.*)|*.*" })
                    {
                        if (d.ShowDialog(this) != DialogResult.OK) return;
                        img = d.FileName;
                    }
                await Executar("Importar DraStic", tk => DraStic.Importar(img, u, Log));
            }));
            p.Controls.Add(Texto("Desinstalar: 1) clique em Desinstalar, 2) ligue o aparelho uma vez, 3) volte aqui e clique em Remover arquivos."));
            p.Controls.Add(Linha(
                Botao("Desinstalar", async (s, e) => { var u = Unidade(); if (u != null) await Executar("Desinstalar", tk => Instalacao.Desinstalar(u, Log)); }),
                Botao("Remover arquivos", async (s, e) =>
                {
                    var u = Unidade();
                    if (u == null) return;
                    var r = MessageBox.Show(this, "Manter as capas baixadas (koukios\\labels_manual)?", "Remover arquivos", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                    if (r != DialogResult.Cancel) await Executar("Remover arquivos", tk => Instalacao.RemoverArquivos(u, r == DialogResult.Yes, Log));
                })));
            t.Controls.Add(p);
            return t;
        }

        // ---------- aba 3: labels ----------
        TabPage AbaLabels()
        {
            var t = new TabPage("3. Labels");
            var p = Pagina();
            p.Controls.Add(Texto("Gera as imagens dos cartuchos para cada jogo do cartão. Ordem de preferência: sua capa em " +
                                 "koukios\\labels_manual\\<sistema>\\<nome da ROM>.png, depois a capa baixada, depois a imagem do gamelist."));
            p.Controls.Add(chkBaixar);
            p.Controls.Add(chkRefazer);
            p.Controls.Add(Botao("Gerar labels", async (s, e) =>
            {
                var u = Unidade();
                bool baixar = chkBaixar.Checked, refazer = chkRefazer.Checked;
                if (u != null) await Executar("Gerar labels", tk => Labels.Gerar(u, baixar, refazer, Log, Progresso, tk));
            }, true));
            p.Controls.Add(Texto("Label errada ou faltando num jogo? Procure pelo nome (aceita \"Esmeralda\" para \"Emerald\"), identifique pela " +
                                 "própria ROM (cabeçalho e CRC na lista No-Intro), escolha a capa vendo a prévia ou use uma imagem do PC. " +
                                 "A escolha fica guardada e só o pack daquele console é refeito."));
            p.Controls.Add(Botao("Procurar/Trocar label de um jogo...", (s, e) =>
            {
                var u = Unidade();
                if (u != null) using (var j = new JanelaLabel(u, Log)) j.ShowDialog(this);
            }));
            t.Controls.Add(p);
            return t;
        }

        // ---------- aba 4: ROMs ----------
        TabPage AbaRoms()
        {
            var t = new TabPage("4. ROMs");
            var p = Pagina();
            p.Controls.Add(Texto("Solte aqui ROMs ou pastas (misturadas): cada arquivo vai para a pasta do seu console pela extensão. " +
                                 "Os de extensão ambígua (.zip, .iso, .cue...) precisam de um console escolhido. Nada é sobrescrito."));
            lstRoms.Columns.Add("Arquivo", 420);
            lstRoms.Columns.Add("Console", 180);
            lstRoms.Columns.Add("Situação", 200);
            lstRoms.DragEnter += Arrastar;
            lstRoms.DragDrop += Soltar;
            p.Controls.Add(lstRoms);
            foreach (var c in Roms.Consoles().Values.OrderBy(c => c.Nome)) cmbConsole.Items.Add(c);
            p.Controls.Add(Linha(
                Botao("Adicionar arquivos...", (s, e) =>
                {
                    using (var d = new OpenFileDialog { Multiselect = true, Title = "ROMs" })
                        if (d.ShowDialog(this) == DialogResult.OK) AdicionarRoms(d.FileNames);
                }),
                Botao("Adicionar pasta...", (s, e) =>
                {
                    using (var d = new FolderBrowserDialog())
                        if (d.ShowDialog(this) == DialogResult.OK) AdicionarRoms(new[] { d.SelectedPath });
                }),
                Botao("Limpar lista", (s, e) => lstRoms.Items.Clear()),
                Botao("Lista para testar no aparelho", (s, e) =>
                {
                    var u = Unidade();
                    if (u == null) return;
                    try { Process.Start("notepad.exe", $"\"{Roms.ListaTeste(u, Log)}\""); }
                    catch (Exception ex) { Log("Não consegui gerar a lista: " + ex.Message); }
                })));
            p.Controls.Add(Linha(new Label { Text = "Console para os selecionados:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) }, cmbConsole,
                Botao("Aplicar", (s, e) =>
                {
                    if (!(cmbConsole.SelectedItem is Console_ c)) return;
                    foreach (ListViewItem it in lstRoms.SelectedItems) { it.SubItems[1].Text = c.Pasta; it.SubItems[2].Text = "ok"; it.ForeColor = SystemColors.WindowText; }
                })));
            p.Controls.Add(Botao("Copiar para o cartão", async (s, e) =>
            {
                var u = Unidade();
                if (u == null) return;
                var itens = lstRoms.Items.Cast<ListViewItem>().Where(i => i.SubItems[1].Text.Length > 0)
                    .Select(i => (i.Text, i.SubItems[1].Text)).ToList();
                int faltam = lstRoms.Items.Count - itens.Count;
                if (itens.Count == 0) { Log("Nada pronto para copiar."); return; }
                if (faltam > 0) Log($"{faltam} arquivo(s) sem console ficam de fora.");
                await Executar("Copiar ROMs", tk => Roms.Copiar(u, itens, Log, Progresso, tk));
            }, true));
            t.Controls.Add(p);
            return t;
        }

        // ---------- aba 5: saves ----------
        TabPage AbaSaves()
        {
            var t = new TabPage("5. Saves");
            var p = Pagina();
            p.Controls.Add(Texto("Saves e save states do RetroArch no cartão. Nada é apagado de vez: \"Mover para a lixeira\" guarda em " +
                                 "koukios\\saves_trash, de onde dá para restaurar (aqui ou no aparelho, em Configurações > Saves)."));
            lstSaves.Columns.Add("Jogo", 330);
            lstSaves.Columns.Add("Tipo", 80);
            lstSaves.Columns.Add("Tamanho", 80);
            lstSaves.Columns.Add("Data", 120);
            lstSaves.Columns.Add("Onde", 190);
            p.Controls.Add(lstSaves);
            p.Controls.Add(Linha(
                Botao("Atualizar", (s, e) => ListarSaves()),
                Botao("Backup de todos para o PC...", async (s, e) => await BackupSaves(true), true),
                Botao("Backup dos selecionados...", async (s, e) => await BackupSaves(false)),
                Botao("Restaurar backup do PC...", async (s, e) =>
                {
                    var u = Unidade();
                    if (u == null) return;
                    using (var d = new FolderBrowserDialog { Description = "Pasta " + Saves.PREFIXO_BACKUP + "... criada pelo backup" })
                        if (d.ShowDialog(this) == DialogResult.OK) await Executar("Restaurar saves", tk => Saves.RestaurarBackup(u, d.SelectedPath, Log));
                    ListarSaves();
                })));
            p.Controls.Add(Linha(
                Botao("Mover selecionados para a lixeira", async (s, e) =>
                {
                    var u = Unidade();
                    var sel = SavesSelecionados().Where(x => x.Lote == null).ToList();
                    if (u == null || sel.Count == 0) return;
                    if (MessageBox.Show(this, $"Mover {sel.Count} save(s) para koukios\\saves_trash?\nO jogo deixa de ver esse progresso até você restaurar.",
                            "Saves", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
                    await Executar("Lixeira", tk => { foreach (var x in sel) Log($"  {x.Rel} -> lixeira ({Saves.ParaLixeira(u, x)})"); });
                    ListarSaves();
                }),
                Botao("Restaurar da lixeira", async (s, e) =>
                {
                    var u = Unidade();
                    var sel = SavesSelecionados().Where(x => x.Lote != null).ToList();
                    if (u == null || sel.Count == 0) { Log("Selecione itens marcados como lixeira."); return; }
                    await Executar("Restaurar da lixeira", tk => { foreach (var x in sel) { Saves.RestaurarLixeira(u, x, Log); Log("  restaurado: " + x.Rel); } });
                    ListarSaves();
                }),
                Botao("Abrir lixeira", (s, e) =>
                {
                    var u = Unidade();
                    if (u == null) return;
                    string l = Path.Combine(u, Saves.LIXEIRA.Replace('/', '\\'));
                    if (Directory.Exists(l)) Process.Start("explorer.exe", $"\"{l}\""); else Log("A lixeira de saves está vazia.");
                })));
            t.Controls.Add(p);
            return t;
        }

        IEnumerable<SaveInfo> SavesSelecionados() => lstSaves.SelectedItems.Cast<ListViewItem>().Select(i => (SaveInfo)i.Tag);

        void ListarSaves()
        {
            if (!(cmbUnidade.SelectedItem is DriveInfo d)) return;
            List<SaveInfo> l;
            try { l = Saves.Listar(d.RootDirectory.FullName); }
            catch (Exception ex) { Log("Não consegui listar os saves: " + ex.Message); return; }
            lstSaves.BeginUpdate();
            lstSaves.Items.Clear();
            foreach (var s in l)
            {
                var it = new ListViewItem(new[] { s.Nome, s.Tipo, s.Tamanho >= 1 << 20 ? $"{s.Tamanho / 1048576.0:0.0} MB" : $"{(s.Tamanho + 1023) / 1024} KB",
                                                  s.Data.ToString("dd/MM/yyyy HH:mm"), s.Lote != null ? "lixeira " + s.Lote : Path.GetDirectoryName(s.Rel.Replace('/', '\\')) })
                { Tag = s };
                if (s.Lote != null) it.ForeColor = SystemColors.GrayText;
                lstSaves.Items.Add(it);
            }
            lstSaves.EndUpdate();
            Log($"{l.Count(x => x.Lote == null)} save(s) no cartão, {l.Count(x => x.Lote != null)} na lixeira.");
        }

        async Task BackupSaves(bool todos)
        {
            var u = Unidade();
            if (u == null) return;
            var itens = todos ? lstSaves.Items.Cast<ListViewItem>().Select(i => (SaveInfo)i.Tag).ToList() : SavesSelecionados().ToList();
            if (itens.Count(x => x.Lote == null) == 0) { Log("Nenhum save para copiar (Atualizar? selecionou só itens da lixeira?)."); return; }
            using (var d = new FolderBrowserDialog { Description = "Onde guardar o backup (uma pasta " + Saves.PREFIXO_BACKUP + "... será criada)" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                string pasta = null;
                await Executar("Backup de saves", tk => pasta = Saves.Backup(u, itens, d.SelectedPath, Log));
                if (pasta != null) Process.Start("explorer.exe", $"\"{pasta}\"");
            }
        }

        void Arrastar(object s, DragEventArgs e) => e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;

        void Soltar(object s, DragEventArgs e)
        {
            if (!(e.Data.GetData(DataFormats.FileDrop) is string[] caminhos)) return;
            abas.SelectedIndex = 3;
            AdicionarRoms(caminhos);
        }

        void AdicionarRoms(IEnumerable<string> caminhos)
        {
            var arquivos = new List<string>();
            foreach (var c in caminhos)
                if (Directory.Exists(c)) arquivos.AddRange(Directory.GetFiles(c, "*", SearchOption.AllDirectories));
                else if (File.Exists(c)) arquivos.Add(c);
            lstRoms.BeginUpdate();
            foreach (var f in arquivos)
            {
                string pasta = Roms.Destino(f, out var motivo);
                var it = new ListViewItem(new[] { f, pasta ?? "", pasta != null ? "ok" : motivo });
                if (pasta == null) it.ForeColor = Color.DarkOrange;
                lstRoms.Items.Add(it);
            }
            lstRoms.EndUpdate();
            Log($"{arquivos.Count} arquivo(s) na lista.");
        }
    }

    static class Programa
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            int c = Array.IndexOf(args, "--captura"); // desenha cada aba em PNG (documentação/teste) e sai
            if (c >= 0 && c + 1 < args.Length)
            {
                var j = new Janela(args) { StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), ShowInTaskbar = false };
                j.Show();
                Application.DoEvents();
                j.Capturar(args[c + 1]);
                j.Close();
                return;
            }
            Application.Run(new Janela(args));
        }
    }
}
