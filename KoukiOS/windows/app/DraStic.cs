// DraStic (proprietary) from the user's OWN factory image to the user's own card. KoukiOS never ships it:
// this only copies /storage/.config/emulationstation/scripts/drastic out of the image's ext4 /storage partition
// (p8 of the R36S factory layout) into koukios/drastic on the full-KoukiOS card.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Kouki
{
    /// <summary>Minimal read-only ext4 reader (extents, no inline_data), same as system/tools/brand_koukios.py.</summary>
    public class Ext4
    {
        readonly Stream f;
        readonly long baseOfs;
        readonly int bs, isz, dsz;
        readonly uint ipg;
        readonly long gdt;
        readonly bool bit64;

        public Ext4(Stream s, long start)
        {
            f = s; baseOfs = start;
            var sb = Read(1024, 1024);
            if (BitConverter.ToUInt16(sb, 0x38) != 0xEF53) throw new InvalidDataException("não é ext4");
            uint incompat = BitConverter.ToUInt32(sb, 0x60);
            if ((incompat & 0x8000) != 0) throw new InvalidDataException("ext4 com inline_data não é suportado");
            bs = 1024 << (int)BitConverter.ToUInt32(sb, 0x18);
            ipg = BitConverter.ToUInt32(sb, 0x28);
            isz = BitConverter.ToUInt16(sb, 0x58);
            bit64 = (incompat & 0x80) != 0;
            dsz = bit64 ? BitConverter.ToUInt16(sb, 0xFE) : 32;
            gdt = (BitConverter.ToUInt32(sb, 0x14) + 1L) * bs;
        }

        byte[] Read(long ofs, int n)
        {
            var b = new byte[n];
            f.Seek(baseOfs + ofs, SeekOrigin.Begin);
            int got = 0;
            while (got < n) { int r = f.Read(b, got, n - got); if (r <= 0) throw new EndOfStreamException(); got += r; }
            return b;
        }

        byte[] Inode(uint n)
        {
            uint g = (n - 1) / ipg, i = (n - 1) % ipg;
            var d = Read(gdt + g * dsz, dsz);
            long t = BitConverter.ToUInt32(d, 8);
            if (bit64) t |= (long)BitConverter.ToUInt32(d, 0x28) << 32;
            return Read(t * bs + i * isz, isz);
        }

        public static bool EhPasta(byte[] ino) => (BitConverter.ToUInt16(ino, 0) & 0xF000) == 0x4000;

        public byte[] Dados(byte[] ino)
        {
            long size = BitConverter.ToUInt32(ino, 4) | (long)BitConverter.ToUInt32(ino, 0x6C) << 32;
            if ((BitConverter.ToUInt32(ino, 0x20) & 0x80000) == 0) throw new InvalidDataException("arquivo sem extents");
            var outp = new byte[size];
            void Walk(byte[] no, int o)
            {
                if (BitConverter.ToUInt16(no, o) != 0xF30A) throw new InvalidDataException("extent corrompido");
                int n = BitConverter.ToUInt16(no, o + 2), depth = BitConverter.ToUInt16(no, o + 6);
                for (int k = 0; k < n; k++)
                {
                    int e = o + 12 + 12 * k;
                    if (depth == 0)
                    {
                        long lblk = BitConverter.ToUInt32(no, e);
                        int len = BitConverter.ToUInt16(no, e + 4);
                        bool unwritten = len > 32768;
                        if (unwritten) len -= 32768; // reads as zeros
                        long phys = (long)BitConverter.ToUInt16(no, e + 6) << 32 | BitConverter.ToUInt32(no, e + 8);
                        long pos = lblk * bs, n2 = Math.Min((long)len * bs, size - pos);
                        if (n2 > 0 && !unwritten) Array.Copy(Read(phys * bs, (int)n2), 0, outp, pos, n2);
                    }
                    else
                    {
                        long leaf = BitConverter.ToUInt32(no, e + 4) | (long)BitConverter.ToUInt16(no, e + 8) << 32;
                        Walk(Read(leaf * bs, bs), 0);
                    }
                }
            }
            Walk(ino, 0x28);
            return outp;
        }

        /// <summary>(name, inode number) of a directory's entries, without "." and "..".</summary>
        public List<KeyValuePair<string, uint>> Listar(uint dir)
        {
            var r = new List<KeyValuePair<string, uint>>();
            var d = Dados(Inode(dir));
            for (int o = 0; o + 8 <= d.Length;)
            {
                uint ino = BitConverter.ToUInt32(d, o);
                int rec = BitConverter.ToUInt16(d, o + 4), nl = d[o + 6];
                if (rec < 8) break;
                string nome = Encoding.UTF8.GetString(d, o + 8, nl);
                if (ino != 0 && nome != "." && nome != "..") r.Add(new KeyValuePair<string, uint>(nome, ino));
                o += rec;
            }
            return r;
        }

        public uint Achar(string caminho)
        {
            uint n = 2;
            foreach (var parte in caminho.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries))
            {
                uint achou = 0;
                foreach (var kv in Listar(n)) if (kv.Key == parte) { achou = kv.Value; break; }
                if (achou == 0) throw new FileNotFoundException("não achei " + caminho + " na imagem");
                n = achou;
            }
            return n;
        }

        /// <summary>Copies a directory tree to a folder on the PC; returns how many files.</summary>
        public int Copiar(uint dir, string destino)
        {
            Directory.CreateDirectory(destino);
            int total = 0;
            foreach (var kv in Listar(dir))
            {
                var ino = Inode(kv.Value);
                int tipo = BitConverter.ToUInt16(ino, 0) & 0xF000;
                string alvo = Path.Combine(destino, kv.Key);
                if (tipo == 0x4000) total += Copiar(kv.Value, alvo);
                else if (tipo == 0x8000) { File.WriteAllBytes(alvo, Dados(ino)); total++; }
            }
            return total;
        }
    }

    public static class DraStic
    {
        public const string Aviso =
            "O DraStic é um programa PROPRIETÁRIO (não é software livre). O KoukiOS não o distribui.\n\n" +
            "Esta opção só copia o DraStic que já veio no SEU aparelho, a partir da SUA imagem de fábrica, " +
            "para o SEU cartão (koukios\\drastic). Não compartilhe essa pasta nem a coloque em repositórios.\n\n" +
            "Continuar?";

        const string PASTA = "/.config/emulationstation/scripts/drastic";

        /// <summary>Start (bytes) of the ext4 /storage partition: the first ext4 logical partition after the extended one.</summary>
        static long AcharStorage(Stream s)
        {
            var mbr = new byte[512];
            s.Seek(0, SeekOrigin.Begin);
            s.Read(mbr, 0, 512);
            for (int i = 0; i < 4; i++)
            {
                int e = 446 + 16 * i;
                if (mbr[e + 4] != 0x05 && mbr[e + 4] != 0x0F && mbr[e + 4] != 0x85) continue;
                long ext = BitConverter.ToUInt32(mbr, e + 8), cur = ext;
                for (int guard = 0; guard < 16; guard++)
                {
                    var ebr = new byte[512];
                    s.Seek(cur * 512, SeekOrigin.Begin);
                    s.Read(ebr, 0, 512);
                    long abs = cur + BitConverter.ToUInt32(ebr, 446 + 8);
                    var sb = new byte[2];
                    s.Seek(abs * 512 + 1024 + 0x38, SeekOrigin.Begin);
                    s.Read(sb, 0, 2);
                    if (ebr[446 + 4] != 0 && BitConverter.ToUInt16(sb, 0) == 0xEF53)
                    {
                        try { new Ext4(s, abs * 512).Achar(PASTA); return abs * 512; } catch (FileNotFoundException) { }
                    }
                    if (ebr[462 + 4] == 0) break;
                    cur = ext + BitConverter.ToUInt32(ebr, 462 + 8);
                }
            }
            throw new InvalidDataException("Esta imagem não tem o DraStic do sistema de fábrica (/storage/.config/emulationstation/scripts/drastic).");
        }

        /// <summary>Copies DraStic from the factory image to raiz\koukios\drastic. Keeps the user's existing config and saves.</summary>
        public static void Importar(string imagem, string raiz, Action<string> log)
        {
            if (!Instalacao.Goodluck(raiz))
                throw new InvalidOperationException("O DraStic já faz parte do sistema de fábrica; importar só serve no cartão do KoukiOS completo.");
            string destino = Path.Combine(raiz, "koukios", "drastic"), tmp = destino + ".novo";
            using (var s = File.OpenRead(imagem))
            {
                var fs = new Ext4(s, AcharStorage(s));
                if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                int n = fs.Copiar(fs.Achar(PASTA), tmp);
                log($"DraStic: {n} arquivos lidos da sua imagem.");
            }
            if (!File.Exists(Path.Combine(tmp, "drastic"))) { Directory.Delete(tmp, true); throw new InvalidDataException("A pasta do DraStic na imagem não tem o programa."); }
            // an existing koukios/drastic keeps its config/ and saves (the user's); only the program files are refreshed
            foreach (var f in Directory.GetFiles(tmp, "*", SearchOption.AllDirectories))
            {
                string rel = f.Substring(tmp.Length + 1), alvo = Path.Combine(destino, rel);
                if (File.Exists(alvo) && rel.StartsWith("config")) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(alvo));
                File.Copy(f, alvo, true);
            }
            Directory.Delete(tmp, true);
            Instalacao.ConfigGravar(raiz, "ds_emu", "2");
            log("DraStic copiado para koukios\\drastic e escolhido como emulador de DS (Ajustes > Sistema muda isso).");
        }
    }
}
