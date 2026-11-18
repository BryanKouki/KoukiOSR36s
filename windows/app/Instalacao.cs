// Instala, atualiza, liga/desliga e desinstala o KoukiOS numa partição ROMS (o pacote vem embutido no exe).
// Original (EmuELEC): ROMS/backup/ee_backup_config.tar.gz é restaurado no boot e cria o drop-in do systemd.
// goodluckOS: tudo na partição HOME; o .local/launcher.sh (que o appd mantém rodando) passa a abrir o KoukiOS.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;

namespace Kouki
{
    public static class Instalacao
    {
        const string TAR = "ee_backup_config.tar.gz";

        public static Stream Recurso(string nome) =>
            Assembly.GetExecutingAssembly().GetManifestResourceStream(nome) ?? throw new Exception("Recurso ausente: " + nome);

        static byte[] Embutido(string caminho)
        {
            using (var z = new ZipArchive(Recurso("card.zip"), ZipArchiveMode.Read))
            {
                var e = z.Entries.FirstOrDefault(x => x.FullName.Replace('\\', '/') == caminho) ?? throw new Exception("Falta no pacote: " + caminho);
                using (var s = e.Open())
                using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
            }
        }

        public static string VersaoEmbutida()
        {
            try { return System.Text.Encoding.UTF8.GetString(Embutido("koukios/VERSAO.txt")).Trim(); }
            catch { return "?"; }
        }

        static bool Iguais(string arq, byte[] dados) => File.Exists(arq) && File.ReadAllBytes(arq).SequenceEqual(dados);

        public enum Sit { Ausente, Ativo, AtivacaoPendente, DesinstalacaoPendente, Desativado, Reinstalar }

        /// <summary>Same as Estado, as data (KoukiOS Manager translates it): situation, installed version, switched off.</summary>
        public static Sit Situacao(string raiz, out string versao, out bool desligado)
        {
            string k = Path.Combine(raiz, "koukios");
            versao = File.Exists(Path.Combine(k, "VERSAO.txt")) ? File.ReadAllText(Path.Combine(k, "VERSAO.txt")).Trim() : "?";
            desligado = File.Exists(Path.Combine(k, "DESLIGAR")) || File.Exists(Path.Combine(k, "DISABLED"));
            if (!File.Exists(Path.Combine(k, "kouki"))) return Sit.Ausente;
            if (Goodluck(raiz)) return Iguais(Path.Combine(raiz, ".local", "launcher.sh"), Embutido(GL + ".local/launcher.sh")) ? Sit.Ativo : Sit.Reinstalar;
            byte[] ativo = Embutido("backup/" + TAR), vazio = Embutido("koukios/desinstalar/" + TAR);
            string b = Path.Combine(raiz, "backup");
            var rest = Directory.Exists(b) ? Directory.GetFiles(b, "restored_*" + TAR).OrderBy(File.GetLastWriteTimeUtc).ToArray() : new string[0];
            if (Iguais(Path.Combine(b, TAR), ativo)) return Sit.AtivacaoPendente;
            if (Iguais(Path.Combine(b, TAR), vazio)) return Sit.DesinstalacaoPendente;
            if (rest.Length > 0 && File.ReadAllBytes(rest.Last()).SequenceEqual(ativo)) return Sit.Ativo;
            if (rest.Length > 0 && File.ReadAllBytes(rest.Last()).SequenceEqual(vazio)) return Sit.Desativado;
            return Sit.Reinstalar;
        }

        /// <summary>Texto curto com o estado do KoukiOS nesse cartão.</summary>
        public static string Estado(string raiz)
        {
            if (Goodluck(raiz)) return EstadoGoodluck(raiz);
            string k = Path.Combine(raiz, "koukios");
            if (!File.Exists(Path.Combine(k, "kouki"))) return "KoukiOS não está neste cartão.";
            string v = File.Exists(Path.Combine(k, "VERSAO.txt")) ? File.ReadAllText(Path.Combine(k, "VERSAO.txt")).Trim() : "?";
            string s = $"KoukiOS {v} copiado.";
            byte[] ativo = Embutido("backup/" + TAR), vazio = Embutido("koukios/desinstalar/" + TAR);
            string b = Path.Combine(raiz, "backup");
            var restaurados = Directory.Exists(b)
                ? Directory.GetFiles(b, "restored_*" + TAR).OrderBy(File.GetLastWriteTimeUtc).ToArray()
                : new string[0];
            if (Iguais(Path.Combine(b, TAR), ativo)) s += " Ativação pendente: ligue o aparelho, espere o ES, desligue e ligue de novo.";
            else if (Iguais(Path.Combine(b, TAR), vazio)) s += " Desinstalação pendente: ligue o aparelho uma vez.";
            else if (restaurados.Length > 0 && File.ReadAllBytes(restaurados.Last()).SequenceEqual(ativo)) s += " Ativo no sistema (abre antes do ES).";
            else if (restaurados.Length > 0 && File.ReadAllBytes(restaurados.Last()).SequenceEqual(vazio)) s += " Desativado no sistema (desinstalado).";
            else s += " Ativação não encontrada: use Instalar de novo.";
            if (File.Exists(Path.Combine(k, "DESLIGAR"))) s += " DESLIGADO (arquivo DESLIGAR).";
            return s;
        }

        static void ColocarTar(string raiz, byte[] tar)
        {
            string b = Path.Combine(raiz, "backup");
            Directory.CreateDirectory(b);
            string alvo = Path.Combine(b, TAR);
            if (File.Exists(alvo) && !Iguais(alvo, Embutido("backup/" + TAR)) && !Iguais(alvo, Embutido("koukios/desinstalar/" + TAR)))
                throw new Exception("Já existe um backup do EmuELEC esperando para ser restaurado (backup\\" + TAR + "). " +
                                    "Ligue o aparelho uma vez para ele ser aplicado, ou mova esse arquivo, e tente de novo.");
            File.WriteAllBytes(alvo, tar);
        }

        /// <summary>Copia/atualiza os arquivos do KoukiOS sem apagar labels, estado, log nem capas baixadas.</summary>
        /// <summary>koukios/config.txt ("key value" per line, written by the carousel): one value, or null.</summary>
        public static string ConfigLer(string raiz, string chave)
        {
            string f = Path.Combine(raiz, "koukios", "config.txt");
            if (!File.Exists(f)) return null;
            foreach (var l in File.ReadAllLines(f))
                if (l.StartsWith(chave + " ")) return l.Substring(chave.Length + 1).Trim();
            return null;
        }

        /// <summary>Sets one key in koukios/config.txt, keeping every other line (the carousel reads it at start).</summary>
        public static void ConfigGravar(string raiz, string chave, string valor)
        {
            string f = Path.Combine(raiz, "koukios", "config.txt");
            var linhas = File.Exists(f) ? File.ReadAllLines(f).Where(l => !l.StartsWith(chave + " ")).ToList() : new List<string>();
            linhas.Add(chave + " " + valor);
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            File.WriteAllText(f, string.Join("\n", linhas) + "\n", new UTF8Encoding(false));
        }

        /// <summary>First install: the carousel starts in Windows' language (pt-BR, es or en).</summary>
        static void IdiomaInicial(string raiz)
        {
            if (File.Exists(Path.Combine(raiz, "koukios", "config.txt"))) return;
            string c = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            ConfigGravar(raiz, "lang", c == "pt" ? "pt-BR" : c == "es" ? "es" : "en");
        }

        public static void Instalar(string raiz, Action<string> log)
        {
            IdiomaInicial(raiz);
            if (Goodluck(raiz)) { InstalarGoodluck(raiz, log); return; }
            using (var z = new ZipArchive(Recurso("card.zip"), ZipArchiveMode.Read))
                foreach (var e in z.Entries)
                {
                    if (e.FullName.EndsWith("/") || e.FullName.StartsWith("backup/") || e.FullName.StartsWith(GL)) continue;
                    string dest = Path.Combine(raiz, e.FullName.Replace('/', '\\'));
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    using (var s = e.Open())
                    using (var o = File.Create(dest)) s.CopyTo(o);
                }
            Directory.CreateDirectory(Path.Combine(raiz, "koukios", "labels"));
            ColocarTar(raiz, Embutido("backup/" + TAR));
            log($"KoukiOS {VersaoEmbutida()} copiado para {raiz}. Agora: ligue o aparelho, espere o ES, desligue e ligue de novo.");
        }

        public static void Ligar(string raiz, bool ligado, Action<string> log)
        {
            string f = Path.Combine(raiz, "koukios", "DESLIGAR");
            string outro = Goodluck(raiz) ? "o Puppy" : "o ES";
            if (ligado) { if (File.Exists(f)) File.Delete(f); log("KoukiOS ligado: abre no próximo boot."); }
            else { File.WriteAllText(f, ""); log($"KoukiOS desligado: {outro} abre direto (apague o DESLIGAR ou use Ligar para voltar)."); }
        }

        public static void Desinstalar(string raiz, Action<string> log)
        {
            if (Goodluck(raiz)) { DesinstalarGoodluck(raiz, log); return; }
            ColocarTar(raiz, Embutido("koukios/desinstalar/" + TAR));
            Ligar(raiz, false, log);
            log("Desinstalação preparada: ligue o aparelho uma vez. Depois use \"Remover arquivos\" para apagar a pasta koukios.");
        }

        public static void RemoverArquivos(string raiz, bool manterCapas, Action<string> log)
        {
            string k = Path.Combine(raiz, "koukios");
            if (!Directory.Exists(k)) { log("Não há pasta koukios."); return; }
            foreach (var d in Directory.GetDirectories(k))
                if (!(manterCapas && Path.GetFileName(d) == "labels_manual")) Directory.Delete(d, true);
            foreach (var f in Directory.GetFiles(k)) File.Delete(f);
            if (!Directory.EnumerateFileSystemEntries(k).Any()) Directory.Delete(k);
            log(manterCapas ? "Arquivos do KoukiOS removidos (capas baixadas mantidas em koukios\\labels_manual)." : "Pasta koukios removida.");
        }

        // ---------- goodluckOS (partição HOME) ----------
        const string GL = "goodluck/";
        const string INI = "# >>> KoukiOS (não edite entre estas linhas)", FIM = "# <<< KoukiOS";

        /// <summary>Partição HOME do goodluckOS (tem o launcher que o appd roda).</summary>
        public static bool Goodluck(string raiz) => File.Exists(Path.Combine(raiz, ".local", "launcher.sh"));

        /// <summary>Onde ficam as pastas de ROMs: raiz\roms no goodluckOS, a própria raiz no EmuELEC.</summary>
        public static string RaizRoms(string raiz) => Goodluck(raiz) ? Path.Combine(raiz, "roms") : raiz;

        /// <summary>KoukiOS's header and [padhotkeys] from ours, every other section (DSperate's own, the user's) from the
        /// file on the card.</summary>
        public static string MergePadHotkeys(string onCard, string ours)
        {
            string Section(string t, string name)
            {
                int i = t.IndexOf("[" + name + "]");
                if (i < 0) return null;
                int j = t.IndexOf("\n[", i + 1);
                return j < 0 ? t.Substring(i) : t.Substring(i, j + 1 - i);
            }
            string head = ours.Substring(0, ours.IndexOf("[padhotkeys]"));
            string pad = Section(ours, "padhotkeys").TrimEnd('\n') + "\n";
            string rest = onCard;
            int h = rest.IndexOf("\n[") >= 0 && !rest.StartsWith("[") ? rest.IndexOf("\n[") + 1 : 0; // drop our old header
            rest = rest.Substring(h);
            string oldPad = Section(rest, "padhotkeys");
            if (oldPad != null) rest = rest.Replace(oldPad, "");
            return head + pad + (rest.Trim().Length > 0 ? "\n" + rest.TrimStart('\n') : "");
        }

        static string SemBloco(string texto)
        {
            int a = texto.IndexOf(INI, StringComparison.Ordinal), b = texto.IndexOf(FIM, StringComparison.Ordinal);
            if (a < 0 || b < a) return texto;
            return texto.Substring(0, a).TrimEnd('\n') + "\n" + texto.Substring(b + FIM.Length).TrimStart('\n');
        }

        static string EstadoGoodluck(string raiz)
        {
            string k = Path.Combine(raiz, "koukios");
            if (!File.Exists(Path.Combine(k, "kouki"))) return "KoukiOS: o carrossel não está neste cartão.";
            string v = File.Exists(Path.Combine(k, "VERSAO.txt")) ? File.ReadAllText(Path.Combine(k, "VERSAO.txt")).Trim() : "?";
            string s = $"KoukiOS {v} (sistema completo) copiado.";
            s += Iguais(Path.Combine(raiz, ".local", "launcher.sh"), Embutido(GL + ".local/launcher.sh"))
                ? " Ativo: abre direto ao ligar." : " O launcher não é o do KoukiOS: use Instalar de novo.";
            if (File.Exists(Path.Combine(k, "DESLIGAR"))) s += " DESLIGADO (arquivo DESLIGAR).";
            return s;
        }

        static void InstalarGoodluck(string raiz, Action<string> log)
        {
            string orig = Path.Combine(raiz, "koukios", "original");
            Directory.CreateDirectory(orig);
            string lanc = Path.Combine(raiz, ".local", "launcher.sh"), apps = Path.Combine(raiz, "apps.puppy");
            byte[] nossoLanc = Embutido(GL + ".local/launcher.sh");
            // guarda os originais só na primeira vez (reinstalar não pode sobrescrever o backup com a nossa versão)
            if (!Iguais(lanc, nossoLanc) && !File.Exists(Path.Combine(orig, "launcher.sh"))) File.Copy(lanc, Path.Combine(orig, "launcher.sh"));
            if (File.Exists(apps) && !File.Exists(Path.Combine(orig, "apps.puppy"))) File.Copy(apps, Path.Combine(orig, "apps.puppy"));
            using (var z = new ZipArchive(Recurso("card.zip"), ZipArchiveMode.Read))
                foreach (var e in z.Entries)
                {
                    if (!e.FullName.StartsWith(GL) || e.FullName.EndsWith("/")) continue;
                    string rel = e.FullName.Substring(GL.Length);
                    if (rel == "apps.puppy") continue;
                    string dest = Path.Combine(raiz, rel.Replace('/', '\\'));
                    if (rel == ".config/dsperate/dsperate.ini" && File.Exists(dest))
                    {
                        // ours (header kept even after DSperate writes the file back): refresh only [padhotkeys]
                        string old = File.ReadAllText(dest).Replace("\r\n", "\n"), ours;
                        using (var r = new StreamReader(e.Open())) ours = r.ReadToEnd().Replace("\r\n", "\n");
                        if (old.Contains("shipped by KoukiOS")) File.WriteAllText(dest, MergePadHotkeys(old, ours), new UTF8Encoding(false));
                        continue;
                    }
                    if (rel.StartsWith(".config/") && File.Exists(dest)) continue; // opções de core: as do usuário ficam
                    if (rel == "koukios/volume" && File.Exists(dest)) continue; // 50% só na primeira instalação
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    using (var s = e.Open())
                    using (var o = File.Create(dest)) s.CopyTo(o);
                }
            // apps.puppy do usuário: só acrescenta o nosso bloco (entrada KoukiOS no Puppy + sistemas novos)
            string atual = File.Exists(apps) ? SemBloco(File.ReadAllText(apps).Replace("\r\n", "\n")) : "";
            string bloco = System.Text.Encoding.UTF8.GetString(Embutido(GL + "apps.puppy")).Replace("\r\n", "\n").TrimEnd('\n');
            File.WriteAllText(apps, atual.TrimEnd('\n') + "\n\n" + INI + "\n" + bloco + "\n" + FIM + "\n", new System.Text.UTF8Encoding(false));
            Directory.CreateDirectory(Path.Combine(raiz, "koukios", "labels"));
            Directory.CreateDirectory(Path.Combine(raiz, "roms", "nds"));
            log($"KoukiOS {VersaoEmbutida()} instalado ({raiz}). Já abre no próximo boot.");
        }

        static void DesinstalarGoodluck(string raiz, Action<string> log)
        {
            string orig = Path.Combine(raiz, "koukios", "original"), lanc = Path.Combine(raiz, ".local", "launcher.sh");
            if (File.Exists(Path.Combine(orig, "launcher.sh"))) File.Copy(Path.Combine(orig, "launcher.sh"), lanc, true);
            else File.WriteAllText(lanc, "/usr/bin/puppy\n"); // conteúdo de fábrica do goodluckOS
            string apps = Path.Combine(raiz, "apps.puppy");
            if (File.Exists(apps)) File.WriteAllText(apps, SemBloco(File.ReadAllText(apps)), new System.Text.UTF8Encoding(false));
            log("Desinstalado: o Puppy volta a abrir no próximo boot. \"Remover arquivos\" apaga a pasta koukios (as ROMs ficam).");
        }
    }
}
