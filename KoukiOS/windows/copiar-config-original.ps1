# copiar-config-original.ps1
# Le a particao de ROMs (FAT32) DENTRO da imagem de fabrica, sem extrair 13 GB, e copia para o
# cartao novo (a particao de ROMs dele, ex. G:) a estrutura de pastas e os arquivos pequenos:
# pastas de cada console, icones, temas, gamelists, bios, configuracoes. ROMs grandes ficam de fora.
# Nao altera a imagem. Nunca sobrescreve arquivo que ja existe no destino. Gera uma lista completa.
$ErrorActionPreference = 'Stop'

function Fim([string]$m, [string]$cor = 'White') {
    if ($m) { Write-Host $m -ForegroundColor $cor }
    Read-Host "Enter para fechar" | Out-Null
    exit
}

$cs = @'
using System;
using System.IO;
using System.Text;
using System.Collections.Generic;

public class FatEntry { public string Name; public bool Dir; public uint Cluster; public uint Size; }

public class Fat32Reader
{
    Stream s; long off; int bps, spc; long dataStart; uint rootClus; uint[] fat; long clusBytes;
    public string Label;
    public long Files, Bytes, Dirs, CopiedFiles, CopiedBytes, Skipped, Failed;
    public StreamWriter Lista;
    public List<string> Erros = new List<string>();

    public Fat32Reader(Stream st, long offset)
    {
        s = st; off = offset;
        byte[] b = ReadAt(0, 512);
        bps = b[11] | (b[12] << 8); spc = b[13];
        int rsv = b[14] | (b[15] << 8); int nf = b[16];
        uint fsz = BitConverter.ToUInt32(b, 36);
        rootClus = BitConverter.ToUInt32(b, 44);
        if (bps != 512 && bps != 1024 && bps != 2048 && bps != 4096) throw new Exception("Setor de boot da particao nao parece FAT32 (bytes/setor = " + bps + ").");
        if (spc == 0 || fsz == 0 || nf == 0) throw new Exception("Setor de boot da particao nao parece FAT32.");
        Label = Encoding.ASCII.GetString(b, 71, 11).Trim();
        long fatStart = (long)rsv * bps;
        dataStart = fatStart + (long)nf * fsz * bps;
        clusBytes = (long)spc * bps;
        byte[] f = ReadAt(fatStart, (int)(fsz * bps));
        fat = new uint[f.Length / 4];
        for (int i = 0; i < fat.Length; i++) fat[i] = BitConverter.ToUInt32(f, i * 4) & 0x0FFFFFFF;
    }

    byte[] ReadAt(long pos, int n)
    {
        s.Seek(off + pos, SeekOrigin.Begin);
        byte[] b = new byte[n]; int got = 0;
        while (got < n) { int r = s.Read(b, got, n - got); if (r <= 0) break; got += r; }
        return b;
    }

    List<uint> Chain(uint c)
    {
        List<uint> l = new List<uint>();
        int guard = 0;
        while (c >= 2 && c < 0x0FFFFFF8 && c < fat.Length && guard < 20000000) { l.Add(c); c = fat[c]; guard++; }
        return l;
    }

    List<FatEntry> ReadDir(uint c)
    {
        List<FatEntry> res = new List<FatEntry>();
        List<uint> ch = Chain(c);
        List<byte> all = new List<byte>();
        foreach (uint k in ch) all.AddRange(ReadAt(dataStart + (long)(k - 2) * clusBytes, (int)clusBytes));
        byte[] b = all.ToArray();
        Dictionary<int, string> parts = new Dictionary<int, string>();
        for (int i = 0; i + 32 <= b.Length; i += 32)
        {
            byte first = b[i];
            if (first == 0) break;
            if (first == 0xE5) { parts.Clear(); continue; }
            byte attr = b[i + 11];
            if (attr == 0x0F)
            {
                int seq = first & 0x1F;
                StringBuilder sb = new StringBuilder();
                int[] pos = new int[] { 1, 3, 5, 7, 9, 14, 16, 18, 20, 22, 24, 28, 30 };
                foreach (int p in pos)
                {
                    int ch2 = b[i + p] | (b[i + p + 1] << 8);
                    if (ch2 == 0 || ch2 == 0xFFFF) { break; }
                    sb.Append((char)ch2);
                }
                parts[seq] = sb.ToString();
                continue;
            }
            if ((attr & 0x08) != 0) { parts.Clear(); continue; }
            string name;
            if (parts.Count > 0)
            {
                StringBuilder sb2 = new StringBuilder();
                for (int q = 1; q <= parts.Count; q++) { string pp; if (parts.TryGetValue(q, out pp)) sb2.Append(pp); }
                name = sb2.ToString();
            }
            else
            {
                string bn = Encoding.ASCII.GetString(b, i, 8).TrimEnd();
                string ex = Encoding.ASCII.GetString(b, i + 8, 3).TrimEnd();
                if ((b[i + 12] & 0x08) != 0) bn = bn.ToLower();
                if ((b[i + 12] & 0x10) != 0) ex = ex.ToLower();
                name = ex.Length > 0 ? bn + "." + ex : bn;
            }
            parts.Clear();
            if (name == "." || name == "..") continue;
            FatEntry e = new FatEntry();
            e.Name = name; e.Dir = (attr & 0x10) != 0;
            e.Cluster = ((uint)(b[i + 20] | (b[i + 21] << 8)) << 16) | (uint)(b[i + 26] | (b[i + 27] << 8));
            e.Size = BitConverter.ToUInt32(b, i + 28);
            res.Add(e);
        }
        return res;
    }

    void CopyFile(FatEntry e, string dest)
    {
        List<uint> ch = Chain(e.Cluster);
        using (FileStream o = new FileStream(dest, FileMode.Create, FileAccess.Write))
        {
            long left = e.Size;
            foreach (uint k in ch)
            {
                if (left <= 0) break;
                int n = (int)Math.Min(clusBytes, left);
                byte[] d = ReadAt(dataStart + (long)(k - 2) * clusBytes, n);
                o.Write(d, 0, n);
                left -= n;
            }
        }
    }

    static string Limpa(string n)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
        return n.TrimEnd(' ', '.');
    }

    public void Walk(uint cluster, string rel, string destRoot, bool dry, long maxSize, string[] keep)
    {
        List<FatEntry> items = ReadDir(cluster);
        foreach (FatEntry e in items)
        {
            string nome = Limpa(e.Name);
            string r2 = rel + "\\" + nome;
            if (e.Dir)
            {
                Dirs++;
                if (Lista != null) Lista.WriteLine("{0,12}  {1}", "<DIR>", r2);
                if (!dry) { try { Directory.CreateDirectory(destRoot + r2); } catch (Exception ex) { Failed++; Erros.Add(r2 + " : " + ex.Message); continue; } }
                Walk(e.Cluster, r2, destRoot, dry, maxSize, keep);
            }
            else
            {
                Files++; Bytes += e.Size;
                if (Lista != null) Lista.WriteLine("{0,12}  {1}", e.Size, r2);
                bool manter = e.Size <= maxSize;
                if (!manter) { string low = r2.ToLower(); foreach (string k in keep) { if (low.Contains("\\" + k + "\\")) { manter = true; break; } } }
                if (!manter) { Skipped++; continue; }
                CopiedFiles++; CopiedBytes += e.Size;
                if (dry) continue;
                string d = destRoot + r2;
                if (File.Exists(d)) { continue; }
                try { CopyFile(e, d); }
                catch (Exception ex) { Failed++; Erros.Add(r2 + " : " + ex.Message); }
                if (CopiedFiles % 500 == 0) Console.WriteLine("  ... " + CopiedFiles + " arquivos");
            }
        }
    }

    public void Raiz(string destRoot, bool dry, long maxSize, string[] keep)
    {
        Files = 0; Bytes = 0; Dirs = 0; CopiedFiles = 0; CopiedBytes = 0; Skipped = 0; Failed = 0; Erros.Clear();
        Walk(rootClus, "", destRoot, dry, maxSize, keep);
    }

    public List<string> TopLevel()
    {
        List<string> l = new List<string>();
        foreach (FatEntry e in ReadDir(rootClus)) l.Add((e.Dir ? "[pasta] " : "[arq]   ") + e.Name);
        return l;
    }
}
'@

try {
    Write-Host ""
    Write-Host "===== Copiar estrutura/configuracao do original para o cartao novo =====" -ForegroundColor Cyan
    Add-Type -TypeDefinition $cs -Language CSharp
    Add-Type -AssemblyName System.Windows.Forms

    $dlg = New-Object System.Windows.Forms.OpenFileDialog
    $dlg.Title = 'Escolha a imagem de FABRICA (r36s.img)'
    $dlg.Filter = 'Imagens (*.img)|*.img|Todos (*.*)|*.*'
    if ($dlg.ShowDialog() -ne [System.Windows.Forms.DialogResult]::OK) { Fim "Cancelado." }
    $Img = $dlg.FileName

    $fb = New-Object System.Windows.Forms.FolderBrowserDialog
    $fb.ShowNewFolderButton = $true
    Write-Host ""
    Write-Host "  1 = so esqueleto/configs (arquivos ate 3 MB)  -> para o cartao novo"
    Write-Host "  2 = TUDO, incluindo todas as ROMs (~13 GB)    -> decompilar a particao inteira numa pasta"
    $modo = Read-Host "Escolha 1 ou 2"
    $fb.Description = if ($modo -eq '2') { 'Escolha (ou crie) uma pasta VAZIA com ~14 GB livres, ex.: E:\Backups\fabrica_roms' } else { 'Escolha a particao de ROMs do cartao NOVO (ex.: G:\). Nada sera sobrescrito.' }
    if ($fb.ShowDialog() -ne [System.Windows.Forms.DialogResult]::OK) { Fim "Cancelado." }
    $Dest = $fb.SelectedPath.TrimEnd('\')
    if ($Dest.Length -le 3 -and -not (Test-Path $Dest)) { Fim "Destino invalido." 'Red' }

    $fs = [IO.File]::Open($Img, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::ReadWrite)
    $mbr = New-Object byte[] 512
    [void]$fs.Read($mbr, 0, 512)
    $best = $null
    for ($i = 0; $i -lt 4; $i++) {
        $o = 446 + 16 * $i
        $t = [int]$mbr[$o + 4]
        if ($t -eq 0x0B -or $t -eq 0x0C) {
            $st = [long][BitConverter]::ToUInt32($mbr, $o + 8)
            $ct = [long][BitConverter]::ToUInt32($mbr, $o + 12)
            if ($best -eq $null -or $ct -gt $best.Ct) { $best = [pscustomobject]@{ St = $st; Ct = $ct } }
        }
    }
    if (-not $best) { Fim "Nao achei a particao FAT32 de ROMs na imagem." 'Red' }
    Write-Host ("Particao de ROMs na imagem: setor {0} (byte {1:N0}), {2:N1} GB" -f $best.St, ($best.St * 512), ($best.Ct * 512 / 1GB))

    $fat = New-Object Fat32Reader($fs, ($best.St * 512))
    Write-Host ("Rotulo do volume original: '{0}'" -f $fat.Label)
    Write-Host "Itens na raiz do original:"
    $fat.TopLevel() | ForEach-Object { Write-Host "   $_" }

    $keep = @('themes', 'bios', 'system', 'music', 'icons', 'overlays', 'splash', 'config', 'mplayer', 'screenshots')
    $max = [long]3MB
    if ($modo -eq '2') { $max = [long]::MaxValue }
    $listaPath = Join-Path (Split-Path -Parent $Img) 'LISTA_PARTICAO_ROMS_ORIGINAL.txt'
    $fat.Lista = New-Object IO.StreamWriter($listaPath, $false, [Text.Encoding]::UTF8)

    Write-Host ""
    Write-Host "Analisando (nao copia nada ainda)..."
    $fat.Raiz($Dest, $true, $max, $keep)
    $fat.Lista.Close(); $fat.Lista = $null
    Write-Host ("Original: {0} pastas, {1} arquivos, {2:N2} GB no total." -f $fat.Dirs, $fat.Files, ($fat.Bytes / 1GB))
    Write-Host ("Seria copiado: {0} arquivos, {1:N0} MB (arquivos > 3 MB ficam de fora, exceto em temas/bios/etc.)." -f $fat.CopiedFiles, ($fat.CopiedBytes / 1MB))
    Write-Host ("Lista completa salva em: " + $listaPath)

    $livre = (Get-PSDrive -Name $Dest.Substring(0, 1)).Free
    if ($livre -lt ($fat.CopiedBytes + 100MB)) { Fim "Sem espaco suficiente em $Dest." 'Red' }
    $r = Read-Host "Copiar para $Dest ? (S/N)"
    if ($r -notmatch '^[sSyY]') { Fim "Nada foi copiado." }

    Write-Host "Copiando..."
    $fat.Raiz($Dest, $false, $max, $keep)
    $fs.Close()

    Write-Host ""
    Write-Host "==================================================" -ForegroundColor Green
    Write-Host "                   CONCLUIDO" -ForegroundColor Green
    Write-Host "==================================================" -ForegroundColor Green
    Write-Host ("  Pastas criadas/conferidas: {0}" -f $fat.Dirs)
    Write-Host ("  Arquivos copiados: {0} ({1:N0} MB)" -f $fat.CopiedFiles, ($fat.CopiedBytes / 1MB))
    Write-Host ("  Ja existiam (mantidos) ou grandes demais (ignorados): {0} ignorados grandes" -f $fat.Skipped)
    if ($fat.Failed -gt 0) {
        Write-Host ("  Falhas: {0} (veja abaixo)" -f $fat.Failed) -ForegroundColor Yellow
        $fat.Erros | Select-Object -First 15 | ForEach-Object { Write-Host "    $_" }
    }
    Write-Host "  Proximo passo: ejete o cartao, coloque no R36S e teste o boot e o tema."
    try { [void][System.Windows.Forms.MessageBox]::Show("Concluido. Copiados $($fat.CopiedFiles) arquivos para $Dest", 'Copia concluida', 'OK', 'Information') } catch { }
    Fim ""
}
catch {
    Write-Host ""
    Write-Host ("ERRO: " + $_.Exception.Message) -ForegroundColor Red
    Write-Host "Copie esta mensagem e cole no chat. A imagem original nao foi alterada."
    Fim ""
}
