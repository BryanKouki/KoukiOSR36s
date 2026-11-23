// Ports on a KoukiOS complete (goodluckOS) card, as Puppy keeps them: the game in ports/<name>/, its menu entry in
// .local/share/applications/<name>.puppy (CATEGORY=Ports, NAME, ICON, COMMAND) and its icon in .local/share/icons.
// The carousel shows them as the "Ports" platform (frontend/src/library.c), with koukios/labels/ports.pack made here
// from the icons. A port zip is extracted at the HOME root, as goodluckOS ports are installed by hand.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Kouki
{
    public static class Ports
    {
        public class Port { public string Entry, Name, Icon, Command, Folder; public bool Love; }

        const string Home = "/home/player/";
        static string Entries(string raiz) => Path.Combine(raiz, ".local", "share", "applications");

        /// <summary>A device path under /home/player on this card (the HOME partition is the card's root), else null.</summary>
        static string NoCartao(string raiz, string devPath) =>
            devPath != null && devPath.StartsWith(Home) ? Path.Combine(raiz, devPath.Substring(Home.Length).Replace('/', '\\')) : null;

        public static List<Port> Listar(string raiz)
        {
            var r = new List<Port>();
            if (raiz == null || !Directory.Exists(Entries(raiz))) return r;
            foreach (var f in Directory.GetFiles(Entries(raiz), "*.puppy").OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                string cat = null, nome = null, icone = null, cmd = null;
                foreach (var l in File.ReadAllLines(f))
                {
                    var t = l.TrimEnd('\r');
                    if (t.StartsWith("CATEGORY=")) cat = t.Substring(9);
                    else if (t.StartsWith("NAME=")) nome = t.Substring(5);
                    else if (t.StartsWith("ICON=")) icone = t.Substring(5);
                    else if (t.StartsWith("COMMAND=")) cmd = t.Substring(8);
                }
                if (!string.Equals(cat, "Ports", StringComparison.OrdinalIgnoreCase)) continue;
                // the port's folder: ports/<x> in the command (/home/player/ports/gambit21/run.sh -> ports\gambit21)
                string pasta = null;
                int i = cmd?.IndexOf(Home + "ports/") ?? -1;
                if (i >= 0) { string resto = cmd.Substring(i + Home.Length + 6); int j = resto.IndexOfAny(new[] { '/', ' ', '"', '\'' }); pasta = NoCartao(raiz, Home + "ports/" + (j < 0 ? resto : resto.Substring(0, j))); }
                var p = new Port { Entry = f, Name = string.IsNullOrEmpty(nome) ? Path.GetFileNameWithoutExtension(f) : nome, Icon = NoCartao(raiz, icone), Command = cmd, Folder = pasta };
                p.Love = p.Folder != null && Directory.Exists(p.Folder) && Directory.GetFiles(p.Folder, "*.love").Length > 0;
                r.Add(p);
            }
            return r;
        }

        /// <summary>A LOVE runtime somewhere in ports/ (love or love-11.5, and its lib/): what LOVE ports such as GAMBIT 21
        /// borrow when they ship none. goodluckOS has no LOVE of its own.</summary>
        public static bool TemLove(string raiz)
        {
            string d = Path.Combine(raiz, "ports");
            return Directory.Exists(d) && Directory.GetDirectories(d).Any(p => (File.Exists(Path.Combine(p, "love")) || File.Exists(Path.Combine(p, "love-11.5"))) &&
                                                                                Directory.Exists(Path.Combine(p, "lib")));
        }

        /// <summary>Extracts a port zip at the HOME root. Only ports/, .local/share/applications and .local/share/icons are
        /// taken (anything else is listed and left out); no path may leave the card. Returns the files written.</summary>
        public static int Instalar(string raiz, string zip, Action<string> log)
        {
            string baseDir = Path.GetFullPath(raiz).TrimEnd('\\') + "\\";
            int n = 0;
            using (var z = ZipFile.OpenRead(zip))
            {
                var aceitos = new[] { "ports/", ".local/share/applications/", ".local/share/icons/" };
                if (!z.Entries.Any(e => e.FullName.Replace('\\', '/').StartsWith("ports/")))
                    throw new InvalidDataException("Este .zip não tem a pasta ports/ de um port do goodluckOS.");
                foreach (var e in z.Entries)
                {
                    string rel = e.FullName.Replace('\\', '/');
                    if (rel.EndsWith("/")) continue;
                    if (!aceitos.Any(a => rel.StartsWith(a))) { log("  fora: " + rel); continue; }
                    string dest = Path.GetFullPath(Path.Combine(baseDir, rel.Replace('/', '\\')));
                    if (!dest.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase)) { log("  recusado (sai do cartão): " + rel); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    using (var s = e.Open())
                    using (var o = File.Create(dest)) s.CopyTo(o);
                    n++;
                }
            }
            GerarPack(raiz, log);
            log($"Port instalado: {n} arquivos de {Path.GetFileName(zip)}.");
            return n;
        }

        /// <summary>The port's folder, entry and icon (when no other port uses it) go to the Recycle Bin.</summary>
        public static void Remover(string raiz, Port p, Action<string> lixeira, Action<string> log)
        {
            if (p.Folder != null && Directory.Exists(p.Folder)) lixeira(p.Folder);
            if (File.Exists(p.Entry)) lixeira(p.Entry);
            if (p.Icon != null && File.Exists(p.Icon) && !Listar(raiz).Any(o => o.Entry != p.Entry && string.Equals(o.Icon, p.Icon, StringComparison.OrdinalIgnoreCase)))
                lixeira(p.Icon);
            GerarPack(raiz, log);
            log("Port removido (na Lixeira): " + p.Name);
        }

        /// <summary>koukios/labels/ports.pack: each port's icon, keyed by its entry's file name (the carousel's game file).</summary>
        public static void GerarPack(string raiz, Action<string> log)
        {
            var entradas = new SortedDictionary<uint, byte[]>();
            foreach (var p in Listar(raiz))
                if (p.Icon != null && File.Exists(p.Icon))
                    try { entradas[Labels.Fnv1a(Path.GetFileName(p.Entry))] = Labels.Para565(p.Icon, 1.0, 0.5); } // assets/systems.txt: ports card:1.0
                    catch (Exception ex) { log($"  {p.Name}: ícone ilegível ({ex.Message})"); }
            Labels.EscreverPack(Path.Combine(raiz, "koukios", "labels", "ports.pack"), entradas);
        }
    }
}
