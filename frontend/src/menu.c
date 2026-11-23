#define _DEFAULT_SOURCE /* setenv/tzset with -std=c11 */
#include "menu.h"
#include "view.h"
#include "lang.h"
#include "device.h"
#include "saves.h"
#include "sound.h"
#include "ui.h"
#include <SDL.h>
#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>

Config cfg;
static char cfg_path[512];

/* name, background top/bottom, accent, panel and line in dark mode */
const Palette palettes[NPALETTES] = {
    {"palette.default", 0xDCDCDC, 0xA6A6A6, 0x22D39A, 0x1D1F22, 0x2A2D31},
    {"palette.ember", 0xE9D7D1, 0xB5958C, 0xFF5A5A, 0x1E1A1A, 0x2B2525},
    {"palette.pastel", 0xF2E4EE, 0xB9CDE4, 0xEE7A9A, 0x221E2A, 0x302A3A},
    {"palette.sepia", 0xE6D8BF, 0xB0966F, 0xD39A3E, 0x211C15, 0x2E271E},
    {"palette.forest", 0xD5E3D2, 0x8FA88A, 0x3FAE5A, 0x18201A, 0x243026},
    {"palette.grape", 0xE4DAF0, 0xA996C4, 0x9B5DE5, 0x1E1A26, 0x2B2536},
    {"palette.mono", 0xE2E2E2, 0x9A9A9A, 0x6E6E6E, 0x1C1C1C, 0x2A2A2A},
    {"palette.ocean", 0xD3E6F0, 0x86AEC8, 0x2E8BE0, 0x161E26, 0x223040},
    {"palette.sunset", 0xF6DCC8, 0xD99A7E, 0xFF7A3D, 0x24191A, 0x352426},
};
const uint32_t media_colors[NCOLORS] = {
    0xF4F4F2, 0xA4A6A4, 0x262628, 0xEDEAE2, 0xD8CBB0, 0x7A5236, 0xF0281E, 0xE8502E, 0xF2E21E, 0x1ED25E,
    0x18C8A8, 0x2A8C9C, 0x3A6AE0, 0x7048B0, 0x9A7AA8, 0xEC7AA8, 0xC8A040, 0xC4C8D0, 0x6E2A2A, 0x1E3A6E,
};
const char *const AA_NAMES[NAA] = {"aa.pixel4", "aa.pixel3", "aa.pixel2", "aa.sharp1", "aa.smooth2"};
static const char *const SORT_NAMES[NSORTS] = {"sort.title", "sort.most_played", "sort.recent_played", "sort.recent_added"};
static const char *const LOG_NAMES[3] = {"log.off", "log.basic", "log.complete"};
static const char *const MAT_NAMES[NMATS] = {"material.default", "material.opaque", "material.translucent", "material.transparent", "material.glitter", "material.metallic"};

static float clampf(float v, float a, float b) { return v < a ? a : v > b ? b : v; }
static uint32_t ca(uint32_t rgb, float a) { return (rgb << 8) | (uint32_t)(clampf(a, 0, 1) * 255.0f); }
static float lum(uint32_t c) { return (0.3f * (float)((c >> 16) & 255) + 0.59f * (float)((c >> 8) & 255) + 0.11f * (float)(c & 255)) / 255.0f; }

PanelColors panel_colors(void)
{
    PanelColors c;
    if (cfg.dark) {
        c.panel = PAL->panel_dark;
        c.line = PAL->line_dark;
        c.sel = PAL->line_dark + 0x0F0F0F;
        c.text = 0xF2ECEC;
        c.soft = 0x9C9494;
        c.danger_bg = 0x3A1515;
        c.danger_text = 0xFF5A5A;
    } else {
        c.panel = 0xEDEDEF;
        c.line = 0xFFFFFF;
        c.sel = 0xD6D6DA;
        c.text = 0x111114;
        c.soft = 0x6A6A70;
        c.danger_bg = 0xE04848;
        c.danger_text = 0xFFFFFF;
    }
    return c;
}

/* ---------- config.txt: "key value" per line (old Portuguese keys are still read) ---------- */
static int find_sys(const char *name)
{
    for (int s = 0; s < nsystems; s++)
        if (!strcmp(systems[s].name, name)) return s;
    return -1;
}

static int visible_count(void)
{
    int n = 0;
    for (int s = 0; s < nsystems; s++) n += !cfg.hidden[s];
    return n;
}

static int lim(int v, int a, int b) { return v < a ? a : v > b ? b : v; }

void cfg_load(const char *data_dir)
{
    snprintf(cfg_path, sizeof cfg_path, "%s/config.txt", data_dir);
    memset(&cfg, 0, sizeof cfg);
    cfg.volume = 6;
    { /* the system's language (LANG, e.g. pt_BR.UTF-8); KoukiOS Studio also writes "lang" from Windows at install */
        const char *l = getenv("LANG");
        cfg.lang = l && !strncmp(l, "pt", 2) ? LANG_PT_BR : l && !strncmp(l, "es", 2) ? LANG_ES : LANG_EN;
    }
#ifdef KOUKI_DEBUG
    cfg.log = 2; /* test build: Complete (FPS line on screen, every button in the log) */
#else
    cfg.log = 1; /* public build: Basic (errors and events only, no FPS line) */
#endif
    cfg.dark = 1;
    cfg.ds_emu = 1; /* DSperate safe: the default */
    cfg.aa = AA_PIXEL3;
    cfg.grad_auto = 1;
    cfg.pattern_scale = 100;
    cfg.bg_speed = 100;
    cfg.sens = 100;
    cfg.deadzone = 20;
    cfg.fast_skip = 10;
    cfg.track_play = 1;
    cfg.music_vol = 6;
    cfg.master = 10;
    memset(cfg.color, 1, sizeof cfg.color);
    FILE *f = fopen(cfg_path, "r");
    char l[256], name[64];
    while (f && fgets(l, sizeof l, f)) {
        int v, m, c;
        unsigned h;
        if (sscanf(l, "palette %d", &v) == 1 || sscanf(l, "paleta %d", &v) == 1) cfg.palette = lim(v, 0, NPALETTES - 1);
        else if (sscanf(l, "dark %d", &v) == 1 || sscanf(l, "escuro %d", &v) == 1) cfg.dark = v != 0;
        else if (sscanf(l, "mode2d %d", &v) == 1 || sscanf(l, "modo2d %d", &v) == 1) cfg.mode2d = v != 0;
        else if (sscanf(l, "volume %d", &v) == 1) cfg.volume = lim(v, 0, 10);
        else if (sscanf(l, "aa %d", &v) == 1) cfg.aa = lim(v, 0, NAA - 1);
        else if (sscanf(l, "log %d", &v) == 1) cfg.log = lim(v, 0, 2);
        else if (sscanf(l, "pattern %d", &v) == 1 || sscanf(l, "padrao %d", &v) == 1) cfg.pattern = lim(v, 0, 2);
        else if (sscanf(l, "grad_auto %d", &v) == 1) cfg.grad_auto = v != 0;
        else if (sscanf(l, "grad_inv %d", &v) == 1) cfg.grad_inv = v != 0;
        else if (sscanf(l, "pattern_scale %d", &v) == 1 || sscanf(l, "padrao_esc %d", &v) == 1) cfg.pattern_scale = lim(v, 50, 400);
        else if (sscanf(l, "bg_speed %d", &v) == 1 || sscanf(l, "rolagem %d", &v) == 1) cfg.bg_speed = lim(v, 0, 400);
        else if (sscanf(l, "pause_idle %d", &v) == 1 || sscanf(l, "pausar %d", &v) == 1) cfg.pause_idle = v != 0;
        else if (sscanf(l, "sens %d", &v) == 1) cfg.sens = lim(v, 50, 200);
        else if (sscanf(l, "deadzone %d", &v) == 1 || sscanf(l, "zona %d", &v) == 1) cfg.deadzone = lim(v, 5, 40);
        else if (sscanf(l, "sort %d", &v) == 1) cfg.sort = lim(v, 0, NSORTS - 1);
        else if (sscanf(l, "fill_dup %d", &v) == 1) cfg.fill_dup = v != 0;
        else if (sscanf(l, "open_fav %d", &v) == 1) cfg.open_fav = v != 0;
        else if (sscanf(l, "fast_skip %d", &v) == 1) cfg.fast_skip = lim(v, 2, 25);
        else if (sscanf(l, "jump_letter %d", &v) == 1) cfg.jump_letter = v != 0;
        else if (sscanf(l, "track_play %d", &v) == 1) cfg.track_play = v != 0;
        else if (sscanf(l, "max_fps30 %d", &v) == 1) cfg.max_fps30 = v != 0;
        else if (sscanf(l, "music_vol %d", &v) == 1) cfg.music_vol = lim(v, 0, 10);
        else if (sscanf(l, "music %d", &v) == 1) cfg.music = v != 0;
        else if (sscanf(l, "shuffle %d", &v) == 1) cfg.shuffle = v != 0;
        else if (sscanf(l, "mute_all %d", &v) == 1) cfg.mute_all = v != 0;
        else if (sscanf(l, "master %d", &v) == 1) cfg.master = lim(v, 0, 10);
        else if (sscanf(l, "start_with %d", &v) == 1) cfg.start_with = v != 0;
        else if (sscanf(l, "ds_emu %d", &v) == 1) cfg.ds_emu = lim(v, 0, NDS_EMU - 1);
        else if (sscanf(l, "tz %63s", name) == 1) {
            for (int k = 0; k < NTZ; k++) if (!strcmp(name, TZ_NAMES[k])) cfg.tz = k;
        }
        else if (!strncmp(l, "track_off ", 10)) { /* a file name may have spaces: the rest of the line */
            l[strcspn(l, "\r\n")] = 0;
            snd_track_off(l + 10);
        }
        else if (sscanf(l, "lang %15s", name) == 1) {
            for (int k = 0; k < LANG_COUNT; k++) if (!strcmp(name, LANG_CODES[k])) cfg.lang = k;
        }
        else if (sscanf(l, "hidden %63s", name) == 1 || sscanf(l, "oculto %63s", name) == 1) {
            int s = find_sys(name);
            if (s >= 0) cfg.hidden[s] = 1;
        } else if ((sscanf(l, "media %63s %x %d %d", name, &h, &m, &c) == 4 || sscanf(l, "midia %63s %x %d %d", name, &h, &m, &c) == 4) && m > 0 && m < NMATS && c >= 0 && c < NCOLORS) {
            int s = find_sys(name);
            for (int g = s < 0 ? 0 : systems[s].first; s >= 0 && g < systems[s].first + systems[s].n; g++)
                if (games[g].hash == h) { cfg.mat[g] = (uint8_t)m; cfg.color[g] = (uint8_t)c; }
        }
    }
    if (f) fclose(f);
    if (!visible_count()) memset(cfg.hidden, 0, sizeof cfg.hidden); /* never an empty carousel */
}

void cfg_save(void)
{
    if (!cfg_path[0]) return;
    FILE *f = fopen(cfg_path, "w");
    if (!f) { SDL_Log("could not save %s", cfg_path); return; }
    fprintf(f, "# KoukiOS: written by the carousel (Y opens the settings)\n"
               "palette %d\ndark %d\nmode2d %d\nvolume %d\naa %d\nlog %d\n"
               "pattern %d\ngrad_auto %d\ngrad_inv %d\npattern_scale %d\nbg_speed %d\npause_idle %d\nsens %d\ndeadzone %d\nlang %s\n",
            cfg.palette, cfg.dark, cfg.mode2d, cfg.volume, cfg.aa, cfg.log,
            cfg.pattern, cfg.grad_auto, cfg.grad_inv, cfg.pattern_scale, cfg.bg_speed, cfg.pause_idle, cfg.sens, cfg.deadzone, LANG_CODES[cfg.lang]);
    fprintf(f, "sort %d\nfill_dup %d\nopen_fav %d\nfast_skip %d\njump_letter %d\ntrack_play %d\nmax_fps30 %d\n"
               "music %d\nmusic_vol %d\nshuffle %d\nmute_all %d\n",
            cfg.sort, cfg.fill_dup, cfg.open_fav, cfg.fast_skip, cfg.jump_letter, cfg.track_play, cfg.max_fps30,
            cfg.music, cfg.music_vol, cfg.shuffle, cfg.mute_all);
    fprintf(f, "master %d\nstart_with %d\nds_emu %d\ntz %s\n", cfg.master, cfg.start_with, cfg.ds_emu, TZ_NAMES[cfg.tz]);
    for (int i = 0; i < snd_off_count(); i++)
        if (snd_off_name(i)[0]) fprintf(f, "track_off %s\n", snd_off_name(i));
    for (int s = 0; s < nsystems; s++)
        if (cfg.hidden[s]) fprintf(f, "hidden %s\n", systems[s].name);
    /* shortcut: only saves games present now; customization of a ROM removed from the card is lost on save */
    for (int g = 0; g < ngames; g++)
        if (cfg.mat[g]) fprintf(f, "media %s %08x %d %d\n", systems[games[g].sys_id].name, (unsigned)games[g].hash, cfg.mat[g], cfg.color[g]);
    fclose(f);
}

/* ---------- tab items: the same array is used to draw and to navigate ---------- */
/* same order as Socket; no RomM, Feedback or Dual Screen (the R36S has no network and no second screen) */
enum { TAB_PLATFORMS, TAB_APPEARANCE, TAB_DISPLAY, TAB_CAROUSEL, TAB_GAMES, TAB_AUDIO, TAB_CONTROLS, TAB_SYSTEM, TAB_STATS, TAB_ABOUT, NTABS };
static const char *const TABS[NTABS] = {"settings.tab.platforms", "settings.tab.appearance", "settings.tab.display", "settings.tab.carousel",
                                        "settings.tab.games", "settings.tab.audio", "settings.tab.controls", "settings.tab.system",
                                        "settings.tab.stats", "settings.tab.about"};
static const int TAB_ICONS[NTABS] = {ICO_JOYSTICK, ICO_BRUSH, ICO_MONITOR, ICO_CAROUSEL, ICO_FLOPPY, ICO_SOUND, ICO_GAMEPAD, ICO_POWER, ICO_CHART, ICO_INFO};
/* zoneinfo names (goodluckOS has /usr/share/zoneinfo); the list fits one modal */
const char *const TZ_NAMES[NTZ] = {"UTC", "America/Sao_Paulo", "America/Manaus", "America/Argentina/Buenos_Aires", "America/Mexico_City",
                                   "America/New_York", "America/Los_Angeles", "Europe/Lisbon", "Europe/Madrid"};
static const char *const DS_NAMES[NDS_EMU] = {"ds.fast", "ds.safe", "ds.drastic"};

/* DraStic is the user's own copy (KoukiOS Manager copies it from their factory image to <data>/drastic): without it
 * ds.sh can only run DSperate, so the menu says so instead of accepting a choice that would not be used */
static int drastic_present(void)
{
    char p[600];
    size_t n = strlen(cfg_path) >= 11 ? strlen(cfg_path) - 11 : 0; /* <data>/config.txt -> <data> */
    snprintf(p, sizeof p, "%.*s/drastic/drastic", (int)n, cfg_path);
    FILE *f = fopen(p, "rb");
    if (f) fclose(f);
    return f != NULL;
}
static const char *ds_name(int i) { return i == DS_DRASTIC && !drastic_present() ? T("ds.drastic_missing") : T(DS_NAMES[i]); }

void tz_apply(void)
{
#ifndef _WIN32
    setenv("TZ", TZ_NAMES[cfg.tz], 1);
    tzset();
#endif
}

enum { MOD_NONE, MOD_MATERIAL, MOD_PALETTE, MOD_RENDER, MOD_PATTERN, MOD_GRAD, MOD_AA, MOD_SAVE, MOD_TRASH, MOD_CONFIRM, MOD_LOG, MOD_LANG, MOD_SORT, MOD_FPS,
       MOD_START, MOD_DSEMU, MOD_TZ, MOD_CLOCK };
enum { IT_LIST, IT_TOGGLE, IT_SLIDER, IT_SYSTEM, IT_SAVE, IT_BUTTON, IT_HIDDEN, IT_TRACK, IT_INFO, IT_STAT };
enum { BTN_BACKUP, BTN_POWER_MENU }; /* what an IT_BUTTON does (its idx) */
typedef struct {
    int kind, icon, modal, idx;
    const char *label;
    char value[64];
    int *var, min, max, step, fmt; /* toggle and slider; fmt: 0 number, 1 hundredths, 2 percentage */
} Item;
#define MAX_ITEMS (MAX_SAVES + 2 + 512 > 80 ? MAX_SAVES + 2 + 512 : 80) /* Games tab: playtime toggle, up to 512 hidden games, backup button, saves */
static Item items[MAX_ITEMS];

static int screen, closing, target_game, tab = TAB_APPEARANCE, column, focus, modal, modal_foco, modal_n, cur_novo, saves_loaded, quit_req;
static int clk[5], clk_field, app_pending = -1, app_top; /* date/time being edited (local): year month day hour minute */
static int vol_sis = -1, power_pending, power_choice, modal_idx, view_changed; /* mixer volume (-1 = no mixer); power menu */
static float openness, openness_v, scroll, scroll_v, scroll_target;
static char desc[1200]; /* gamelist <desc> of the game in Inspect */
static float cur[4], cur_v[4], cur_alvo[4], ofx, ofy; /* focus cursor, relative to the panel offset */

static Item *new_item(int *n, int kind, int icon, const char *rot)
{
    Item *it = &items[(*n)++];
    memset(it, 0, sizeof *it);
    it->kind = kind;
    it->icon = icon;
    it->label = rot;
    return it;
}

static int build_items(void)
{
    int n = 0;
    Item *it;
    if (tab == TAB_PLATFORMS)
        for (int i = 0; i < nsystems; i++) { /* in the user's order (L/R move the focused one) */
            int s = order_index(i);
            it = new_item(&n, IT_SYSTEM, -1, s == sys_favorites ? T("platform.favorites") : systems[s].title[0] ? systems[s].title : systems[s].name);
            it->idx = s;
        }
    else if (tab == TAB_APPEARANCE) {
        it = new_item(&n, IT_LIST, ICO_PALETTE, T("settings.palette"));
        snprintf(it->value, sizeof it->value, "%s", T(PAL->name));
        it->modal = MOD_PALETTE;
        it = new_item(&n, IT_TOGGLE, -1, T("settings.dark_mode"));
        it->var = &cfg.dark;
        it = new_item(&n, IT_LIST, ICO_PATTERN, T("settings.bg_pattern"));
        snprintf(it->value, sizeof it->value, "%s", cfg.pattern == 2 ? T("pattern.lava") : cfg.pattern ? T("pattern.crosses") : T("pattern.dots"));
        it->modal = MOD_PATTERN;
        it = new_item(&n, IT_LIST, ICO_GRADIENT, T("settings.bg_gradient"));
        snprintf(it->value, sizeof it->value, "%s", cfg.grad_auto ? T("gradient.auto") : T("gradient.palette"));
        it->modal = MOD_GRAD;
        it = new_item(&n, IT_TOGGLE, -1, T("settings.invert_gradient"));
        it->var = &cfg.grad_inv;
        it = new_item(&n, IT_SLIDER, -1, T("settings.pattern_scale"));
        it->var = &cfg.pattern_scale; it->min = 50; it->max = 400; it->step = 25; it->fmt = 1;
        it = new_item(&n, IT_SLIDER, -1, T("settings.bg_speed"));
        it->var = &cfg.bg_speed; it->min = 0; it->max = 400; it->step = 25; it->fmt = 1;
    } else if (tab == TAB_DISPLAY) {
        it = new_item(&n, IT_LIST, ICO_CUBE, T("settings.antialias"));
        snprintf(it->value, sizeof it->value, "%s", T(AA_NAMES[cfg.aa]));
        it->modal = MOD_AA;
        it = new_item(&n, IT_LIST, ICO_GAMEPAD, T("settings.render_mode"));
        snprintf(it->value, sizeof it->value, "%s", cfg.mode2d ? T("render.2d") : "3D");
        it->modal = MOD_RENDER;
        it = new_item(&n, IT_LIST, ICO_MONITOR, T("settings.max_fps"));
        snprintf(it->value, sizeof it->value, "%s", cfg.max_fps30 ? T("fps.30") : T("fps.60"));
        it->modal = MOD_FPS;
        it = new_item(&n, IT_LIST, ICO_CHART, T("settings.log"));
        snprintf(it->value, sizeof it->value, "%s", T(LOG_NAMES[cfg.log]));
        it->modal = MOD_LOG;
        it = new_item(&n, IT_LIST, ICO_INFO, T("settings.language"));
        snprintf(it->value, sizeof it->value, "%s", LANG_NAMES[cfg.lang]);
        it->modal = MOD_LANG;
    } else if (tab == TAB_CAROUSEL) {
        it = new_item(&n, IT_TOGGLE, -1, T("settings.pause_idle"));
        it->var = &cfg.pause_idle;
        it = new_item(&n, IT_LIST, ICO_CAROUSEL, T("settings.sort"));
        snprintf(it->value, sizeof it->value, "%s", T(SORT_NAMES[cfg.sort]));
        it->modal = MOD_SORT;
        it = new_item(&n, IT_TOGGLE, -1, T("settings.fill_dup"));
        it->var = &cfg.fill_dup;
        it = new_item(&n, IT_TOGGLE, -1, T("settings.open_fav"));
        it->var = &cfg.open_fav;
        it = new_item(&n, IT_SLIDER, -1, T("settings.fast_skip"));
        it->var = &cfg.fast_skip; it->min = 2; it->max = 25; it->step = 1;
        it = new_item(&n, IT_TOGGLE, -1, T("settings.jump_letter"));
        it->var = &cfg.jump_letter;
    } else if (tab == TAB_AUDIO) {
        if (vol_sis >= 0) {
            it = new_item(&n, IT_SLIDER, -1, T("settings.system_volume"));
            it->var = &vol_sis; it->min = 0; it->max = 100; it->step = 5; it->fmt = 2;
        }
        it = new_item(&n, IT_SLIDER, -1, T("settings.master")); /* like a game: Master, Music, Effects */
        it->var = &cfg.master; it->min = 0; it->max = 10; it->step = 1;
        it = new_item(&n, IT_SLIDER, -1, T("settings.music_vol"));
        it->var = &cfg.music_vol; it->min = 0; it->max = 10; it->step = 1;
        it = new_item(&n, IT_SLIDER, -1, T("settings.effects"));
        it->var = &cfg.volume; it->min = 0; it->max = 10; it->step = 1;
        it = new_item(&n, IT_TOGGLE, -1, T("settings.music"));
        it->var = &cfg.music;
        if (cfg.music) { /* Random mode and the track list only show once music is on */
            it = new_item(&n, IT_TOGGLE, -1, T("settings.shuffle"));
            it->var = &cfg.shuffle;
            int nt = snd_tracks();
            if (!nt) new_item(&n, IT_INFO, -1, T("music.empty"));
            for (int i = 0; i < nt && n < MAX_ITEMS - 2; i++) { /* A: this track may play or not */
                it = new_item(&n, IT_TRACK, -1, snd_track_name(i));
                it->idx = i;
            }
        }
        it = new_item(&n, IT_TOGGLE, -1, T("settings.mute_all"));
        it->var = &cfg.mute_all;
    } else if (tab == TAB_CONTROLS) {
        it = new_item(&n, IT_SLIDER, -1, T("settings.stick_sensitivity"));
        it->var = &cfg.sens; it->min = 50; it->max = 200; it->step = 10; it->fmt = 2;
        it = new_item(&n, IT_SLIDER, -1, T("settings.stick_deadzone"));
        it->var = &cfg.deadzone; it->min = 5; it->max = 40; it->step = 5; it->fmt = 2;
    } else if (tab == TAB_STATS) {
        /* from games.txt: playtime and last played per game (Settings > Games > playtime must be on to count) */
        uint32_t total = 0;
        int played = 0, last = -1, top[8], ntop = 0;
        for (int g = 0; g < ngames; g++) {
            if (!game_play_s[g]) continue;
            total += game_play_s[g];
            played++;
            if (last < 0 || game_last_t[g] > game_last_t[last]) last = g;
            int k; /* insertion into the 8 most played, kept in order */
            if (ntop < 8) k = ntop++;
            else if (game_play_s[top[7]] >= game_play_s[g]) continue;
            else k = 7;
            for (; k > 0 && game_play_s[top[k - 1]] < game_play_s[g]; k--) top[k] = top[k - 1];
            top[k] = g;
        }
        if (!played) new_item(&n, IT_INFO, -1, T("stats.empty"));
        else {
            it = new_item(&n, IT_STAT, -1, T("stats.total"));
            snprintf(it->value, sizeof it->value, T("stats.total_value"), (unsigned)(total / 3600), (unsigned)(total / 60 % 60), played);
            static char last_caption[128]; /* the caption must outlive build_items: when, then the game below it */
            char when[32] = "";
            time_t t = (time_t)game_last_t[last];
            struct tm *lt = t >= 1577836800 ? localtime(&t) : NULL; /* before 2020: the clock was not set then */
            if (lt) strftime(when, sizeof when, cfg.lang == LANG_EN ? "%Y-%m-%d %H:%M" : "%d/%m/%Y %H:%M", lt);
            snprintf(last_caption, sizeof last_caption, "%s  ·  %s", T("stats.last"), when[0] ? when : T("stats.no_date"));
            it = new_item(&n, IT_STAT, -1, last_caption);
            snprintf(it->value, sizeof it->value, "%s", lib_str(games[last].name));
            for (int i = 0; i < ntop; i++) {
                int g = top[i];
                char pt[32];
                playtime_text(g, pt, sizeof pt);
                it = new_item(&n, IT_STAT, -1, lib_str(games[g].name));
                const char *sys = systems[games[g].sys_id].title[0] ? systems[games[g].sys_id].title : systems[games[g].sys_id].name;
                snprintf(it->value, sizeof it->value, "%d.  %s  ·  %s", i + 1, pt, sys);
            }
        }
    } else if (tab == TAB_SYSTEM) {
        if (lib_goodluck) { /* full KoukiOS: what opens at power-on */
            it = new_item(&n, IT_LIST, ICO_RESTART, T("settings.start_with"));
            snprintf(it->value, sizeof it->value, "%s", cfg.start_with ? "Puppy" : "KoukiOS");
            it->modal = MOD_START;
        }
        it = new_item(&n, IT_LIST, ICO_GAMEPAD, T("settings.ds_emu"));
        snprintf(it->value, sizeof it->value, "%s", ds_name(cfg.ds_emu));
        it->modal = MOD_DSEMU;
        if (!drastic_present()) new_item(&n, IT_INFO, -1, T("system.drastic_hint"));
        it = new_item(&n, IT_LIST, ICO_CHART, T("settings.datetime"));
        time_t now = time(NULL);
        struct tm *lt = localtime(&now);
        if (lt) strftime(it->value, sizeof it->value, "%Y-%m-%d %H:%M", lt);
        it->modal = MOD_CLOCK;
        it = new_item(&n, IT_LIST, ICO_INFO, T("settings.timezone"));
        snprintf(it->value, sizeof it->value, "%s", TZ_NAMES[cfg.tz]);
        it->modal = MOD_TZ;
        it = new_item(&n, IT_BUTTON, ICO_POWER, T("settings.power")); /* the power button's menu, from here too */
        it->idx = BTN_POWER_MENU;
        if (lib_goodluck) { /* how to come back, and the recovery that always works */
            new_item(&n, IT_INFO, -1, T("system.start_hint1"));
            new_item(&n, IT_INFO, -1, T("system.start_hint2"));
        }
    } else if (tab == TAB_GAMES) {
        if (!saves_loaded) { saves_list(); saves_loaded = 1; }
        it = new_item(&n, IT_TOGGLE, -1, T("settings.track_play"));
        it->var = &cfg.track_play;
        for (int g = 0; g < ngames && n < 513; g++) /* hidden games: A shows the game again */
            if (game_hidden[g]) {
                it = new_item(&n, IT_HIDDEN, -1, lib_str(games[g].name));
                it->idx = g;
            }
        it = new_item(&n, IT_BUTTON, ICO_FLOPPY, T("settings.backup_all"));
        snprintf(it->value, sizeof it->value, "%d", nsaves);
        for (int i = 0; i < nsaves && n < MAX_ITEMS; i++) {
            it = new_item(&n, IT_SAVE, -1, saves[i].game >= 0 ? lib_str(games[saves[i].game].name) : saves[i].stem);
            it->idx = i;
        }
    }
    return n;
}

static int item_height(const Item *it) { return it->kind == IT_SLIDER ? 62 : it->kind == IT_LIST || it->kind == IT_TOGGLE || it->kind == IT_HIDDEN || it->kind == IT_TRACK || it->kind == IT_INFO || it->kind == IT_STAT ? 42 : 36; }

/* ---------- springs and opening ---------- */
static int spring_update(float *x, float *v, float target, float k, float eps, float dt)
{
    *v += (k * (target - *x) - 2.0f * sqrtf(k) * *v) * dt; /* criticamente amortecida */
    *x += *v * dt;
    if (fabsf(target - *x) < eps && fabsf(*v) < eps * 20) { *x = target; *v = 0; return 0; }
    return 1;
}

int menu_screen(void) { return screen; }
float menu_openness(void) { return clampf(openness, 0, 1); }
int menu_quit(void) { return quit_req; }

int menu_view_changed(void)
{
    int v = view_changed;
    view_changed = 0;
    return v;
}

int menu_app(void)
{
    int a = app_pending;
    app_pending = -1;
    return a;
}

int menu_power(void)
{
    int e = power_pending;
    power_pending = 0;
    return e;
}

void menu_open(int t, int game)
{
    screen = t;
    closing = modal = column = focus = quit_req = 0;
    target_game = game;
    cur_novo = 1;
    saves_loaded = 0;
    scroll = scroll_v = scroll_target = 0;
    if (t == SCREEN_SETTINGS) { tab = TAB_APPEARANCE; vol_sis = vol_get(); }
    if (t == SCREEN_POWER) focus = 3; /* starts on Cancel */
    if (t == SCREEN_CUSTOMIZE && game >= 0 && lib_desc(game, desc, sizeof desc) < 0) desc[0] = 0;
    snd_play(SND_OPEN);
}

static void open_modal(int id, int n, int selected)
{
    if (id == MOD_CLOCK) { /* starts on the current local time */
        time_t now = time(NULL);
        struct tm *t = localtime(&now);
        int y = t ? t->tm_year + 1900 : 2026;
        clk[0] = y < 2020 ? 2026 : y; clk[1] = t ? t->tm_mon + 1 : 1; clk[2] = t ? t->tm_mday : 1;
        clk[3] = t ? t->tm_hour : 12; clk[4] = t ? t->tm_min : 0;
        clk_field = 0;
    }
    modal = id;
    modal_n = n;
    modal_foco = selected < 0 ? 0 : selected;
    snd_play(SND_OPEN);
}

static int modal_count(int id) { return id == MOD_DSEMU ? NDS_EMU : id == MOD_TZ ? NTZ : id == MOD_CLOCK ? 1 : id == MOD_SORT ? NSORTS : id == MOD_FPS ? 2 : id == MOD_PATTERN ? 3 : id == MOD_LANG ? LANG_COUNT : id == MOD_LOG ? 3 : id == MOD_MATERIAL ? NMATS : id == MOD_PALETTE ? NPALETTES : id == MOD_AA ? NAA : id == MOD_TRASH ? 1 : 2; }

static int modal_selected(void)
{
    switch (modal) {
    case MOD_MATERIAL: return cfg.mat[target_game];
    case MOD_PALETTE: return cfg.palette;
    case MOD_RENDER: return cfg.mode2d;
    case MOD_PATTERN: return cfg.pattern;
    case MOD_GRAD: return cfg.grad_auto;
    case MOD_AA: return cfg.aa;
    case MOD_LOG: return cfg.log;
    case MOD_LANG: return cfg.lang;
    case MOD_SORT: return cfg.sort;
    case MOD_FPS: return cfg.max_fps30;
    case MOD_START: return cfg.start_with;
    case MOD_DSEMU: return cfg.ds_emu;
    case MOD_TZ: return cfg.tz;
    default: return -1;
    }
}

static const char *modal_item(int i)
{
    switch (modal) {
    case MOD_MATERIAL: return T(MAT_NAMES[i]);
    case MOD_PALETTE: return T(palettes[i].name);
    case MOD_RENDER: return i ? T("render.2d") : "3D";
    case MOD_PATTERN: return i == 2 ? T("pattern.lava") : i ? T("pattern.crosses") : T("pattern.dots");
    case MOD_SORT: return T(SORT_NAMES[i]);
    case MOD_FPS: return i ? T("fps.30") : T("fps.60");
    case MOD_START: return i ? T("start.puppy") : T("start.koukios");
    case MOD_DSEMU: return ds_name(i);
    case MOD_TZ: return TZ_NAMES[i];
    case MOD_GRAD: return i ? T("gradient.auto") : T("gradient.palette");
    case MOD_AA: return T(AA_NAMES[i]);
    case MOD_LOG: return T(LOG_NAMES[i]);
    case MOD_LANG: return LANG_NAMES[i];
    case MOD_SAVE: return i ? T("save.move_to_trash") : T("save.backup");
    case MOD_CONFIRM: return i ? (power_choice == POWER_REBOOT ? T("power.confirm_reboot") : T("power.confirm_off")) : T("common.cancel");
    default: return T("save.restore");
    }
}

static void close_menu(void) { closing = 1; modal = 0; cfg_save(); snd_play(SND_BACK); }

void menu_button(int bt)
{
    if (!screen || closing) return;
    int f0 = focus, a0 = tab, c0 = column, m0 = modal_foco;
    if (modal == MOD_CLOCK) { /* date and time: left/right pick the field, up/down change it, A sets the clock */
        static const int LO[5] = {2020, 1, 1, 0, 0}, HI[5] = {2099, 12, 31, 23, 59};
        if (bt == BT_LEFT && clk_field > 0) clk_field--;
        else if (bt == BT_RIGHT && clk_field < 4) clk_field++;
        else if (bt == BT_UP || bt == BT_DOWN) {
            int *v = &clk[clk_field], d = bt == BT_UP ? 1 : -1;
            *v = *v + d > HI[clk_field] ? LO[clk_field] : *v + d < LO[clk_field] ? HI[clk_field] : *v + d;
        } else if (bt == BT_B) { modal = 0; snd_play(SND_BACK); return; }
        else if (bt == BT_A) {
            struct tm t;
            memset(&t, 0, sizeof t);
            t.tm_year = clk[0] - 1900; t.tm_mon = clk[1] - 1; t.tm_mday = clk[2]; t.tm_hour = clk[3]; t.tm_min = clk[4];
            t.tm_isdst = -1;
            time_t utc = mktime(&t); /* local (TZ of the setting) -> UTC; 31 Feb becomes 3 Mar, as a calendar would */
            int r = utc == (time_t)-1 || clock_set((long long)utc) != 0;
            modal = 0;
            snd_play(r ? SND_ERROR : SND_CONFIRM);
            return;
        }
        snd_play(SND_NAVIGATE);
        return;
    }
    if (modal) {
        if (bt == BT_UP && modal_foco > 0) modal_foco--;
        else if (bt == BT_DOWN && modal_foco < modal_n - 1) modal_foco++;
        else if (bt == BT_B) { modal = 0; snd_play(SND_BACK); }
        else if (bt == BT_A) {
            int r = 0, sv = modal_idx; /* index in saves[] of the item that opened the modal */
            switch (modal) {
            case MOD_MATERIAL: cfg.mat[target_game] = (uint8_t)modal_foco; break;
            case MOD_PALETTE: cfg.palette = modal_foco; break;
            case MOD_RENDER: cfg.mode2d = modal_foco; break;
            case MOD_PATTERN: cfg.pattern = modal_foco; break;
            case MOD_GRAD: cfg.grad_auto = modal_foco; break;
            case MOD_AA: cfg.aa = modal_foco; break;
            case MOD_LOG: cfg.log = modal_foco; break;
            case MOD_LANG: cfg.lang = modal_foco; lang_set(cfg.lang); break; /* applies immediately */
            case MOD_SORT: cfg.sort = modal_foco; view_changed = 1; break;
            case MOD_FPS: cfg.max_fps30 = modal_foco; break;
            case MOD_START: cfg.start_with = modal_foco; break;
            case MOD_DSEMU: if (modal_foco == DS_DRASTIC && !drastic_present()) r = 1; else cfg.ds_emu = modal_foco; break; /* not on the card: refused (error sound) */
            case MOD_TZ: cfg.tz = modal_foco; tz_apply(); break;
            case MOD_SAVE: r = modal_foco == 0 ? saves_backup(sv) : saves_to_trash(sv); break;
            case MOD_TRASH: r = saves_restore(sv); break;
            case MOD_CONFIRM: /* defaults to Cancel; only "Yes" powers off/restarts */
                if (modal_foco == 1) { power_pending = power_choice; modal = 0; close_menu(); return; }
                break;
            }
            modal = 0;
            snd_play(r ? SND_ERROR : SND_CONFIRM);
        }
        if (modal && modal_foco != m0) snd_play(SND_NAVIGATE);
        return;
    }
    if (bt == BT_B) { close_menu(); return; }
    if (screen == SCREEN_APPS) { /* goodluckOS: Puppy's applications (Puppy itself is in the power menu); factory: ES */
        int n = lib_goodluck ? lib_napps : 1;
        if (bt == BT_UP && focus > 0) focus--;
        else if (bt == BT_DOWN && focus < n - 1) focus++;
        else if (bt == BT_A && n) {
            if (lib_goodluck) app_pending = focus;
            else quit_req = 1;
            close_menu();
        }
        if (focus != f0) snd_play(SND_NAVIGATE);
        return;
    }
    if (screen == SCREEN_POWER) { /* Power off, Restart, Classic menu, Cancel */
        if (bt == BT_UP && focus > 0) focus--;
        else if (bt == BT_DOWN && focus < 3) focus++;
        else if (bt == BT_A && focus < 2) { power_choice = focus == 0 ? POWER_OFF : POWER_REBOOT; open_modal(MOD_CONFIRM, 2, 0); }
        else if (bt == BT_A && focus == 2) { quit_req = 1; close_menu(); }
        else if (bt == BT_A) close_menu();
        if (focus != f0) snd_play(SND_NAVIGATE);
        return;
    }
    if (screen == SCREEN_CUSTOMIZE) { /* focus 0 = material; 1..NCOLORS = colours, 5-column grid; then Favorite, Hide */
        int col = (focus - 1) % 5, line_i = (focus - 1) / 5, nl = (NCOLORS + 4) / 5, fav = NCOLORS + 1, hide = NCOLORS + 2;
        if (bt == BT_UP && focus == hide) focus = fav;
        else if (bt == BT_UP && focus == fav) focus = NCOLORS - 4;
        else if (bt == BT_UP && focus > 0) focus = line_i == 0 ? 0 : focus - 5;
        else if (bt == BT_DOWN && focus >= fav) focus = hide;
        else if (bt == BT_DOWN) focus = focus == 0 ? 1 : line_i < nl - 1 && focus + 5 <= NCOLORS ? focus + 5 : fav;
        else if (bt == BT_LEFT && focus > 0 && focus <= NCOLORS && col > 0) focus--;
        else if (bt == BT_RIGHT && focus > 0 && col < 4 && focus < NCOLORS) focus++;
        else if (bt == BT_A && focus == 0) open_modal(MOD_MATERIAL, NMATS, cfg.mat[target_game]);
        else if (bt == BT_A && focus >= fav) {
            uint8_t *v = focus == fav ? &game_fav[target_game] : &game_hidden[target_game];
            *v ^= 1;
            view_changed = 1;
            view_save();
            snd_play(SND_CONFIRM);
        }
        else if (bt == BT_A) {
            cfg.color[target_game] = (uint8_t)(focus - 1);
            if (cfg.mat[target_game] == MAT_DEFAULT) cfg.mat[target_game] = MAT_OPAQUE; /* with Default the colour does not show */
            snd_play(SND_CONFIRM);
        }
    } else if (column == 0) { /* abas */
        if (bt == BT_UP && tab > 0) tab--;
        else if (bt == BT_DOWN && tab < NTABS - 1) tab++;
        else if ((bt == BT_RIGHT || bt == BT_A) && tab != TAB_ABOUT) { column = 1; focus = 0; }
        if (tab != a0) scroll = scroll_v = scroll_target = 0;
    } else {
        int n = build_items();
        Item *it = focus < n ? &items[focus] : NULL;
        if (bt == BT_UP && focus > 0) focus--;
        else if (bt == BT_DOWN && focus < n - 1) focus++;
        else if (it && it->kind == IT_SYSTEM && (bt == BT_L || bt == BT_R)) { /* move the platform in the order */
            int d = bt == BT_R ? 1 : -1;
            if (focus + d >= 0 && focus + d < n) { order_move(it->idx, d); focus += d; snd_play(SND_NAVIGATE); }
            return;
        } else if (it && it->kind == IT_SLIDER && (bt == BT_LEFT || bt == BT_RIGHT)) {
            int v = *it->var + (bt == BT_RIGHT ? it->step : -it->step);
            if (v >= it->min && v <= it->max) {
                *it->var = v;
                if (it->var == &cfg.volume || it->var == &cfg.master || it->var == &cfg.music_vol)
                    snd_levels(cfg.master, cfg.volume, cfg.music_vol, cfg.mute_all);
                if (it->var == &vol_sis) vol_set(v);
                snd_play(SND_NAVIGATE);
            }
            return;
        } else if (bt == BT_LEFT) column = 0;
        else if (bt == BT_A && it) {
            switch (it->kind) {
            case IT_LIST: open_modal(it->modal, modal_count(it->modal), -1); modal_foco = lim(modal_selected(), 0, modal_n - 1); break;
            case IT_TOGGLE:
                *it->var = !*it->var;
                if (it->var == &cfg.mute_all) snd_levels(cfg.master, cfg.volume, cfg.music_vol, cfg.mute_all);
                if (it->var == &cfg.music || it->var == &cfg.shuffle) snd_music(cfg.music, cfg.shuffle);
                snd_play(SND_CONFIRM);
                break;
            case IT_TRACK: snd_track_toggle(it->idx); snd_play(SND_CONFIRM); break;
            case IT_INFO: case IT_STAT: break;
            case IT_HIDDEN: game_hidden[it->idx] = 0; view_changed = 1; view_save(); snd_play(SND_CONFIRM); break;
            case IT_SYSTEM:
                if (!cfg.hidden[it->idx] && visible_count() <= 1) snd_play(SND_ERROR); /* there is always one left */
                else { cfg.hidden[it->idx] ^= 1; snd_play(SND_CONFIRM); }
                break;
            case IT_BUTTON:
                if (it->idx == BTN_POWER_MENU) { menu_open(SCREEN_POWER, -1); return; }
                snd_play(saves_backup(-1) ? SND_ERROR : SND_CONFIRM);
                break;
            case IT_SAVE:
                modal_idx = it->idx;
                open_modal(saves[it->idx].batch[0] ? MOD_TRASH : MOD_SAVE, saves[it->idx].batch[0] ? 1 : 2, 0);
                break;
            }
        }
    }
    if (focus != f0 || tab != a0 || column != c0) snd_play(SND_NAVIGATE);
}

int menu_step(float dt)
{
    if (!screen) return 0;
    int a = spring_update(&openness, &openness_v, closing ? 0.0f : 1.0f, 300, 0.002f, dt);
    for (int i = 0; i < 4; i++) a |= spring_update(&cur[i], &cur_v[i], cur_alvo[i], 600, 0.05f, dt);
    a |= spring_update(&scroll, &scroll_v, scroll_target, 400, 0.05f, dt);
    if (closing && !a) { screen = closing = 0; openness = openness_v = 0; }
    return a;
}

/* ---------- desenho ---------- */
static void focus_on(float x, float y, float w, float h)
{
    float a[4] = {x - ofx, y - ofy, w, h};
    for (int i = 0; i < 4; i++) {
        cur_alvo[i] = a[i];
        if (cur_novo) { cur[i] = a[i]; cur_v[i] = 0; }
    }
    cur_novo = 0;
}

static void center_text(float x, float w, float y, const char *s, uint32_t color) { ui_text(x + (w - ui_width(s)) * 0.5f, y, s, color); }

static void chevron(float x, float y, float a) /* light circle with the down arrow (Socket's dropdown) */
{
    PanelColors c = panel_colors();
    ui_box(x, y, 26, 26, 13, ca(c.text, a));
    ui_icon(x + 5, y + 5, ICO_DOWN, ca(c.panel, a));
}

static void section_label(float x, float y, const char *s, float a) /* "Material", "Color": text in a row box */
{
    PanelColors c = panel_colors();
    ui_box(x, y, ui_width(s) + 14, 26, 5, ca(c.line, a));
    ui_text(x + 7, y + 3, s, ca(c.soft, a));
}

static void draw_close_button(float x, float y, float w, float a)
{
    PanelColors c = panel_colors();
    ui_box(x, y, w, 32, 6, ca(c.danger_bg, a));
    ui_button(x + 8, y + 7, 18, "B", ca(c.danger_text, a), ca(c.danger_bg, a));
    ui_text(x + 32, y + 6, T("common.close"), ca(c.danger_text, a));
}

static void swatches(float x, float y, const Palette *p, float a)
{
    const uint32_t c[4] = {p->bg_top, p->bg_bottom, p->panel_dark, p->accent};
    for (int i = 0; i < 4; i++) ui_box(x + (float)i * 14, y, 12, 12, 3, ca(c[i], a));
}

static void draw_item(const Item *it, float x, float y, float w, float a, int focused)
{
    PanelColors c = panel_colors();
    char txt[96];
    float h = (float)item_height(it);
    switch (it->kind) {
    case IT_LIST:
        ui_box(x, y, w, h, 6, ca(c.line, a));
        ui_icon(x + 10, y + 13, it->icon, ca(c.text, a));
        ui_font(FONT_S);
        ui_text(x + 36, y + 4, it->label, ca(c.soft, a));
        ui_font(FONT_L);
        ui_truncate(txt, it->value, 32);
        ui_text(x + 36, y + 18, txt, ca(c.text, a));
        if (it->modal == MOD_PALETTE) swatches(x + w - 100, y + 15, PAL, a);
        chevron(x + w - 36, y + 8, a);
        break;
    case IT_STAT: /* Settings > Statistics: small caption, value under it; read only */
        ui_box(x, y, w, h, 6, ca(c.line, a));
        ui_font(FONT_S);
        ui_truncate(txt, it->label, 44);
        ui_text(x + 12, y + 4, txt, ca(c.soft, a));
        ui_font(FONT_L);
        ui_truncate(txt, it->value, 34);
        ui_text(x + 12, y + 18, txt, ca(c.text, a));
        break;
    case IT_INFO: /* a line of text in the list (e.g. empty music folder) */
        ui_box(x, y, w, h, 6, ca(c.line, a * 0.6f));
        ui_font(FONT_S);
        ui_truncate(txt, it->label, 44);
        ui_text(x + 10, y + (h - 14) * 0.5f, txt, ca(c.soft, a));
        ui_font(FONT_L);
        break;
    case IT_HIDDEN: /* a hidden game in Settings > Games: A shows it again */
        ui_box(x, y, w, h, 6, ca(c.line, a));
        ui_truncate(txt, it->label, 28);
        ui_text(x + 10, y + (h - 20) * 0.5f, txt, ca(c.soft, a));
        ui_font(FONT_S);
        ui_text(x + w - 12 - ui_width(T("common.hidden")), y + (h - 14) * 0.5f, T("common.hidden"), ca(c.soft, a));
        ui_font(FONT_L);
        break;
    case IT_TOGGLE:
    case IT_TRACK:
    case IT_SYSTEM: {
        int on = it->kind == IT_TOGGLE ? *it->var : it->kind == IT_TRACK ? snd_track_on(it->idx) : !cfg.hidden[it->idx];
        ui_box_grad(x, y, w, h, 6, 0.55f, ca(c.line, a), ca(on ? PAL->accent : c.line, a));
        ui_truncate(txt, it->label, 30);
        ui_text(x + 10, y + (h - 20) * 0.5f, txt, ca(c.text, a));
        const char *v = on ? T("common.on") : T("common.off");
        if (it->kind == IT_SYSTEM) {
            snprintf(txt, sizeof txt, "%d", view_n(it->idx));
            ui_font(FONT_S);
            ui_text(x + w - 64 - ui_width(txt), y + (h - 14) * 0.5f, txt, ca(c.soft, a));
            ui_font(FONT_L);
        }
        ui_text(x + w - 12 - ui_width(v), y + (h - 20) * 0.5f, v, ca(on ? 0xFFFFFF : c.soft, a));
        break;
    }
    case IT_SLIDER: {
        ui_box(x, y, ui_width(it->label) + 12, 24, 5, ca(c.line, a * 0.7f));
        ui_text(x + 6, y + 2, it->label, ca(c.soft, a));
        float ry = y + 28, rh = 34;
        ui_box(x, ry, w, rh, 6, ca(c.line, a));
        float t0 = x + 34, t1 = x + w - 34;
        for (int i = 0; i <= 30; i++) { /* slider */
            float tx = t0 + (t1 - t0) * (float)i / 30.0f;
            float on = (float)i / 30.0f <= (float)(*it->var - it->min) / (float)(it->max - it->min);
            ui_box(tx - 1, ry + (i % 5 ? 10.0f : 6.0f), 2, i % 5 ? 14.0f : 22.0f, 1, ca(on ? PAL->accent : c.soft, a * (on ? 0.8f : 0.25f)));
        }
        ui_box(x + 8, ry + 8, 18, 18, 3, ca(c.text, a));
        ui_icon(x + 9, ry + 9, ICO_LEFT, ca(c.panel, a));
        ui_box(x + w - 26, ry + 8, 18, 18, 3, ca(c.text, a));
        ui_icon(x + w - 25, ry + 9, ICO_RIGHT, ca(c.panel, a));
        if ((it->fmt == 0 || it->var == &vol_sis) && !*it->var) strcpy(txt, T("common.mute"));
        else if (it->fmt == 2) snprintf(txt, sizeof txt, "%d%%", *it->var);
        else if (it->fmt == 0) snprintf(txt, sizeof txt, "%d", *it->var);
        else snprintf(txt, sizeof txt, "%d.%02d", *it->var / 100, *it->var % 100);
        ui_box(x + (w - ui_width(txt)) * 0.5f - 6, ry + 6, ui_width(txt) + 12, 22, 4, ca(c.line, a));
        center_text(x, w, ry + 7, txt, ca(c.text, a));
        if (focused) focus_on(x - 3, ry - 3, w + 6, rh + 6);
        return;
    }
    case IT_BUTTON:
        ui_box(x, y, w, h, 6, ca(PAL->accent, a));
        ui_icon(x + 10, y + 10, it->icon, ca(0xFFFFFF, a));
        snprintf(txt, sizeof txt, it->value[0] ? "%s (%s)" : "%s", it->label, it->value);
        ui_text(x + 36, y + 8, txt, ca(0xFFFFFF, a));
        break;
    case IT_SAVE: {
        const Save *s = &saves[it->idx];
        int trashed = s->batch[0] != 0;
        ui_box(x, y, w, h, 6, ca(trashed ? c.sel : c.line, a));
        ui_truncate(txt, it->label, trashed ? 22 : 28);
        ui_text(x + 10, y + 8, txt, ca(trashed ? c.soft : c.text, a));
        if (s->size >= 1024 * 1024) snprintf(txt, sizeof txt, "%s%s %.1f MB", trashed ? T("save.trash_tag") : "", s->kind, (double)s->size / (1024.0 * 1024.0));
        else snprintf(txt, sizeof txt, "%s%s %u KB", trashed ? T("save.trash_tag") : "", s->kind, (unsigned)((s->size + 1023) / 1024));
        ui_font(FONT_S);
        ui_text(x + w - 10 - ui_width(txt), y + 11, txt, ca(c.soft, a));
        ui_font(FONT_L);
        break;
    }
    }
    if (focused) focus_on(x - 3, y - 3, w + 6, h + 6);
}

static void draw_about(float x, float y, float a)
{
    static const char *const L[] = {
        "KoukiOS 0.2.1", "", "about.1", "about.2", "", "about.author", "", "about.licenses",
    };
    PanelColors c = panel_colors();
    for (int i = 0; i < (int)(sizeof L / sizeof L[0]); i++) ui_text(x + 4, y + 8 + (float)i * 26, T(L[i]), ca(c.text, a));
}

static void draw_settings(int w, int h, float ab)
{
    PanelColors c = panel_colors();
    ofx = 0;
    ofy = (1 - ab) * 30; /* rises a little while appearing */
    ui_box(0, 0, (float)w, (float)h, 0, ca(0x000000, 0.45f * ab));
    float px = 8, py = 8 + ofy, pw = (float)w - 16, ph = (float)h - 16;
    ui_box(px, py, pw, ph, 16, ca(c.panel, ab));
    for (int i = 0; i < NTABS; i++) {
        float y = py + 12 + (float)i * 38;
        ui_box(px + 12, y, 148, 32, 6, ca(i == tab ? c.sel : c.line, ab));
        ui_icon(px + 22, y + 8, TAB_ICONS[i], ca(c.text, ab));
        center_text(px + 36, 120, y + 6, T(TABS[i]), ca(c.text, ab)); /* as in Socket: icon on the left, name centred */
        if (column == 0 && i == tab) focus_on(px + 9, y - 3, 154, 38);
    }
    draw_close_button(px + 12, py + ph - 44, 96, ab);
    float cx = px + 170, cy = py + 12, cw = pw - 182, end = py + ph - 12;
    if (tab == TAB_ABOUT) { draw_about(cx, cy, ab); return; }
    int n = build_items();
    if (focus >= n) focus = n ? n - 1 : 0;
    if (tab == TAB_PLATFORMS) {
        ui_font(FONT_S);
        ui_text(cx + 4, cy, T("platforms.hint"), ca(c.soft, ab));
        ui_font(FONT_L);
        cy += 18;
    }
    if (tab == TAB_GAMES && saves_msg()[0]) { /* result of the last action, at the top of the list */
        char txt[96];
        ui_font(FONT_S);
        ui_truncate(txt, saves_msg(), 60);
        ui_text(cx + 4, cy, txt, ca(c.soft, ab));
        ui_font(FONT_L);
        cy += 18;
    }
    float y = 0, fy = 0, fh = 0;
    for (int i = 0; i < n; i++) { /* spring scrolling keeping the focused item in view */
        if (i == focus) { fy = y; fh = (float)item_height(&items[i]); }
        y += (float)item_height(&items[i]) + 6;
    }
    if (column == 1) {
        if (fy < scroll_target) scroll_target = fy;
        if (fy + fh > scroll_target + (end - cy)) scroll_target = fy + fh - (end - cy);
    }
    y = cy - scroll;
    for (int i = 0; i < n; i++) {
        float hh = (float)item_height(&items[i]);
        if (y + hh >= cy && y <= end) {
            float va = ab * clampf(fminf((y + hh - cy) / hh, (end - y) / hh), 0, 1) * (y < cy || y + hh > end ? 0.6f : 1.0f);
            draw_item(&items[i], cx, y, cw, va, column == 1 && i == focus);
        }
        y += hh + 6;
    }
    if (tab == TAB_CONTROLS) { /* button table (docs: KoukiOS-completo.md, Controls) */
        static const char *const L[] = {
            "controls.1", "controls.2", "controls.3", "controls.4", "controls.5", "controls.6", "controls.7",
        };
        ui_font(FONT_S);
        for (int i = 0; i < (int)(sizeof L / sizeof L[0]); i++)
            if (y + 8 + (float)i * 18 < end) ui_text(cx + 4, y + 8 + (float)i * 18, T(L[i]), ca(c.soft, ab));
        ui_font(FONT_L);
    }
}

static void draw_customize(int w, int h, float ab)
{
    PanelColors c = panel_colors();
    char txt[96];
    int g = target_game, m = cfg.mat[g];
    ofx = (1 - ab) * 330; /* comes in from the right; the item moves to the left (main.c) */
    ofy = 0;
    float px = 322 + ofx, py = 10, pw = 308, ph = (float)h - 20;
    ui_box(px, py, pw, ph, 16, ca(c.panel, 0.98f));
    ui_box(px + 10, py + 10, pw - 20, 26, 6, ca(c.line, 1));
    center_text(px, pw, py + 13, T("custom.title"), ca(c.text, 1));
    section_label(px + 10, py + 46, T("custom.material"), 1);
    Item it;
    memset(&it, 0, sizeof it);
    it.kind = IT_LIST;
    it.icon = ICO_PATTERN;
    it.label = T("custom.type");
    it.modal = MOD_MATERIAL;
    snprintf(it.value, sizeof it.value, "%s", T(MAT_NAMES[m]));
    draw_item(&it, px + 10, py + 78, pw - 20, 1, focus == 0);
    section_label(px + 10, py + 130, T("custom.color"), 1);
    for (int i = 0; i < NCOLORS; i++) {
        float x = px + 12 + (float)(i % 5) * 58, y = py + 162 + (float)(i / 5) * 40;
        ui_box(x, y, 52, 34, 7, ca(0x000000, 0.35f));
        ui_box(x + 3, y + 3, 46, 28, 5, ca(media_colors[i], 1));
        if (m != MAT_DEFAULT && cfg.color[g] == i) ui_box(x + 20, y + 11, 12, 12, 6, ca(lum(media_colors[i]) > 0.6f ? 0x111114 : 0xFFFFFF, 1));
        if (focus == i + 1) focus_on(x - 3, y - 3, 58, 40);
    }
    Item t;
    memset(&t, 0, sizeof t);
    t.kind = IT_TOGGLE;
    int fav = game_fav[g], hid = game_hidden[g];
    t.label = T("custom.favorite");
    t.var = &fav;
    draw_item(&t, px + 10, py + 326, pw - 20, 1, focus == NCOLORS + 1);
    t.label = T("custom.hide");
    t.var = &hid;
    draw_item(&t, px + 10, py + 374, pw - 20, 1, focus == NCOLORS + 2);
    /* game info on the left, under the item: name, playtime, gamelist description */
    float ix = 14, iy = 312;
    ui_truncate(txt, lib_str(games[g].name), 40);
    ui_box(ix - 4, iy - 4, 300, 124, 8, ca(0x000000, 0.35f * ab));
    ui_text(ix, iy, txt, ca(0xFFFFFF, ab));
    ui_font(FONT_S);
    playtime_text(g, txt, sizeof txt);
    if (cfg.track_play && txt[0]) { ui_text(ix, iy + 20, txt, ca(0xFFD27A, ab)); iy += 16; }
    const char *d = desc;
    for (int line_i = 0; line_i < 6 && *d; line_i++) { /* word wrap at ~42 columns */
        while (*d == ' ' || *d == '\n') d++;
        int len = (int)strlen(d), cut = len < 42 ? len : 42;
        for (int k = 0; k < cut; k++) if (d[k] == '\n') { cut = k; break; }
        if (cut == 42 && len > 42) { int k = cut; while (k > 20 && d[k] != ' ') k--; if (k > 20) cut = k; }
        char ln[64];
        snprintf(ln, sizeof ln, "%.*s%s", cut, d, line_i == 5 && cut < len ? "..." : "");
        ui_text(ix, iy + 22 + (float)line_i * 15, ln, ca(0xE0E0E0, ab));
        d += cut;
    }
    ui_font(FONT_L);
    float yf = (float)h - 38;
    float x = 12 + ui_hint(12, yf, "B", T("common.close"), ab, c.danger_bg, c.danger_text, c.danger_text) + 8;
    ui_hint(x, yf, "A", T("common.choose"), ab, 0xE6E6E8, 0x111114, 0x111114);
    (void)w;
}

/* power menu (short tap on the power button): big buttons, focus with the D-pad, A confirms, B cancels */
static void draw_power(int w, int h, float ab)
{
    static const char *const POWER_OPTIONS[4] = {"power.off", "power.reboot", "", "common.cancel"};
    static const int POWER_ICONS[4] = {ICO_POWER, ICO_RESTART, ICO_GAMEPAD, ICO_LEFT};
    PanelColors c = panel_colors();
    float mw = 380, mh = 44 + 4 * 54 + 8, mx = ((float)w - mw) * 0.5f, my = ((float)h - mh) * 0.5f + (1 - ab) * 20;
    ofx = 0;
    ofy = (1 - ab) * 20;
    ui_box(0, 0, (float)w, (float)h, 0, ca(0x000000, 0.6f * ab));
    ui_box(mx, my, mw, mh, 16, ca(c.panel, ab));
    ui_box(mx + 8, my + 8, mw - 16, 28, 6, ca(c.line, ab));
    center_text(mx, mw, my + 12, T("power.title"), ca(c.text, ab));
    for (int i = 0; i < 4; i++) {
        float y = my + 44 + (float)i * 54;
        int danger = i == 0;
        ui_box(mx + 8, y, mw - 16, 48, 8, ca(danger ? c.danger_bg : c.line, ab));
        ui_icon(mx + 24, y + 16, POWER_ICONS[i], ca(danger ? c.danger_text : c.text, ab));
        ui_text(mx + 56, y + 14, i == 2 ? (lib_goodluck ? T("power.classic_menu") : "EmulationStation") : T(POWER_OPTIONS[i]),
                 ca(danger ? c.danger_text : c.text, ab));
        if (i == focus) focus_on(mx + 5, y - 3, mw - 10, 54);
    }
}

static void draw_apps(int w, int h, float ab)
{
    PanelColors c = panel_colors();
    int n = lib_goodluck ? lib_napps : 1, rows = n < 7 ? (n ? n : 1) : 7; /* 7 rows fit; the list scrolls with the focus */
    if (focus < app_top) app_top = focus;
    if (focus >= app_top + rows) app_top = focus - rows + 1;
    float mw = 360, mh = 44 + (float)rows * 40 + 48, mx = ((float)w - mw) * 0.5f, my = ((float)h - mh) * 0.5f + (1 - ab) * 20;
    char txt[64];
    ofx = 0;
    ofy = (1 - ab) * 20;
    ui_box(0, 0, (float)w, (float)h, 0, ca(0x000000, 0.35f * ab));
    ui_box(mx, my, mw, mh, 14, ca(c.panel, ab));
    ui_box(mx + 8, my + 8, mw - 16, 26, 6, ca(c.line, ab));
    center_text(mx, mw, my + 11, T("apps.title"), ca(c.text, ab));
    if (!n) center_text(mx, mw, my + 51, T("apps.none"), ca(c.soft, ab));
    for (int r = 0; r < rows && app_top + r < n; r++) {
        int i = app_top + r;
        float y = my + 44 + (float)r * 40;
        ui_box(mx + 8, y, mw - 16, 34, 6, ca(c.line, ab));
        ui_icon(mx + 18, y + 9, ICO_GAMEPAD, ca(c.text, ab));
        ui_truncate(txt, lib_goodluck ? lib_apps[i].name : "EmulationStation", 26);
        ui_text(mx + 44, y + 7, txt, ca(c.text, ab));
        if (i == focus) focus_on(mx + 5, y - 3, mw - 10, 40);
    }
    draw_close_button(mx + 8, my + mh - 42, mw - 16, ab);
}

static void draw_clock(int w, int h)
{
    PanelColors c = panel_colors();
    float mw = 380, mh = 44 + 70 + 30 + 50, mx = ((float)w - mw) * 0.5f, my = ((float)h - mh) * 0.5f;
    char txt[16];
    ui_box(0, 0, (float)w, (float)h, 0, ca(0x000000, 0.35f));
    ui_box(mx, my, mw, mh, 14, ca(c.panel, 1));
    ui_box(mx + 8, my + 8, mw - 16, 26, 6, ca(c.line, 1));
    center_text(mx, mw, my + 11, T("settings.datetime"), ca(c.text, 1));
    static const float FW[5] = {74, 46, 46, 46, 46}; /* YYYY - MM - DD   HH : MM */
    static const char *const SEP[5] = {"-", "-", "", ":", ""};
    float x = mx + 26, y = my + 54;
    for (int i = 0; i < 5; i++) {
        snprintf(txt, sizeof txt, i ? "%02d" : "%04d", clk[i]);
        ui_box(x, y, FW[i], 40, 8, ca(i == clk_field ? c.sel : c.line, 1));
        center_text(x, FW[i], y + 11, txt, ca(c.text, 1));
        if (i == clk_field) focus_on(x - 3, y - 3, FW[i] + 6, 46);
        x += FW[i];
        center_text(x, i == 2 ? 30 : 14, y + 11, SEP[i], ca(c.soft, 1));
        x += i == 2 ? 30 : 14;
    }
    ui_font(FONT_S);
    center_text(mx, mw, my + 108, T("clock.hint"), ca(c.soft, 1));
    ui_font(FONT_L);
    draw_close_button(mx + 8, my + mh - 42, mw - 16, 1);
}

static void draw_modal(int w, int h)
{
    static const char *const MODAL_TITLES[] = {"", "custom.material", "settings.palette", "settings.render_mode", "settings.bg_pattern",
                                      "settings.bg_gradient", "settings.antialias", "modal.save", "modal.trash",
                                      "modal.confirm", "settings.log", "settings.language", "settings.sort", "settings.max_fps",
                                      "settings.start_with", "settings.ds_emu", "settings.timezone", "settings.datetime"};
    if (modal == MOD_CLOCK) { draw_clock(w, h); return; }
    PanelColors c = panel_colors();
    int selected = modal_selected();
    float mw = 340, mh = 44 + (float)modal_n * 38 + 50, mx = ((float)w - mw) * 0.5f, my = ((float)h - mh) * 0.5f;
    ui_box(0, 0, (float)w, (float)h, 0, ca(0x000000, 0.35f));
    ui_box(mx, my, mw, mh, 14, ca(c.panel, 1));
    ui_box(mx + 8, my + 8, mw - 16, 26, 6, ca(c.line, 1));
    center_text(mx, mw, my + 11, T(MODAL_TITLES[modal]), ca(c.text, 1));
    for (int i = 0; i < modal_n; i++) {
        float y = my + 44 + (float)i * 38;
        ui_box(mx + 8, y, mw - 16, 32, 6, ca(i == selected ? c.sel : c.line, 1));
        ui_text(mx + 20, y + 6, modal_item(i), ca(c.text, 1));
        if (modal == MOD_PALETTE) swatches(mx + mw - 110, y + 10, &palettes[i], 1);
        if (i == selected) ui_box(mx + mw - 36, y + 9, 14, 14, 7, ca(PAL->accent, 1));
        if (i == modal_foco) focus_on(mx + 5, y - 3, mw - 10, 38);
    }
    draw_close_button(mx + 8, my + mh - 42, mw - 16, 1);
}

int menu_draw(int w, int h)
{
    if (!screen) return 0;
    float ab = menu_openness();
    ui_font(FONT_L);
    if (screen == SCREEN_CUSTOMIZE) draw_customize(w, h, ab);
    else if (screen == SCREEN_APPS) draw_apps(w, h, ab);
    else if (screen == SCREEN_POWER) draw_power(w, h, ab);
    else draw_settings(w, h, ab);
    if (modal) draw_modal(w, h);
    ui_outline(cur[0] + ofx, cur[1] + ofy, cur[2], cur[3], 8, ca(panel_colors().text, ab));
    /* the cursor and scroll targets are set here, after the spring step: if they changed, the carousel
     * must keep drawing (otherwise it sleeps with the cursor stuck in the old place) */
    int missing = fabsf(scroll_target - scroll) > 0.05f;
    for (int i = 0; i < 4; i++) missing |= fabsf(cur_alvo[i] - cur[i]) > 0.05f;
    return missing;
}
