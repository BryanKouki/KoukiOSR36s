// ROMs: cada arquivo vai para a pasta do console pela extensão (tabela e regras do R36S Studio).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace Kouki
{
    public class Console_
    {
        public string Pasta, Nome;
        public HashSet<string> Exts;
        public override string ToString() => $"{Nome} ({Pasta})";
    }

    public static class Roms
    {
        // extensões que vários consoles usam: o arquivo precisa de console escolhido à mão
        static readonly HashSet<string> Genericas = new HashSet<string>
        {
            ".zip", ".7z", ".bin", ".iso", ".cue", ".chd", ".img", ".m3u", ".dsk", ".rom", ".st", ".sg", ".pbp", ".cso", ".gcm", ".rvz", ".gdi", ".cdi",
        };
        static readonly Dictionary<string, string> NaoSuportado = new Dictionary<string, string>
        {
            { ".3ds", "Nintendo 3DS" }, { ".cia", "Nintendo 3DS" }, { ".nsp", "Nintendo Switch" }, { ".xci", "Nintendo Switch" },
            { ".wud", "Wii U" }, { ".wux", "Wii U" }, { ".xex", "Xbox 360" }, { ".xbe", "Xbox" }, { ".vpk", "PS Vita" }, { ".pkg", "PS3" },
        };
        static readonly string[] Prioridade =
        {
            "nes", "snes", "gb", "gbc", "gba", "nds", "n64", "megadrive", "mastersystem", "gamegear", "pcengine", "psx", "psp", "dreamcast",
            "atari2600", "atari7800", "atarilynx", "ngp", "ngpc", "wonderswan", "wonderswancolor", "virtualboy", "fds", "pokemini",
            "sega32x", "segacd", "saturn",
        };

        // goodluckOS: pastas em roms\ com outros nomes para alguns consoles
        static readonly Dictionary<string, string> PastaGoodluck = new Dictionary<string, string>
        {
            { "megadrive", "genesis" }, { "mastersystem", "sms" }, { "gamegear", "gg" },
        };

        /// <summary>Nome da pasta no padrão do EmuELEC (o das tabelas) a partir do nome no cartão.</summary>
        public static string NomeEs(string pasta) => PastaGoodluck.FirstOrDefault(kv => kv.Value == pasta).Key ?? pasta;

        static Dictionary<string, Console_> consoles;

        public static Dictionary<string, Console_> Consoles()
        {
            if (consoles != null) return consoles;
            consoles = new Dictionary<string, Console_>();
            using (var r = new StreamReader(Instalacao.Recurso("consoles.txt"), Encoding.UTF8))
                for (string l; (l = r.ReadLine()) != null;)
                {
                    var p = l.Trim().Split('|');
                    if (p.Length != 3) continue;
                    consoles[p[0]] = new Console_
                    {
                        Pasta = p[0],
                        Nome = p[1],
                        Exts = new HashSet<string>(p[2].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)),
                    };
                }
            return consoles;
        }

        /// <summary>Pasta do console para o arquivo, ou null (ambíguo/desconhecido). motivo explica o null.</summary>
        public static string Destino(string arquivo, out string motivo)
        {
            string ext = Path.GetExtension(arquivo).ToLowerInvariant();
            motivo = null;
            if (NaoSuportado.TryGetValue(ext, out var n)) { motivo = n + ": não roda no aparelho"; return null; }
            if (Genericas.Contains(ext)) { motivo = "extensão usada por vários consoles: escolha o console"; return null; }
            var cand = Consoles().Values.Where(c => c.Exts.Contains(ext)).Select(c => c.Pasta).ToList();
            if (cand.Count == 0) { motivo = "extensão desconhecida"; return null; }
            return Prioridade.FirstOrDefault(cand.Contains) ?? cand[0];
        }

        // KoukiOS completo: núcleo de cada pasta (blocos [ARCHIVE] do apps.puppy do sistema + o DS do KoukiOS)
        static readonly Dictionary<string, string> NucleoKoukios = new Dictionary<string, string>
        {
            { "psx", "pcsx_rearmed" }, { "gb", "gambatte" }, { "gbc", "gambatte" }, { "snes", "snes9x2005" }, { "gba", "mgba" },
            { "nes", "fceumm" }, { "dos", "dosbox" }, { "psp", "ppsspp" }, { "genesis", "genesis_plus_gx" }, { "sms", "genesis_plus_gx" },
            { "gg", "genesis_plus_gx" }, { "segacd", "genesis_plus_gx" }, { "nds", "desmume2015 (KoukiOS)" },
        };

        /// <summary>Lista de ROMs do cartão para testar no aparelho: koukios\ROMS_TEST.csv e .md, com colunas para marcar.
        /// Retorna o caminho do .md.</summary>
        public static string ListaTeste(string raiz, Action<string> log)
        {
            bool gl = Instalacao.Goodluck(raiz);
            string roms = Instalacao.RaizRoms(raiz), dir = Path.Combine(raiz, "koukios");
            Directory.CreateDirectory(dir);
            var midia = new Dictionary<string, string>();
            string mapa = Path.Combine(dir, "assets", "systems.txt");
            if (File.Exists(mapa))
                foreach (var l in File.ReadAllLines(mapa))
                {
                    var p = l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length == 2 && !l.StartsWith("#")) midia[p[0]] = p[1];
                }
            var linhas = new List<string[]>();
            foreach (var pasta in Directory.GetDirectories(roms).OrderBy(d => d))
            {
                string nome = Path.GetFileName(pasta), es = NomeEs(nome);
                if (!Consoles().TryGetValue(es, out var c)) continue;
                string m = midia.TryGetValue(nome, out var mm) ? mm : midia.TryGetValue(es, out mm) ? mm : "card:0.75";
                if (m == "-") continue;
                string tipo = m.StartsWith("card:") ? "capa plana" : "3D " + m;
                string nucleo = gl ? (NucleoKoukios.TryGetValue(nome, out var n) ? n : "?") : "padrão do EmulationStation";
                foreach (var f in Directory.GetFiles(pasta).OrderBy(f => f))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (!c.Exts.Contains(ext)) continue;
                    linhas.Add(new[] { c.Nome, nome, Path.GetFileName(f), ext, nucleo, tipo });
                }
            }
            string q(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
            var csv = new StringBuilder("Console,Pasta,Arquivo,Extensão,Emulador/núcleo,Mídia exibida,Abre?,Roda?,Mídia correta?,Obs\r\n");
            foreach (var l in linhas) csv.Append(string.Join(",", l.Select(q)) + ",,,,\r\n");
            File.WriteAllText(Path.Combine(dir, "ROMS_TEST.csv"), csv.ToString(), new UTF8Encoding(true)); // BOM: o Excel abre os acentos certo
            var md = new StringBuilder($"# ROMs para testar no aparelho ({DateTime.Now:dd/MM/yyyy HH:mm})\n\n" +
                "Para cada jogo: abre? roda? a mídia (cartucho/disco/capa) é a certa? Se não abrir, guarde `koukios/game.log`.\n\n" +
                "| Console | Arquivo | Emulador/núcleo | Mídia | Abre? | Roda? | Mídia correta? | Obs |\n|---|---|---|---|---|---|---|---|\n");
            foreach (var l in linhas) md.Append($"| {l[0]} | {l[2].Replace("|", "\\|")} | {l[4]} | {l[5]} | | | | |\n");
            string saida = Path.Combine(dir, "ROMS_TEST.md");
            File.WriteAllText(saida, md.ToString(), new UTF8Encoding(false));
            log($"{linhas.Count} ROMs em koukios\\ROMS_TEST.csv e ROMS_TEST.md");
            return saida;
        }

        /// <summary>Copia os arquivos para raiz\pasta\; nunca sobrescreve. Retorna quantos copiou.</summary>
        public static int Copiar(string raiz, IList<(string arquivo, string pasta)> itens, Action<string> log, Action<double> progresso,
                                 CancellationToken cancelar)
        {
            long total = itens.Sum(i => new FileInfo(i.arquivo).Length), feito = 0;
            long livre = new DriveInfo(raiz.Substring(0, 1)).AvailableFreeSpace;
            if (total > livre) throw new Exception($"Sem espaço: precisa de {total / 1e9:0.00} GB, há {livre / 1e9:0.00} GB livres.");
            int copiados = 0;
            var buf = new byte[1 << 20];
            bool gl = Instalacao.Goodluck(raiz);
            string roms = Instalacao.RaizRoms(raiz);
            foreach (var (arquivo, pastaEs) in itens)
            {
                cancelar.ThrowIfCancellationRequested();
                string pasta = gl && PastaGoodluck.TryGetValue(pastaEs, out var g) ? g : pastaEs;
                string dir = Path.Combine(roms, pasta), dest = Path.Combine(dir, Path.GetFileName(arquivo));
                long tam0 = new FileInfo(arquivo).Length;
                if (gl && !Directory.Exists(dir))
                {
                    log($"  sem emulador no KoukiOS para {pastaEs}, fica de fora: {Path.GetFileName(arquivo)}");
                    feito += tam0;
                    continue;
                }
                Directory.CreateDirectory(dir);
                long tam = tam0;
                if (File.Exists(dest)) { log($"  já existe, mantido: {pasta}\\{Path.GetFileName(arquivo)}"); feito += tam; continue; }
                try
                {
                    using (var i = File.OpenRead(arquivo))
                    using (var o = new FileStream(dest, FileMode.CreateNew))
                        for (int r; (r = i.Read(buf, 0, buf.Length)) > 0;)
                        {
                            cancelar.ThrowIfCancellationRequested();
                            o.Write(buf, 0, r);
                            feito += r;
                            progresso(total > 0 ? (double)feito / total : 1);
                        }
                }
                catch
                {
                    File.Delete(dest); // nada de ROM pela metade no cartão
                    throw;
                }
                copiados++;
            }
            log($"{copiados} ROMs copiadas.");
            return copiados;
        }
    }
}
