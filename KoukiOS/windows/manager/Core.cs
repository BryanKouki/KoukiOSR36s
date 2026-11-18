// KoukiOS Manager: language, settings, the connected card and the background job runner.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Kouki.Manager
{
    /// <summary>Every text exists in the three languages at the place it is used: S(en, pt-BR, es). Switching is a repaint.</summary>
    public static class L
    {
        public static int Cur = 1;
        public static readonly string[] Names = { "English", "Português (Brasil)", "Español" }, Codes = { "en", "pt-BR", "es" };
        public static event Action Changed;
        public static string S(string en, string pt, string es) => Cur == 0 ? en : Cur == 1 ? pt : es;
        public static void Set(int i) { Cur = Math.Max(0, Math.Min(2, i)); Prefs.Save("lang", Codes[Cur]); Changed?.Invoke(); }
        public static void Init()
        {
            string p = Prefs.Get("lang");
            int i = Array.IndexOf(Codes, p);
            if (i < 0) { string c = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName; i = c == "pt" ? 1 : c == "es" ? 2 : 0; }
            Cur = i;
        }
    }

    /// <summary>The Manager's own preferences: %LOCALAPPDATA%\KoukiOS\manager.ini (language, PC saves folder, last image).</summary>
    public static class Prefs
    {
        static readonly string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KoukiOS", "manager.ini");
        static Dictionary<string, string> v;
        static void Load()
        {
            if (v != null) return;
            v = new Dictionary<string, string>();
            try { foreach (var l in File.ReadAllLines(file)) { int i = l.IndexOf('='); if (i > 0) v[l.Substring(0, i)] = l.Substring(i + 1); } } catch { }
        }
        public static string Get(string k, string def = null) { Load(); return v.TryGetValue(k, out var s) ? s : def; }
        public static void Save(string k, string val)
        {
            Load(); v[k] = val;
            try { Directory.CreateDirectory(Path.GetDirectoryName(file)); File.WriteAllLines(file, v.Select(kv => kv.Key + "=" + kv.Value)); } catch { }
        }
    }

    /// <summary>The card plugged in (its ROMS / HOME partition, seen by Windows); updated on WM_DEVICECHANGE and every 3 s.</summary>
    public static class Card
    {
        public static List<DriveInfo> Drives = new List<DriveInfo>();
        public static DriveInfo Drive;
        public static event Action Changed;
        static string sig = "";
        public static string Override; // --card <folder>: a card copied to the PC (tests, screenshots)
        public static string Root => Override ?? Drive?.RootDirectory.FullName;
        public static bool Present => Override != null || Drive != null;
        public static bool Full => Present && Instalacao.Goodluck(Root);     // KoukiOS complete (goodluckOS HOME)
        public static bool HasKouki => Present && File.Exists(Path.Combine(Root, "koukios", "kouki"));

        public static void Refresh(bool force = false)
        {
            if (Override != null) { if (force) Changed?.Invoke(); return; }
            List<DriveInfo> list;
            try { list = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Removable && d.IsReady).ToList(); }
            catch { list = new List<DriveInfo>(); }
            string s = string.Join("|", list.Select(d => d.Name + d.VolumeLabel + d.TotalSize));
            if (s == sig && !force) return;
            sig = s;
            string before = Drive?.Name;
            Drives = list;
            Drive = list.FirstOrDefault(d => d.Name == before)
                 ?? list.FirstOrDefault(d => Directory.Exists(Path.Combine(d.Name, "koukios")) || Directory.Exists(Path.Combine(d.Name, "roms")) ||
                                             d.VolumeLabel.ToUpperInvariant().Contains("ROMS") || d.VolumeLabel.ToUpperInvariant().Contains("KOUKI"))
                 ?? list.FirstOrDefault();
            Changed?.Invoke();
        }

        public static void Choose(DriveInfo d) { Drive = d; Changed?.Invoke(); }
    }

    /// <summary>One background job at a time: the window never freezes; progress and the last message go to the status bar.</summary>
    public static class Jobs
    {
        public static bool Busy;
        public static string Title = "", Message = "";
        public static double Progress = -1;
        public static readonly List<string> History = new List<string>();
        public static event Action Changed;
        public static CancellationTokenSource Cancel;
        public static Control Ui;

        public static void Log(string s)
        {
            if (Ui != null && Ui.InvokeRequired) { Ui.BeginInvoke(new Action(() => Log(s))); return; }
            Message = s;
            History.Add($"[{DateTime.Now:HH:mm:ss}] {s}");
            if (History.Count > 500) History.RemoveAt(0);
            Changed?.Invoke();
        }

        public static void SetProgress(double f)
        {
            if (Ui != null && Ui.InvokeRequired) { Ui.BeginInvoke(new Action(() => SetProgress(f))); return; }
            Progress = f; Changed?.Invoke();
        }

        /// <summary>Runs work off the UI thread; errors become a message box, never a crash. Returns false if it failed or was cancelled.</summary>
        public static async Task<bool> Run(string title, Action<CancellationToken> work)
        {
            if (Busy) return false;
            Busy = true; Title = title; Progress = 0; Cancel = new CancellationTokenSource();
            Log("== " + title);
            bool ok = false;
            try { var tk = Cancel.Token; await Task.Run(() => work(tk)); ok = true; }
            catch (OperationCanceledException) { Log(L.S("Cancelled.", "Cancelado.", "Cancelado.")); }
            catch (Exception ex) { Log(L.S("ERROR: ", "ERRO: ", "ERROR: ") + ex.Message); Dlg.Error(Ui, title, ex.Message); }
            finally { Busy = false; Progress = -1; Card.Refresh(true); Changed?.Invoke(); }
            return ok;
        }
    }
}
