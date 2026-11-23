#include "library.h"
#include <SDL.h>
#include <dirent.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

System systems[MAX_SYSTEMS];
int nsystems;
Game games[MAX_GAMES];
int ngames;
int lib_goodluck;

#define POOL (1u << 20)
static char pool[POOL];
static uint32_t npool = 1; /* 0 = string vazia */
static char root_[256];
static char conf[64 * 1024]; /* emuelec.conf inteiro */
static char buf[2u << 20];   /* XML file being read (es_systems.cfg ~ 200 KB; big gamelist ~ 1 MB) */

const char *lib_str(uint32_t ofs) { return pool + ofs; }

uint32_t lib_hash(const char *s)
{
    uint32_t h = 2166136261u;
    while (*s) { h ^= (uint8_t)*s++; h *= 16777619u; }
    return h;
}

static uint32_t stash(const char *s, size_t n)
{
    if (npool + n + 1 > POOL) return 0;
    uint32_t o = npool;
    memcpy(pool + o, s, n);
    pool[o + n] = 0;
    npool += (uint32_t)n + 1;
    return o;
}

static long read_file(const char *fpath, char *dst, long max)
{
    FILE *f = fopen(fpath, "rb");
    if (!f) return -1;
    long n = (long)fread(dst, 1, (size_t)max - 1, f);
    fclose(f);
    dst[n] = 0;
    return n;
}

/* device path ("/storage/...") -> real path (on the PC, inside the test folder) */
static void resolve(const char *fpath, char *out, int size)
{
    if (root_[0] && !strncmp(fpath, "/storage", 8)) snprintf(out, size, "%s%s", root_, fpath + 8);
    else if (root_[0] && (!strncmp(fpath, "/usr/", 5) || !strncmp(fpath, "/home/", 6) || !strncmp(fpath, "/media/", 7))) snprintf(out, size, "%s%s", root_, fpath); /* PC: fixture */
    else snprintf(out, size, "%s", fpath);
}
void lib_real(const char *fpath, char *out, int size) { resolve(fpath, out, size); }

/* content of the first <tag>...</tag> between begin and end, with XML entities decoded */
static int tag(const char *begin, const char *end, const char *name, char *out, int size)
{
    char a[40], f[40];
    snprintf(a, sizeof a, "<%s>", name);
    snprintf(f, sizeof f, "</%s>", name);
    const char *p = strstr(begin, a);
    if (!p || p >= end) return 0;
    p += strlen(a);
    const char *q = strstr(p, f);
    if (!q || q > end) return 0;
    while (p < q && (*p == ' ' || *p == '\n' || *p == '\r' || *p == '\t')) p++;
    while (q > p && (q[-1] == ' ' || q[-1] == '\n' || q[-1] == '\r' || q[-1] == '\t')) q--;
    int k = 0;
    while (p < q && k < size - 1) {
        static const char *ent[][2] = {{"&amp;", "&"}, {"&apos;", "'"}, {"&quot;", "\""}, {"&lt;", "<"}, {"&gt;", ">"}};
        int found = 0;
        if (*p == '&')
            for (int e = 0; e < 5; e++) {
                size_t l = strlen(ent[e][0]);
                if (!strncmp(p, ent[e][0], l)) { out[k++] = ent[e][1][0]; p += l; found = 1; break; }
            }
        if (!found) out[k++] = *p++;
    }
    out[k] = 0;
    return 1;
}

static void load_medias(const char *data_dir)
{
    char fpath[512], l[128];
    snprintf(fpath, sizeof fpath, "%s/assets/systems.txt", data_dir);
    FILE *f = fopen(fpath, "r");
    for (int i = 0; i < nsystems; i++) strcpy(systems[i].media, "case_075"); /* no model of its own: our 3D game case, 3:4 cover */
    while (f && fgets(l, sizeof l, f)) {
        char s[32], m[24];
        if (l[0] == '#' || sscanf(l, "%31s %23s", s, m) != 2) continue;
        for (int i = 0; i < nsystems; i++)
            if (!strcmp(systems[i].name, s)) strcpy(systems[i].media, m);
    }
    if (f) fclose(f);
}

static int cmp_game(const void *a, const void *b)
{
    const Game *x = a, *y = b;
    return SDL_strcasecmp(pool + x->name, pool + y->name);
}

static int ext_ok(const System *s, const char *fname)
{
    const char *e = strrchr(fname, '.');
    if (!e) return 0;
    size_t n = strlen(e);
    for (const char *p = s->ext; *p; p++)
        if ((p == s->ext || p[-1] == ' ') && !SDL_strncasecmp(p, e, n) && (p[n] == ' ' || p[n] == 0)) return 1;
    return 0;
}

/* files that exist in the system folder: hash table (open addressing), rebuilt per system */
#define TAB 16384 /* power of 2, > 2 * MAX_GAMES */
static uint32_t tab_h[TAB];
static int32_t tab_i[TAB]; /* index in fnames[] + 1; 0 = empty */
static uint32_t fnames[MAX_GAMES]; /* file name in the temporary pool */
static char fnames_pool[512 * 1024];
static uint8_t used[MAX_GAMES];

static int tab_find(uint32_t h, const char *name)
{
    for (uint32_t k = h & (TAB - 1);; k = (k + 1) & (TAB - 1)) {
        if (!tab_i[k]) return -1;
        if (tab_h[k] == h && !strcmp(fnames_pool + fnames[tab_i[k] - 1], name)) return tab_i[k] - 1;
    }
}

static void add_entry(const char *devdir, int si, const char *name, const char *fname_rel, uint32_t h)
{
    char fpath[700];
    if (ngames >= MAX_GAMES) return;
    snprintf(fpath, sizeof fpath, "%s/%s", devdir, fname_rel);
    Game *j = &games[ngames];
    j->hash = h;
    j->name = stash(name, strlen(name));
    j->fname = stash(fpath, strlen(fpath));
    j->sys_id = (uint16_t)si;
    if (j->name && j->fname) ngames++;
}

/* Ports: a Puppy entry file (.local/share/applications/<x>.puppy) is a port when CATEGORY=Ports; its NAME is the
 * game's name. 1 = a port (name in out) */
static int port_name(const char *dir, const char *file, char *out, int size)
{
    char fpath[700], l[300];
    int port = 0;
    snprintf(fpath, sizeof fpath, "%s/%s", dir, file);
    FILE *f = fopen(fpath, "r");
    while (f && fgets(l, sizeof l, f)) {
        l[strcspn(l, "\r\n")] = 0;
        if (!SDL_strncasecmp(l, "CATEGORY=", 9)) port = !SDL_strcasecmp(l + 9, "Ports");
        else if (!strncmp(l, "NAME=", 5) && l[5]) snprintf(out, size, "%s", l + 5);
    }
    if (f) fclose(f);
    return port;
}

/* games of one folder of system s (device path devdir), appended to games[] */
static void read_dir(System *s, int si, const char *devdir)
{
    char dir[512], fpath[600], txt[512], fname[512];
    resolve(devdir, dir, sizeof dir);
    /* 1) what really exists in the folder (ES also only shows files that exist) */
    memset(tab_i, 0, sizeof tab_i);
    int nfnames = 0;
    size_t np = 0;
    DIR *d = opendir(dir);
    struct dirent *e;
    while (d && (e = readdir(d)) && nfnames < MAX_GAMES) {
        if (e->d_name[0] == '.' || !ext_ok(s, e->d_name)) continue;
        size_t l = strlen(e->d_name) + 1;
        if (np + l > sizeof fnames_pool) break;
        memcpy(fnames_pool + np, e->d_name, l);
        uint32_t h = lib_hash(e->d_name);
        uint32_t k = h & (TAB - 1);
        while (tab_i[k]) k = (k + 1) & (TAB - 1);
        tab_h[k] = h;
        tab_i[k] = nfnames + 1;
        fnames[nfnames] = (uint32_t)np;
        used[nfnames++] = 0;
        np += l;
    }
    if (d) closedir(d);
    if (!nfnames) return;
    /* 1b) the firmware copies /usr/roms/<system> again on every boot (mount_romfs.sh: 104 NES homebrews):
     * those files are hidden; deleting them from the card does not help and we do not touch the system */
    char sys_fw[300];
    snprintf(sys_fw, sizeof sys_fw, "/usr/roms/%s", s->name);
    resolve(sys_fw, fpath, sizeof fpath);
    d = opendir(fpath);
    int hidden_n = 0;
    while (d && (e = readdir(d))) {
        int i = tab_find(lib_hash(e->d_name), e->d_name);
        if (i >= 0 && !used[i]) { used[i] = 2; hidden_n++; }
    }
    if (d) closedir(d);
    if (hidden_n) SDL_Log("%s: %d factory firmware games hidden", s->name, hidden_n);
    for (int i = 0; i < nfnames; i++) { /* .cue tracks and .m3u discs: hidden behind the file that lists them */
        const char *nm = fnames_pool + fnames[i], *x = strrchr(nm, '.');
        int cue = x && !SDL_strcasecmp(x, ".cue"), m3u = x && !SDL_strcasecmp(x, ".m3u");
        if (!cue && !m3u) continue;
        snprintf(fpath, sizeof fpath, "%s/%s", dir, nm);
        FILE *f = fopen(fpath, "r");
        char line[512];
        while (f && fgets(line, sizeof line, f)) {
            char ref[300] = "";
            if (cue) { char *q = strchr(line, '"'), *q2 = q ? strchr(q + 1, '"') : NULL; if (strstr(line, "FILE") && q2) snprintf(ref, sizeof ref, "%.*s", (int)(q2 - q - 1), q + 1); }
            else { snprintf(ref, sizeof ref, "%s", line); ref[strcspn(ref, "\r\n")] = 0; }
            int j = ref[0] ? tab_find(lib_hash(ref), ref) : -1;
            if (j >= 0 && j != i && !used[j]) used[j] = 2;
        }
        if (f) fclose(f);
    }
    /* 2) gamelist.xml: nice name, only for files that exist */
    snprintf(fpath, sizeof fpath, "%s/gamelist.xml", dir);
    if (read_file(fpath, buf, sizeof buf) > 0)
        for (char *p = buf; (p = strstr(p, "<game")) && ngames < MAX_GAMES;) {
            char *end = strstr(p, "</game>");
            if (!end) break;
            if (tag(p, end, "path", fname, sizeof fname) && !(tag(p, end, "hidden", txt, sizeof txt) && !strcmp(txt, "true"))) {
                const char *rel = fname[0] == '.' && fname[1] == '/' ? fname + 2 : fname;
                if (!strchr(rel, '/')) { /* subfolders are left out for now */
                    int i = tab_find(lib_hash(rel), rel);
                    if (i >= 0 && !used[i]) {
                        if (!tag(p, end, "name", txt, sizeof txt)) snprintf(txt, sizeof txt, "%s", rel);
                        add_entry(devdir, si, txt, rel, lib_hash(rel));
                        used[i] = 1;
                    }
                }
            }
            p = end + 7;
        }
    /* 3) files the gamelist does not list: name = file name without extension */
    for (int i = 0; i < nfnames; i++) {
        if (used[i]) continue;
        const char *name = fnames_pool + fnames[i];
        snprintf(txt, sizeof txt, "%s", name);
        char *point = strrchr(txt, '.');
        if (point) *point = 0;
        if (!strcmp(s->name, "ports") && !port_name(dir, name, txt, sizeof txt)) continue;
        add_entry(devdir, si, txt, name, lib_hash(name));
    }
}

static void read_games(System *s, int si)
{
    s->first = ngames;
    read_dir(s, si, s->dir);
    if (s->dir2[0]) read_dir(s, si, s->dir2); /* goodluckOS: the second card (TF-2, /media/external) too */
    s->n = ngames - s->first;
    qsort(games + s->first, (size_t)s->n, sizeof(Game), cmp_game);
    int w = s->first;
    for (int g = s->first; g < s->first + s->n; g++) {
        const char *nm = pool + games[g].name, *d = strstr(nm, "(Disc ");
        if (d && d[6] >= '2' && d[6] <= '9' && w > s->first && !strncmp(pool + games[w - 1].name, nm, (size_t)(d - nm)) &&
            strstr(pool + games[w - 1].name, "(Disc 1)"))
            continue;
        games[w++] = games[g];
    }
    ngames -= s->first + s->n - w;
    s->n = w - s->first;
}

int lib_desc(int g, char *out, int size)
{
    char dir[512], fpath[600], rel[512];
    const System *s = &systems[games[g].sys_id];
    const char *fn = pool + games[g].fname, *base = strrchr(fn, '/');
    resolve(s->dir, dir, sizeof dir);
    snprintf(fpath, sizeof fpath, "%s/gamelist.xml", dir);
    if (read_file(fpath, buf, sizeof buf) <= 0) return -1;
    base = base ? base + 1 : fn;
    for (char *p = buf; (p = strstr(p, "<game")); ) {
        char *end = strstr(p, "</game>");
        if (!end) break;
        if (tag(p, end, "path", rel, sizeof rel)) {
            const char *r = rel[0] == '.' && rel[1] == '/' ? rel + 2 : rel;
            if (!strcmp(r, base)) return tag(p, end, "desc", out, size) ? 0 : -1;
        }
        p = end + 7;
    }
    return -1;
}

/* goodluckOS: systems from the [ARCHIVE] blocks of apps.puppy (the system's and the user's in /home/player).
 * COMMAND uses %s for the ROM; ENTRY_EXTENSIONS has no dot, separated by ';'. */
/* a finished [ARCHIVE] block: new platform, or replaces an earlier one with the same name */
static void puppy_finish(System *s)
{
    if (!s || !s->name[0] || !s->dir[0] || !s->command[0]) return;
    for (int i = 0; i < nsystems; i++)
        if (&systems[i] != s && !strcmp(systems[i].name, s->name)) {
            SDL_Log("apps.puppy: %s replaced (%s)", s->name, s->command);
            systems[i] = *s;
            return;
        }
    nsystems++;
}

App lib_apps[MAX_APPS];
int lib_napps;

static void app_finish(App *a)
{
    if (!a || !a->name[0] || !a->command[0]) return;
    if (strstr(a->command, "/sbin/reboot") || strstr(a->command, "/sbin/poweroff") || strstr(a->command, "kouki_puppy") ||
        !strcmp(a->command, "true") || !SDL_strcasecmp(a->name, "KoukiOS"))
        return; /* power menu, and the way back to us */
    for (int i = 0; i < lib_napps; i++)
        if (!strcmp(lib_apps[i].name, a->name)) { lib_apps[i] = *a; return; } /* the user's file replaces the system's */
    if (lib_napps < MAX_APPS) lib_apps[lib_napps++] = *a;
}

static void load_puppy(const char *filename)
{
    static App app;
    int in_app = 0;
    char fpath[512];
    resolve(filename, fpath, sizeof fpath);
    if (read_file(fpath, buf, sizeof buf) < 0) return;
    System *s = NULL;
    for (char *l = buf; l && *l && nsystems < MAX_SYSTEMS;) {
        char *end = strchr(l, '\n');
        if (end) *end = 0;
        if (end && end > l && end[-1] == '\r') end[-1] = 0;
        if (l[0] == '[' && in_app) { app_finish(&app); in_app = 0; }
        if (!strncmp(l, "[ENTRY]", 7)) { memset(&app, 0, sizeof app); in_app = 1; }
        if (in_app && l[0] != '[' && l[0] != '#') {
            if (!strncmp(l, "NAME=", 5)) snprintf(app.name, sizeof app.name, "%s", l + 5);
            else if (!strncmp(l, "COMMAND=", 8)) snprintf(app.command, sizeof app.command, "%s", l + 8);
        }
        if (!strncmp(l, "[ARCHIVE]", 9)) {
            puppy_finish(s);
            s = &systems[nsystems];
            memset(s, 0, sizeof *s);
        } else if (l[0] == '[') {
            puppy_finish(s);
            s = NULL; /* [ENTRY] and others: applications, not games */
        } else if (s && l[0] != '#') {
            char *eq = strchr(l, '=');
            if (eq) {
                *eq = 0;
                const char *v = eq + 1;
                if (!SDL_strcasecmp(l, "NAME")) snprintf(s->title, sizeof s->title, "%s", v);
                else if (!SDL_strcasecmp(l, "COMMAND")) snprintf(s->command, sizeof s->command, "%s", v);
                else if (!SDL_strcasecmp(l, "ENTRY_DIRECTORIES")) {
                    size_t n1 = strcspn(v, ";");
                    snprintf(s->dir, sizeof s->dir, "%.*s", (int)n1, v);
                    if (v[n1] == ';') snprintf(s->dir2, sizeof s->dir2, "%.*s", (int)strcspn(v + n1 + 1, ";"), v + n1 + 1);
                    /* the platform is named after its last folder (goodluckOS main has "roms/doom;.../roms/nds" for DS) */
                    const char *d = s->dir2[0] ? s->dir2 : s->dir, *b = strrchr(d, '/');
                    snprintf(s->name, sizeof s->name, "%s", b ? b + 1 : d);
                } else if (!SDL_strcasecmp(l, "ENTRY_EXTENSIONS")) {
                    int k = 0;
                    for (const char *p = v; *p && k < (int)sizeof s->ext - 24;) {
                        size_t n = strcspn(p, ";");
                        if (n > 0 && n < 10) {
                            k += snprintf(s->ext + k, sizeof s->ext - k, " .%.*s", (int)n, p);
                            k += snprintf(s->ext + k, sizeof s->ext - k, " .");
                            for (size_t i = 0; i < n; i++) s->ext[k++] = (char)SDL_toupper((unsigned char)p[i]);
                            s->ext[k] = 0;
                        }
                        p += n + (p[n] == ';');
                    }
                }
            }
        }
        l = end ? end + 1 : NULL;
    }
    if (nsystems < MAX_SYSTEMS) puppy_finish(s);
    if (in_app) app_finish(&app);
}

int lib_load(const char *root, const char *data_dir)
{
    char fpath[512];
    Uint32 t0 = SDL_GetTicks();
    snprintf(root_, sizeof root_, "%s", root ? root : "");
    nsystems = 0;
    lib_napps = 0;
    resolve("/usr/share/puppy/apps.puppy", fpath, sizeof fpath);
    FILE *test = fopen(fpath, "rb");
    lib_goodluck = test != NULL;
    if (test) { /* goodluckOS */
        fclose(test);
        conf[0] = 0;
        load_puppy("/usr/share/puppy/apps.puppy");
        load_puppy("/home/player/apps.puppy");
        /* Ports: Puppy's own CATEGORY=Ports entries, a platform of their own (kept out of apps.puppy, which Puppy
         * reads too and already shows them); koukios/port.sh runs the entry's COMMAND */
        if (nsystems < MAX_SYSTEMS) {
            System *s = &systems[nsystems++];
            memset(s, 0, sizeof *s);
            snprintf(s->name, sizeof s->name, "ports");
            snprintf(s->title, sizeof s->title, "Ports");
            snprintf(s->dir, sizeof s->dir, "/home/player/.local/share/applications");
            snprintf(s->ext, sizeof s->ext, " .puppy");
            snprintf(s->command, sizeof s->command, "sh /home/player/koukios/port.sh %%s");
        }
        goto medias;
    }
    resolve("/storage/.config/emuelec/configs/emuelec.conf", fpath, sizeof fpath);
    if (read_file(fpath, conf, sizeof conf) < 0) conf[0] = 0;
    resolve("/storage/.config/emulationstation/es_systems.cfg", fpath, sizeof fpath);
    if (read_file(fpath, buf, sizeof buf) < 0) {
        resolve("/usr/config/emulationstation/es_systems.cfg", fpath, sizeof fpath);
        if (read_file(fpath, buf, sizeof buf) < 0) { SDL_Log("no es_systems.cfg"); return -1; }
    }
    /* systems (the buffer is reused for the gamelists afterwards: copy everything first) */
    for (char *p = buf; (p = strstr(p, "<system>")) && nsystems < MAX_SYSTEMS;) {
        char *end = strstr(p, "</system>");
        if (!end) break;
        System *s = &systems[nsystems];
        memset(s, 0, sizeof *s);
        tag(p, end, "name", s->name, sizeof s->name);
        tag(p, end, "fullname", s->title, sizeof s->title);
        tag(p, end, "path", s->dir, sizeof s->dir);
        tag(p, end, "extension", s->ext, sizeof s->ext);
        tag(p, end, "command", s->command, sizeof s->command);
        /* default emulator/core: <core default="true">, otherwise the first one */
        char *emu_tag = strstr(p, "<emulator name=\"");
        char *def = strstr(p, "<core default=\"true\">");
        if (def && def < end) {
            char *prev = NULL;
            for (char *q = p; (q = strstr(q, "<emulator name=\"")) && q < def; q++) prev = q;
            emu_tag = prev;
            sscanf(def + 21, "%47[^<]", s->core);
        } else if (emu_tag && emu_tag < end) {
            char *c = strstr(emu_tag, "<core>");
            if (c && c < end) sscanf(c + 6, "%47[^<]", s->core);
        }
        if (emu_tag && emu_tag < end) sscanf(emu_tag + 16, "%31[^\"]", s->emulator);
        if (s->name[0] && s->dir[0] && strcmp(s->command, "ignore")) nsystems++;
        p = end + 9;
    }
medias:
    load_medias(data_dir);
    /* systems with no media ("-") or no games are dropped */
    int k = 0;
    ngames = 0;
    for (int i = 0; i < nsystems; i++) {
        if (!strcmp(systems[i].media, "-")) continue;
        if (k != i) systems[k] = systems[i];
        read_games(&systems[k], k);
        if (systems[k].n > 0) k++;
        else ngames = systems[k].first;
    }
    nsystems = k;
    SDL_Log("library: %d systems, %d games, pool %u B, %u ms", nsystems, ngames, npool, SDL_GetTicks() - t0);
    return 0;
}

/* value of "key=" in emuelec.conf (whole line), or NULL */
static const char *conf_value(const char *ckey, char *out, int size)
{
    size_t n = strlen(ckey);
    for (const char *p = conf; p && *p; p = strchr(p, '\n') ? strchr(p, '\n') + 1 : NULL) {
        if (!strncmp(p, ckey, n) && p[n] == '=') {
            int k = 0;
            for (p += n + 1; *p && *p != '\n' && *p != '\r' && k < size - 1;) out[k++] = *p++;
            out[k] = 0;
            return k ? out : NULL;
        }
    }
    return NULL;
}

/* 'text' with single quotes escaped for the shell */
static int quotes(const char *s, char *out, int size)
{
    int k = 0;
    if (k < size - 1) out[k++] = '\'';
    for (; *s && k < size - 6; s++) {
        if (*s == '\'') { memcpy(out + k, "'\\''", 4); k += 4; }
        else out[k++] = *s;
    }
    out[k++] = '\'';
    out[k] = 0;
    return k;
}

int lib_command(int g, const char *guid, char *output, int size)
{
    const Game *j = &games[g];
    const System *s = &systems[j->sys_id];
    char emu[64], core[64], ckey[512], tmp[128], rom[768], ctrl[128];
    const char *fname = lib_str(j->fname), *base = strrchr(fname, '/') ? strrchr(fname, '/') + 1 : fname;
    snprintf(emu, sizeof emu, "%s", s->emulator);
    snprintf(core, sizeof core, "%s", s->core);
    /* emuelec.conf overrides: per system, then per game (system["file"].core) */
    snprintf(ckey, sizeof ckey, "%s.emulator", s->name);
    if (conf_value(ckey, tmp, sizeof tmp)) snprintf(emu, sizeof emu, "%s", tmp);
    snprintf(ckey, sizeof ckey, "%s.core", s->name);
    if (conf_value(ckey, tmp, sizeof tmp)) snprintf(core, sizeof core, "%s", tmp);
    snprintf(ckey, sizeof ckey, "%s[\"%s\"].emulator", s->name, base);
    if (conf_value(ckey, tmp, sizeof tmp)) snprintf(emu, sizeof emu, "%s", tmp);
    snprintf(ckey, sizeof ckey, "%s[\"%s\"].core", s->name, base);
    if (conf_value(ckey, tmp, sizeof tmp)) snprintf(core, sizeof core, "%s", tmp);
    quotes(fname, rom, sizeof rom);
    snprintf(ctrl, sizeof ctrl, "-p1index 0 -p1guid %s ", guid);
    /* replaces the placeholders of the system's <command>, as ES does */
    int k = 0;
    for (const char *p = s->command; *p && k < size - 1;) {
        const char *rep = NULL;
        size_t n = 0;
        if (!strncmp(p, "%ROM%", 5)) { rep = rom; n = 5; }
        else if (!strncmp(p, "%SYSTEM%", 8)) { rep = s->name; n = 8; }
        else if (!strncmp(p, "%CORE%", 6)) { rep = core; n = 6; }
        else if (!strncmp(p, "%EMULATOR%", 10)) { rep = emu; n = 10; }
        else if (!strncmp(p, "%CONTROLLERSCONFIG%", 19)) { rep = ctrl; n = 19; }
        else if (!strncmp(p, "%s", 2)) { rep = rom; n = 2; } /* goodluckOS (apps.puppy) */
        if (rep) {
            int l = (int)strlen(rep);
            if (k + l >= size) return -1;
            memcpy(output + k, rep, (size_t)l);
            k += l;
            p += n;
        } else output[k++] = *p++;
    }
    output[k] = 0;
    return 0;
}
