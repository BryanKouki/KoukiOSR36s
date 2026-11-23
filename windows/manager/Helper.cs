// KoukiOS Manager: administrator only for the moment of writing a disk. The window stays a normal process; the same exe
// starts elevated as a separate helper (--helper <pipe> ...), does only that job and reports through a named pipe:
//   "P 0.42" progress, "L text" log line, "R value" result, "E text" error. When the helper exits, the job is over.
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Kouki.Manager
{
    public static class Helper
    {
        /// <summary>From the window: runs the helper elevated and relays its progress; returns its result (R line) or throws its error.</summary>
        public static string RunElevated(string args, CancellationToken cancel)
        {
            string name = "KoukiOS-Manager-" + Guid.NewGuid().ToString("N");
            using (var server = new NamedPipeServerStream(name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous))
            {
                Process p;
                try
                {
                    p = Process.Start(new ProcessStartInfo(Application.ExecutablePath, $"--helper {name} {args}") { Verb = "runas", UseShellExecute = true });
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    throw new OperationCanceledException(L.S("Administrator permission was refused: nothing was written.",
                        "A permissão de administrador foi recusada: nada foi gravado.", "Se rechazó el permiso de administrador: no se grabó nada."));
                }
                var wait = server.BeginWaitForConnection(null, null);
                while (!wait.AsyncWaitHandle.WaitOne(200))
                    if (p.HasExited) throw new Exception(L.S("The helper closed before starting.", "O ajudante fechou antes de começar.", "El ayudante se cerró antes de empezar."));
                server.EndWaitForConnection(wait);
                string result = null, error = null;
                using (var r = new StreamReader(server, Encoding.UTF8))
                    for (string l; (l = r.ReadLine()) != null;)
                    {
                        if (l.Length < 2) continue;
                        string v = l.Substring(2);
                        switch (l[0])
                        {
                            case 'P': if (double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f)) Jobs.SetProgress(f); break;
                            case 'L': Jobs.Log(v); break;
                            case 'R': result = v; break;
                            case 'E': error = v; break;
                        }
                    }
                p.WaitForExit();
                if (error != null) throw new Exception(error);
                return result;
            }
        }

        /// <summary>The elevated side (Program.Main with --helper). Only these jobs exist: write a card, patch a card's system.</summary>
        public static int Run(string[] a)
        {
            using (var pipe = new NamedPipeClientStream(".", a[1], PipeDirection.Out))
            {
                pipe.Connect(10000);
                var w = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true };
                object lk = new object();
                void Send(char k, string s) { lock (lk) w.WriteLine(k + " " + (s ?? "").Replace('\n', ' ').Replace('\r', ' ')); }
                try
                {
                    if (a[2] == "--write") Write(a[3], int.Parse(a[4]), a[5], a[6] == "1", a[7] == "1", s => Send('L', s), f => Send('P', f.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)), out string letter, r => Send('R', r));
                    else if (a[2] == "--system") Cartao.AtualizarSistema(a[3], s => Send('L', s));
                    else throw new ArgumentException("job?");
                    return 0;
                }
                catch (Exception ex) { Send('E', ex.Message); return 1; }
            }
        }

        /// <summary>Card types: original = factory image only; hybrid = factory image + KoukiOS on ROMS; full = goodluckOS image -> KoukiOS.</summary>
        static void Write(string image, int disk, string mode, bool cat, bool factoryRoms, Action<string> log, Action<double> progress, out string letter, Action<string> result)
        {
            var d = Cartao.ListarCartoes().FirstOrDefault(x => x.Numero == disk) ?? throw new Exception("disk " + disk + "?");
            var plan = Cartao.Planejar(image, d);
            if ((mode == "full") != plan.Goodluck)
                throw new Exception(mode == "full" ? "This is not the goodluckOS image." : "This is the goodluckOS image, not the factory one.");
            if (cat && plan.Bootlogo != null)
                using (var m = new MemoryStream())
                {
                    Instalacao.Recurso("bootlogo.bmp").CopyTo(m);
                    if (m.Length == Cartao.TAM_BOOTLOGO) plan.NovoBootlogo = m.ToArray();
                }
            // said either way: a boot picture left as it was must not look like a success
            if (cat) log(plan.NovoBootlogo != null ? "Boot screen: the KoukiOS cat replaces bootlogo.bmp (checked with the rest of the system)."
                                                  : "Boot screen NOT changed: this image has no bootlogo.bmp of the expected size (640x480, 921,654 bytes) in its boot partition.");
            var tk = CancellationToken.None;
            letter = Cartao.Gravar(plan, log, progress, tk);
            progress(0);
            Cartao.CopiarEstrutura(plan.Imagem, letter, factoryRoms, log, progress, tk); // folders, BIOS, gamelists; the HOME on goodluckOS
            if (mode != "original") Instalacao.Instalar(letter, log);
            progress(1);
            result(letter);
        }
    }
}
