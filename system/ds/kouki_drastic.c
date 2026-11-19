/* libkouki_drastic.so: loaded into the user's own DraStic (r2.4.0.0p, armhf, SDL2 renderer) with LD_PRELOAD by ds.sh.
 * Built by build_kouki_drastic.py; tested on the PC by kouki_drastic_test.c (a fake SDL that checks every call).
 *
 * 1. Colours and stripes: DraStic creates its two DS screen textures before it sets their pixel format (format 0 =
 *    "renderer's first format", 32-bit on goodluckOS' SDL 2.32) and then sends 16-bit rows: wrong colours and the image
 *    cut into stripes. Turning "high resolution 3D" on recreated them with the right format, which is why it fixed the
 *    colours. SDL 2.32's GLES2 renderer has no 16-bit textures anyway (it converts each frame to 32-bit), so here a
 *    screen texture is always ARGB8888 and DraStic's 16-bit rows are converted by us.
 *    Diagnosis: with $KOUKI_DS_DUMP set (a folder), the 300th game frame is saved there once: DraStic's own rows
 *    (rows_N.raw), the panel as drawn (panel.raw, ARGB8888) and info.txt (renderer, formats, sizes).
 * 2. Views: the 15 screen positions of Advanced Drastic at 640x480 (github.com/trngaje/drastic_layout,
 *    bg/640x480/layout.json, indices 0-14; 15-16 are its removed "high resolution" type), on our own backgrounds.
 *    DraStic's screens are collected during the frame and drawn at present time, the larger one first, over a
 *    background that covers the whole panel (no leftovers from older frames at the edges).
 * 3. Keys, only while a game is shown (DraStic does not see them; its menu still does):
 *    R2 next view, SELECT+R2 previous view, R3 swap the screens, SELECT+R3 next background.
 * The choice is kept in $KOUKI_DS_VIEW ("view N", "bg N", "swap N" lines) for the next game. */
#ifndef KOUKI_TEST
#define _GNU_SOURCE /* RTLD_NEXT */
#include <dlfcn.h>
#endif
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

typedef unsigned int u32;
typedef unsigned char u8;
typedef struct SDL_Renderer SDL_Renderer;
typedef struct SDL_Texture SDL_Texture;
typedef struct { int x, y, w, h; } SDL_Rect;
typedef struct { int x, y; } SDL_Point;
typedef union {
    u32 type;
    struct { u32 type, timestamp; int which; u8 button, state, pad1, pad2; } jbutton;
    u8 pad[56];
} SDL_Event;

#define FMT_RGB565 0x15151002u
#define FMT_ARGB8888 0x16362004u
#define ACCESS_STREAMING 1
#define JOYBUTTONDOWN 0x603
#define JOYBUTTONUP 0x604
#define BTN_R2 7 /* GA36-MB Gamepad (DraStic codes 1024 + N in drastic.cfg) */
#define BTN_SELECT 8
#define BTN_R3 12
#define W 640
#define H 480

typedef struct { const char *name; int type, rot; SDL_Rect s[2]; } View; /* type 1 transparent, 2 rotated, 4 single */
static const View VIEWS[] = {
    {"vh_t0", 1, 0, {{0, 0, 160, 120}, {0, 0, 640, 480}}},
    {"vh_t1", 1, 0, {{0, 0, 256, 192}, {0, 0, 640, 480}}},
    {"s0", 4, 0, {{0, 0, 0, 0}, {64, 48, 512, 384}}},
    {"s1", 4, 0, {{0, 0, 0, 0}, {0, 0, 640, 480}}},
    {"v0", 0, 0, {{192, 48, 256, 192}, {192, 240, 256, 192}}},
    {"v1", 0, 0, {{160, 0, 320, 240}, {160, 240, 320, 240}}},
    {"h0", 0, 0, {{64, 144, 256, 192}, {320, 144, 256, 192}}},
    {"h1", 0, 0, {{0, 120, 320, 240}, {320, 120, 320, 240}}},
    {"vh_s0", 0, 0, {{0, 0, 480, 360}, {480, 360, 160, 120}}},
    {"vh_s1", 0, 0, {{0, 0, 384, 288}, {384, 288, 256, 192}}},
    {"vh_s2", 0, 0, {{80, 0, 480, 360}, {240, 360, 160, 120}}},
    {"vh_c0", 0, 0, {{128, 0, 384, 288}, {192, 288, 256, 192}}},
    {"vh_c1", 0, 0, {{0, 96, 384, 288}, {384, 144, 256, 192}}},
    {"hh0", 2, 90, {{0, 26, 427, 320}, {320, 26, 427, 320}}},
    {"hh1", 2, 270, {{360, 53, 373, 280}, {0, 0, 480, 360}}},
};
#define NVIEWS ((int)(sizeof VIEWS / sizeof VIEWS[0]))
#define DEFAULT_VIEW 5 /* v1: both screens stacked, as large as they fit */

/* our own backgrounds: top colour, bottom colour, bezel; style 0 = black */
static const u32 STYLES[][3] = {
    {0x000000, 0x000000, 0x000000},
    {0x24272e, 0x0e0f12, 0x33363f}, /* graphite */
    {0x1c2a4a, 0x0a1020, 0x2b3c63}, /* night blue */
    {0x3d1a2a, 0x150910, 0x55283b}, /* wine */
    {0x1d3a2c, 0x0a1610, 0x2a5240}, /* forest */
    {0xd9d6cf, 0xa9a59c, 0xeeebe4}, /* light */
};
#define NSTYLES ((int)(sizeof STYLES / sizeof STYLES[0]))

/* ---- pure layout logic (tested on the PC) ---- */

/* the slot that shows the DS top screen: the large one in the transparent and single views */
static int top_slot(const View *v, int swap) { return ((v->type == 1 || v->type == 4) ? 1 : 0) ^ swap; }

/* where a slot is on the panel (box) and the rectangle/angle SDL_RenderCopyEx needs to put it there: a rotated
 * view's w/h are the screen's own, so it covers h x w on the panel, rotated around the box centre */
static void slot_place(const View *v, int slot, SDL_Rect *dst, SDL_Rect *box, double *angle)
{
    SDL_Rect r = v->s[slot];
    *angle = v->rot;
    if (v->rot) {
        int cx = r.x + r.h / 2, cy = r.y + r.w / 2;
        *box = (SDL_Rect){r.x, r.y, r.h, r.w};
        *dst = (SDL_Rect){cx - r.w / 2, cy - r.h / 2, r.w, r.h};
    } else
        *box = *dst = r;
}

/* a point of DraStic's screen rectangle d (its own coordinates) on the panel, through the slot showing it */
static void map_point(const View *v, int slot, SDL_Rect d, double px, double py, double *X, double *Y)
{
    SDL_Rect dst, box;
    double a, u = (px - d.x) / d.w, t = (py - d.y) / d.h, uu = u, tt = t;
    slot_place(v, slot, &dst, &box, &a);
    if (v->rot == 90) uu = 1 - t, tt = u; /* clockwise: the screen's left edge becomes the top */
    else if (v->rot == 270) uu = t, tt = 1 - u;
    *X = box.x + uu * box.w;
    *Y = box.y + tt * box.h;
}

static int covers_panel(SDL_Rect b) { return b.x <= 0 && b.y <= 0 && b.x + b.w >= W && b.y + b.h >= H; }

static u32 mix(u32 a, u32 b, int t, int n) /* a..b at t/n */
{
    u32 o = 0;
    for (int s = 0; s < 24; s += 8) o |= (u32)((((a >> s) & 255) * (n - t) + ((b >> s) & 255) * t) / n) << s;
    return o;
}

/* background of a view: vertical gradient, and a rounded bezel around each screen not covering the panel */
static void bg_render(u32 *px, const View *v, int style)
{
    const u32 *c = STYLES[style];
    for (int y = 0; y < H; y++) {
        u32 row = 0xff000000u | mix(c[0], c[1], y, H - 1);
        for (int x = 0; x < W; x++) px[y * W + x] = row;
    }
    if (!style) return;
    for (int s = 0; s < 2; s++) {
        SDL_Rect dst, b;
        double a;
        if (!v->s[s].w) continue;
        slot_place(v, s, &dst, &b, &a);
        if (covers_panel(b)) continue;
        const int m = 6, rad = 10; /* bezel width, corner radius */
        for (int y = b.y - m; y < b.y + b.h + m; y++) {
            if (y < 0 || y >= H) continue;
            for (int x = b.x - m; x < b.x + b.w + m; x++) {
                if (x < 0 || x >= W) continue;
                int dx = x < b.x - m + rad ? b.x - m + rad - x : x > b.x + b.w + m - 1 - rad ? x - (b.x + b.w + m - 1 - rad) : 0;
                int dy = y < b.y - m + rad ? b.y - m + rad - y : y > b.y + b.h + m - 1 - rad ? y - (b.y + b.h + m - 1 - rad) : 0;
                if (dx * dx + dy * dy > rad * rad) continue;
                int inner = x >= b.x - 1 && x <= b.x + b.w && y >= b.y - 1 && y <= b.y + b.h;
                u32 col = inner ? mix(c[1], 0, 1, 2) : y < b.y - m + 2 ? mix(c[2], 0xffffff, 1, 6) : c[2];
                px[y * W + x] = 0xff000000u | col;
            }
        }
    }
}

/* ---- SDL hooks ---- */

#ifdef KOUKI_TEST
void *mock_find(const char *name);
#define FIND(n) mock_find(n)
#else
#define FIND(n) dlsym(RTLD_NEXT, n)
#endif

#define SDL_FUNCS(X) \
    X(SDL_Texture *, SDL_CreateTexture, (SDL_Renderer *, u32, int, int, int)) \
    X(int, SDL_UpdateTexture, (SDL_Texture *, const SDL_Rect *, const void *, int)) \
    X(int, SDL_RenderCopy, (SDL_Renderer *, SDL_Texture *, const SDL_Rect *, const SDL_Rect *)) \
    X(int, SDL_RenderCopyEx, (SDL_Renderer *, SDL_Texture *, const SDL_Rect *, const SDL_Rect *, double, const SDL_Point *, int)) \
    X(int, SDL_RenderSetLogicalSize, (SDL_Renderer *, int, int)) \
    X(void, SDL_RenderGetLogicalSize, (SDL_Renderer *, int *, int *)) \
    X(void, SDL_RenderPresent, (SDL_Renderer *)) \
    X(void, SDL_DestroyTexture, (SDL_Texture *)) \
    X(int, SDL_PollEvent, (SDL_Event *)) \
    X(int, SDL_SetTextureBlendMode, (SDL_Texture *, int)) \
    X(int, SDL_SetTextureAlphaMod, (SDL_Texture *, u8)) \
    X(int, SDL_SetTextureScaleMode, (SDL_Texture *, int)) \
    X(int, SDL_SetRenderDrawColor, (SDL_Renderer *, u8, u8, u8, u8)) \
    X(int, SDL_RenderClear, (SDL_Renderer *))     X(int, SDL_RenderReadPixels, (SDL_Renderer *, const SDL_Rect *, u32, void *, int))     X(int, SDL_GetRendererOutputSize, (SDL_Renderer *, int *, int *))     X(int, SDL_GetRendererInfo, (SDL_Renderer *, RendererInfo *))
typedef struct { const char *name; u32 flags, nformats, formats[16]; int max_w, max_h; } RendererInfo;
#define DECL(ret, name, args) static ret(*r_##name) args;
SDL_FUNCS(DECL)

static void resolve(void)
{
    static int done;
    if (done) return;
    done = 1;
#define RES(ret, name, args) r_##name = (ret(*) args)FIND(#name);
    SDL_FUNCS(RES)
}

#define MAXT 8
static struct { SDL_Texture *d; int w, h; u32 asked, *conv; } tex[MAXT]; /* DS screens (ARGB8888), our 16->32-bit buffer */
static struct { int ti, set; SDL_Rect d; } scr[2];             /* this frame: 0 = DS top, 1 = DS bottom */
static struct { SDL_Texture *t; SDL_Rect s, d; int has_s; } ovl[8]; /* other copies in a game frame (the stylus) */
static int novl, game, lw, lh, sel_held;
static SDL_Renderer *ren;
static int view = DEFAULT_VIEW, bgs = 1, swp;
static SDL_Texture *bgt;
static int bg_view = -1, bg_style = -1;
static u32 bgpx[W * H];
static int frames, dumping; /* dumping: 1 = this frame's rows and panel are being saved */

/* DraStic's 16-bit rows (RGB565) to ARGB8888, bits replicated so white stays white */
static void rgb565_to_argb(const void *src, int pitch, u32 *dst, int w, int h)
{
    for (int y = 0; y < h; y++) {
        const unsigned short *s = (const unsigned short *)((const u8 *)src + (size_t)y * pitch);
        for (int x = 0; x < w; x++) {
            u32 p = s[x], r = p >> 11, g = p >> 5 & 63, b = p & 31;
            *dst++ = 0xff000000u | (r << 3 | r >> 2) << 16 | (g << 2 | g >> 4) << 8 | (b << 3 | b >> 2);
        }
    }
}

static FILE *dump_open(const char *name, const char *mode)
{
    const char *d = getenv("KOUKI_DS_DUMP");
    char p[512];
    if (!d) return NULL;
    snprintf(p, sizeof p, "%s/%s", d, name);
    return fopen(p, mode);
}

static void load_state(void)
{
    static int done;
    const char *p = getenv("KOUKI_DS_VIEW");
    FILE *f;
    char k[16];
    int n;
    if (done) return;
    done = 1;
    f = p ? fopen(p, "r") : NULL;
    while (f && fscanf(f, "%15s %d", k, &n) == 2) {
        if (!strcmp(k, "view") && n >= 0 && n < NVIEWS) view = n;
        else if (!strcmp(k, "bg") && n >= 0 && n < NSTYLES) bgs = n;
        else if (!strcmp(k, "swap")) swp = n != 0;
    }
    if (f) fclose(f);
    fprintf(stderr, "kouki_drastic: view %d (%s), background %d, swap %d\n", view, VIEWS[view].name, bgs, swp);
}

static void save_state(void)
{
    const char *p = getenv("KOUKI_DS_VIEW");
    FILE *f = p ? fopen(p, "w") : NULL;
    if (f) {
        fprintf(f, "view %d\nbg %d\nswap %d\n", view, bgs, swp);
        fclose(f);
    }
    fprintf(stderr, "kouki_drastic: view %d (%s), background %d, swap %d\n", view, VIEWS[view].name, bgs, swp);
}

static int find_tex(SDL_Texture *t)
{
    for (int i = 0; t && i < MAXT; i++)
        if (tex[i].d == t) return i;
    return -1;
}

static int is_screen(int w, int h) { return (w == 256 && h == 192) || (w == 512 && h == 384); }
static int is_game_size(int w, int h) { return (w == 256 && h == 384) || (w == 512 && h == 192) || (w == 256 && h == 192); }

SDL_Texture *SDL_CreateTexture(SDL_Renderer *r, u32 fmt, int access, int w, int h)
{
    resolve();
    load_state();
    ren = r;
    int screen = access == ACCESS_STREAMING && is_screen(w, h);
    SDL_Texture *t = r_SDL_CreateTexture(r, screen ? FMT_ARGB8888 : fmt, access, w, h);
    if (t && screen)
        for (int i = 0; i < MAXT; i++)
            if (!tex[i].d) {
                tex[i].d = t, tex[i].w = w, tex[i].h = h, tex[i].asked = fmt, tex[i].conv = NULL;
                break;
            }
    return t;
}

int SDL_UpdateTexture(SDL_Texture *t, const SDL_Rect *rc, const void *px, int pitch)
{
    resolve();
    int i = find_tex(t);
    if (i < 0) return r_SDL_UpdateTexture(t, rc, px, pitch);
    int w = tex[i].w, h = tex[i].h;
    if (dumping && !rc) {
        char n[32];
        snprintf(n, sizeof n, "rows_%d.raw", i);
        FILE *f = dump_open(n, "wb");
        if (f) fwrite(px, 1, (size_t)pitch * h, f), fclose(f);
        if ((f = dump_open("info.txt", "a"))) {
            fprintf(f, "rows_%d.raw: %dx%d pitch %d (DraStic asked format %08x)\n", i, w, h, pitch, tex[i].asked);
            fclose(f);
        }
    }
    if (rc || pitch != w * 2) return r_SDL_UpdateTexture(t, rc, px, pitch); /* 32-bit rows: as they are */
    if (!tex[i].conv && !(tex[i].conv = malloc((size_t)w * h * 4))) return -1;
    rgb565_to_argb(px, pitch, tex[i].conv, w, h);
    return r_SDL_UpdateTexture(t, NULL, tex[i].conv, w * 4);
}

void SDL_DestroyTexture(SDL_Texture *t)
{
    resolve();
    int i = find_tex(t);
    if (i >= 0) {
        free(tex[i].conv);
        tex[i].d = NULL, tex[i].conv = NULL;
        for (int k = 0; k < 2; k++)
            if (scr[k].ti == i) scr[k].set = 0;
    }
    r_SDL_DestroyTexture(t);
}

int SDL_RenderSetLogicalSize(SDL_Renderer *r, int w, int h)
{
    resolve();
    load_state();
    ren = r;
    game = is_game_size(w, h);
    novl = scr[0].set = scr[1].set = 0;
    if (!game) return r_SDL_RenderSetLogicalSize(r, w, h);
    lw = w, lh = h;
    return r_SDL_RenderSetLogicalSize(r, W, H); /* the views are in panel pixels */
}

void SDL_RenderGetLogicalSize(SDL_Renderer *r, int *w, int *h)
{
    resolve();
    if (!game) {
        r_SDL_RenderGetLogicalSize(r, w, h);
        return;
    }
    if (w) *w = lw; /* DraStic saves and restores its own size around its menu */
    if (h) *h = lh;
}

int SDL_RenderCopy(SDL_Renderer *r, SDL_Texture *t, const SDL_Rect *s, const SDL_Rect *d)
{
    resolve();
    if (!game) return r_SDL_RenderCopy(r, t, s, d);
    SDL_Rect dd = d ? *d : (SDL_Rect){0, 0, lw, lh};
    int i = find_tex(t);
    if (i >= 0) {
        int k = (lh == 384 && dd.y >= 192) || (lw == 512 && dd.x >= 256); /* DraStic draws the bottom screen below/right */
        scr[k].ti = i, scr[k].d = dd, scr[k].set = 1;
    } else if (novl < 8) {
        ovl[novl].t = t, ovl[novl].d = dd, ovl[novl].has_s = s != NULL;
        if (s) ovl[novl].s = *s;
        novl++;
    }
    return 0;
}

static void draw_bg(SDL_Renderer *r, const View *v)
{
    if (bg_view != view || bg_style != bgs) {
        if (!bgt) bgt = r_SDL_CreateTexture(r, FMT_ARGB8888, 0, W, H);
        bg_render(bgpx, v, bgs);
        if (bgt) r_SDL_UpdateTexture(bgt, NULL, bgpx, W * 4);
        bg_view = view, bg_style = bgs;
    }
    r_SDL_SetRenderDrawColor(r, 0, 0, 0, 255);
    r_SDL_RenderClear(r);
    if (bgt) r_SDL_RenderCopy(r, bgt, NULL, NULL);
}

static void compose(SDL_Renderer *r)
{
    const View *v = &VIEWS[view];
    int ts = top_slot(v, swp), big = v->s[0].w * v->s[0].h >= v->s[1].w * v->s[1].h ? 0 : 1;
    draw_bg(r, v);
    for (int n = 0; n < 2; n++) {
        int slot = n ? !big : big, k = slot == ts ? 0 : 1;
        if (!v->s[slot].w || !scr[k].set || !tex[scr[k].ti].d) continue;
        SDL_Texture *t = tex[scr[k].ti].d;
        SDL_Rect dst, box;
        double a;
        slot_place(v, slot, &dst, &box, &a);
        if (r_SDL_SetTextureScaleMode) /* whole multiples stay sharp, the rest is smoothed */
            r_SDL_SetTextureScaleMode(t, dst.w % tex[scr[k].ti].w || dst.h % tex[scr[k].ti].h ? 1 : 0);
        int see_through = v->type == 1 && slot != big;
        if (see_through) r_SDL_SetTextureBlendMode(t, 1), r_SDL_SetTextureAlphaMod(t, 160);
        if (a) r_SDL_RenderCopyEx(r, t, NULL, &dst, a, NULL, 0);
        else r_SDL_RenderCopy(r, t, NULL, &dst);
        if (see_through) r_SDL_SetTextureAlphaMod(t, 255), r_SDL_SetTextureBlendMode(t, 0);
    }
    for (int o = 0; o < novl; o++) { /* the stylus: on the screen it points at, scaled like it */
        SDL_Rect d = ovl[o].d;
        for (int k = 1; k >= 0; k--) {
            SDL_Rect sd = scr[k].d;
            if (!scr[k].set || d.x < sd.x || d.y < sd.y || d.x >= sd.x + sd.w || d.y >= sd.y + sd.h) continue;
            int slot = k == 0 ? ts : !ts;
            if (!v->s[slot].w) break;
            double X, Y, sc = (double)v->s[slot].w / sd.w;
            map_point(v, slot, sd, d.x, d.y, &X, &Y);
            SDL_Rect out = {(int)X, (int)Y, (int)(d.w * sc + 0.5), (int)(d.h * sc + 0.5)};
            if (out.w < 12) out.w = out.h = 12;
            r_SDL_RenderCopyEx(r, ovl[o].t, ovl[o].has_s ? &ovl[o].s : NULL, &out, v->rot, &(SDL_Point){0, 0}, 0);
            break;
        }
    }
    novl = 0; /* the screens stay: a present without new copies shows the same frame again */
}

static void dump_panel(SDL_Renderer *r)
{
    RendererInfo ri;
    int w = W, h = H;
    FILE *f = dump_open("info.txt", "a");
    memset(&ri, 0, sizeof ri);
    if (f && r_SDL_GetRendererInfo && !r_SDL_GetRendererInfo(r, &ri)) {
        fprintf(f, "renderer %s flags %x formats", ri.name ? ri.name : "?", ri.flags);
        for (u32 k = 0; k < ri.nformats && k < 16; k++) fprintf(f, " %08x", ri.formats[k]);
        fprintf(f, "\n");
    }
    if (r_SDL_GetRendererOutputSize) r_SDL_GetRendererOutputSize(r, &w, &h);
    if (f) fprintf(f, "panel.raw: %dx%d ARGB8888, view %d (%s), frame %d\n", w, h, view, VIEWS[view].name, frames + 1), fclose(f);
    u32 *px = r_SDL_RenderReadPixels && w > 0 && h > 0 ? malloc((size_t)w * h * 4) : NULL;
    if (px && !r_SDL_RenderReadPixels(r, NULL, FMT_ARGB8888, px, w * 4) && (f = dump_open("panel.raw", "wb")))
        fwrite(px, 4, (size_t)w * h, f), fclose(f);
    free(px);
    fprintf(stderr, "kouki_drastic: frame %d saved in %s\n", frames + 1, getenv("KOUKI_DS_DUMP"));
}

void SDL_RenderPresent(SDL_Renderer *r)
{
    resolve();
    if (game) {
        compose(r);
        if (dumping) dump_panel(r), dumping = 0;
        if (++frames == 299 && getenv("KOUKI_DS_DUMP")) dumping = 1; /* the next frame's rows and panel */
    }
    r_SDL_RenderPresent(r);
}

/* 1 = ours (not passed to DraStic) */
static int hotkey(const SDL_Event *e)
{
    if (e->type != JOYBUTTONDOWN && e->type != JOYBUTTONUP) return 0;
    int b = e->jbutton.button, down = e->type == JOYBUTTONDOWN;
    if (b == BTN_SELECT) sel_held = down;
    if (!game || (b != BTN_R2 && b != BTN_R3)) return 0;
    if (!down) return 1;
    if (b == BTN_R2) view = (view + (sel_held ? NVIEWS - 1 : 1)) % NVIEWS;
    else if (sel_held) bgs = (bgs + 1) % NSTYLES;
    else swp ^= 1;
    save_state();
    return 1;
}

int SDL_PollEvent(SDL_Event *e)
{
    resolve();
    for (;;) {
        int r = r_SDL_PollEvent(e);
        if (!r || !e || !hotkey(e)) return r;
    }
}
