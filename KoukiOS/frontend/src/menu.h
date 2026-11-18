/* Persistent settings, palettes and the panels over the carousel. Layout measured on Socket's captures
 * (640x480), with our own code, icons and colours: Inspect/Customize (media material and colour), Settings
 * (Platforms, Appearance, Display, Audio, Games, About), Apps, the spring focus cursor and the list modal. */
#ifndef KOUKI_MENU_H
#define KOUKI_MENU_H
#include "library.h"
#include <stdint.h>

typedef struct {
    const char *name;
    uint32_t bg_top, bg_bottom; /* background gradient when it does not come from the art */
    uint32_t accent;                /* toggles, slider, markers */
    uint32_t panel_dark, line_dark;   /* panels in dark mode */
} Palette;
extern const Palette palettes[];
#define NPALETTES 9

enum { MAT_DEFAULT, MAT_OPAQUE, MAT_TRANSLUCENT, MAT_TRANSPARENT, MAT_GLITTER, MAT_METALLIC, NMATS };
#define NCOLORS 20
extern const uint32_t media_colors[NCOLORS];

/* anti-aliasing = resolution the media is drawn at before upscaling (pixel-3D) */
enum { AA_PIXEL4, AA_PIXEL3, AA_PIXEL2, AA_SHARP, AA_SMOOTH, NAA };
extern const char *const AA_NAMES[NAA];

typedef struct {
    int palette, dark, mode2d, volume, aa, log, lang; /* lang: LANG_* (lang.h) */ /* log: 0 off, 1 basic, 2 complete */
    int pause_idle, sens, deadzone; /* carousel: stop the idle animation; analog sticks: sensitivity and dead zone in % */
    int pattern, grad_auto, grad_inv, pattern_scale, bg_speed; /* background (pattern: 0 dots, 1 crosses, 2 lava lamp); scale and speed in hundredths */
    int sort, fill_dup, open_fav, fast_skip, jump_letter; /* carousel: SORT_* (view.h), repeat few games, start on Favorites, L2/R2 */
    int track_play, max_fps30; /* games: playtime; display: 30 FPS cap */
    int start_with, ds_emu, tz; /* system: 0 KoukiOS / 1 Puppy at power-on; DS_*; index in TZ_NAMES */
    int master, music, music_vol, shuffle, mute_all; /* audio: Master 0..10 (like a game's), music on, Music 0..10, Random mode, mute */ /* audio: background music (koukios/background-menu, off by default), 0..10, shuffle, silence everything */
    uint8_t hidden[MAX_SYSTEMS];
    uint8_t mat[MAX_GAMES], color[MAX_GAMES]; /* per game */
} Config;
extern Config cfg;
#define PAL (&palettes[cfg.palette])

/* panel colours for the dark mode setting */
typedef struct { uint32_t panel, line, sel, text, soft, danger_bg, danger_text; } PanelColors;
PanelColors panel_colors(void);

/* <data>/config.txt; load after lib_load (customization is per game) */
void cfg_load(const char *data_dir);
void cfg_save(void);

enum { BT_NONE, BT_LEFT, BT_RIGHT, BT_UP, BT_DOWN, BT_A, BT_B, BT_X, BT_Y, BT_L, BT_R, BT_START, BT_SELECT, BT_L2, BT_R2 };
enum { SCREEN_NONE, SCREEN_CUSTOMIZE, SCREEN_SETTINGS, SCREEN_APPS, SCREEN_POWER };

void menu_open(int screen, int game); /* game: target of Customize */
int menu_screen(void);                 /* open or closing */
float menu_openness(void);           /* 0..1 */
void menu_button(int bt);
int menu_step(float dt);            /* fixed step; 1 = still animating */
int menu_draw(int w, int h);     /* inside the UI batch; 1 = the cursor still has to move */
int menu_quit(void);                 /* 1 = the user chose to leave to ES/Puppy in Apps */
int menu_view_changed(void);        /* 1 once after sort, hidden game or favorite changed: rebuild the view */
int menu_power(void);              /* POWER_OFF/POWER_REBOOT confirmed in the power menu (once); 0 = nothing */
int menu_app(void);                /* index in lib_apps chosen in Apps (once); -1 = nothing */
void tz_apply(void);               /* TZ of the process from cfg.tz */
enum { DS_FAST, DS_SAFE, DS_DRASTIC, NDS_EMU };
#define NTZ 9
extern const char *const TZ_NAMES[NTZ];

#endif
