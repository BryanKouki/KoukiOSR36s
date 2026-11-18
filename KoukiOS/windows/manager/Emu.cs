// Emulator profiles for KoukiOS complete, estimated from the device's hardware (koukios/device.txt, written by the carousel).
// Each emulator has a known cost (MHz of one Cortex-A7 core needed for full speed, from public measurements of these
// cores on A7-class handhelds); load = cost / what the device gives. Every core option key and value written here exists
// in that core's binary on goodluckOS (checked by the Manager's tests). Before the first change, the card's own files are
// copied to koukios/manager_backup/<emulator>/ and "Restore" puts them back exactly (or removes ours if there was none).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Kouki.Manager
{
    public class Device
    {
        public string Model = "R36S (GA36-MB)", Soc = "Allwinner A33", Gpu = "Mali-400 MP2", Screen = "640x480@56Hz", System = "";
        public int Cores = 4, Mhz = 1200, RamMb = 494;
        public bool Recorded;

        public static Device Read(string root)
        {
            var d = new Device();
            string f = root == null ? null : Path.Combine(root, "koukios", "device.txt");
            if (f == null || !File.Exists(f)) return d;
            var kv = File.ReadAllLines(f).Where(l => l.Contains('=') && !l.StartsWith("#")).ToDictionary(l => l.Substring(0, l.IndexOf('=')), l => l.Substring(l.IndexOf('=') + 1).Trim());
            string Get(string k, string def) => kv.TryGetValue(k, out var v) && v.Length > 0 && v != "unknown" ? v : def;
            d.Model = Get("model", d.Model); d.Soc = Get("soc", d.Soc); d.Gpu = Get("gpu", d.Gpu); d.Screen = Get("screen", d.Screen); d.System = Get("system", "");
            if (int.TryParse(Get("cpu_cores", ""), out int c) && c > 0) d.Cores = c;
            if (int.TryParse(Get("cpu_max_mhz", ""), out int m) && m > 0) d.Mhz = m;
            if (int.TryParse(Get("ram_mb", ""), out int r) && r > 0) d.RamMb = r;
            d.Recorded = true;
            return d;
        }
        public bool OldGpu => Gpu.Contains("Mali-400") || Gpu.Contains("Mali400") || Gpu.Contains("Lima") || Gpu.Contains("Mali-450");
    }

    public enum Weight { Light, Medium, Heavy }
    public enum Profile { Smooth, Balanced, Quality }

    public class Emulator
    {
        public string Id, Name, Systems, Lib;   // Lib: RetroArch library name (config folder); null = DSperate (its own ini)
        public int Cost;                        // MHz of one A7 core for full speed
        public double Threads = 1;              // how much of a second core it uses
        public bool Gpu3D;                      // needs the GPU (PSP)
        public Func<Profile, Dictionary<string, string>> Options = p => new Dictionary<string, string>();
        public bool IntegerScale;               // the console's picture fits whole multiples of 640x480

        public double Load(Device d) => Cost / (d.Mhz * Math.Min(Threads, d.Cores)) * (Gpu3D && d.OldGpu ? 1.5 : 1);
        public Weight Class(Device d) { double l = Load(d); return l <= 0.6 ? Weight.Light : l <= 0.95 ? Weight.Medium : Weight.Heavy; }
    }

    public static class Emu
    {
        static Dictionary<string, string> D(params string[] kv) { var d = new Dictionary<string, string>(); for (int i = 0; i + 1 < kv.Length; i += 2) d[kv[i]] = kv[i + 1]; return d; }

        public static readonly List<Emulator> All = new List<Emulator>
        {
            new Emulator { Id = "quicknes", Name = "QuickNES", Systems = "NES", Lib = "QuickNES", Cost = 150, IntegerScale = true,
                Options = p => p == Profile.Quality ? D("quicknes_no_sprite_limit", "enabled") : D("quicknes_no_sprite_limit", "disabled") },
            new Emulator { Id = "fceumm", Name = "FCEUmm", Systems = "NES", Lib = "FCEUmm", Cost = 250, IntegerScale = true,
                Options = p => p == Profile.Quality ? D("fceumm_nospritelimit", "enabled", "fceumm_sndlowpass", "enabled") : D("fceumm_nospritelimit", "disabled", "fceumm_sndlowpass", "disabled") },
            new Emulator { Id = "gambatte", Name = "Gambatte", Systems = "Game Boy / Color", Lib = "Gambatte", Cost = 250, IntegerScale = true },
            new Emulator { Id = "genesis", Name = "Genesis Plus GX", Systems = "Mega Drive / Master System / Game Gear / Sega CD", Lib = "Genesis Plus GX", Cost = 600, IntegerScale = true,
                Options = p => p == Profile.Smooth ? D("genesis_plus_gx_frameskip", "auto", "genesis_plus_gx_no_sprite_limit", "disabled", "genesis_plus_gx_audio_filter", "disabled")
                             : p == Profile.Balanced ? D("genesis_plus_gx_frameskip", "auto", "genesis_plus_gx_no_sprite_limit", "disabled", "genesis_plus_gx_audio_filter", "disabled")
                             : D("genesis_plus_gx_frameskip", "disabled", "genesis_plus_gx_no_sprite_limit", "enabled", "genesis_plus_gx_audio_filter", "low-pass") },
            new Emulator { Id = "snes9x2005", Name = "Snes9x 2005", Systems = "Super Nintendo", Lib = "Snes9x 2005", Cost = 650, IntegerScale = true,
                Options = p => p == Profile.Quality ? D("snes9x_2005_frameskip", "disabled", "snes9x_2005_reduce_sprite_flicker", "enabled")
                             : D("snes9x_2005_frameskip", "auto", "snes9x_2005_reduce_sprite_flicker", "disabled") },
            new Emulator { Id = "pcsx", Name = "PCSX-ReARMed", Systems = "PlayStation", Lib = "PCSX-ReARMed", Cost = 750, Threads = 1.3,
                Options = p => p == Profile.Smooth ? D("pcsx_rearmed_frameskip_type", "auto", "pcsx_rearmed_dithering", "disabled", "pcsx_rearmed_spu_thread", "enabled")
                             : p == Profile.Balanced ? D("pcsx_rearmed_frameskip_type", "auto_threshold", "pcsx_rearmed_dithering", "enabled", "pcsx_rearmed_spu_thread", "enabled")
                             : D("pcsx_rearmed_frameskip_type", "disabled", "pcsx_rearmed_dithering", "enabled", "pcsx_rearmed_spu_thread", "enabled") },
            new Emulator { Id = "mgba", Name = "mGBA", Systems = "Game Boy Advance", Lib = "mGBA", Cost = 900, IntegerScale = true,
                Options = p => p == Profile.Smooth ? D("mgba_frameskip", "auto_threshold", "mgba_frameskip_threshold", "33", "mgba_interframe_blending", "OFF", "mgba_audio_low_pass_filter", "disabled")
                             : p == Profile.Balanced ? D("mgba_frameskip", "auto", "mgba_interframe_blending", "OFF", "mgba_audio_low_pass_filter", "disabled")
                             : D("mgba_frameskip", "disabled", "mgba_interframe_blending", "mix", "mgba_audio_low_pass_filter", "enabled") },
            new Emulator { Id = "dsperate", Name = "DSperate", Systems = "Nintendo DS", Lib = null, Cost = 1700, Threads = 1.4,
                Options = p => p == Profile.Smooth ? D("emu.frameskip", "3", "emu.frameskip_mode", "adaptive", "emu.idle_skip", "1", "video.aa", "false", "audio.buffer_size", "120")
                             : p == Profile.Balanced ? D("emu.frameskip", "2", "emu.frameskip_mode", "adaptive", "emu.idle_skip", "1", "video.aa", "false", "audio.buffer_size", "auto")
                             : D("emu.frameskip", "1", "emu.frameskip_mode", "adaptive", "emu.idle_skip", "1", "video.aa", "false", "audio.buffer_size", "auto") },
            new Emulator { Id = "desmume", Name = "DeSmuME 2015", Systems = "Nintendo DS (RetroArch)", Lib = "DeSmuME 2015", Cost = 2400, Threads = 1.3,
                Options = p => D("desmume_internal_resolution", "256x192", "desmume_num_cores", "2", "desmume_advanced_timing", "disabled") },
            new Emulator { Id = "ppsspp", Name = "PPSSPP", Systems = "PSP", Lib = "PPSSPP", Cost = 2600, Threads = 1.3, Gpu3D = true,
                Options = p => p == Profile.Smooth ? D("ppsspp_internal_resolution", "480x272", "ppsspp_frameskip", "2", "ppsspp_frameskiptype", "Number of frames", "ppsspp_texture_filtering", "Nearest", "ppsspp_cpu_core", "JIT")
                             : p == Profile.Balanced ? D("ppsspp_internal_resolution", "480x272", "ppsspp_frameskip", "1", "ppsspp_frameskiptype", "Number of frames", "ppsspp_texture_filtering", "Auto", "ppsspp_cpu_core", "JIT")
                             : D("ppsspp_internal_resolution", "480x272", "ppsspp_frameskip", "Off", "ppsspp_texture_filtering", "Linear", "ppsspp_cpu_core", "JIT") },
        };

        /// <summary>RetroArch per-core override (video/audio). vsync stays off: the panel is 56 Hz, so vsync would hold 60 FPS games at ~55 (8% slower).</summary>
        public static Dictionary<string, string> Overrides(Emulator e, Profile p)
        {
            var d = D("video_vsync", "false", "video_shader_enable", "false", "video_smooth", "false");
            d["video_threaded"] = p == Profile.Quality ? "false" : "true";               // threaded: more FPS headroom, one frame more latency
            d["audio_latency"] = p == Profile.Smooth ? "96" : p == Profile.Balanced ? "64" : "48";
            d["video_scale_integer"] = e.IntegerScale && p == Profile.Quality ? "true" : "false";
            return d;
        }

        public static string Dir(string root, Emulator e) => Path.Combine(root, ".config", "retroarch", "config", e.Lib);
        static string Ini(string root) => Path.Combine(root, ".config", "dsperate", "dsperate.ini");
        static string Backup(string root, Emulator e) => Path.Combine(root, "koukios", "manager_backup", e.Id);
        static string State(string root) => Path.Combine(root, "koukios", "emu_profiles.txt");

        public static IEnumerable<string> Files(string root, Emulator e) =>
            e.Lib == null ? new[] { Ini(root) } : new[] { Path.Combine(Dir(root, e), e.Lib + ".opt"), Path.Combine(Dir(root, e), e.Lib + ".cfg") };

        /// <summary>Emulator id -> profile, for the ones optimised now.</summary>
        public static Dictionary<string, Profile> Current(string root)
        {
            var r = new Dictionary<string, Profile>();
            if (root == null || !File.Exists(State(root))) return r;
            foreach (var l in File.ReadAllLines(State(root)))
            {
                var p = l.Split(' ');
                if (p.Length == 2 && Enum.TryParse(p[1], out Profile pr)) r[p[0]] = pr;
            }
            return r;
        }

        static void SaveState(string root, Dictionary<string, Profile> s) =>
            File.WriteAllText(State(root), "# KoukiOS Manager: emulators optimised (id profile); koukios/manager_backup has the originals\n" +
                                            string.Concat(s.Select(kv => kv.Key + " " + kv.Value + "\n")), new UTF8Encoding(false));

        /// <summary>key = "value" files (.opt, .cfg): sets the given keys, keeps every other line.</summary>
        static void SetKeys(string file, Dictionary<string, string> kv)
        {
            var lines = File.Exists(file) ? File.ReadAllLines(file).ToList() : new List<string>();
            foreach (var p in kv)
            {
                string line = $"{p.Key} = \"{p.Value}\"";
                int i = lines.FindIndex(l => l.Split('=')[0].Trim() == p.Key);
                if (i >= 0) lines[i] = line; else lines.Add(line);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
        }

        /// <summary>INI with sections (DSperate): "section.key" -> value; other sections and keys untouched.</summary>
        static void SetIni(string file, Dictionary<string, string> kv)
        {
            var lines = File.Exists(file) ? File.ReadAllLines(file).ToList() : new List<string>();
            foreach (var p in kv)
            {
                string sec = p.Key.Substring(0, p.Key.IndexOf('.')), key = p.Key.Substring(sec.Length + 1), line = $"{key} = {p.Value}";
                int s = lines.FindIndex(l => l.Trim() == "[" + sec + "]");
                if (s < 0) { lines.Add(""); lines.Add("[" + sec + "]"); lines.Add(line); continue; }
                int end = lines.FindIndex(s + 1, l => l.TrimStart().StartsWith("["));
                if (end < 0) end = lines.Count;
                int k = lines.FindIndex(s + 1, end - s - 1, l => l.Split('=')[0].Trim() == key && !l.TrimStart().StartsWith("#"));
                if (k >= 0) lines[k] = line; else lines.Insert(end, line);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
        }

        public static void Apply(string root, Emulator e, Profile p, Action<string> log)
        {
            if (!Instalacao.Goodluck(root)) throw new InvalidOperationException("KoukiOS complete only");
            var st = Current(root);
            string bk = Backup(root, e);
            if (!st.ContainsKey(e.Id)) // first time: keep the card's own files, and which ones did not exist
            {
                if (Directory.Exists(bk)) Directory.Delete(bk, true);
                Directory.CreateDirectory(bk);
                foreach (var f in Files(root, e))
                    if (File.Exists(f)) File.Copy(f, Path.Combine(bk, Path.GetFileName(f)));
                    else File.WriteAllText(Path.Combine(bk, Path.GetFileName(f) + ".absent"), "");
            }
            if (e.Lib == null) SetIni(Ini(root), e.Options(p));
            else
            {
                SetKeys(Path.Combine(Dir(root, e), e.Lib + ".opt"), e.Options(p));
                SetKeys(Path.Combine(Dir(root, e), e.Lib + ".cfg"), Overrides(e, p));
            }
            st[e.Id] = p;
            SaveState(root, st);
            log($"{e.Name}: {p}");
        }

        public static void Restore(string root, Emulator e, Action<string> log)
        {
            var st = Current(root);
            string bk = Backup(root, e);
            foreach (var f in Files(root, e))
            {
                string b = Path.Combine(bk, Path.GetFileName(f));
                if (File.Exists(b)) File.Copy(b, f, true);
                else if (File.Exists(b + ".absent") && File.Exists(f)) File.Delete(f);
            }
            if (Directory.Exists(bk)) Directory.Delete(bk, true);
            st.Remove(e.Id);
            SaveState(root, st);
            log($"{e.Name}: restored");
        }
    }
}
