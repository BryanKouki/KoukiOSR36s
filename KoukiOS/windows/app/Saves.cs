// Saves (RetroArch) do cartão: listar, backup para o PC, restaurar backup, lixeira. Mesmo formato do carrossel
// (frontend/src/saves.c): koukios\saves_trash\<data>\<caminho relativo à partição>. Nada é apagado de vez.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Kouki
{
    public class SaveInfo
    {
        public string Rel;   // relativo à partição, com '/'
        public string Lote;  // pasta da data na lixeira; null = save em uso
        public string Nome, Tipo;
        public long Tamanho;
        public DateTime Data;
    }

    public static class Saves
    {
        static readonly HashSet<string> Exts = new HashSet<string> { ".srm", ".sav", ".dsv", ".eep", ".sra", ".fla", ".mpk", ".mcd", ".mcr", ".rtc" };
        static readonly Regex State = new Regex(@"^(.+)\.(state(\d{0,3})|state\.auto)$");
        public const string LIXEIRA = "koukios/saves_trash", PREFIXO_BACKUP = "KoukiOS-saves-";

        /// <summary>true se o arquivo é save ou state; nome = ROM sem extensão. A miniatura (.state1.png) não conta.</summary>
        public static bool Tipo(string arquivo, out string nome, out string tipo)
        {
            var m = State.Match(arquivo);
            if (m.Success)
            {
                nome = m.Groups[1].Value;
                tipo = m.Groups[2].Value == "state.auto" ? "auto" : m.Groups[3].Value.Length > 0 ? "state " + m.Groups[3].Value : "state";
                return true;
            }
            nome = Path.GetFileNameWithoutExtension(arquivo);
            tipo = "save";
            return Exts.Contains(Path.GetExtension(arquivo)) && nome.Length > 0;
        }

        static string Abs(string raiz, string rel) => Path.Combine(raiz, rel.Replace('/', Path.DirectorySeparatorChar));

        static void Andar(string abs, string rel, int prof, string lote, List<SaveInfo> l)
        {
            if (!Directory.Exists(abs)) return;
            foreach (var d in Directory.GetDirectories(abs))
            {
                string n = Path.GetFileName(d);
                if (rel.Length == 0 && lote == null && (n == "koukios" || n == "savestates" || n == "System Volume Information")) continue;
                if (prof > 0) Andar(d, rel.Length > 0 ? rel + "/" + n : n, prof - 1, lote, l);
            }
            foreach (var f in Directory.GetFiles(abs))
            {
                string n = Path.GetFileName(f);
                if (!Tipo(n, out var nome, out var tipo)) continue;
                var fi = new FileInfo(f);
                l.Add(new SaveInfo { Rel = rel.Length > 0 ? rel + "/" + n : n, Lote = lote, Nome = nome, Tipo = tipo, Tamanho = fi.Length, Data = fi.LastWriteTime });
            }
        }

        /// <summary>Saves em uso (por nome) e depois os da lixeira.</summary>
        public static List<SaveInfo> Listar(string raiz)
        {
            var uso = new List<SaveInfo>();
            if (Instalacao.Goodluck(raiz))
            {
                Andar(Abs(raiz, ".config/retroarch/saves"), ".config/retroarch/saves", 3, null, uso);
                Andar(Abs(raiz, ".config/retroarch/states"), ".config/retroarch/states", 3, null, uso);
                Andar(Abs(raiz, "roms/nds"), "roms/nds", 0, null, uso);                            // DSperate: .sav next to the ROM
                Andar(Abs(raiz, "koukios/drastic/backup"), "koukios/drastic/backup", 0, null, uso); // DraStic: .dsv
            }
            else
            {
                Andar(raiz, "", 2, null, uso);                                  // .srm ao lado da ROM
                Andar(Abs(raiz, "savestates"), "savestates", 3, null, uso);     // savestates\<sistema>\[core\]
            }
            var lix = new List<SaveInfo>();
            string pl = Abs(raiz, LIXEIRA);
            if (Directory.Exists(pl))
                foreach (var d in Directory.GetDirectories(pl)) Andar(d, "", 8, Path.GetFileName(d), lix);
            int Ordem(SaveInfo a, SaveInfo b) => a.Nome != b.Nome ? string.CompareOrdinal(a.Nome, b.Nome) : string.CompareOrdinal(a.Tipo, b.Tipo);
            uso.Sort(Ordem);
            lix.Sort(Ordem);
            uso.AddRange(lix);
            return uso;
        }

        /// <summary>Faz f com o save e com a miniatura do state, se houver.</summary>
        static void ComPng(Action<string, string> f, string a, string b)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(b));
            f(a, b);
            if (File.Exists(a + ".png")) f(a + ".png", b + ".png");
        }

        static void Mover(string a, string b) => File.Move(a, b); // nunca sobrescreve (lança se b existir)

        /// <summary>Caminho na lixeira que ainda não existe.</summary>
        static string Livre(string raiz, string rel, out string lote)
        {
            string d = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            for (int k = 0; ; k++)
            {
                lote = k == 0 ? d : $"{d}-{k}";
                string c = Abs(raiz, LIXEIRA + "/" + lote + "/" + rel);
                if (!File.Exists(c)) return c;
            }
        }

        /// <summary>Copia os saves (em uso) para destino\KoukiOS-saves-data\caminho. Retorna a pasta criada.</summary>
        public static string Backup(string raiz, IEnumerable<SaveInfo> itens, string destino, Action<string> log)
        {
            string pasta = Path.Combine(destino, PREFIXO_BACKUP + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            int n = 0;
            foreach (var s in itens.Where(s => s.Lote == null))
            {
                ComPng((a, b) => File.Copy(a, b, false), Abs(raiz, s.Rel), Abs(pasta, s.Rel));
                n++;
            }
            log($"{n} save(s) copiados para {pasta}");
            return pasta;
        }

        /// <summary>Volta um backup do PC para o cartão. Um save que já esteja no cartão vai antes para a lixeira.</summary>
        public static int RestaurarBackup(string raiz, string pasta, Action<string> log)
        {
            if (!Path.GetFileName(pasta.TrimEnd('\\', '/')).StartsWith(PREFIXO_BACKUP))
                throw new Exception($"Escolha uma pasta {PREFIXO_BACKUP}... criada pelo backup.");
            int n = 0;
            foreach (var f in Directory.GetFiles(pasta, "*", SearchOption.AllDirectories))
            {
                if (!Tipo(Path.GetFileName(f), out _, out _)) continue; // a miniatura vem junto com o state
                string rel = f.Substring(pasta.TrimEnd('\\', '/').Length + 1).Replace('\\', '/'), dest = Abs(raiz, rel);
                if (File.Exists(dest))
                {
                    if (File.ReadAllBytes(dest).SequenceEqual(File.ReadAllBytes(f))) continue; // igual: nada a fazer
                    ComPng(Mover, dest, Livre(raiz, rel, out var lote));
                    log($"  o save atual foi para a lixeira ({lote}): {rel}");
                }
                ComPng((a, b) => File.Copy(a, b, false), f, dest);
                n++;
            }
            log($"{n} save(s) restaurados.");
            return n;
        }

        public static string ParaLixeira(string raiz, SaveInfo s)
        {
            if (s.Lote != null) throw new Exception("Já está na lixeira.");
            ComPng(Mover, Abs(raiz, s.Rel), Livre(raiz, s.Rel, out var lote));
            return lote;
        }

        /// <summary>Da lixeira de volta ao lugar; um save que já esteja lá vai antes para a lixeira.</summary>
        public static void RestaurarLixeira(string raiz, SaveInfo s, Action<string> log)
        {
            if (s.Lote == null) throw new Exception("Não está na lixeira.");
            string dest = Abs(raiz, s.Rel);
            if (File.Exists(dest))
            {
                ComPng(Mover, dest, Livre(raiz, s.Rel, out var lote));
                log($"  o save atual foi para a lixeira ({lote}): {s.Rel}");
            }
            ComPng(Mover, Abs(raiz, LIXEIRA + "/" + s.Lote + "/" + s.Rel), dest);
        }
    }
}
