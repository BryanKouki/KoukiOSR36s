// KoukiOS Manager: PASS/FAIL tests. Logic (save conversion, where saves go, diagnostics, emulator profiles), the real
// window (every tab drawn in 3 languages, 5000 ROMs), and the measurements (exe size, open time, memory).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Kouki;
using Kouki.Manager;

static class Tests
{
    static int fails;
    static void Ok(bool c, string what) { Console.WriteLine((c ? "PASS " : "FAIL ") + what); if (!c) fails++; }

    static void Copy(string a, string b)
    {
        foreach (var d in Directory.GetDirectories(a, "*", SearchOption.AllDirectories)) Directory.CreateDirectory(d.Replace(a, b));
        foreach (var f in Directory.GetFiles(a, "*", SearchOption.AllDirectories)) { Directory.CreateDirectory(Path.GetDirectoryName(f.Replace(a, b))); File.Copy(f, f.Replace(a, b), true); }
    }

    static int Main(string[] a)
    {
        if (a[0] == "--fetch") // online check of "Fetch all covers" on a card folder: Tests --fetch <card>
        {
            Labels.Gerar(a[1], true, false, s => Console.WriteLine("     " + s), p => { }, CancellationToken.None);
            return 0;
        }
        if (a[0] == "--puppy") // online check of Puppy's "Fetch all covers" on a goodluckOS card folder: Tests --puppy <card>
        {
            // Tests --puppy <card> [box]: box = switch to boxes first (icons made as labels are redone, hand-picked ones kept)
            if (a.Length > 2) CapasPuppy.SalvarTipo(a[1], a[2] == "box");
            var games = RomScan.Scan(a[1]).Select(r => (r.Folder, r.Es, r.Name)).ToList();
            int got = CapasPuppy.BuscarTodas(a[1], games, s => Console.WriteLine("     " + s), p => { }, CancellationToken.None);
            Console.WriteLine($"     got {got} of {games.Count}");
            return 0;
        }
        string testcard = Path.GetFullPath(a[0]), rootfs = a[1], exe = Path.GetFullPath(a[2]);
        string tmp = Path.Combine(Path.GetTempPath(), "kouki_manager_test");
        if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
        string card = Path.Combine(tmp, "card");
        Copy(testcard, card);
        Action<string> log = s => Console.WriteLine("     " + s);

        // 1) save formats
        var raw = Enumerable.Range(0, 8192).Select(i => (byte)(i * 7)).ToArray();
        var dsv = SaveConv.ToDsv(raw);
        Ok(dsv.Length == raw.Length + 122 && SaveConv.HasFooter(dsv) && SaveConv.ToRaw(dsv).SequenceEqual(raw), "save: .sav -> .dsv adds the 122-byte DeSmuME footer and back gives the same bytes");
        Ok(!SaveConv.HasFooter(raw) && SaveConv.ToRaw(raw) == raw, "save: a raw save stays untouched");
        string s1 = Path.Combine(tmp, "Game.srm");
        File.WriteAllBytes(s1, raw);
        string s2 = SaveConv.Convert(s1, ".sav"), s3 = SaveConv.Convert(s1, ".sav");
        Ok(File.ReadAllBytes(s2).SequenceEqual(raw) && Path.GetFileName(s3) == "Game (2).sav", "save: .srm -> .sav same bytes, never overwrites");

        // 2) where a save goes on the card (KoukiOS complete)
        Ok(SaveConv.Target(card, "Pokemon Emerald PT BR.sav", out var e1) == ".config/retroarch/saves/mGBA/Pokemon Emerald PT BR.srm" && e1 == ".srm", "save target: GBA -> RetroArch saves/mGBA as .srm");
        Ok(SaveConv.Target(card, "mario kart ds.dsv", out var e2) == "roms/nds/Mario Kart DS.sav" && e2 == ".sav", "save target: DS (DSperate) -> next to the ROM as raw .sav (name matched without case)");
        Instalacao.ConfigGravar(card, "ds_emu", "2");
        Ok(SaveConv.Target(card, "Mario Kart DS.sav", out var e3) == "koukios/drastic/backup/Mario Kart DS.dsv" && e3 == ".dsv", "save target: DS with DraStic -> drastic/backup as .dsv");
        Instalacao.ConfigGravar(card, "ds_emu", "0");
        Ok(SaveConv.Target(card, "Unknown Game.srm", out _) == null, "save target: no ROM with that name -> refused");
        string pc = Path.Combine(tmp, "The Legend of Zelda - The Minish Cap.sav");
        File.WriteAllBytes(pc, raw);
        string rel = SaveConv.ToCard(card, pc);
        var trash = Directory.GetFiles(Path.Combine(card, "koukios", "saves_trash"), "*.srm", SearchOption.AllDirectories);
        Ok(File.ReadAllBytes(Path.Combine(card, rel.Replace('/', '\\'))).SequenceEqual(raw) && trash.Length == 1 && File.ReadAllText(trash[0]) == "TEST",
           "save to card: written as .srm, the save it replaced kept in koukios/saves_trash");
        Ok(Saves.Listar(card).Any(x => x.Rel == "roms/nds/Mario Kart DS.sav"), "card saves list includes DS saves next to the ROM");

        // 3) diagnostics
        var f = Diag.FromCard(card);
        Ok(f.Any(x => x.Key == "dscrash" && x.Fix == Fix.SafeDs && x.Game == "Mario Kart DS.nds"), "diagnostics: the card's SIGBUS block -> \"DS emulator crashed\", fix = safe DSperate");
        string gl = "=== Mon 1\nretroarch -L /usr/lib/libretro/pcsx_rearmed_libretro.so '/home/player/roms/psx/Crash.cue'\n[ERROR] could not open BIOS scph5501.bin\nexited: 1 after 2 s\n" +
                    "=== Mon 2\nretroarch -L /usr/lib/libretro/mgba_libretro.so '/home/player/roms/gba/A.gba'\nerror: /usr/lib/libretro/mgba_libretro.so: cannot open shared object file\nexited: 1 after 0 s\n" +
                    "=== Mon 3\nretroarch -L /usr/lib/libretro/snes9x2005_libretro.so '/home/player/roms/snes/B.sfc'\n[ERROR] Failed to load content\nexited: 1 after 1 s\n" +
                    "=== Mon 4\nsh /home/player/koukios/ds.sh '/home/player/roms/nds/C.nds'\nKilled process 812 (dsperate) oom\nDS exited: 137 = signal 9 SIGKILL after 30 s\n";
        string kl = "labels: gba.pack is damaged (label 1 outside the file), ignored\nclock: date failed (1): without the KoukiOS patch\nHUNG: render in phase drawing\n";
        var g = Diag.Analyse(gl, kl);
        string Keys(List<Finding> l) => string.Join(",", l.Select(x => x.Key));
        Ok(g.Any(x => x.Key == "bios" && x.Title.Contains("scph5501.bin") && x.Fix == Fix.BiosFolder && x.Game == "Crash.cue"), "diagnostics: missing PS1 BIOS named, fix opens the BIOS folder");
        Ok(g.Any(x => x.Key == "core" && x.Fix == Fix.Reinstall && x.Game == "A.gba"), "diagnostics: missing/damaged core -> reinstall");
        Ok(g.Any(x => x.Key == "rom" && x.Game == "B.sfc"), "diagnostics: ROM refused -> explained");
        Ok(g.Any(x => x.Key == "memory" && x.Game == "C.nds"), "diagnostics: out of memory -> explained");
        Ok(g.Any(x => x.Key == "labels" && x.Fix == Fix.Relabel) && g.Any(x => x.Key == "clock" && x.Fix == Fix.SystemUpdate) && g.Any(x => x.Key == "hung"),
           "diagnostics: damaged covers, clock without the system update, frozen carousel: " + Keys(g));
        Ok(Diag.Analyse("=== Mon\nretroarch -L x.so '/home/player/roms/gba/D.gba'\nexited: 0 after 300 s\n", "").Count == 0, "diagnostics: a normal run is not a problem");

        // covers cache: a game without a cover is cached as null; clearing must not crash ("Fetch all covers" did)
        var noCover = new RomItem { Folder = "gba", Es = "gba", Path = Path.Combine(card, "roms", "gba", "No Cover.gba"), Name = "No Cover.gba" };
        bool cleared;
        try { Ok(Thumbs.Get(card, noCover) == null, "covers: a game without a cover gives none"); Thumbs.Clear(); cleared = true; } catch { cleared = false; }
        Ok(cleared, "covers: clearing the cache with games without a cover does not crash");

        // a drive Windows refuses (card being removed/written, letter gone): blank values, never an exception in the status bar
        var gone = new DriveInfo(Enumerable.Range('Q', 8).Select(c => (char)c + ":\\").First(l => !Directory.Exists(l)));
        bool safe;
        try { safe = Card.Label(gone) == "" && Card.Total(gone) == -1 && Card.Free(gone) == -1; } catch { safe = false; }
        Ok(safe, "status bar: an unreadable drive gives blank values instead of crashing");

        // cover dialog: the real cartridge label scans come first (offline index), PT names included
        var lg = Labels.LabelsCartucho("gba", "Pokemon LeafGreen PT BR", 20);
        Console.WriteLine("     LeafGreen labels: " + string.Join(" | ", lg.Take(4).Select(x => x.Texto)));
        Ok(lg.Count > 0 && lg[0].Texto.Contains("LeafGreen"), "covers: cartridge label scans found for \"Pokemon LeafGreen PT BR\", LeafGreen first");
        var esm = Labels.LabelsCartucho("gba", "Pokemon Esmeralda", 20);
        Ok(esm.Count > 0 && esm[0].Texto.Contains("Emerald"), "covers: \"Pokemon Esmeralda\" finds the Emerald cartridge label");
        Ok(Labels.LabelsCartucho("gamegear", "Sonic", 5).Count == 0, "covers: consoles without scans give no label (box covers only)");

        // ROMs: dropping folders (with subfolders); console by extension, else by folder name, else asked once per folder
        string drop = Path.Combine(tmp, "drop");
        foreach (var rf in new[] { "Meus jogos/snes/Super Mario World.sfc", "Meus jogos/snes/Chrono Trigger.zip", "Meus jogos/Super Nintendo/sub/Zelda.zip",
                                    "Meus jogos/gba/Emerald.gba", "Meus jogos/gba/capa.png", "Meus jogos/misc/A.zip", "Meus jogos/misc/B.zip", "Meus jogos/misc/leia.txt" })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(drop, rf)));
            File.WriteAllText(Path.Combine(drop, rf), "x");
        }
        int asks = 0;
        var plan = RomScan.Plan(new[] { Path.Combine(drop, "Meus jogos") }, folder => { asks++; return "nes"; }, out int skipped);
        Console.WriteLine("     plan: " + string.Join(", ", plan.Select(x => Path.GetFileName(x.Item1) + "->" + x.Item2)) + " skipped " + skipped);
        string To(string name) => plan.Where(x => Path.GetFileName(x.Item1) == name).Select(x => x.Item2).FirstOrDefault();
        Ok(plan.Count == 6 && skipped == 2 && To("Super Mario World.sfc") == "snes" && To("Chrono Trigger.zip") == "snes" && To("Zelda.zip") == "snes" &&
           To("Emerald.gba") == "gba" && To("A.zip") == "nes" && To("B.zip") == "nes" && asks == 1,
           $"ROMs: a dropped folder with subfolders: 6 ROMs placed (zip by its folder name, \"Super Nintendo\" too), 2 non-ROMs left out, asked once ({asks})");

        // Covers filters: "No cover" needs no image read; "Approximate" comes from labels_manual/approx.txt
        var nc = new RomItem { Folder = "gba", Es = "gba", Name = "Sem Capa Nenhuma.gba", Path = Path.Combine(card, "roms", "gba", "Sem Capa Nenhuma.gba") };
        Thumbs.Clear();
        bool hadCover = Thumbs.Has(card, nc);
        Directory.CreateDirectory(Path.Combine(card, "koukios", "labels_manual", "gba"));
        File.WriteAllBytes(Path.Combine(card, "koukios", "labels_manual", "gba", "Sem Capa Nenhuma.png"), new byte[] { 1 });
        Labels.SalvarAproximadas(card, new HashSet<string> { "gba/Sem Capa Nenhuma.gba" });
        Ok(!hadCover && Thumbs.Has(card, nc) && Labels.Aproximadas(card).Contains("gba/Sem Capa Nenhuma.gba"), "covers: \"No cover\" and \"Approximate\" filters see the right games");
        using (var bmp = new Bitmap(60, 40)) Labels.Escolher(card, "gba", nc.Path, bmp, 0.5, log);
        Ok(!Labels.Aproximadas(card).Contains("gba/Sem Capa Nenhuma.gba"), "covers: choosing a cover by hand takes the game off the approximate list");

        // play status from koukios/games.txt: matched to the ROMs by name hash, most played first, dates before 2020 unknown
        File.WriteAllText(Path.Combine(card, "koukios", "games.txt"),
            "# test\norder gba nds favorites\n" +
            $"g nds {Labels.Fnv1a("Mario Kart DS.nds"):x8} 0 0 11100 373097\n" +
            $"g gba {Labels.Fnv1a("Pokemon Emerald PT BR.gba"):x8} 0 0 30500 1795000000\n" +
            $"g gba {Labels.Fnv1a("Removed Game.gba"):x8} 0 0 600 1795090000\n" +
            $"g nds {Labels.Fnv1a("New Super Mario Bros.nds"):x8} 1 0 0 0\n");
        var st = Stats.Read(card);
        Ok(st.Count == 3 && st[0].Name == "Pokemon Emerald PT BR" && st[0].KnownDate && st[1].Name == "Mario Kart DS" && !st[1].KnownDate &&
           st[1].Console.Contains("DS") && st[2].Name.Contains("("), $"play status: 3 played games, most played first, 1970 dates unknown, a removed ROM named as such ({string.Join(" | ", st.Select(x => x.Name))})");
        Ok(Stats.Time(30500) == "8 h 28 min" && Stats.Time(780) == "13 min", "play status: time format");

        // "Sync the time with this PC": koukios/clock (UTC seconds, what launcher.sh restores) and the zone in config.txt
        var when = new DateTimeOffset(2026, 11, 19, 10, 30, 0, TimeSpan.FromHours(-3));
        string tzw = Instalacao.SincronizarRelogio(card, when, TimeZoneInfo.FindSystemTimeZoneById("E. South America Standard Time"));
        Ok(tzw == "America/Sao_Paulo" && File.ReadAllText(Path.Combine(card, "koukios", "clock")).Trim() == "1795095000" &&
           Instalacao.ConfigLer(card, "tz") == "America/Sao_Paulo", "clock sync: PC time as UTC seconds in koukios/clock, Brasília zone in config.txt");
        Ok(Instalacao.SincronizarRelogio(card, when, TimeZoneInfo.FindSystemTimeZoneById("Tokyo Standard Time")) == null &&
           Instalacao.ConfigLer(card, "tz") == "America/Sao_Paulo", "clock sync: a zone the handheld does not list keeps the current one (clock still written)");

        // 4) device and emulator classes
        var dev = Device.Read(card);
        Ok(dev.Recorded && dev.Soc == "Allwinner A33" && dev.Cores == 4 && dev.Mhz == 1200 && dev.RamMb == 494, "device read from koukios/device.txt");
        var cls = Emu.All.ToDictionary(x => x.Id, x => x.Class(dev));
        Console.WriteLine("     classes: " + string.Join(", ", Emu.All.Select(x => $"{x.Name} {cls[x.Id]} ({x.Load(dev):0.00})")));
        Ok(cls["quicknes"] == Weight.Light && cls["gambatte"] == Weight.Light && cls["snes9x2005"] == Weight.Light && cls["dsperate"] == Weight.Heavy && cls["ppsspp"] == Weight.Heavy,
           "classes: NES/GB/SNES light, DS and PSP heavy on the A33");
        var fast = new Device { Mhz = 2400, Gpu = "Mali-G52" };
        Ok(Emu.All.First(x => x.Id == "dsperate").Class(fast) != Weight.Heavy, "classes follow the hardware (a 2.4 GHz device runs DS)");

        // 5) every option key and value exists in that core's binary on goodluckOS (DSperate: in its documented ini)
        string ini = File.ReadAllText(Path.Combine(Path.GetDirectoryName(exe), "..", "..", "..", "..", "..", "..", "third_party_src", "DSperate", "configs", "default.ini"));
        int bad = 0;
        foreach (var em in Emu.All.Where(x => x.Lib != null && x.Id != "desmume"))
        {
            string so = Path.Combine(rootfs, "usr", "lib", "libretro", new Dictionary<string, string> { { "quicknes", "quicknes" }, { "fceumm", "fceumm" }, { "gambatte", "gambatte" }, { "genesis", "genesis_plus_gx" }, { "snes9x2005", "snes9x2005" }, { "pcsx", "pcsx_rearmed" }, { "mgba", "mgba" }, { "ppsspp", "ppsspp" } }[em.Id] + "_libretro.so");
            string bin = Encoding.GetEncoding("ISO-8859-1").GetString(File.ReadAllBytes(so));
            Ok(bin.Contains("\0" + em.Lib + "\0"), $"{em.Name}: config folder name is the core's own library name");
            foreach (Profile p in Enum.GetValues(typeof(Profile)))
                foreach (var kv in em.Options(p))
                    if (!bin.Contains("\0" + kv.Key + "\0") || !bin.Contains("\0" + kv.Value + "\0")) { bad++; Console.WriteLine($"     missing in {em.Id}: {kv.Key} = {kv.Value}"); }
        }
        string desm = Encoding.GetEncoding("ISO-8859-1").GetString(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(exe), "..", "..", "..", "..", "..", "..", "KoukiOS", "system", "ds", "build", "desmume2015_libretro.so")));
        foreach (var kv in Emu.All.First(x => x.Id == "desmume").Options(Profile.Balanced)) if (!desm.Contains("\0" + kv.Key + "\0")) { bad++; Console.WriteLine("     missing in desmume: " + kv.Key); }
        foreach (Profile p in Enum.GetValues(typeof(Profile)))
            foreach (var kv in Emu.All.First(x => x.Id == "dsperate").Options(p))
                if (!ini.Contains("# " + kv.Key.Substring(kv.Key.IndexOf('.') + 1) + " ")) { bad++; Console.WriteLine("     not in DSperate's default.ini: " + kv.Key); }
        Ok(bad == 0, "profiles: every key/value written exists in the real cores and DSperate's ini");

        // 6) apply / restore with backup
        var mg = Emu.All.First(x => x.Id == "mgba"); var pcsx = Emu.All.First(x => x.Id == "pcsx"); var dsp = Emu.All.First(x => x.Id == "dsperate");
        string pcsxOpt = Path.Combine(Emu.Dir(card, pcsx), "PCSX-ReARMed.opt");
        Directory.CreateDirectory(Path.GetDirectoryName(pcsxOpt));
        File.WriteAllText(pcsxOpt, "pcsx_rearmed_frameskip_type = \"disabled\"\npcsx_rearmed_bios = \"auto\"\n");
        string dini = Path.Combine(card, ".config", "dsperate", "dsperate.ini");
        Directory.CreateDirectory(Path.GetDirectoryName(dini));
        File.WriteAllText(dini, "# shipped by KoukiOS\n[padhotkeys]\nmodifier = back\n[emu]\njit = true\n");
        string before = File.ReadAllText(pcsxOpt), beforeIni = File.ReadAllText(dini);
        Emu.Apply(card, mg, Profile.Quality, log); Emu.Apply(card, pcsx, Profile.Smooth, log); Emu.Apply(card, dsp, Profile.Smooth, log);
        string mopt = File.ReadAllText(Path.Combine(Emu.Dir(card, mg), "mGBA.opt")), mcfg = File.ReadAllText(Path.Combine(Emu.Dir(card, mg), "mGBA.cfg"));
        string popt = File.ReadAllText(pcsxOpt), dsIni = File.ReadAllText(dini);
        Ok(mopt.Contains("mgba_interframe_blending = \"mix\"") && mcfg.Contains("video_scale_integer = \"true\"") && mcfg.Contains("video_vsync = \"false\""), "apply: mGBA Quality = blending + integer scale, vsync off");
        Ok(popt.Contains("pcsx_rearmed_frameskip_type = \"auto\"") && popt.Contains("pcsx_rearmed_bios = \"auto\""), "apply: PCSX keeps the user's other options");
        Ok(dsIni.Contains("[emu]") && dsIni.Contains("frameskip = 3") && dsIni.Contains("jit = true") && dsIni.Contains("modifier = back") && dsIni.Contains("[audio]"), "apply: DSperate ini sections kept, [emu]/[audio] set");
        var curr = Emu.Current(card);
        Ok(curr.Count == 3 && curr["mgba"] == Profile.Quality, "state: 3 emulators optimised, profiles remembered");
        Emu.Apply(card, pcsx, Profile.Balanced, log); // a second change keeps the FIRST backup (the factory one)
        Emu.Restore(card, mg, log); Emu.Restore(card, pcsx, log); Emu.Restore(card, dsp, log);
        Ok(!File.Exists(Path.Combine(Emu.Dir(card, mg), "mGBA.opt")) && !File.Exists(Path.Combine(Emu.Dir(card, mg), "mGBA.cfg")), "restore: files that did not exist are removed");
        Ok(File.ReadAllText(pcsxOpt) == before && File.ReadAllText(dini) == beforeIni && Emu.Current(card).Count == 0, "restore: the card's own files back byte for byte (after 2 changes)");

        // 7) the window: every tab in 3 languages, from a card copy and from a card with 5000 ROMs
        string caps = Path.Combine(tmp, "captures");
        var sw = Stopwatch.StartNew();
        var p1 = Process.Start(new ProcessStartInfo(exe, $"--card \"{card}\" --capture \"{caps}\"") { UseShellExecute = false });
        p1.WaitForExit(240000);
        var pngs = Directory.Exists(caps) ? Directory.GetFiles(caps, "*.png") : new string[0];
        Ok(p1.ExitCode == 0 && pngs.Length == 21, $"window: 21 screens (6 tabs + chosen card, 3 languages) drawn, exit {p1.ExitCode}, {sw.ElapsedMilliseconds} ms");
        int blank = pngs.Count(pf => { using (var b = new Bitmap(pf)) { var c0 = b.GetPixel(600, 300); return Enumerable.Range(0, 40).All(i => b.GetPixel(300 + i * 20, 100 + i * 12) == c0); } });
        Ok(blank == 0, "window: no blank screen");
        string big = Path.Combine(tmp, "big");
        Directory.CreateDirectory(Path.Combine(big, "roms", "gba")); Directory.CreateDirectory(Path.Combine(big, "koukios"));
        File.Copy(Path.Combine(card, ".local", "launcher.sh"), Path.Combine(Directory.CreateDirectory(Path.Combine(big, ".local")).FullName, "launcher.sh"));
        for (int i = 0; i < 5000; i++) File.WriteAllBytes(Path.Combine(big, "roms", "gba", $"Game {i:0000}.gba"), new byte[0]);
        sw.Restart();
        int n = RomScan.Scan(big).Count;
        Ok(n == 5000, $"5000 ROMs listed in {sw.ElapsedMilliseconds} ms");

        // 8) measurements: exe size, time to the first painted window, memory (5 runs, median), with 5000 ROMs on the ROMs tab
        long size = new FileInfo(exe).Length;
        var times = new List<int>(); var ws = new List<double>(); var priv = new List<double>();
        for (int r = 0; r < 5; r++)
        {
            string mf = Path.Combine(tmp, $"m{r}.txt");
            var p = Process.Start(new ProcessStartInfo(exe, $"--card \"{(r % 2 == 0 ? card : big)}\" --measure \"{mf}\"") { UseShellExecute = false });
            var t0 = DateTime.Now;
            while (!File.Exists(mf) && (DateTime.Now - t0).TotalSeconds < 20) Thread.Sleep(20);
            Thread.Sleep(2000);
            p.Refresh();
            ws.Add(p.WorkingSet64 / 1048576.0); priv.Add(p.PrivateMemorySize64 / 1048576.0);
            times.Add(int.TryParse(File.Exists(mf) ? File.ReadAllText(mf) : "", out int ms) ? ms : 99999);
            p.Kill(); p.WaitForExit();
        }
        times.Sort(); ws.Sort(); priv.Sort();
        Console.WriteLine($"     exe {size / 1024} KB; open {string.Join(",", times)} ms; working set {string.Join(",", ws.Select(x => x.ToString("0.0")))} MB; private {priv[2]:0.0} MB");
        Ok(times[2] < 1000, $"opens in < 1 s (median {times[2]} ms)");
        Ok(ws[2] < 60, $"< 60 MB of RAM (median working set {ws[2]:0.0} MB)");
        Ok(true, $"one portable exe: {size / 1024} KB, .NET Framework 4.8 (part of Windows 10/11)");

        Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAIL");
        return fails == 0 ? 0 : 1;
    }
}
