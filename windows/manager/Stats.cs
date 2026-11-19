// Play statistics from the card: koukios/games.txt, written by the carousel ("g <system> <hash> <fav> <hidden> <seconds>
// <last played, unix time>"); the hash is FNV-1a of the ROM's file name, matched against the ROMs on the card.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Kouki.Manager
{
    public class PlayStat
    {
        public string Name, Console;
        public long Seconds, Last; // Last: unix time; before 2020 = the handheld's clock was not set then
        public bool KnownDate => Last >= 1577836800;
    }

    public static class Stats
    {
        public static List<PlayStat> Read(string root)
        {
            var r = new List<PlayStat>();
            string f = root == null ? null : Path.Combine(root, "koukios", "games.txt");
            if (f == null || !File.Exists(f)) return r;
            var roms = RomScan.Scan(root).GroupBy(x => (x.Folder, Labels.Fnv1a(x.Name))).ToDictionary(g => g.Key, g => g.First());
            foreach (var l in File.ReadAllLines(f))
            {
                var p = l.Split(' ');
                if (p.Length < 7 || p[0] != "g" || !uint.TryParse(p[2], System.Globalization.NumberStyles.HexNumber, null, out uint h)) continue;
                long.TryParse(p[5], out long s); long.TryParse(p[6], out long t);
                if (s <= 0) continue;
                roms.TryGetValue((p[1], h), out var rom);
                r.Add(new PlayStat
                {
                    Name = rom != null ? Path.GetFileNameWithoutExtension(rom.Name) : L.S("(game no longer on the card)", "(jogo que não está mais no cartão)", "(juego que ya no está en la tarjeta)"),
                    Console = rom?.Console ?? p[1], Seconds = s, Last = t,
                });
            }
            return r.OrderByDescending(x => x.Seconds).ToList();
        }

        public static string Time(long s) => s >= 3600 ? $"{s / 3600} h {s / 60 % 60:00} min" : $"{Math.Max(1, s / 60)} min";

        public static string Date(PlayStat p) => p.KnownDate
            ? DateTimeOffset.FromUnixTimeSeconds(p.Last).ToLocalTime().ToString(L.Cur == 0 ? "yyyy-MM-dd HH:mm" : "dd/MM/yyyy HH:mm")
            : L.S("date unknown (clock not set then)", "data desconhecida (relógio não acertado)", "fecha desconocida (reloj sin ajustar)");
    }
}
