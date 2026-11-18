using System;
using System.IO;
using System.Linq;
using System.Threading;
using Kouki;

static class Testes
{
    static int falhas;
    static void Ok(bool c, string o) { Console.WriteLine((c ? "ok   " : "FALHA") + " " + o); if (!c) falhas++; }

    static int Main(string[] a)
    {
        string img = a[0], tmp = a[1], roms = a[2];
        var nada = CancellationToken.None;
        Action<string> log = s => Console.WriteLine("     " + s);

        // 1) plano de gravação contra um disco fictício (nada é aberto para escrita)
        var p = Cartao.Planejar(img, new Disco { Numero = 99, Nome = "teste", Tamanho = 15931539456, Barramento = "SD" });
        Ok(p.Roms.Inicio == 3383336 && p.BytesSistema == 3383336L * 512, $"plano 16 GB: ROMs no setor {p.Roms.Inicio}, sistema {p.BytesSistema / 1e9:0.00} GB");
        Ok(p.NovoTamanhoRoms * 512 / 1e9 > 14 && !p.RomsLimitadaA32GB && p.Rotulo == "ROMS", $"ROMS nova {p.NovoTamanhoRoms * 512 / 1e9:0.0} GB, rótulo {p.Rotulo}");
        var p64 = Cartao.Planejar(img, new Disco { Numero = 99, Tamanho = 64L * 1000 * 1000 * 1000 });
        Ok(p64.RomsLimitadaA32GB && p64.NovoTamanhoRoms * 512 == 32L << 30, "cartão de 64 GB: ROMS limitada a 32 GB");
        try { Cartao.Planejar(img, new Disco { Numero = 99, Tamanho = 1700L * 1000 * 1000 }); Ok(false, "cartão pequeno recusado"); }
        catch (Exception e) { Ok(e.Message.Contains("pequeno"), "cartão pequeno recusado"); }

        // 2) estrutura de fábrica de dentro da imagem (só leitura)
        string est = Path.Combine(tmp, "estrutura");
        Directory.CreateDirectory(est);
        Cartao.CopiarEstrutura(img, est, false, log, f => { }, nada);
        Ok(Directory.Exists(Path.Combine(est, "gba")) && !Directory.Exists(Path.Combine(est, "System Volume Information")) && Directory.GetFiles(est, "gamelist.xml", SearchOption.AllDirectories).Length > 0,
           "estrutura copiada (pastas + gamelists)");

        // 3) instalar / estado / desligar / desinstalar / remover numa pasta qualquer
        string cart = Path.Combine(tmp, "card");
        Directory.CreateDirectory(cart);
        Instalacao.Instalar(cart, log);
        Ok(File.Exists(Path.Combine(cart, "koukios", "kouki")) && File.Exists(Path.Combine(cart, "backup", "ee_backup_config.tar.gz")), "instalar copia binário e ativação");
        Ok(Instalacao.Estado(cart).Contains("Ativação pendente"), "estado: " + Instalacao.Estado(cart));
        File.Move(Path.Combine(cart, "backup", "ee_backup_config.tar.gz"), Path.Combine(cart, "backup", "restored_01_ee_backup_config.tar.gz"));
        Ok(Instalacao.Estado(cart).Contains("Ativo no sistema"), "depois do boot: " + Instalacao.Estado(cart));
        Instalacao.Ligar(cart, false, log);
        Ok(Instalacao.Estado(cart).Contains("DESLIGADO"), "desligar");
        File.WriteAllText(Path.Combine(cart, "backup", "ee_backup_config.tar.gz"), "backup do usuário");
        try { Instalacao.Desinstalar(cart, log); Ok(false, "não sobrescreve backup do usuário"); }
        catch (Exception e) { Ok(e.Message.Contains("restaurado"), "não sobrescreve backup do usuário"); }
        File.Delete(Path.Combine(cart, "backup", "ee_backup_config.tar.gz"));
        Instalacao.Desinstalar(cart, log);
        Ok(Instalacao.Estado(cart).Contains("Desinstalação pendente"), "desinstalar prepara o tar vazio");
        Directory.CreateDirectory(Path.Combine(cart, "koukios", "labels_manual", "gba"));
        Instalacao.RemoverArquivos(cart, true, log);
        Ok(!File.Exists(Path.Combine(cart, "koukios", "kouki")) && Directory.Exists(Path.Combine(cart, "koukios", "labels_manual")), "remover mantém capas");

        // 4) ROMs por extensão
        Ok(Roms.Destino("x.gba", out _) == "gba" && Roms.Destino("x.sfc", out _) == "snes" && Roms.Destino("x.md", out _) == "megadrive", "extensões claras");
        Ok(Roms.Destino("x.zip", out var m1) == null && m1.Contains("vários"), "zip pede console");
        Ok(Roms.Destino("x.3ds", out var m2) == null && m2.Contains("3DS"), "3DS recusado");

        // 5) labels no fixture (sem internet) e conferência do formato
        Labels.Gerar(roms, false, false, log, f => { }, nada);
        string pack = Path.Combine(roms, "koukios", "labels", "gba.pack");
        var d = File.ReadAllBytes(pack);
        Ok(d.Length == 12 + 8 + 32768 && BitConverter.ToUInt32(d, 12) == Labels.Fnv1a("Pokemon - Emerald Version (USA).gba"), "pack gba: 1 label, hash certo");
        Ok(Labels.Normalizar("Pokemon Esmeralda PT BR.gba") == "pokemon esmeralda", "normalização de nome");
        // portrait box on a wide label (Master System 2.32): the whole cover, centred, border-colour bands, not stretched
        using (var box = new System.Drawing.Bitmap(70, 100))
        {
            using (var g = System.Drawing.Graphics.FromImage(box)) { g.Clear(System.Drawing.Color.Blue); g.FillRectangle(System.Drawing.Brushes.Red, 5, 5, 60, 90); }
            var t = Labels.Para565(box, 2.32, 0.5);
            Func<int, int, int> px = (x, y) => t[(y * 128 + x) * 2] | (t[(y * 128 + x) * 2 + 1] << 8);
            Ok(px(64, 64) == 0xF800 && px(2, 64) == 0x001F && px(125, 64) == 0x001F, "label: capa inteira sem esticar quando o corte perderia > 30%");
        }
        // label finder (offline parts): ROM header, CRC32, saving a choice with the user's crop
        string romT = Path.Combine(tmp, "hdr.gba");
        var hdrB = new byte[0x200];
        System.Text.Encoding.ASCII.GetBytes("POKEMON EMERBPEE").CopyTo(hdrB, 0xA0);
        File.WriteAllBytes(romT, hdrB);
        Ok(Labels.Cabecalho(romT) == "POKEMON EMER (BPEE)", "label: nome do cabeçalho da ROM GBA: " + Labels.Cabecalho(romT));
        File.WriteAllBytes(romT, System.Text.Encoding.ASCII.GetBytes("123456789"));
        Ok(Labels.Crc32(romT) == 0xCBF43926, "CRC32 (valor de referência)");
        string fakeCard = Path.Combine(tmp, "card_gl");
        if (Directory.Exists(fakeCard)) Directory.Delete(fakeCard, true);
        Directory.CreateDirectory(Path.Combine(fakeCard, ".local"));
        File.WriteAllText(Path.Combine(fakeCard, ".local", "launcher.sh"), "/usr/bin/puppy\n");
        Directory.CreateDirectory(Path.Combine(fakeCard, "roms", "gba"));
        File.Copy(Path.Combine(roms, "gba", "Pokemon - Emerald Version (USA).gba"), Path.Combine(fakeCard, "roms", "gba", "Emerald.gba"));
        using (var cover = new System.Drawing.Bitmap(100, 140))
        {
            using (var gr = System.Drawing.Graphics.FromImage(cover)) gr.Clear(System.Drawing.Color.Green);
            Labels.Escolher(fakeCard, "gba", "Emerald.gba", cover, 0.0, log);
        }
        var packG = File.ReadAllBytes(Path.Combine(fakeCard, "koukios", "labels", "gba.pack"));
        Ok(File.Exists(Path.Combine(fakeCard, "koukios", "labels_manual", "gba", "Emerald.png")) && BitConverter.ToUInt32(packG, 12) == Labels.Fnv1a("Emerald.gba"),
           "label: escolha guardada em labels_manual e só o gba.pack refeito");
        // config.txt keys written by the Studio, the rest kept
        Instalacao.ConfigGravar(fakeCard, "lang", "en");
        Instalacao.ConfigGravar(fakeCard, "ds_emu", "1");
        Instalacao.ConfigGravar(fakeCard, "ds_emu", "2");
        Ok(Instalacao.ConfigLer(fakeCard, "ds_emu") == "2" && Instalacao.ConfigLer(fakeCard, "lang") == "en" &&
           File.ReadAllText(Path.Combine(fakeCard, "koukios", "config.txt")).Split('\n').Count(l => l.StartsWith("ds_emu")) == 1, "config.txt: chave trocada, resto mantido");
        // DraStic from the factory image (ext4 /storage, read-only) to the full-KoukiOS card
        DraStic.Importar(img, fakeCard, log);
        string dr = Path.Combine(fakeCard, "koukios", "drastic");
        var dBin = File.ReadAllBytes(Path.Combine(dr, "drastic"));
        Ok(dBin.Length == 1385512 && dBin[0] == 0x7F && dBin[1] == (byte)'E' && File.Exists(Path.Combine(dr, "config", "drastic.cfg")) &&
           File.Exists(Path.Combine(dr, "system", "drastic_bios_arm9.bin")) && Instalacao.ConfigLer(fakeCard, "ds_emu") == "2",
           "DraStic copiado da imagem de fábrica (ELF de 1385512 B, config, system) e escolhido");
        File.WriteAllText(Path.Combine(dr, "config", "drastic.cfg"), "minha config");
        DraStic.Importar(img, fakeCard, log);
        Ok(File.ReadAllText(Path.Combine(dr, "config", "drastic.cfg")) == "minha config", "DraStic: importar de novo mantém a config do usuário");
        // "Atualizar o sistema do cartão": on a copy of the goodluckOS image (the card the Studio writes has the same bytes)
        string glImg = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(img)), "..", "goodluck_base_a33_panel2", "goodluckOS-GA36-MB-A33-Rhododendron.img");
        if (File.Exists(glImg))
        {
            string copia = Path.Combine(tmp, "gl.img");
            File.Copy(glImg, copia, true);
            var linhas = new System.Collections.Generic.List<string>();
            using (var s = new FileStream(copia, FileMode.Open, FileAccess.ReadWrite)) Cartao.AplicarMarca(s, linhas.Add);
            using (var s = new FileStream(copia, FileMode.Open, FileAccess.ReadWrite)) Cartao.AplicarMarca(s, linhas.Add);
            Ok(linhas.Count == 2 && linhas[0].Contains("13 trechos novos") && linhas[1].Contains("já atualizado (13"), "sistema do cartão: aplica 13 trechos, 2ª vez nada: " + string.Join(" / ", linhas));
            bool recusou = false;
            try { using (var s = new FileStream(img, FileMode.Open, FileAccess.Read)) Cartao.ConferirMarca(s, out _); }
            catch (InvalidDataException) { recusou = true; }
            Ok(recusou, "sistema do cartão: imagem de fábrica (outro sistema) recusada sem escrever");
            File.Delete(copia);
        }
        else Ok(false, "imagem goodluckOS não encontrada para o teste do sistema do cartão");
        // lista de ROMs para testar no aparelho (item 7)
        string lista = Roms.ListaTeste(roms, log);
        string csvTeste = File.ReadAllText(Path.Combine(roms, "koukios", "ROMS_TEST.csv"));
        Ok(File.Exists(lista) && csvTeste.TrimStart('﻿').StartsWith("Console,") && csvTeste.Contains("Advance Wars (USA).gba") && csvTeste.Contains("Abre?"),
           "lista de ROMs para teste (csv + md)");
        // gamelist de fábrica com jogo que não está no cartão não vira sistema nas labels
        string fant = Path.Combine(tmp, "fantasma");
        if (Directory.Exists(fant)) Directory.Delete(fant, true);
        Directory.CreateDirectory(Path.Combine(fant, "dreamcast"));
        File.WriteAllText(Path.Combine(fant, "dreamcast", "gamelist.xml"),
            "<gameList><game><path>./Sonic Adventure (USA).chd</path><image>./img/sonic.png</image></game></gameList>");
        Labels.Gerar(fant, false, false, log, f => { }, nada);
        Ok(!File.Exists(Path.Combine(fant, "koukios", "labels", "dreamcast.pack")), "labels: entradas fantasma do gamelist ignoradas");

        // 5a) saves: listar, backup, lixeira, restaurar (cartão falso no padrão do EmuELEC)
        string sc = Path.Combine(tmp, "saves_cartao"), spc = Path.Combine(tmp, "saves_pc");
        if (Directory.Exists(sc)) Directory.Delete(sc, true);
        if (Directory.Exists(spc)) Directory.Delete(spc, true);
        Directory.CreateDirectory(Path.Combine(sc, "gba"));
        Directory.CreateDirectory(Path.Combine(sc, "savestates", "gba", "mGBA"));
        Directory.CreateDirectory(Path.Combine(sc, "koukios"));
        File.WriteAllText(Path.Combine(sc, "gba", "Zelda (USA).gba"), "rom");
        File.WriteAllText(Path.Combine(sc, "gba", "Zelda (USA).srm"), "v1");
        File.WriteAllText(Path.Combine(sc, "savestates", "gba", "mGBA", "Zelda (USA).state2"), "st");
        File.WriteAllText(Path.Combine(sc, "savestates", "gba", "mGBA", "Zelda (USA).state2.png"), "png");
        File.WriteAllText(Path.Combine(sc, "koukios", "x.srm"), "não é save do usuário");
        Ok(Saves.Tipo("a.state.auto", out var sn, out var st) && sn == "a" && st == "auto" && !Saves.Tipo("a.state1.png", out _, out _), "saves: tipos");
        var ls = Saves.Listar(sc);
        Ok(ls.Count == 2 && ls.Any(x => x.Rel == "gba/Zelda (USA).srm") && ls.Any(x => x.Tipo == "state 2"), "saves: lista " + string.Join(", ", ls.Select(x => x.Rel)));
        string bk = Saves.Backup(sc, ls, spc, log);
        Ok(File.Exists(Path.Combine(bk, "savestates", "gba", "mGBA", "Zelda (USA).state2.png")) && File.Exists(Path.Combine(bk, "gba", "Zelda (USA).srm")), "saves: backup com miniatura");
        Saves.ParaLixeira(sc, ls.First(x => x.Tipo == "save"));
        ls = Saves.Listar(sc);
        Ok(!File.Exists(Path.Combine(sc, "gba", "Zelda (USA).srm")) && ls.Count(x => x.Lote != null) == 1, "saves: lixeira tira o save do lugar");
        File.WriteAllText(Path.Combine(sc, "gba", "Zelda (USA).srm"), "v2"); // o jogo criou um save novo
        Saves.RestaurarLixeira(sc, ls.First(x => x.Lote != null), log);
        ls = Saves.Listar(sc);
        Ok(File.ReadAllText(Path.Combine(sc, "gba", "Zelda (USA).srm")) == "v1" && ls.Count(x => x.Lote != null) == 1, "saves: restaurar guarda o save novo na lixeira");
        File.WriteAllText(Path.Combine(sc, "gba", "Zelda (USA).srm"), "v3");
        Saves.RestaurarBackup(sc, bk, log);
        Ok(File.ReadAllText(Path.Combine(sc, "gba", "Zelda (USA).srm")) == "v1" && Saves.Listar(sc).Count(x => x.Lote != null) == 2, "saves: restaurar backup do PC");
        try { Saves.RestaurarBackup(sc, spc, log); Ok(false, "saves: recusa pasta errada"); }
        catch (Exception e) { Ok(e.Message.Contains(Saves.PREFIXO_BACKUP), "saves: recusa pasta errada"); }

        // 5a2) dsperate.ini: ours, already written back by DSperate (it adds [net]); reinstall refreshes only [padhotkeys]
        {
            string onCard = "# DSperate settings shipped by KoukiOS for the R36S (old header line)\n# more of the old header\n\n" +
                            "[padhotkeys]\nmodifier = back\nquit = mod+start\npause = mod+north\n\n[net]\nmac_suffix = 7654371\n";
            string ours = "# DSperate settings shipped by KoukiOS for the R36S (new header)\n\n[padhotkeys]\nmodifier = back\n" +
                          "quit = mod+start\npause = mod+north\nlayout_next = +righttrigger\nlayout_prev = none\nscreen_swap = +lefttrigger\n";
            string m = Instalacao.MergePadHotkeys(onCard, ours);
            Ok(m.Contains("screen_swap = +lefttrigger") && m.Contains("mac_suffix = 7654371") && m.Contains("(new header)") &&
               !m.Contains("old header") && m.Split(new[] { "[padhotkeys]" }, StringSplitOptions.None).Length == 2,
               "dsperate.ini: hotkeys updated, DSperate's [net] kept");
        }

        // 5b) bootlogo da imagem de fábrica
        Ok(Bootlogo(img, p), "bootlogo.bmp achado na FAT16 da imagem de fábrica");

        // 5c) opcional: imagem do goodluckOS (--goodluck <img>)
        int gi = Array.IndexOf(a, "--goodluck");
        if (gi > 0 && gi + 1 < a.Length)
        {
            string gimg = a[gi + 1];
            var gp = Cartao.Planejar(gimg, new Disco { Numero = 99, Tamanho = 15931539456 });
            Ok(gp.Goodluck && gp.Rotulo == "KOUKIOS" && gp.Roms.Inicio == 1048576, $"goodluck: plano HOME no setor {gp.Roms.Inicio}");
            Ok(Bootlogo(gimg, gp), "goodluck: bootlogo.bmp achado");
            Ok(gp.Marca != null && gp.Marca.Count == 11, "goodluck: marca KoukiOS confere com a imagem: " + (gp.MarcaMotivo ?? gp.Marca.Count + " trechos"));
            // sobreposição em blocos de 4 KB (cortando os trechos), como na gravação: só os trechos mudam
            if (gp.Marca != null)
            {
                bool certo = true;
                using (var f = File.OpenRead(gimg))
                    foreach (var (ofs, novo) in gp.Marca)
                    {
                        long ini = ofs - 4096 - 123, fim = ofs + novo.Length + 4096;
                        var orig = new byte[fim - ini];
                        f.Seek(ini, SeekOrigin.Begin);
                        f.Read(orig, 0, orig.Length);
                        var saida = (byte[])orig.Clone();
                        for (long pos = ini; pos < fim; pos += 4096)
                        {
                            int n = (int)Math.Min(4096, fim - pos);
                            var b = new byte[n];
                            Array.Copy(saida, pos - ini, b, 0, n);
                            Cartao.SobreporBootlogo(gp, b, pos, n);
                            Array.Copy(b, 0, saida, pos - ini, n);
                        }
                        for (long i = ini; i < fim; i++)
                        {
                            bool dentro = i >= ofs && i < ofs + novo.Length;
                            byte esperado = dentro ? novo[i - ofs] : orig[i - ini];
                            bool outroTrecho = gp.Marca.Exists(m => i >= m.ofs && i < m.ofs + m.novo.Length);
                            if (!outroTrecho && saida[i - ini] != esperado || dentro && saida[i - ini] != esperado) { certo = false; break; }
                        }
                    }
                Ok(certo, "goodluck: gravação troca exatamente os trechos da marca");
            }
            string home = Path.Combine(tmp, "glhome");
            Directory.CreateDirectory(home);
            Cartao.CopiarEstrutura(gimg, home, false, log, f => { }, nada);
            Ok(Instalacao.Goodluck(home) && Directory.Exists(Path.Combine(home, "roms", "gba")), "goodluck: HOME copiada (launcher + roms)");
            Instalacao.Instalar(home, log);
            Instalacao.Instalar(home, log); // reinstalar não duplica bloco nem perde o backup original
            string apps = File.ReadAllText(Path.Combine(home, "apps.puppy"));
            Ok(apps.Split(new[] { ">>> KoukiOS" }, StringSplitOptions.None).Length == 2 && apps.Contains("Example Entry"), "goodluck: apps.puppy com um bloco e o original preservado");
            Ok(File.ReadAllText(Path.Combine(home, "koukios", "original", "launcher.sh")).Contains("/usr/bin/puppy"), "goodluck: launcher original guardado");
            Ok(File.ReadAllText(Path.Combine(home, ".local", "launcher.sh")).Contains("/home/player/koukios") && !File.ReadAllText(Path.Combine(home, ".local", "launcher.sh")).Contains("\r"),
               "goodluck: launcher do KoukiOS (LF)");
            Ok(Instalacao.Estado(home).Contains("Ativo"), "goodluck: " + Instalacao.Estado(home));
            string md = Path.Combine(tmp, "Sonic (USA).md"), n64 = Path.Combine(tmp, "Mario (USA).z64");
            File.WriteAllText(md, "x");
            File.WriteAllText(n64, "x");
            Roms.Copiar(home, new[] { (md, "megadrive"), (n64, "n64") }, log, f => { }, nada);
            Ok(File.Exists(Path.Combine(home, "roms", "genesis", "Sonic (USA).md")) && !Directory.Exists(Path.Combine(home, "roms", "n64")),
               "goodluck: megadrive vai para roms\\genesis; sem emulador fica de fora");
            Instalacao.Desinstalar(home, log);
            Ok(!File.ReadAllText(Path.Combine(home, "apps.puppy")).Contains("KoukiOS") &&
               File.ReadAllText(Path.Combine(home, ".local", "launcher.sh")).Contains("/usr/bin/puppy"), "goodluck: desinstalar devolve launcher e apps.puppy");
        }

        // 6) opcional: capas pela internet (libretro-thumbnails)
        if (a.Contains("--internet"))
        {
            Labels.Gerar(roms, true, false, log, f => { }, nada);
            var capas = Directory.GetFiles(Path.Combine(roms, "koukios", "labels_manual"), "*.png", SearchOption.AllDirectories);
            foreach (var c in capas) Console.WriteLine("     capa: " + c.Substring(roms.Length));
            Ok(capas.Length >= 5, $"capas baixadas: {capas.Length}");
        }

        Console.WriteLine(falhas == 0 ? "TODOS OK" : $"{falhas} FALHA(S)");
        return falhas;
    }

    // os trechos achados, juntos, têm de formar um BMP 640x480 de 24 bits
    static bool Bootlogo(string img, PlanoGravacao p)
    {
        if (p.Bootlogo == null) return false;
        var m = new MemoryStream();
        using (var f = File.OpenRead(img))
            foreach (var (ofs, len) in p.Bootlogo)
            {
                var b = new byte[len];
                f.Seek(ofs, SeekOrigin.Begin);
                f.Read(b, 0, len);
                m.Write(b, 0, len);
            }
        var d = m.ToArray();
        return d.Length == Cartao.TAM_BOOTLOGO && d[0] == 'B' && d[1] == 'M' && BitConverter.ToInt32(d, 18) == 640 && BitConverter.ToInt16(d, 28) == 24;
    }
}
