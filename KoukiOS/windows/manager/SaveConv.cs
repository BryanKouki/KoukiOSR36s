// Save formats and where a save lives on the card, for the Saves tab.
//  .srm (RetroArch) and .sav (raw, DSperate, most emulators) are the same bytes for cartridge saves: only the name changes.
//  .dsv (DraStic / DeSmuME) = the raw save + a 122-byte DeSmuME footer, removed or added here.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Kouki.Manager
{
    public static class SaveConv
    {
        const string Snip = "|<--Snip above here to create a raw sav by excluding this DeSmuME savedata footer:", Tail = "|-DESMUME SAVE-|";
        public const int Footer = 122;

        public static bool HasFooter(byte[] d) =>
            d.Length >= Footer && Encoding.ASCII.GetString(d, d.Length - 16, 16) == Tail && Encoding.ASCII.GetString(d, d.Length - Footer, Snip.Length) == Snip;

        public static byte[] ToRaw(byte[] d)
        {
            if (!HasFooter(d)) return d;
            int size = BitConverter.ToInt32(d, d.Length - Footer + Snip.Length);
            size = size > 0 && size <= d.Length - Footer ? size : d.Length - Footer;
            return d.Take(size).ToArray();
        }

        public static byte[] ToDsv(byte[] raw)
        {
            raw = ToRaw(raw);
            int n = raw.Length, addr = n <= 512 ? 1 : n <= 65536 ? 2 : 3;
            var o = new MemoryStream();
            o.Write(raw, 0, n);
            var s = Encoding.ASCII.GetBytes(Snip); o.Write(s, 0, s.Length);
            foreach (int v in new[] { n, n, 0, addr, n, 0 }) o.Write(BitConverter.GetBytes(v), 0, 4);
            var t = Encoding.ASCII.GetBytes(Tail); o.Write(t, 0, t.Length);
            return o.ToArray();
        }

        /// <summary>Writes src converted to ext (".srm", ".sav", ".dsv") next to it; never overwrites (adds " (2)"). Returns the new file.</summary>
        public static string Convert(string src, string ext)
        {
            byte[] d = File.ReadAllBytes(src), o = ext == ".dsv" ? ToDsv(d) : ToRaw(d);
            string dest = Free(Path.Combine(Path.GetDirectoryName(src), Path.GetFileNameWithoutExtension(src) + ext));
            File.WriteAllBytes(dest, o);
            return dest;
        }

        public static string Free(string path)
        {
            if (!File.Exists(path)) return path;
            string dir = Path.GetDirectoryName(path), stem = Path.GetFileNameWithoutExtension(path), ext = Path.GetExtension(path);
            for (int k = 2; ; k++) { string p = Path.Combine(dir, $"{stem} ({k}){ext}"); if (!File.Exists(p)) return p; }
        }

        // KoukiOS complete: RetroArch keeps saves in .config/retroarch/saves/<core library name>/ (sort_savefiles_enable)
        static readonly Dictionary<string, string> CoreOf = new Dictionary<string, string>
        {
            { "gb", "Gambatte" }, { "gbc", "Gambatte" }, { "gba", "mGBA" }, { "snes", "Snes9x 2005" }, { "nes", "FCEUmm" },
            { "genesis", "Genesis Plus GX" }, { "sms", "Genesis Plus GX" }, { "gg", "Genesis Plus GX" }, { "segacd", "Genesis Plus GX" },
            { "psx", "PCSX-ReARMed" }, { "psp", "PPSSPP" },
        };

        /// <summary>Where a save for this game goes on the card (relative path, '/') and in which format; null if no ROM matches its name.</summary>
        public static string Target(string root, string pcFile, out string ext)
        {
            ext = null;
            string stem = Path.GetFileNameWithoutExtension(pcFile);
            var rom = RomScan.Scan(root).FirstOrDefault(r => string.Equals(Path.GetFileNameWithoutExtension(r.Name), stem, StringComparison.OrdinalIgnoreCase));
            if (rom == null) return null;
            stem = Path.GetFileNameWithoutExtension(rom.Name);
            if (Instalacao.Goodluck(root))
            {
                if (rom.Folder == "nds")
                {
                    if (Instalacao.ConfigLer(root, "ds_emu") == "2") { ext = ".dsv"; return $"koukios/drastic/backup/{stem}.dsv"; }
                    ext = ".sav"; return $"roms/nds/{stem}.sav"; // DSperate: next to the ROM
                }
                if (!CoreOf.TryGetValue(rom.Folder, out var core)) return null;
                ext = ".srm"; return $".config/retroarch/saves/{core}/{stem}.srm";
            }
            ext = rom.Folder == "nds" ? ".sav" : ".srm"; // factory: next to the ROM
            return $"{rom.Folder}/{stem}{ext}";
        }

        /// <summary>Copies a PC save to its place on the card, converted; a different save already there goes to koukios/saves_trash first.</summary>
        public static string ToCard(string root, string pcFile)
        {
            string rel = Target(root, pcFile, out string ext) ?? throw new Exception(L.S("No game with this name on the card: ", "Nenhum jogo com esse nome no cartão: ", "Ningún juego con ese nombre en la tarjeta: ") + Path.GetFileName(pcFile));
            byte[] d = File.ReadAllBytes(pcFile);
            d = ext == ".dsv" ? ToDsv(d) : ToRaw(d);
            string dest = Path.Combine(root, rel.Replace('/', '\\'));
            if (File.Exists(dest))
            {
                if (File.ReadAllBytes(dest).SequenceEqual(d)) return rel;
                string trash = Path.Combine(root, Saves.LIXEIRA.Replace('/', '\\'), DateTime.Now.ToString("yyyyMMdd-HHmmss"), rel.Replace('/', '\\'));
                Directory.CreateDirectory(Path.GetDirectoryName(trash));
                File.Move(dest, Free(trash));
            }
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            File.WriteAllBytes(dest, d);
            return rel;
        }
    }
}
