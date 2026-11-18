// Diagnostics: reads koukios/game.log (one block per game run, "=== date ...") and koukios/koukios.log from the card and
// turns what went wrong into plain words, each with the action that fixes it (when there is one we can do from the PC).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Kouki.Manager
{
    public enum Fix { None, SafeDs, Reinstall, Relabel, SystemUpdate, TurnOn, BiosFolder, OpenLog }

    public class Finding
    {
        public string Key, Title, Text, Game, When;
        public Fix Fix;
        public bool Severe = true;
    }

    public static class Diag
    {
        static readonly Regex Bios = new Regex(@"(scph\w*\.bin|psxonpsp\w*\.bin|gba_bios\.bin|gb_bios\.bin|gbc_bios\.bin|bios[79]\.bin|firmware\.bin|bios_CD_[UEJ]\.bin|syscard\d\.pce|disksys\.rom|neogeo\.zip)", RegexOptions.IgnoreCase);
        static readonly Regex Missing = new Regex(@"not found|missing|could not|couldn'?t|failed|no such|unable", RegexOptions.IgnoreCase);

        static string GameOf(string block)
        {
            var rom = Regex.Match(block, @"[\\/]roms[\\/][^/\\\n]+[\\/]([^/\\\n'""]+?\.[A-Za-z0-9]{2,4})['""\s]");
            return rom.Success ? rom.Groups[1].Value : null;
        }

        public static List<Finding> Analyse(string gameLog, string kouLog)
        {
            var r = new List<Finding>();
            void Add(string key, string title, string text, Fix fix, string game, string when, bool severe = true)
            {
                if (r.Any(x => x.Key == key && x.Game == game)) return; // the same cause for the same game once (the newest)
                r.Add(new Finding { Key = key, Title = title, Text = text, Fix = fix, Game = game, When = when, Severe = severe });
            }
            if (!string.IsNullOrEmpty(gameLog))
            {
                var blocks = Regex.Split(gameLog, @"(?m)^(?====)").Where(b => b.StartsWith("===")).Reverse().Take(40);
                foreach (var b in blocks)
                {
                    string when = Regex.Match(b, @"^=== ([^\n]*?)(?: DS:|\n|$)").Groups[1].Value.Trim(), game = GameOf(b) ?? "?";
                    var bios = b.Split('\n').Where(l => Missing.IsMatch(l)).Select(l => Bios.Match(l)).FirstOrDefault(m => m.Success);
                    if (b.Contains("cannot open shared object file") || b.Contains("Failed to open libretro core") || Regex.IsMatch(b, @"Exec format error|ELF.*corrupt|bad ELF"))
                        Add("core", L.S($"\"{game}\" did not start: its emulator is missing or damaged", $"\"{game}\" não abriu: o emulador dele está faltando ou corrompido", $"\"{game}\" no se abrió: falta su emulador o está dañado"),
                            L.S("The system tried to open the game, but the file that runs this console (the \"core\") could not be loaded. Reinstalling KoukiOS puts its own emulators back.",
                                "O sistema tentou abrir o jogo, mas o arquivo que roda esse console (o \"núcleo\") não pôde ser carregado. Reinstalar o KoukiOS coloca os emuladores dele de volta.",
                                "El sistema intentó abrir el juego, pero no se pudo cargar el archivo que ejecuta esa consola (el \"núcleo\"). Reinstalar KoukiOS repone sus emuladores."), Fix.Reinstall, game, when);
                    else if (bios != null)
                        Add("bios", L.S($"BIOS missing for \"{game}\": {bios.Value}", $"Falta a BIOS de \"{game}\": {bios.Value}", $"Falta la BIOS de \"{game}\": {bios.Value}"),
                            L.S($"This console needs the file {bios.Value} from the original hardware. It cannot be downloaded legally: copy your own dump into the BIOS folder (the button opens it), with exactly this name.",
                                $"Esse console precisa do arquivo {bios.Value}, do aparelho original. Ele não pode ser baixado legalmente: copie o seu próprio para a pasta de BIOS (o botão abre), com exatamente esse nome.",
                                $"Esta consola necesita el archivo {bios.Value} del aparato original. No se puede descargar legalmente: copia el tuyo en la carpeta de BIOS (el botón la abre), con ese nombre exacto."), Fix.BiosFolder, game, when);
                    else if (Regex.IsMatch(b, @"DS exited: \d+ = signal \d+ SIG(BUS|SEGV|ILL)"))
                        Add("dscrash", L.S($"The DS emulator crashed in \"{game}\"", $"O emulador de DS travou em \"{game}\"", $"El emulador de DS se colgó en \"{game}\""),
                            L.S("DSperate (fast) stopped with a memory error. The safe build is slower but avoids it; switch with one click (or in the handheld: Settings > System > DS emulator).",
                                "O DSperate (rápido) parou com um erro de memória. A versão segura é mais lenta, mas evita isso; troque com um clique (ou no aparelho: Ajustes > Sistema > Emulador de DS).",
                                "DSperate (rápido) se detuvo con un error de memoria. La versión segura es más lenta pero lo evita; cámbiala con un clic (o en la consola: Ajustes > Sistema > Emulador de DS)."), Fix.SafeDs, game, when);
                    else if (Regex.IsMatch(b, @"oom|Out of memory|Killed process|signal 9 SIGKILL", RegexOptions.IgnoreCase))
                        Add("memory", L.S($"\"{game}\" ran out of memory", $"\"{game}\" ficou sem memória", $"\"{game}\" se quedó sin memoria"),
                            L.S("The handheld has about 500 MB. Try the Smooth profile for this emulator (Settings tab) or a smaller version of the game (not the compressed one).",
                                "O aparelho tem cerca de 500 MB. Use o perfil Fluido para esse emulador (aba Ajustes) ou uma versão menor do jogo (sem compressão).",
                                "La consola tiene unos 500 MB. Usa el perfil Fluido para ese emulador (pestaña Ajustes) o una versión más pequeña del juego (sin comprimir)."), Fix.None, game, when);
                    else if (Regex.IsMatch(b, @"Failed to load content|Could not read content|failed to load ROM|Invalid ROM|unsupported|bad checksum", RegexOptions.IgnoreCase))
                        Add("rom", L.S($"\"{game}\" could not be read", $"\"{game}\" não pôde ser lido", $"\"{game}\" no se pudo leer"),
                            L.S("The emulator opened but the game file was refused: it may be damaged, incomplete, or for another console (check the folder). A zip with several files also fails.",
                                "O emulador abriu, mas recusou o arquivo do jogo: ele pode estar corrompido, incompleto ou ser de outro console (confira a pasta). Um zip com vários arquivos também falha.",
                                "El emulador se abrió pero rechazó el archivo: puede estar dañado, incompleto o ser de otra consola (revisa la carpeta). Un zip con varios archivos también falla."), Fix.None, game, when);
                    else if (Regex.IsMatch(b, @"exited: 127\b|not found\s*$", RegexOptions.Multiline))
                        Add("missing", L.S($"\"{game}\": the emulator program was not found", $"\"{game}\": o programa do emulador não foi encontrado", $"\"{game}\": no se encontró el programa del emulador"),
                            L.S("The command to run this console points to a program that is not on the card. Reinstalling KoukiOS fixes the ones KoukiOS brings.",
                                "O comando desse console aponta para um programa que não está no cartão. Reinstalar o KoukiOS resolve os que o KoukiOS traz.",
                                "El comando de esta consola apunta a un programa que no está en la tarjeta. Reinstalar KoukiOS repone los que trae KoukiOS."), Fix.Reinstall, game, when);
                }
            }
            if (!string.IsNullOrEmpty(kouLog))
            {
                var lines = kouLog.Split('\n').Reverse().Take(4000).ToList();
                if (lines.Any(l => l.Contains("HUNG:")))
                    Add("hung", L.S("The carousel froze and was restarted", "O carrossel travou e foi reiniciado", "El carrusel se colgó y se reinició"),
                        L.S("KoukiOS noticed the screen stopped and reopened by itself. If it repeats, set Settings > Display > Log to Complete on the handheld and send koukios.log.",
                            "O KoukiOS percebeu que a tela parou e reabriu sozinho. Se repetir, ponha Ajustes > Tela > Log em Completo no aparelho e envie o koukios.log.",
                            "KoukiOS notó que la pantalla se detuvo y se reabrió solo. Si se repite, pon Ajustes > Pantalla > Registro en Completo y envía koukios.log."), Fix.OpenLog, null, null, false);
                if (lines.Any(l => l.Contains("labels:") && l.Contains("damaged")))
                    Add("labels", L.S("A covers file is damaged", "Um arquivo de capas está corrompido", "Un archivo de carátulas está dañado"),
                        L.S("The card was probably removed while covers were being written. Rebuilding them takes a few seconds.",
                            "O cartão provavelmente foi tirado enquanto as capas eram gravadas. Refazer leva alguns segundos.",
                            "Probablemente la tarjeta se quitó mientras se grababan las carátulas. Rehacerlas tarda unos segundos."), Fix.Relabel, null, null);
                if (lines.Any(l => l.Contains("clock: date failed")))
                    Add("clock", L.S("The clock cannot be set", "O relógio não pode ser acertado", "El reloj no se puede ajustar"),
                        L.S("The card's system does not have the KoukiOS update that allows setting the time. \"Update the card's system\" adds it without erasing anything.",
                            "O sistema do cartão não tem a atualização do KoukiOS que permite acertar a hora. \"Atualizar o sistema do cartão\" coloca, sem apagar nada.",
                            "El sistema de la tarjeta no tiene la actualización de KoukiOS que permite ajustar la hora. \"Actualizar el sistema\" la añade sin borrar nada."), Fix.SystemUpdate, null, null);
                if (lines.Take(30).Any(l => l.Contains("no executable") && l.Contains("DISABLED")))
                    Add("off", L.S("KoukiOS did not open at the last power-on", "O KoukiOS não abriu no último boot", "KoukiOS no se abrió en el último arranque"),
                        L.S("It is switched off (DISABLED file) or its program is missing. Turning it on (or reinstalling) brings it back at the next power-on.",
                            "Ele está desligado (arquivo DISABLED) ou o programa está faltando. Ligar (ou reinstalar) traz de volta no próximo boot.",
                            "Está desactivado (archivo DISABLED) o falta su programa. Activarlo (o reinstalar) lo devuelve en el próximo arranque."), Fix.TurnOn, null, null);
            }
            return r;
        }

        public static List<Finding> FromCard(string root)
        {
            string Read(string f) { try { var p = Path.Combine(root, "koukios", f); return File.Exists(p) ? File.ReadAllText(p) : ""; } catch { return ""; } }
            return root == null ? new List<Finding>() : Analyse(Read("game.log"), Read("koukios.log"));
        }
    }
}
