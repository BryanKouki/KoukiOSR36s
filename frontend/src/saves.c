#define _DEFAULT_SOURCE /* glibc sync() and mkdir() with -std=c11 */
#include "saves.h"
#include "lang.h"
#include "library.h"
#include <SDL.h>
#include <dirent.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/stat.h>
#include <time.h>
#ifdef _WIN32
#include <direct.h>
#define make_dir(p) _mkdir(p)
#else
#include <unistd.h>
#define make_dir(p) mkdir(p, 0755)
#endif

Save saves[MAX_SAVES];
int nsaves;
static char root[256], data_dir_[256], msg[160];
static uint32_t hash_stem[MAX_GAMES];
static int hashes;

int saves_kind(const char *name, char *kind, char *stem, int size)
{
    static const char *const EXTS[] = {"srm", "sav", "dsv", "eep", "sra", "fla", "mpk", "mcd", "mcr", "rtc"};
    const char *p = strrchr(name, '.');
    if (!p || p == name) return 0;
    const char *ext = p + 1;
    size_t cut = (size_t)(p - name);
    if (!strcmp(ext, "auto")) { /* x.state.auto */
        if (cut < 7 || strncmp(p - 6, ".state", 6)) return 0;
        strcpy(kind, "auto");
        cut -= 6;
    } else if (!strncmp(ext, "state", 5)) { /* x.state, x.state1 ... (the thumbnail x.state1.png is not included) */
        for (const char *d = ext + 5; *d; d++)
            if (*d < '0' || *d > '9' || d - ext > 7) return 0;
        if (ext[5]) snprintf(kind, 12, "state %s", ext + 5);
        else strcpy(kind, "state");
    } else {
        int ok = 0;
        for (int i = 0; i < (int)(sizeof EXTS / sizeof EXTS[0]); i++) ok |= !strcmp(ext, EXTS[i]);
        if (!ok) return 0;
        strcpy(kind, "save");
    }
    if (cut >= (size_t)size) cut = (size_t)size - 1;
    memcpy(stem, name, cut);
    stem[cut] = 0;
    return 1;
}

void saves_init(const char *data_dir)
{
    snprintf(data_dir_, sizeof data_dir_, "%s", data_dir);
    lib_real(lib_goodluck ? "/home/player" : "/storage/roms", root, sizeof root);
    static const char *const OLD[2][2] = {{"lixeira_saves", "saves_trash"}, {"backup_saves", "saves_backup"}};
    for (int i = 0; i < 2; i++) { /* folders of versions before the English names: renamed once, nothing lost */
        char a[512], b[512];
        snprintf(a, sizeof a, "%s/%s", data_dir, OLD[i][0]);
        snprintf(b, sizeof b, "%s/%s", data_dir, OLD[i][1]);
        if (access(a, F_OK) == 0 && access(b, F_OK) != 0 && rename(a, b) == 0) SDL_Log("saves: %s -> %s", OLD[i][0], OLD[i][1]);
    }
}

const char *saves_msg(void) { return msg; }

static int game_of(const char *stem)
{
    if (!hashes) { /* ROM name without extension, once */
        for (int g = 0; g < ngames; g++) {
            char n[256];
            const char *a = lib_str(games[g].fname), *b = strrchr(a, '/');
            snprintf(n, sizeof n, "%s", b ? b + 1 : a);
            char *e = strrchr(n, '.');
            if (e) *e = 0;
            hash_stem[g] = lib_hash(n);
        }
        hashes = 1;
    }
    uint32_t h = lib_hash(stem);
    for (int g = 0; g < ngames; g++)
        if (hash_stem[g] == h) return g;
    return -1;
}

/* goes down depth folder levels; at the root skips koukios and savestates (that one is scanned separately) */
static void walk(const char *abs, const char *rel, int depth, const char *batch)
{
    DIR *d = opendir(abs);
    if (!d) return;
    struct dirent *e;
    while ((e = readdir(d)) && nsaves < MAX_SAVES) {
        const char *n = e->d_name;
        if (!strcmp(n, ".") || !strcmp(n, "..")) continue;
        if (!rel[0] && !batch[0] && (!strcmp(n, "koukios") || !strcmp(n, "savestates"))) continue;
        char a[512], r[256];
        snprintf(a, sizeof a, "%s/%s", abs, n);
        snprintf(r, sizeof r, "%s%s%s", rel, rel[0] ? "/" : "", n);
        struct stat st;
        if (stat(a, &st)) continue;
        if (S_ISDIR(st.st_mode)) {
            if (depth > 0) walk(a, r, depth - 1, batch);
            continue;
        }
        Save *s = &saves[nsaves];
        if (strlen(r) >= sizeof s->rel || !saves_kind(n, s->kind, s->stem, sizeof s->stem)) continue;
        strcpy(s->rel, r);
        snprintf(s->batch, sizeof s->batch, "%s", batch);
        s->size = (uint32_t)st.st_size;
        s->game = game_of(s->stem);
        nsaves++;
    }
    closedir(d);
}

static int cmp_save(const void *a, const void *b)
{
    const Save *x = a, *y = b;
    int c = strcmp(x->stem, y->stem);
    return c ? c : strcmp(x->kind, y->kind);
}

int saves_list(void)
{
    char a[512];
    nsaves = 0;
    if (lib_goodluck) {
        snprintf(a, sizeof a, "%s/.config/retroarch/saves", root);
        walk(a, ".config/retroarch/saves", 3, "");
        snprintf(a, sizeof a, "%s/.config/retroarch/states", root);
        walk(a, ".config/retroarch/states", 3, "");
    } else {
        walk(root, "", 2, "");                 /* .srm next to the ROM */
        snprintf(a, sizeof a, "%s/savestates", root);
        walk(a, "savestates", 3, "");          /* savestates/<system>/[core/] */
    }
    int in_use = nsaves;
    qsort(saves, (size_t)in_use, sizeof saves[0], cmp_save);
    snprintf(a, sizeof a, "%s/saves_trash", data_dir_);
    DIR *d = opendir(a);
    struct dirent *e;
    while (d && (e = readdir(d))) {
        if (e->d_name[0] == '.' || strlen(e->d_name) >= sizeof saves[0].batch) continue;
        char l[512];
        snprintf(l, sizeof l, "%s/%s", a, e->d_name);
        walk(l, "", 8, e->d_name);
    }
    if (d) closedir(d);
    qsort(saves + in_use, (size_t)(nsaves - in_use), sizeof saves[0], cmp_save);
    return nsaves;
}

/* ---------- arquivos ---------- */
static int exists(const char *c)
{
    struct stat st;
    return !stat(c, &st);
}

static void dirs_of(const char *filename) /* mkdir -p of the file's folder */
{
    char t[512];
    snprintf(t, sizeof t, "%s", filename);
    for (char *p = t + 1; *p; p++)
        if (*p == '/') { *p = 0; make_dir(t); *p = '/'; }
}

static int copy_file(const char *a, const char *b)
{
    static char buf[64 * 1024];
    FILE *i = fopen(a, "rb");
    if (!i) return -1;
    dirs_of(b);
    FILE *o = fopen(b, "wb");
    if (!o) { fclose(i); return -1; }
    int err = 0;
    for (size_t n; (n = fread(buf, 1, sizeof buf, i)) > 0;)
        if (fwrite(buf, 1, n, o) != n) { err = 1; break; }
    err |= ferror(i);
    fclose(i);
    err |= fclose(o) != 0;
    if (err) remove(b); /* no half-made copy */
    return err ? -1 : 0;
}

static int do_move(const char *a, const char *b) /* rename; across partitions, copy and only then remove the original */
{
    dirs_of(b);
    if (!rename(a, b)) return 0;
    if (copy_file(a, b)) return -1;
    return remove(a);
}

/* applies f to the save and, if present, to the state thumbnail (x.state1.png) */
static int with_png(int (*f)(const char *, const char *), const char *a, const char *b)
{
    if (f(a, b)) return -1;
    char pa[520], pb[520];
    snprintf(pa, sizeof pa, "%s.png", a);
    snprintf(pb, sizeof pb, "%s.png", b);
    if (exists(pa)) f(pa, pb);
    return 0;
}

static void sincronizar(void)
{
#ifndef _WIN32
    sync(); /* FAT32: the device may be powered off right after */
#endif
}

/* <data>/<base>/<date>[-k]/<rel> that does not exist yet; batch receives the date folder */
static void free_name(const char *base, const char *rel, char *out, int size, char *batch, int tl)
{
    char d[24];
    time_t t = time(NULL);
    strftime(d, sizeof d, "%Y%m%d-%H%M%S", localtime(&t));
    for (int k = 0; k < 100; k++) {
        if (k) snprintf(batch, (size_t)tl, "%s-%d", d, k);
        else snprintf(batch, (size_t)tl, "%s", d);
        snprintf(out, (size_t)size, "%s/%s/%s/%s", data_dir_, base, batch, rel);
        if (!exists(out)) return;
    }
}

int saves_backup(int i)
{
    char a[512], b[512], batch[24] = "";
    int n = 0, err = 0;
    for (int k = i < 0 ? 0 : i; k < nsaves && (i < 0 || k == i); k++) {
        if (saves[k].batch[0]) continue;
        snprintf(a, sizeof a, "%s/%s", root, saves[k].rel);
        if (!batch[0]) free_name("saves_backup", saves[k].rel, b, sizeof b, batch, sizeof batch);
        snprintf(b, sizeof b, "%s/saves_backup/%s/%s", data_dir_, batch, saves[k].rel);
        if (with_png(copy_file, a, b)) err++;
        else n++;
    }
    sincronizar();
    if (err) snprintf(msg, sizeof msg, T("saves.backup_errors"), n, err);
    else if (n) snprintf(msg, sizeof msg, T("saves.backup_done"), n, batch);
    else snprintf(msg, sizeof msg, "%s", T("saves.none"));
    SDL_Log("saves: %s", msg);
    return err ? -1 : 0;
}

int saves_to_trash(int i)
{
    if (i < 0 || i >= nsaves || saves[i].batch[0]) return -1;
    char a[512], b[512], batch[24];
    snprintf(a, sizeof a, "%s/%s", root, saves[i].rel);
    free_name("saves_trash", saves[i].rel, b, sizeof b, batch, sizeof batch);
    int r = with_png(do_move, a, b);
    sincronizar();
    snprintf(msg, sizeof msg, r ? T("saves.move_failed") : T("saves.moved"), r ? saves[i].stem : batch);
    SDL_Log("saves: %s", msg);
    saves_list();
    return r;
}

int saves_restore(int i)
{
    if (i < 0 || i >= nsaves || !saves[i].batch[0]) return -1;
    char a[512], b[512], c[512], batch[24];
    snprintf(a, sizeof a, "%s/saves_trash/%s/%s", data_dir_, saves[i].batch, saves[i].rel);
    snprintf(b, sizeof b, "%s/%s", root, saves[i].rel);
    int swapped = 0;
    if (exists(b)) { /* the current save is not lost: it goes to the trash in place of the one coming back */
        free_name("saves_trash", saves[i].rel, c, sizeof c, batch, sizeof batch);
        if (with_png(do_move, b, c)) { snprintf(msg, sizeof msg, "%s", T("saves.keep_failed")); return -1; }
        swapped = 1;
    }
    int r = with_png(do_move, a, b);
    sincronizar();
    if (r) snprintf(msg, sizeof msg, T("saves.restore_failed"), saves[i].stem);
    else snprintf(msg, sizeof msg, "%s", T(swapped ? "saves.restored_swapped" : "saves.restored"));
    SDL_Log("saves: %s", msg);
    saves_list();
    return r;
}
