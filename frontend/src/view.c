#define _DEFAULT_SOURCE /* stat() with -std=c11 */
#include "view.h"
#include "lang.h"
#include <SDL.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/stat.h>
#include <time.h>

uint8_t game_fav[MAX_GAMES], game_hidden[MAX_GAMES];
uint32_t game_play_s[MAX_GAMES], game_last_t[MAX_GAMES];
int sys_favorites = -1;

static char data_[256];
static int list[MAX_GAMES * 2]; /* every view, back to back (Favorites repeats games) */
static int vfirst[MAX_SYSTEMS], vn[MAX_SYSTEMS];
static int order[MAX_SYSTEMS], norder;
static uint32_t added_t[MAX_GAMES]; /* file mtime, read only when "Recently added" is used */
static int added_ok, sort_mode;

static int find_sys(const char *name)
{
    for (int s = 0; s < nsystems; s++)
        if (!strcmp(systems[s].name, name)) return s;
    return -1;
}

static int find_game(int s, uint32_t hash)
{
    for (int g = systems[s].first; g < systems[s].first + systems[s].n; g++)
        if (games[g].hash == hash) return g;
    return -1;
}

void view_save(void)
{
    char path[512];
    snprintf(path, sizeof path, "%s/games.txt", data_);
    FILE *f = fopen(path, "w");
    if (!f) { SDL_Log("could not save %s", path); return; }
    fprintf(f, "# KoukiOS: per game: system hash favorite hidden playtime_s last_played (unix time)\norder");
    for (int i = 0; i < norder; i++) fprintf(f, " %s", systems[order[i]].name);
    fprintf(f, "\n");
    for (int g = 0; g < ngames; g++) /* shortcut: data of a ROM removed from the card is lost on the next save */
        if (game_fav[g] || game_hidden[g] || game_play_s[g] || game_last_t[g])
            fprintf(f, "g %s %08x %d %d %u %u\n", systems[games[g].sys_id].name, (unsigned)games[g].hash, game_fav[g],
                    game_hidden[g], (unsigned)game_play_s[g], (unsigned)game_last_t[g]);
    fclose(f);
}

void view_init(const char *data_dir)
{
    snprintf(data_, sizeof data_, "%s", data_dir);
    if (nsystems < MAX_SYSTEMS) { /* Favorites: a platform made of the favorite games of every other one */
        sys_favorites = nsystems++;
        System *s = &systems[sys_favorites];
        memset(s, 0, sizeof *s);
        strcpy(s->name, "favorites");
        strcpy(s->media, "card:0.75");
        s->first = ngames;
    }
    norder = 0;
    char path[512], line[1024], name[64];
    snprintf(path, sizeof path, "%s/games.txt", data_dir);
    FILE *f = fopen(path, "r");
    while (f && fgets(line, sizeof line, f)) {
        unsigned h, p, t;
        int fav, hid;
        if (!strncmp(line, "order", 5)) {
            for (char *tok = strtok(line + 5, " \r\n"); tok; tok = strtok(NULL, " \r\n")) {
                int s = find_sys(tok);
                for (int i = 0; s >= 0 && i < norder; i++) if (order[i] == s) s = -1;
                if (s >= 0) order[norder++] = s;
            }
        } else if (sscanf(line, "g %63s %x %d %d %u %u", name, &h, &fav, &hid, &p, &t) == 6) {
            int s = find_sys(name), g = s < 0 ? -1 : find_game(s, h);
            if (g >= 0) { game_fav[g] = fav != 0; game_hidden[g] = hid != 0; game_play_s[g] = p; game_last_t[g] = t; }
        }
    }
    if (f) fclose(f);
    for (int s = 0; s < nsystems; s++) { /* platforms not in the saved order: at the end, in library order */
        int in = 0;
        for (int i = 0; i < norder; i++) in |= order[i] == s;
        if (!in) order[norder++] = s;
    }
    /* last session: playing.txt is written before a launch; the time until now is the playtime */
    snprintf(path, sizeof path, "%s/playing.txt", data_dir);
    f = fopen(path, "r");
    unsigned h, t0;
    if (f && fscanf(f, "%63s %x %u", name, &h, &t0) == 3) {
        int s = find_sys(name), g = s < 0 ? -1 : find_game(s, h);
        uint32_t now = (uint32_t)time(NULL);
        if (g >= 0 && now > t0) {
            uint32_t d = now - t0;
            if (d > 6 * 3600) d = 6 * 3600; /* shortcut: powered off during a game counts at most 6 h; a real end marker would fix it */
            game_play_s[g] += d;
            game_last_t[g] = t0;
            SDL_Log("playtime: %s +%u s", lib_str(games[g].name), (unsigned)d);
        }
    }
    if (f) { fclose(f); remove(path); view_save(); }
}

static int cmp_view(const void *a, const void *b)
{
    int x = *(const int *)a, y = *(const int *)b;
    uint32_t kx = 0, ky = 0;
    if (sort_mode == SORT_MOST_PLAYED) { kx = game_play_s[x]; ky = game_play_s[y]; }
    else if (sort_mode == SORT_RECENT_PLAYED) { kx = game_last_t[x]; ky = game_last_t[y]; }
    else if (sort_mode == SORT_RECENT_ADDED) { kx = added_t[x]; ky = added_t[y]; }
    if (kx != ky) return kx > ky ? -1 : 1;
    return x - y; /* the library is alphabetical: ties keep the title order */
}

void view_build(int sort)
{
    sort_mode = sort;
    if (sort == SORT_RECENT_ADDED && !added_ok) {
        for (int g = 0; g < ngames; g++) {
            char real[600];
            struct stat st;
            lib_real(lib_str(games[g].fname), real, sizeof real);
            added_t[g] = stat(real, &st) == 0 ? (uint32_t)st.st_mtime : 0;
        }
        added_ok = 1;
    }
    int n = 0;
    for (int s = 0; s < nsystems; s++) {
        vfirst[s] = n;
        if (s == sys_favorites) {
            for (int g = 0; g < ngames; g++)
                if (game_fav[g] && !game_hidden[g]) list[n++] = g;
        } else
            for (int g = systems[s].first; g < systems[s].first + systems[s].n; g++)
                if (!game_hidden[g]) list[n++] = g;
        vn[s] = n - vfirst[s];
        if (sort != SORT_TITLE) qsort(list + vfirst[s], (size_t)vn[s], sizeof list[0], cmp_view);
    }
}

int view_n(int sys) { return sys >= 0 && sys < nsystems ? vn[sys] : 0; }

int view_game(int sys, int pos)
{
    int n = view_n(sys);
    return n ? list[vfirst[sys] + ((pos % n) + n) % n] : 0;
}

int view_find(int sys, int game)
{
    for (int i = 0; i < view_n(sys); i++)
        if (list[vfirst[sys] + i] == game) return i;
    return 0;
}

int order_index(int i) { return i >= 0 && i < norder ? order[i] : 0; }

int order_next(int sys, int dir, const uint8_t *off)
{
    int i = 0;
    while (i < norder && order[i] != sys) i++;
    for (int k = 0; k < norder; k++) {
        i = (i + dir + norder) % norder;
        if (!off[order[i]] && vn[order[i]] > 0) return order[i];
    }
    return sys;
}

void order_move(int sys, int dir)
{
    for (int i = 0; i < norder; i++)
        if (order[i] == sys) {
            int j = i + dir;
            if (j < 0 || j >= norder) return;
            order[i] = order[j];
            order[j] = sys;
            view_save();
            return;
        }
}

void playtime_start(int game)
{
    char path[512];
    snprintf(path, sizeof path, "%s/playing.txt", data_);
    FILE *f = fopen(path, "w");
    if (!f) return;
    fprintf(f, "%s %08x %u\n", systems[games[game].sys_id].name, (unsigned)games[game].hash, (unsigned)time(NULL));
    fclose(f);
}

void playtime_text(int game, char *out, int size)
{
    uint32_t m = game_play_s[game] / 60;
    if (!m) out[0] = 0;
    else if (m < 60) snprintf(out, (size_t)size, T("playtime.min"), (int)m);
    else snprintf(out, (size_t)size, T("playtime.h_min"), (int)(m / 60), (int)(m % 60));
}
