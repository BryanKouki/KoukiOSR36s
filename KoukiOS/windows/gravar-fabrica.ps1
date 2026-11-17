# gravar-fabrica.ps1 (KoukiOS; derivado de PROG/gravar-fabrica-8gb.ps1)
# Grava o inicio da imagem de fabrica do R36S/GA36 (tudo antes da particao de ROMs, ~1,6 GB)
# em um cartao de QUALQUER tamanho (a partir de ~2 GB) e cria uma particao FAT32 vazia de ROMs com o resto do espaco.
# O Windows so formata FAT32 ate 32 GB: em cartao maior, a particao de ROMs fica com 32 GB.
# ATENCAO: APAGA o cartao escolhido. Nao altera o arquivo .img.
$ErrorActionPreference = 'Stop'

# ---------- administrador ----------
$id = [Security.Principal.WindowsIdentity]::GetCurrent()
$pr = New-Object Security.Principal.WindowsPrincipal($id)
if (-not $pr.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    $a = "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`""
    if ($args.Count -gt 0) { $a += " `"$($args[0])`"" }
    Start-Process powershell -Verb RunAs -ArgumentList $a
    exit
}

function Fim([string]$m, [string]$cor = 'White') {
    if ($m) { Write-Host $m -ForegroundColor $cor }
    Read-Host "Enter para fechar" | Out-Null
    exit
}

function Read-Full($s, [byte[]]$buf, [int]$want) {
    $got = 0
    while ($got -lt $want) {
        $r = $s.Read($buf, $got, $want - $got)
        if ($r -le 0) { break }
        $got += $r
    }
    return $got
}

function Get-RangeHash($s, [long]$startByte, [long]$total) {
    $sha = [Security.Cryptography.SHA256]::Create()
    $buf = New-Object byte[] (4MB)
    [void]$s.Seek($startByte, [IO.SeekOrigin]::Begin)
    $done = [int64]0
    while ($done -lt $total) {
        $want = [int][math]::Min([int64]$buf.Length, [int64]($total - $done))
        $r = Read-Full $s $buf $want
        if ($r -le 0) { break }
        [void]$sha.TransformBlock($buf, 0, $r, $null, 0)
        $done += $r
    }
    [void]$sha.TransformFinalBlock((New-Object byte[] 0), 0, 0)
    return [BitConverter]::ToString($sha.Hash)
}

try {
    Write-Host ""
    Write-Host "===== Imagem de fabrica -> cartao novo =====" -ForegroundColor Cyan

    # ---------- 1. imagem ----------
    $Img = $args[0]
    if (-not $Img) {
        Add-Type -AssemblyName System.Windows.Forms
        $dlg = New-Object System.Windows.Forms.OpenFileDialog
        $dlg.Title = 'Escolha a imagem de FABRICA (.img do cartao de 16 GB)'
        $dlg.Filter = 'Imagens de disco (*.img)|*.img|Todos (*.*)|*.*'
        if ($dlg.ShowDialog() -ne [System.Windows.Forms.DialogResult]::OK) { Fim "Cancelado." }
        $Img = $dlg.FileName
    }
    $src = [IO.File]::Open($Img, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::ReadWrite)
    $mbr = New-Object byte[] 512
    [void](Read-Full $src $mbr 512)
    $sig = '{0:X2}{1:X2}' -f $mbr[510], $mbr[511]
    if ($sig -ne 'C35A' -and $sig -ne '55AA') { Fim "Assinatura inesperada ($sig). Este nao parece o MBR da imagem de fabrica. Nada foi alterado." 'Red' }

    # ---------- 2. achar a ultima particao e validar ----------
    $ents = @()
    for ($i = 0; $i -lt 4; $i++) {
        $o = 446 + 16 * $i
        $t = [int]$mbr[$o + 4]
        if ($t -ne 0) {
            $ents += [pscustomobject]@{
                Idx   = $i
                Tipo  = $t
                Start = [long][BitConverter]::ToUInt32($mbr, $o + 8)
                Count = [long][BitConverter]::ToUInt32($mbr, $o + 12)
            }
        }
    }
    $lastE = $ents | Sort-Object Start | Select-Object -Last 1
    if ($lastE.Tipo -notin 0x0B, 0x0C) { Fim "A ultima particao nao e FAT32 (tipo 0x$('{0:X2}' -f $lastE.Tipo)). Nao sei lidar com isso. Nada foi alterado." 'Red' }
    Write-Host ""
    Write-Host "Entradas do MBR da imagem:" -ForegroundColor Cyan
    $ents | ForEach-Object {
        Write-Host ("  entrada {0}: tipo 0x{1:X2} | inicio {2} | tamanho {3} | fim {4}" -f ($_.Idx + 1), $_.Tipo, $_.Start, $_.Count, ($_.Start + $_.Count))
    }
    # particoes normais precisam terminar antes da ultima; a ESTENDIDA (contem as logicas) e tratada a parte
    $extIdx = @()
    foreach ($e in $ents) {
        if ($e.Idx -eq $lastE.Idx) { continue }
        $ehExt = ($e.Tipo -in 0x05, 0x0F, 0x85)
        if ($ehExt) {
            if ($e.Start -ge $lastE.Start) { Fim "A particao estendida comeca depois da ultima. Layout diferente do esperado. Nada foi alterado." 'Red' }
            $extIdx += $e.Idx
        }
        elseif (($e.Start + $e.Count) -gt $lastE.Start) {
            Fim ("A entrada {0} (tipo 0x{1:X2}) termina depois do inicio da ultima. Layout diferente do esperado. Nada foi alterado. Cole as 'Entradas do MBR' acima no chat." -f ($e.Idx + 1), $e.Tipo) 'Red'
        }
    }
    $lastStart = $lastE.Start
    $bytesAntes = $lastStart * 512

    # rotulo do FAT32 original
    $bs = New-Object byte[] 512
    [void]$src.Seek($lastStart * 512, [IO.SeekOrigin]::Begin)
    [void](Read-Full $src $bs 512)
    $label = 'ROMS'
    if ([Text.Encoding]::ASCII.GetString($bs, 82, 5) -eq 'FAT32') {
        $l = [Text.Encoding]::ASCII.GetString($bs, 71, 11).Trim()
        if ($l -and $l -ne 'NO NAME') { $label = $l }
    }

    # procura tabela Allwinner (informativo)
    $head = New-Object byte[] (36MB)
    [void]$src.Seek(0, [IO.SeekOrigin]::Begin)
    $nh = Read-Full $src $head 36MB
    $txt = [Text.Encoding]::GetEncoding(28591).GetString($head, 0, $nh)
    $pos = $txt.IndexOf('softw411')
    $txt = $null

    # ---------- 3. cartao de destino ----------
    $disks = @(Get-Disk | Where-Object { -not $_.IsSystem -and -not $_.IsBoot -and ($_.BusType -in @('USB', 'SD', 'MMC')) })
    if ($disks.Count -eq 0) { Fim "Nenhum cartao encontrado. Conecte o cartao e rode de novo." 'Yellow' }
    $disks | Format-Table Number, FriendlyName, BusType, @{n = 'GB'; e = { [math]::Round($_.Size / 1GB, 2) } }, PartitionStyle -AutoSize | Out-String | Write-Host
    $n = Read-Host "Numero do disco de DESTINO (o cartao novo)"
    if ($n -notmatch '^\d+$') { Fim "Numero invalido." 'Red' }
    $d = $disks | Where-Object { $_.Number -eq [int]$n }
    if (-not $d) { Fim "Esse disco nao esta na lista. Cancelado." 'Red' }
    $n = [int]$n

    $diskSect = [long]($d.Size / 512)
    $endAl = [long]([math]::Floor($diskSect / 2048) * 2048)
    $newCount = $endAl - $lastStart
    if ($newCount -lt (256MB / 512)) { Fim "O cartao e pequeno demais: sobrariam menos de 256 MB para ROMs." 'Red' }
    # Format-Volume do Windows nao cria FAT32 acima de 32 GB
    $maxFat = [long](32GB / 512)
    $limitado = $false
    if ($newCount -gt $maxFat) { $newCount = $maxFat; $limitado = $true }

    # a estendida nao pode passar do fim do cartao novo: se passar, encurta so o tamanho dela
    $ajustes = @()
    $ajustes += [pscustomobject]@{ Idx = $lastE.Idx; Novo = $newCount; Desc = "ROMs (entrada $($lastE.Idx + 1))" }
    foreach ($ix in $extIdx) {
        $ee = $ents | Where-Object { $_.Idx -eq $ix }
        if (($ee.Start + $ee.Count) -gt $endAl) {
            $ajustes += [pscustomobject]@{ Idx = $ix; Novo = ($endAl - $ee.Start); Desc = "estendida (entrada $($ix + 1)) encurtada para caber no cartao" }
        }
    }

    $imgDrive = (Split-Path -Qualifier $Img).TrimEnd(':')
    $conflito = Get-Partition -DiskNumber $n -ErrorAction SilentlyContinue | Where-Object { $_.DriveLetter -and ("$($_.DriveLetter)" -eq $imgDrive) }
    if ($conflito) { Fim "A imagem esta DENTRO do cartao de destino (unidade ${imgDrive}:). Cancelado." 'Red' }

    # ---------- 4. plano e confirmacao ----------
    Write-Host ""
    Write-Host "PLANO" -ForegroundColor Cyan
    Write-Host ("  Imagem ..........: {0}" -f $Img)
    Write-Host ("  Destino .........: disco {0} - {1} - {2:N2} GB" -f $n, $d.FriendlyName, ($d.Size / 1GB))
    Write-Host ("  Copiar ..........: {0:N2} GB (tudo antes da particao de ROMs, inclusive bootloader)" -f ($bytesAntes / 1GB))
    Write-Host ("  Particao de ROMs : inicio no setor {0}, nova com {1:N2} GB, FAT32, rotulo '{2}', VAZIA" -f $lastStart, ($newCount * 512 / 1GB), $label)
    foreach ($aj in $ajustes) { Write-Host ("  Ajuste no MBR ...: {0} -> tamanho {1} setores" -f $aj.Desc, $aj.Novo) }
    if ($limitado) { Write-Host "  Aviso ...........: cartao maior que 34 GB; a particao de ROMs fica com 32 GB (limite do FAT32 no Windows). O resto fica sem uso." -ForegroundColor Yellow }
    if ($pos -ge 0) { Write-Host ("  Tabela Allwinner (softw411) encontrada em {0:N1} MB: sera copiada sem alteracao." -f ($pos / 1MB)) }
    Write-Host ""
    Write-Host "ISSO APAGA TUDO NO DISCO $n." -ForegroundColor Red
    $c = Read-Host "Para continuar, digite exatamente: GRAVAR $n"
    if ($c -ne "GRAVAR $n") { Fim "Cancelado. Nada foi alterado." }

    # ---------- 5. limpar ----------
    Write-Host "Limpando o cartao..."
    $tmp = Join-Path $env:TEMP "gf_clean.txt"
    "select disk $n`r`nclean`r`nexit" | Set-Content -Encoding ASCII $tmp
    diskpart /s $tmp | Out-Null
    Remove-Item $tmp -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 3
    Set-Disk -Number $n -IsOffline $false -ErrorAction SilentlyContinue
    Set-Disk -Number $n -IsReadOnly $false -ErrorAction SilentlyContinue

    # ---------- 6. gravar o inicio (assinatura original) ----------
    Write-Host "Gravando..."
    $dst = New-Object IO.FileStream("\\.\PhysicalDrive$n", [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::ReadWrite)
    $sector0 = New-Object byte[] 512
    try {
        [void]$src.Seek(0, [IO.SeekOrigin]::Begin)
        $buf = New-Object byte[] (4MB)
        $done = [int64]0
        $lastShown = [int64]0
        while ($done -lt $bytesAntes) {
            $want = [int][math]::Min([int64]$buf.Length, [int64]($bytesAntes - $done))
            $r = Read-Full $src $buf $want
            if ($r -ne $want) { throw "Leitura incompleta da imagem (esperado $want, veio $r)." }
            if ($done -eq 0) {
                foreach ($aj in $ajustes) {
                    $cnt = [BitConverter]::GetBytes([uint32]$aj.Novo)
                    [Array]::Copy($cnt, 0, $buf, 446 + 16 * $aj.Idx + 12, 4)
                }
                [Array]::Copy($buf, 0, $sector0, 0, 512)
            }
            $dst.Write($buf, 0, $r)
            $done += $r
            if (($done - $lastShown) -ge 256MB) {
                Write-Host ("  {0:N2} / {1:N2} GB" -f ($done / 1GB), ($bytesAntes / 1GB))
                $lastShown = $done
            }
        }
        $dst.Flush()
    }
    finally { $dst.Close() }
    Write-Host ("  {0:N2} GB gravados." -f ($bytesAntes / 1GB)) -ForegroundColor Green

    # ---------- 7. verificar (do setor 1 em diante) ----------
    Write-Host "Verificando..."
    $total = $bytesAntes - 512
    $h1 = Get-RangeHash $src 512 $total
    $rd = New-Object IO.FileStream("\\.\PhysicalDrive$n", [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::ReadWrite)
    try { $h2 = Get-RangeHash $rd 512 $total } finally { $rd.Close() }
    if ($h1 -ne $h2) { Fim "VERIFICACAO FALHOU: o que foi lido do cartao difere da imagem. O cartao pode estar com defeito." 'Red' }
    Write-Host "  Confere com a imagem." -ForegroundColor Green

    # ---------- 8. assinatura 55AA para o Windows enxergar a particao de ROMs ----------
    $sector0[510] = 0x55
    $sector0[511] = 0xAA
    $w = New-Object IO.FileStream("\\.\PhysicalDrive$n", [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::ReadWrite)
    try { $w.Write($sector0, 0, 512); $w.Flush() } finally { $w.Close() }
    Start-Sleep -Seconds 3
    Set-Disk -Number $n -IsOffline $true -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2
    Set-Disk -Number $n -IsOffline $false -ErrorAction SilentlyContinue
    Update-Disk -Number $n -ErrorAction SilentlyContinue

    $p = $null
    for ($t = 0; $t -lt 10 -and -not $p; $t++) {
        Start-Sleep -Seconds 2
        $p = Get-Partition -DiskNumber $n -ErrorAction SilentlyContinue | Where-Object { $_.Offset -eq ($lastStart * 512) }
    }
    if (-not $p) {
        Fim "Gravei o sistema, mas o Windows nao mostrou a particao de ROMs. Ejete e reconecte o cartao; se ela aparecer sem letra ou como RAW, formate SO ELA como FAT32 (rotulo $label). NAO formate as outras." 'Yellow'
    }

    # ---------- 9. formatar so a particao de ROMs ----------
    Write-Host "Formatando a particao de ROMs (FAT32, '$label')..."
    if (-not $p.DriveLetter) {
        $p | Add-PartitionAccessPath -AssignDriveLetter -ErrorAction SilentlyContinue
        $p = Get-Partition -DiskNumber $n | Where-Object { $_.Offset -eq ($lastStart * 512) }
    }
    $p | Format-Volume -FileSystem FAT32 -NewFileSystemLabel $label -Confirm:$false | Out-Null
    $p = Get-Partition -DiskNumber $n | Where-Object { $_.Offset -eq ($lastStart * 512) }

    Write-Host ""
    $letra = "$($p.DriveLetter):"
    $gbSist = '{0:N2}' -f ($bytesAntes / 1GB)
    $gbRoms = '{0:N2}' -f ($newCount * 512 / 1GB)
    Write-Host "==================================================" -ForegroundColor Green
    Write-Host "           CARTAO CRIADO COM SUCESSO" -ForegroundColor Green
    Write-Host "==================================================" -ForegroundColor Green
    Write-Host "  [OK] Cartao limpo e sistema de fabrica gravado ($gbSist GB)"
    Write-Host "  [OK] Conferido: o que foi gravado e igual a imagem (SHA-256)"
    Write-Host "  [OK] Particao de ROMs criada: unidade $letra  ($gbRoms GB, FAT32, rotulo '$label')"
    Write-Host "  [OK] Tabela de particoes ajustada ao tamanho do cartao"
    Write-Host ""
    Write-Host "  PROXIMOS PASSOS" -ForegroundColor Cyan
    Write-Host "   1. Copie as ROMs para a unidade $letra"
    Write-Host "   2. Ejete o cartao com seguranca e teste no aparelho"
    Write-Host "   3. O Windows pode oferecer FORMATAR outras unidades pequenas desse cartao: CANCELAR"
    Write-Host "   4. A assinatura do MBR ficou 55 AA (o original era C3 5A). Se o aparelho NAO ligar,"
    Write-Host "      volte os bytes 510-511 do setor 0 para C3 5A e teste de novo."
    Write-Host "==================================================" -ForegroundColor Green
    $msg = "CARTAO CRIADO COM SUCESSO`r`n`r`nSistema de fabrica gravado e conferido ($gbSist GB).`r`nParticao de ROMs: unidade $letra ($gbRoms GB, FAT32, '$label').`r`n`r`nCopie as ROMs, ejete com seguranca e teste no aparelho.`r`nSe o Windows oferecer formatar outras unidades desse cartao, clique em Cancelar."
    try {
        Add-Type -AssemblyName System.Windows.Forms
        [void][System.Windows.Forms.MessageBox]::Show($msg, 'Cartao criado com sucesso', 'OK', 'Information')
    } catch { }
    Fim ""
}
catch {
    Write-Host ""
    Write-Host ("ERRO: " + $_.Exception.Message) -ForegroundColor Red
    Write-Host "Se o cartao ja foi limpo, ele esta incompleto: rode o script de novo. A imagem de fabrica nao foi alterada."
    Fim ""
}
