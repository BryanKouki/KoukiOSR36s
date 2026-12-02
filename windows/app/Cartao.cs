// Gravação do cartão a partir da imagem de fábrica e cópia da estrutura de fábrica.
// Port de gravar-fabrica.ps1 e copiar-config-original.ps1 (PROG), com as mesmas verificações.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Kouki
{
    public class Disco
    {
        public int Numero;
        public string Nome;
        public long Tamanho;
        public string Barramento;
        public bool SomenteLeitura;
        public override string ToString() =>
            $"Disco {Numero}: {Nome} — {Tamanho / 1e9:0.0} GB ({Barramento})" + (SomenteLeitura ? "  [SOMENTE LEITURA]" : "");
    }

    public class EntradaMbr
    {
        public int Idx, Tipo;
        public long Inicio, Setores;
    }

    /// <summary>O que a imagem tem e o que será gravado.</summary>
    public class PlanoGravacao
    {
        public string Imagem;
        public Disco Destino;
        public List<EntradaMbr> Entradas = new List<EntradaMbr>();
        public EntradaMbr Roms;
        public long BytesSistema;
        public long NovoTamanhoRoms;
        public bool RomsLimitadaA32GB;
        public string Rotulo = "ROMS";
        public List<(int idx, long setores, string desc)> Ajustes = new List<(int, long, string)>();
        public bool Goodluck;                       // imagem do goodluckOS (p1 ext4 + HOME FAT32)
        public List<(long ofs, int len)> Bootlogo;  // bytes do bootlogo.bmp na imagem (null: não achou)
        public byte[] NovoBootlogo;                 // se definido, grava este no lugar do bootlogo da imagem
        public List<(long ofs, byte[] novo)> Marca; // goodluckOS -> KoukiOS (nome, logos, USB); null: não confere
        public string MarcaMotivo;
    }

    public static class Cartao
    {
        const long SETOR = 512;
        const long MAX_FAT32 = 32L * 1024 * 1024 * 1024 / SETOR; // Format-Volume não cria FAT32 acima de 32 GB

        // ---------- discos removíveis (Get-Disk) ----------
        public static List<Disco> ListarCartoes()
        {
            var l = new List<Disco>();
            var bus = new Dictionary<int, string> { { 7, "USB" }, { 12, "SD" }, { 13, "MMC" } };
            using (var q = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage",
                       "SELECT Number, FriendlyName, Size, BusType, IsSystem, IsBoot, IsReadOnly FROM MSFT_Disk"))
                foreach (ManagementObject d in q.Get())
                {
                    int b = Convert.ToInt32(d["BusType"]);
                    if (!bus.ContainsKey(b) || (bool)d["IsSystem"] || (bool)d["IsBoot"]) continue;
                    l.Add(new Disco
                    {
                        Numero = Convert.ToInt32(d["Number"]),
                        Nome = (string)d["FriendlyName"],
                        Tamanho = Convert.ToInt64(d["Size"]),
                        Barramento = bus[b],
                        SomenteLeitura = d["IsReadOnly"] is bool ro && ro,
                    });
                }
            l.Sort((a, b) => a.Numero.CompareTo(b.Numero));
            return l;
        }

        // ---------- leitura e validação da imagem ----------
        static int LerTudo(Stream s, byte[] b, int n)
        {
            int got = 0;
            while (got < n) { int r = s.Read(b, got, n - got); if (r <= 0) break; got += r; }
            return got;
        }

        public static PlanoGravacao Planejar(string imagem, Disco destino)
        {
            var p = new PlanoGravacao { Imagem = imagem, Destino = destino };
            using (var src = new FileStream(imagem, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                var mbr = new byte[512];
                LerTudo(src, mbr, 512);
                string sig = $"{mbr[510]:X2}{mbr[511]:X2}";
                if (sig != "C35A" && sig != "55AA")
                    throw new Exception($"Assinatura inesperada ({sig}): não parece o MBR da imagem de fábrica. Nada foi alterado.");
                for (int i = 0; i < 4; i++)
                {
                    int o = 446 + 16 * i;
                    if (mbr[o + 4] == 0) continue;
                    p.Entradas.Add(new EntradaMbr
                    {
                        Idx = i,
                        Tipo = mbr[o + 4],
                        Inicio = BitConverter.ToUInt32(mbr, o + 8),
                        Setores = BitConverter.ToUInt32(mbr, o + 12),
                    });
                }
                if (p.Entradas.Count == 0) throw new Exception("A imagem não tem partições.");
                p.Entradas.Sort((a, b) => a.Inicio.CompareTo(b.Inicio));
                p.Roms = p.Entradas[p.Entradas.Count - 1];
                if (p.Roms.Tipo != 0x0B && p.Roms.Tipo != 0x0C)
                    throw new Exception($"A última partição não é FAT32 (tipo 0x{p.Roms.Tipo:X2}). Nada foi alterado.");
                var estendidas = new List<EntradaMbr>();
                foreach (var e in p.Entradas)
                {
                    if (e == p.Roms) continue;
                    if (e.Tipo == 0x05 || e.Tipo == 0x0F || e.Tipo == 0x85)
                    {
                        if (e.Inicio >= p.Roms.Inicio) throw new Exception("A partição estendida começa depois da de ROMs: layout diferente do esperado.");
                        estendidas.Add(e);
                    }
                    else if (e.Inicio + e.Setores > p.Roms.Inicio)
                        throw new Exception($"A entrada {e.Idx + 1} termina depois do início da de ROMs: layout diferente do esperado.");
                }
                p.BytesSistema = p.Roms.Inicio * SETOR;

                var bs = new byte[512];
                src.Seek(p.Roms.Inicio * SETOR, SeekOrigin.Begin);
                LerTudo(src, bs, 512);
                if (Encoding.ASCII.GetString(bs, 82, 5) == "FAT32")
                {
                    string r = Encoding.ASCII.GetString(bs, 71, 11).Trim(' ', '\0');
                    if (r.Length > 0 && r != "NO NAME") p.Rotulo = r;
                }

                p.Goodluck = p.Rotulo == "HOME" && p.Entradas[0].Tipo == 0x83;
                if (p.Goodluck)
                {
                    p.Rotulo = "KOUKIOS"; // nome da partição HOME no Windows (o goodluckOS monta pelo dispositivo, não pelo nome)
                    p.Marca = LerMarca(src, p.BytesSistema, out p.MarcaMotivo);
                }
                p.Bootlogo = AcharBootlogo(src);
                if (p.Bootlogo != null && p.Bootlogo.Exists(e => e.ofs + e.len > p.BytesSistema)) p.Bootlogo = null;

                long setoresDisco = destino.Tamanho / SETOR;
                long fim = setoresDisco / 2048 * 2048;
                p.NovoTamanhoRoms = fim - p.Roms.Inicio;
                if (p.NovoTamanhoRoms < 256L * 1024 * 1024 / SETOR)
                    throw new Exception("O cartão é pequeno demais: sobrariam menos de 256 MB para ROMs.");
                if (p.NovoTamanhoRoms > MAX_FAT32) { p.NovoTamanhoRoms = MAX_FAT32; p.RomsLimitadaA32GB = true; }
                p.Ajustes.Add((p.Roms.Idx, p.NovoTamanhoRoms, "ROMs"));
                foreach (var e in estendidas)
                    if (e.Inicio + e.Setores > fim) p.Ajustes.Add((e.Idx, fim - e.Inicio, "estendida encurtada"));
            }
            // a imagem não pode estar dentro do próprio cartão de destino
            string letraImg = Path.GetPathRoot(Path.GetFullPath(imagem)).Substring(0, 1).ToUpperInvariant();
            foreach (var l in LetrasDoDisco(destino.Numero))
                if (l == letraImg) throw new Exception($"A imagem está dentro do cartão de destino ({l}:). Cancelado.");
            return p;
        }

        // ---------- imagem de abertura (U-Boot) ----------
        const long SETOR_VOLUMN = 73728; // FAT16 "Volumn" com bootlogo.bmp; mesma posição na imagem de fábrica e no goodluckOS
        public const int TAM_BOOTLOGO = 921654; // BMP 640x480 24 bits

        /// <summary>Trechos (offset na imagem, tamanho) do BOOTLOGO.BMP da raiz da FAT16 "Volumn", ou null.</summary>
        public static List<(long ofs, int len)> AcharBootlogo(Stream img)
        {
            long b = SETOR_VOLUMN * SETOR;
            if (img.Length < b + 512) return null;
            var bs = new byte[512];
            img.Seek(b, SeekOrigin.Begin);
            if (LerTudo(img, bs, 512) != 512 || Encoding.ASCII.GetString(bs, 54, 5) != "FAT16") return null;
            int bps = BitConverter.ToUInt16(bs, 11), spc = bs[13], rsv = BitConverter.ToUInt16(bs, 14), nfats = bs[16];
            int raizEnt = BitConverter.ToUInt16(bs, 17), fatSet = BitConverter.ToUInt16(bs, 22);
            if (bps != 512 || spc == 0 || nfats == 0) return null;
            long fat = b + (long)rsv * bps, raiz = fat + (long)nfats * fatSet * bps, dados = raiz + ((raizEnt * 32 + bps - 1) / bps) * (long)bps;
            var dir = new byte[raizEnt * 32];
            img.Seek(raiz, SeekOrigin.Begin);
            LerTudo(img, dir, dir.Length);
            for (int i = 0; i < raizEnt; i++)
            {
                int o = i * 32;
                if (dir[o] == 0) break;
                if (dir[o] == 0xE5 || dir[o + 11] == 0x0F || Encoding.ASCII.GetString(dir, o, 11) != "BOOTLOGOBMP") continue;
                int cl = BitConverter.ToUInt16(dir, o + 26);
                if (BitConverter.ToUInt32(dir, o + 28) != TAM_BOOTLOGO) return null; // formato diferente: não mexe
                var trechos = new List<(long, int)>();
                int resta = TAM_BOOTLOGO, tamCl = spc * bps;
                var e = new byte[2];
                while (resta > 0)
                {
                    if (cl < 2 || cl >= 0xFFF0) return null;
                    int n = Math.Min(resta, tamCl);
                    trechos.Add((dados + (long)(cl - 2) * tamCl, n));
                    resta -= n;
                    img.Seek(fat + 2L * cl, SeekOrigin.Begin);
                    LerTudo(img, e, 2);
                    cl = BitConverter.ToUInt16(e, 0);
                }
                return trechos;
            }
            return null;
        }

        /// <summary>Remendo de marca (sistema/tools/brand_koukios.py): cada trecho só vale se o SHA-256 do original conferir.</summary>
        static List<(long, byte[])> LerMarca(Stream img, long limite, out string motivo)
        {
            motivo = null;
            var lista = new List<(long, byte[])>();
            using (var r = new BinaryReader(Instalacao.Recurso("brand.bin")))
            using (var sha = SHA256.Create())
            {
                if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "KMRC" || r.ReadUInt32() != 1) { motivo = "remendo inválido"; return null; }
                uint n = r.ReadUInt32();
                for (uint i = 0; i < n; i++)
                {
                    long ofs = (long)r.ReadUInt64();
                    int tam = (int)r.ReadUInt32();
                    byte[] h = r.ReadBytes(32), novo = r.ReadBytes(tam);
                    var orig = new byte[tam];
                    img.Seek(ofs, SeekOrigin.Begin);
                    if (ofs + tam > limite || LerTudo(img, orig, tam) != tam || !sha.ComputeHash(orig).SequenceEqual(h))
                    {
                        motivo = "esta imagem do goodluckOS é de outra versão (o remendo foi feito para a Rhododendron)";
                        return null;
                    }
                    lista.Add((ofs, novo));
                }
            }
            return lista;
        }

        /// <summary>
        /// Applies the KoukiOS system patch (brand.bin) to a full-KoukiOS card that is already written, without erasing
        /// anything: each chunk is written only if the card still has the ORIGINAL bytes (SHA-256) and skipped if it already
        /// has ours. Anything else (another system or version) and nothing is written. Needs administrator.
        /// </summary>
        public static void AtualizarSistema(string letra, Action<string> log)
        {
            if (!EhAdmin()) throw new UnauthorizedAccessException("Precisa de administrador.");
            string num = PowerShell($"(Get-Partition -DriveLetter {letra[0]}).DiskNumber").Trim();
            if (!int.TryParse(num, out int n)) throw new IOException("Não achei o disco do cartão " + letra);
            bool completo = Instalacao.Goodluck(letra.Substring(0, 2) + "\\"), marca = false, gato;
            using (var leitura = AbrirDisco(n, false))
            {
                if (completo) // the system patch is goodluckOS's; the factory system + KoukiOS only gets the cat
                {
                    marca = ConferirMarca(leitura, out int ja0).Count > 0;
                    if (!marca) log($"Sistema do cartão já atualizado ({ja0} trechos).");
                }
                gato = GatoFalta(leitura, out _, out _);
                if (!gato) log("O gato do KoukiOS já está na tela de abertura.");
            }
            if (!marca && !gato) return;
            using (var d = AbrirDisco(n, true))
            {
                if (marca) AplicarMarca(d, log);
                if (gato) AplicarGato(d, Path.Combine(letra.Substring(0, 2) + "\\", "koukios", "original", "bootlogo.bmp"), log);
            }
        }

        /// <summary>Is the boot picture (bootlogo.bmp in the FAT16 "Volumn") there and not the KoukiOS cat yet?</summary>
        public static bool GatoFalta(Stream d, out List<(long ofs, int len)> trechos, out byte[] atual)
        {
            trechos = AcharBootlogo(new LeituraAlinhada(d));
            atual = null;
            if (trechos == null) return false; // no bootlogo.bmp of the expected size: nothing to do
            atual = new byte[TAM_BOOTLOGO];
            int i = 0;
            foreach (var (ofs, len) in trechos) { Array.Copy(LerAlinhado(d, ofs, len), 0, atual, i, len); i += len; }
            return !atual.SequenceEqual(Gato());
        }

        static byte[] Gato() { using (var m = new MemoryStream()) { Instalacao.Recurso("bootlogo.bmp").CopyTo(m); return m.ToArray(); } }

        /// <summary>Puts the KoukiOS cat in the card's boot picture, in place; the picture it replaces is saved to `copia`
        /// first (once: an older copy is the original and stays). Sector-aligned writes.</summary>
        public static void AplicarGato(Stream d, string copia, Action<string> log)
        {
            if (!GatoFalta(d, out var trechos, out var atual)) { log("O gato do KoukiOS já está na tela de abertura."); return; }
            byte[] gato = Gato();
            if (gato.Length != TAM_BOOTLOGO) throw new InvalidDataException("bootlogo.bmp do KoukiOS com tamanho errado");
            if (copia != null && !File.Exists(copia)) { Directory.CreateDirectory(Path.GetDirectoryName(copia)); File.WriteAllBytes(copia, atual); }
            int i = 0;
            foreach (var (ofs, len) in trechos) { GravarAlinhado(d, ofs, gato, i, len); i += len; }
            log("Gato do KoukiOS na tela de abertura" + (copia != null ? " (a imagem anterior ficou em " + copia + ")." : "."));
        }

        static void GravarAlinhado(Stream d, long ofs, byte[] novo, int de, int tam)
        {
            long a = ofs & ~511L;
            int len = (int)(((ofs + tam - a) + 511) & ~511L);
            var bloco = new byte[len];
            d.Seek(a, SeekOrigin.Begin);
            LerTudo(d, bloco, len);
            Array.Copy(novo, de, bloco, ofs - a, tam);
            d.Seek(a, SeekOrigin.Begin);
            d.Write(bloco, 0, len);
            d.Flush();
        }

        /// <summary>Reads any offset/length of a raw disk (which only takes whole sectors), for code written for files.</summary>
        sealed class LeituraAlinhada : Stream
        {
            readonly Stream d;
            public LeituraAlinhada(Stream d) { this.d = d; }
            public override bool CanRead => true; public override bool CanSeek => true; public override bool CanWrite => false;
            // shortcut: a raw disk handle has no reliable Length; reads past the end fail on their own
            public override long Length => long.MaxValue;
            public override long Position { get; set; }
            public override int Read(byte[] b, int o, int n) { Array.Copy(LerAlinhado(d, Position, n), 0, b, o, n); Position += n; return n; }
            public override long Seek(long o, SeekOrigin s) => Position = s == SeekOrigin.Begin ? o : s == SeekOrigin.Current ? Position + o : throw new NotSupportedException();
            public override void Flush() { }
            public override void SetLength(long v) => throw new NotSupportedException();
            public override void Write(byte[] b, int o, int n) => throw new NotSupportedException();
        }

        /// <summary>Chunks of brand.bin still to write (original bytes on the disk); throws if any chunk is neither ours nor the original.</summary>
        public static List<(long, byte[])> ConferirMarca(Stream d, out int ja)
        {
            var aplicar = new List<(long, byte[])>();
            ja = 0;
            using (var r = new BinaryReader(Instalacao.Recurso("brand.bin")))
            using (var sha = SHA256.Create())
            {
                if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "KMRC" || r.ReadUInt32() != 1) throw new InvalidDataException("remendo inválido");
                uint k = r.ReadUInt32();
                for (uint i = 0; i < k; i++)
                {
                    long ofs = (long)r.ReadUInt64();
                    int tam = (int)r.ReadUInt32();
                    byte[] h = r.ReadBytes(32), novo = r.ReadBytes(tam), atual = LerAlinhado(d, ofs, tam);
                    if (atual.SequenceEqual(novo)) ja++;
                    else if (sha.ComputeHash(atual).SequenceEqual(h)) aplicar.Add((ofs, novo));
                    // an earlier KoukiOS version of a file the patch rewrites (os-release carries the version; S90backlight
                    // changed in 0.2.2); goodluckOS's own files never name KoukiOS
                    else if (Encoding.ASCII.GetString(atual) is string t && (t.Contains("KoukiOS") || t.Contains("/home/player/koukios"))) aplicar.Add((ofs, novo));
                    else throw new InvalidDataException("Este cartão não é o goodluckOS Rhododendron gravado pelo KoukiOS Studio " +
                                                        "(o trecho em " + ofs + " não confere). Nada foi alterado.");
                }
            }
            return aplicar;
        }

        /// <summary>Checks every chunk first, then writes only the missing ones (sector-aligned, raw disks need it).</summary>
        public static void AplicarMarca(Stream d, Action<string> log)
        {
            var aplicar = ConferirMarca(d, out int ja);
            if (aplicar.Count == 0) { log($"Sistema do cartão já atualizado ({ja} trechos)."); return; }
            foreach (var (ofs, novo) in aplicar) GravarAlinhado(d, ofs, novo, 0, novo.Length);
            log($"Sistema do cartão atualizado: {aplicar.Count} trechos novos, {ja} já estavam (teclas de volume, relógio, botão de ligar, carregador).");
        }

        static byte[] LerAlinhado(Stream d, long ofs, int tam)
        {
            long a = ofs & ~511L;
            int len = (int)(((ofs + tam - a) + 511) & ~511L);
            var bloco = new byte[len];
            d.Seek(a, SeekOrigin.Begin);
            LerTudo(d, bloco, len);
            var r = new byte[tam];
            Array.Copy(bloco, ofs - a, r, 0, tam);
            return r;
        }

        /// <summary>Troca, em buf (bytes [pos, pos+n) da imagem), o bootlogo e os trechos da marca KoukiOS.</summary>
        internal static void SobreporBootlogo(PlanoGravacao p, byte[] buf, long pos, int n)
        {
            if (p.Marca != null)
                foreach (var (ofs, novo) in p.Marca)
                {
                    long a = Math.Max(ofs, pos), z = Math.Min(ofs + novo.Length, pos + n);
                    if (a < z) Array.Copy(novo, a - ofs, buf, a - pos, z - a);
                }
            if (p.NovoBootlogo == null || p.Bootlogo == null) return;
            long src = 0;
            foreach (var (ofs, len) in p.Bootlogo)
            {
                long a = Math.Max(ofs, pos), z = Math.Min(ofs + len, pos + n);
                if (a < z) Array.Copy(p.NovoBootlogo, src + (a - ofs), buf, a - pos, z - a);
                src += len;
            }
        }

        // ---------- gravação ----------
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern SafeFileHandle CreateFile(string nome, uint acesso, uint compart, IntPtr seg, uint criacao, uint flags, IntPtr modelo);

        static FileStream AbrirDisco(int n, bool escrita)
        {
            var h = CreateFile(@"\\.\PhysicalDrive" + n, escrita ? 0xC0000000u : 0x80000000u, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (h.IsInvalid) throw new IOException($"Não consegui abrir o disco {n} (erro {Marshal.GetLastWin32Error()}). Rode como administrador.");
            return new FileStream(h, escrita ? FileAccess.ReadWrite : FileAccess.Read, 4096);
        }

        public static string Gravar(PlanoGravacao p, Action<string> log, Action<double> progresso, CancellationToken cancelar)
        {
            int n = p.Destino.Numero;
            // proteção contra gravação: a do Windows dá para tirar; a física (trava do adaptador, cartão gasto) não
            PowerShell($"Set-Disk -Number {n} -IsReadOnly $false -ErrorAction SilentlyContinue");
            if (PowerShell($"(Get-Disk -Number {n}).IsReadOnly").Trim() == "True")
                throw new Exception(
                    "O cartão está PROTEGIDO CONTRA GRAVAÇÃO e nada foi alterado.\n\n" +
                    "O Windows não conseguiu tirar a proteção: é o próprio cartão (ou o leitor) que se declara somente leitura.\n" +
                    "• Tire e recoloque o cartão; tente outro leitor USB ou outra porta.\n" +
                    "• Se for adaptador SD com trava lateral, destrave.\n" +
                    "• Se continuar em outro leitor, o cartão entrou em proteção permanente (cartões gastos, ou que foram usados como " +
                    "memória interna de celular Android, costumam fazer isso). Não tem conserto pelo PC: use outro cartão.");
            log($"Limpando o disco {n}...");
            Diskpart($"select disk {n}\r\nclean\r\nexit\r\n");
            Thread.Sleep(3000);
            PowerShell($"Set-Disk -Number {n} -IsOffline $false -ErrorAction SilentlyContinue; Set-Disk -Number {n} -IsReadOnly $false -ErrorAction SilentlyContinue");
            if (PowerShell($"(Get-Partition -DiskNumber {n} -ErrorAction SilentlyContinue | Measure-Object).Count").Trim() != "0")
                throw new Exception("Não consegui limpar o cartão (ele ainda tem partições). Feche janelas do Explorer abertas nele, " +
                                    "tire e recoloque o cartão e tente de novo. Nada foi gravado.");

            var setor0 = new byte[512];
            log($"Gravando {p.BytesSistema / 1e9:0.00} GB do sistema...");
            using (var src = new FileStream(p.Imagem, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var dst = AbrirDisco(n, true))
            {
                var buf = new byte[4 * 1024 * 1024];
                long feito = 0;
                while (feito < p.BytesSistema)
                {
                    cancelar.ThrowIfCancellationRequested();
                    int quer = (int)Math.Min(buf.Length, p.BytesSistema - feito);
                    if (LerTudo(src, buf, quer) != quer) throw new IOException("Leitura incompleta da imagem.");
                    SobreporBootlogo(p, buf, feito, quer);
                    if (feito == 0)
                    {
                        foreach (var a in p.Ajustes) Array.Copy(BitConverter.GetBytes((uint)a.setores), 0, buf, 446 + 16 * a.idx + 12, 4);
                        Array.Copy(buf, setor0, 512);
                    }
                    try { dst.Write(buf, 0, quer); }
                    catch (IOException ex)
                    {
                        throw new Exception($"O cartão parou de aceitar gravação em {feito / 1e6:0} MB ({ex.Message}).\n\n" +
                                            "Causas comuns: trava de proteção do adaptador SD, mau contato no leitor ou cartão com defeito. " +
                                            "Tire e recoloque o cartão (ou troque de leitor) e grave de novo do começo.", ex);
                    }
                    feito += quer;
                    progresso(0.85 * feito / p.BytesSistema);
                }
                dst.Flush();
            }

            log("Conferindo o que foi gravado (SHA-256)...");
            string h1, h2;
            using (var src = new FileStream(p.Imagem, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                h1 = Hash(src, 512, p.BytesSistema - 512, null, (b, pos, n) => SobreporBootlogo(p, b, pos, n));
            using (var rd = AbrirDisco(n, false))
                h2 = Hash(rd, 512, p.BytesSistema - 512, f => progresso(0.85 + 0.1 * f));
            if (h1 != h2) throw new Exception("VERIFICAÇÃO FALHOU: o cartão não confere com a imagem. Ele pode estar com defeito.");
            log("Confere com a imagem.");

            // 55AA para o Windows enxergar a partição de ROMs (o original é C35A)
            setor0[510] = 0x55;
            setor0[511] = 0xAA;
            using (var w = AbrirDisco(n, true)) { w.Write(setor0, 0, 512); w.Flush(); }

            log($"Formatando a partição de ROMs (FAT32, '{p.Rotulo}')...");
            long ofs = p.Roms.Inicio * SETOR;
            string letra = PowerShell(
                $"Set-Disk -Number {n} -IsOffline $true -ErrorAction SilentlyContinue; Start-Sleep 2; " +
                $"Set-Disk -Number {n} -IsOffline $false -ErrorAction SilentlyContinue; Update-Disk -Number {n} -ErrorAction SilentlyContinue; " +
                $"$p = $null; for ($t = 0; $t -lt 10 -and -not $p; $t++) {{ Start-Sleep 2; $p = Get-Partition -DiskNumber {n} -ErrorAction SilentlyContinue | Where-Object {{ $_.Offset -eq {ofs} }} }}; " +
                "if (-not $p) { exit 2 }; " +
                $"if (-not $p.DriveLetter) {{ $p | Add-PartitionAccessPath -AssignDriveLetter -ErrorAction SilentlyContinue; $p = Get-Partition -DiskNumber {n} | Where-Object {{ $_.Offset -eq {ofs} }} }}; " +
                $"$p | Format-Volume -FileSystem FAT32 -NewFileSystemLabel '{p.Rotulo}' -Confirm:$false | Out-Null; " +
                $"(Get-Partition -DiskNumber {n} | Where-Object {{ $_.Offset -eq {ofs} }}).DriveLetter").Trim();
            if (letra.Length != 1)
                throw new Exception("Gravei o sistema, mas o Windows não mostrou a partição de ROMs. Ejete e reconecte o cartão; " +
                                    "se ela aparecer como RAW, formate SÓ ELA como FAT32. Não formate as outras.");
            progresso(1);
            log($"Cartão criado: partição de ROMs em {letra}:");
            return letra + ":\\";
        }

        static string Hash(Stream s, long inicio, long total, Action<double> prog, Action<byte[], long, int> ajuste = null)
        {
            using (var sha = SHA256.Create())
            {
                var buf = new byte[4 * 1024 * 1024];
                s.Seek(inicio, SeekOrigin.Begin);
                long feito = 0;
                while (feito < total)
                {
                    int quer = (int)Math.Min(buf.Length, total - feito);
                    int r = LerTudo(s, buf, quer);
                    if (r <= 0) break;
                    ajuste?.Invoke(buf, inicio + feito, r);
                    sha.TransformBlock(buf, 0, r, null, 0);
                    feito += r;
                    prog?.Invoke((double)feito / total);
                }
                sha.TransformFinalBlock(new byte[0], 0, 0);
                return BitConverter.ToString(sha.Hash);
            }
        }

        // ---------- utilitários do Windows ----------
        public static List<string> LetrasDoDisco(int n)
        {
            var l = new List<string>();
            foreach (var s in PowerShell($"(Get-Partition -DiskNumber {n} -ErrorAction SilentlyContinue).DriveLetter").Split('\n'))
                if (s.Trim().Length == 1) l.Add(s.Trim().ToUpperInvariant());
            return l;
        }

        static void Diskpart(string script)
        {
            string arq = Path.Combine(Path.GetTempPath(), "koukios_diskpart.txt");
            File.WriteAllText(arq, script, Encoding.ASCII);
            try { Rodar("diskpart.exe", $"/s \"{arq}\""); }
            finally { File.Delete(arq); }
        }

        public static string PowerShell(string comando) =>
            Rodar("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + comando.Replace("\"", "\\\"") + "\"");

        static string Rodar(string exe, string args)
        {
            var psi = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            using (var pr = Process.Start(psi))
            {
                string o = pr.StandardOutput.ReadToEnd();
                pr.StandardError.ReadToEnd();
                pr.WaitForExit();
                return o;
            }
        }

        public static bool EhAdmin()
        {
            var id = System.Security.Principal.WindowsIdentity.GetCurrent();
            return new System.Security.Principal.WindowsPrincipal(id).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }

        // ---------- estrutura de fábrica (FAT32 de ROMs DENTRO da imagem) ----------
        public static void CopiarEstrutura(string imagem, string destino, bool comRoms, Action<string> log, Action<double> progresso,
                                           CancellationToken cancelar)
        {
            using (var fs = new FileStream(imagem, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                var mbr = new byte[512];
                LerTudo(fs, mbr, 512);
                long inicio = -1, maior = 0;
                for (int i = 0; i < 4; i++)
                {
                    int o = 446 + 16 * i;
                    if (mbr[o + 4] != 0x0B && mbr[o + 4] != 0x0C) continue;
                    long ct = BitConverter.ToUInt32(mbr, o + 12);
                    if (ct > maior) { maior = ct; inicio = BitConverter.ToUInt32(mbr, o + 8); }
                }
                if (inicio < 0) throw new Exception("Não achei a partição FAT32 de ROMs na imagem.");
                var fat = new Fat32(fs, inicio * SETOR) { Cancelar = cancelar };
                long max = comRoms ? long.MaxValue : 3L * 1024 * 1024;
                // .local/.config: HOME do goodluckOS (launcher.sh seria barrado como ROM de "ports")
                string[] manter = { "themes", "bios", "system", "music", "icons", "overlays", "splash", "config", "mplayer", "screenshots", ".local", ".config" };
                if (!comRoms)
                {
                    var exts = new HashSet<string> { ".zip", ".7z", ".bin", ".iso", ".cue", ".chd", ".img", ".cso", ".pbp", ".gdi", ".cdi", ".m3u" };
                    foreach (var c in Roms.Consoles().Values) exts.UnionWith(c.Exts);
                    fat.ExtsRom = exts;
                }
                fat.Percorrer(destino, true, max, manter);
                log($"Imagem: {fat.Pastas} pastas, {fat.Arquivos} arquivos; serão copiados {fat.ACopiar} ({fat.BytesACopiar / 1e6:0} MB). Nada é sobrescrito.");
                var livre = new DriveInfo(destino.Substring(0, 1)).AvailableFreeSpace;
                if (livre < fat.BytesACopiar + 100L * 1024 * 1024) throw new Exception($"Sem espaço em {destino}.");
                fat.Progresso = progresso;
                fat.Percorrer(destino, false, max, manter);
                log($"Estrutura copiada: {fat.Copiados} arquivos." + (fat.Falhas > 0 ? $" Falhas: {fat.Falhas} ({string.Join("; ", fat.Erros.GetRange(0, Math.Min(5, fat.Erros.Count)))})" : ""));
            }
        }
    }

    /// <summary>Leitor de FAT32 dentro de um arquivo (do copiar-config-original.ps1).</summary>
    class Fat32
    {
        class Entrada { public string Nome; public bool Pasta; public uint Cluster; public uint Tamanho; }

        readonly Stream s;
        readonly long off, dados, clusBytes;
        readonly uint raiz;
        readonly uint[] fat;
        public long Pastas, Arquivos, ACopiar, BytesACopiar, Copiados, Falhas;
        public List<string> Erros = new List<string>();
        public Action<double> Progresso;
        public CancellationToken Cancelar;
        public HashSet<string> ExtsRom; // se definido: ROMs ficam de fora (menos nas pastas mantidas, ex.: bios)
        long bytesFeitos;

        public Fat32(Stream st, long offset)
        {
            s = st;
            off = offset;
            byte[] b = Ler(0, 512);
            int bps = b[11] | (b[12] << 8), spc = b[13], rsv = b[14] | (b[15] << 8), nf = b[16];
            uint fsz = BitConverter.ToUInt32(b, 36);
            raiz = BitConverter.ToUInt32(b, 44);
            if ((bps != 512 && bps != 1024 && bps != 2048 && bps != 4096) || spc == 0 || fsz == 0 || nf == 0)
                throw new Exception("A partição de ROMs da imagem não parece FAT32.");
            long inicioFat = (long)rsv * bps;
            dados = inicioFat + (long)nf * fsz * bps;
            clusBytes = (long)spc * bps;
            byte[] f = Ler(inicioFat, (int)(fsz * bps));
            fat = new uint[f.Length / 4];
            for (int i = 0; i < fat.Length; i++) fat[i] = BitConverter.ToUInt32(f, i * 4) & 0x0FFFFFFF;
        }

        byte[] Ler(long pos, int n)
        {
            s.Seek(off + pos, SeekOrigin.Begin);
            var b = new byte[n];
            int got = 0;
            while (got < n) { int r = s.Read(b, got, n - got); if (r <= 0) break; got += r; }
            return b;
        }

        List<uint> Cadeia(uint c)
        {
            var l = new List<uint>();
            for (int guarda = 0; c >= 2 && c < 0x0FFFFFF8 && c < fat.Length && guarda < 20000000; guarda++) { l.Add(c); c = fat[c]; }
            return l;
        }

        List<Entrada> LerPasta(uint c)
        {
            var res = new List<Entrada>();
            var tudo = new List<byte>();
            foreach (uint k in Cadeia(c)) tudo.AddRange(Ler(dados + (k - 2) * clusBytes, (int)clusBytes));
            byte[] b = tudo.ToArray();
            var partes = new Dictionary<int, string>();
            int[] pos = { 1, 3, 5, 7, 9, 14, 16, 18, 20, 22, 24, 28, 30 };
            for (int i = 0; i + 32 <= b.Length; i += 32)
            {
                byte primeiro = b[i];
                if (primeiro == 0) break;
                if (primeiro == 0xE5) { partes.Clear(); continue; }
                byte attr = b[i + 11];
                if (attr == 0x0F)
                {
                    var sb = new StringBuilder();
                    foreach (int p in pos)
                    {
                        int ch = b[i + p] | (b[i + p + 1] << 8);
                        if (ch == 0 || ch == 0xFFFF) break;
                        sb.Append((char)ch);
                    }
                    partes[primeiro & 0x1F] = sb.ToString();
                    continue;
                }
                if ((attr & 0x08) != 0) { partes.Clear(); continue; }
                string nome;
                if (partes.Count > 0)
                {
                    var sb = new StringBuilder();
                    for (int q = 1; q <= partes.Count; q++) if (partes.TryGetValue(q, out var pp)) sb.Append(pp);
                    nome = sb.ToString();
                }
                else
                {
                    string bn = Encoding.ASCII.GetString(b, i, 8).TrimEnd(), ex = Encoding.ASCII.GetString(b, i + 8, 3).TrimEnd();
                    if ((b[i + 12] & 0x08) != 0) bn = bn.ToLowerInvariant();
                    if ((b[i + 12] & 0x10) != 0) ex = ex.ToLowerInvariant();
                    nome = ex.Length > 0 ? bn + "." + ex : bn;
                }
                partes.Clear();
                if (nome == "." || nome == "..") continue;
                res.Add(new Entrada
                {
                    Nome = nome,
                    Pasta = (attr & 0x10) != 0,
                    Cluster = ((uint)(b[i + 20] | (b[i + 21] << 8)) << 16) | (uint)(b[i + 26] | (b[i + 27] << 8)),
                    Tamanho = BitConverter.ToUInt32(b, i + 28),
                });
            }
            return res;
        }

        void CopiarArquivo(Entrada e, string dest)
        {
            using (var o = new FileStream(dest, FileMode.CreateNew, FileAccess.Write))
            {
                long resta = e.Tamanho;
                foreach (uint k in Cadeia(e.Cluster))
                {
                    if (resta <= 0) break;
                    int n = (int)Math.Min(clusBytes, resta);
                    o.Write(Ler(dados + (k - 2) * clusBytes, n), 0, n);
                    resta -= n;
                }
            }
        }

        static string Limpo(string n)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
            return n.TrimEnd(' ', '.');
        }

        void Andar(uint cluster, string rel, string destRaiz, bool simular, long max, string[] manter)
        {
            foreach (var e in LerPasta(cluster))
            {
                Cancelar.ThrowIfCancellationRequested();
                string r2 = rel + "\\" + Limpo(e.Nome);
                if (e.Pasta && rel.Length == 0 && e.Nome.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase)) continue;
                if (e.Pasta)
                {
                    Pastas++;
                    if (!simular) Directory.CreateDirectory(destRaiz + r2);
                    Andar(e.Cluster, r2, destRaiz, simular, max, manter);
                    continue;
                }
                Arquivos++;
                string low = r2.ToLowerInvariant();
                bool pastaMantida = false;
                foreach (string k in manter) if (low.Contains("\\" + k + "\\")) { pastaMantida = true; break; }
                bool ehRom = ExtsRom != null && ExtsRom.Contains(Path.GetExtension(low));
                bool vai = pastaMantida || (e.Tamanho <= max && !ehRom);
                if (!vai) continue;
                if (simular) { ACopiar++; BytesACopiar += e.Tamanho; continue; }
                string d = destRaiz + r2;
                if (File.Exists(d)) continue; // nunca sobrescreve
                try { CopiarArquivo(e, d); Copiados++; }
                catch (Exception ex) { Falhas++; Erros.Add(r2 + ": " + ex.Message); }
                bytesFeitos += e.Tamanho;
                if (BytesACopiar > 0) Progresso?.Invoke((double)bytesFeitos / BytesACopiar);
            }
        }

        public void Percorrer(string destRaiz, bool simular, long max, string[] manter)
        {
            if (simular) { Pastas = Arquivos = ACopiar = BytesACopiar = 0; }
            Copiados = Falhas = bytesFeitos = 0;
            Erros.Clear();
            string d = Path.GetFullPath(destRaiz).TrimEnd('\\');
            if (!d.StartsWith(@"\\?\")) d = @"\\?\" + d; // nomes de ROM longos passam de 260 caracteres
            Andar(raiz, "", d, simular, max, manter);
        }
    }
}
