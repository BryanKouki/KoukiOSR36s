/* PC test of kouki_drastic.c: a fake SDL records every call DraStic's frames lead to, replaying the calls the DraStic
 * binary makes (r2.4.0.0p: textures 256x192 created with format 0, rows of 512 bytes, screens at y 0/192 in a 256x384
 * logical size, the 32x32 stylus copied after them). Usage: kouki_drastic_test [folder for background previews] */
#define KOUKI_TEST
#include "kouki_drastic.c"

typedef struct SDL_Texture { u32 fmt; int access, w, h, alpha, blend, scale, dead; } T;
static T pool[64];
static int npool, fails, presents, logical_w, logical_h, bad_pitch;
static u32 last_px0; /* first pixel of the last 32-bit update */
static struct { T *t; SDL_Rect d; double a; } draws[16];
static int ndraws;
static SDL_Event queue[16];
static int nq;

static SDL_Texture *m_create(SDL_Renderer *r, u32 f, int a, int w, int h)
{
    (void)r;
    T *t = &pool[npool++];
    t->fmt = f ? f : FMT_ARGB8888, t->access = a, t->w = w, t->h = h, t->alpha = 255; /* format 0 = 32-bit, as on the device */
    return t;
}
static int m_update(SDL_Texture *t, const SDL_Rect *rc, const void *p, int pitch)
{
    (void)rc;
    if (pitch != t->w * (t->fmt == FMT_RGB565 ? 2 : 4)) bad_pitch++;
    if (t->fmt == FMT_ARGB8888 && t->w == 256) last_px0 = *(const u32 *)p; /* a DS screen, not the background */
    return 0;
}
static int m_copyex(SDL_Renderer *r, SDL_Texture *t, const SDL_Rect *s, const SDL_Rect *d, double a, const SDL_Point *c, int f)
{
    (void)r, (void)s, (void)c, (void)f;
    if (ndraws < 16) draws[ndraws].t = t, draws[ndraws].d = d ? *d : (SDL_Rect){0, 0, W, H}, draws[ndraws].a = a, ndraws++;
    return 0;
}
static int m_copy(SDL_Renderer *r, SDL_Texture *t, const SDL_Rect *s, const SDL_Rect *d) { return m_copyex(r, t, s, d, 0, NULL, 0); }
static int m_setlog(SDL_Renderer *r, int w, int h) { (void)r, logical_w = w, logical_h = h; return 0; }
static void m_getlog(SDL_Renderer *r, int *w, int *h) { (void)r, *w = logical_w, *h = logical_h; }
static void m_present(SDL_Renderer *r) { (void)r, presents++; }
static void m_destroy(SDL_Texture *t) { t->dead = 1; }
static int m_poll(SDL_Event *e)
{
    if (!nq) return 0;
    *e = queue[0];
    memmove(queue, queue + 1, sizeof queue[0] * --nq);
    return 1;
}
static int m_read(SDL_Renderer *r, const SDL_Rect *rc, u32 f, void *px, int pitch) { (void)r, (void)rc, (void)f; memset(px, 0x7f, (size_t)pitch * H); return 0; }
static int m_outsize(SDL_Renderer *r, int *w, int *h) { (void)r, *w = W, *h = H; return 0; }
static int m_info(SDL_Renderer *r, RendererInfo *i) { (void)r, i->name = "opengles2", i->nformats = 1, i->formats[0] = FMT_ARGB8888; return 0; }
static int m_blend(SDL_Texture *t, int b) { t->blend = b; return 0; }
static int m_alpha(SDL_Texture *t, u8 a) { t->alpha = a; return 0; }
static int m_scale(SDL_Texture *t, int s) { t->scale = s; return 0; }
static int m_color(SDL_Renderer *r, u8 a, u8 b, u8 c, u8 d) { (void)r, (void)a, (void)b, (void)c, (void)d; return 0; }
static int m_clear(SDL_Renderer *r) { (void)r; return 0; }

void *mock_find(const char *n)
{
    static const struct { const char *n; void *f; } t[] = {
        {"SDL_CreateTexture", (void *)m_create}, {"SDL_UpdateTexture", (void *)m_update}, {"SDL_RenderCopy", (void *)m_copy},
        {"SDL_RenderCopyEx", (void *)m_copyex}, {"SDL_RenderSetLogicalSize", (void *)m_setlog},
        {"SDL_RenderGetLogicalSize", (void *)m_getlog}, {"SDL_RenderPresent", (void *)m_present},
        {"SDL_DestroyTexture", (void *)m_destroy}, {"SDL_PollEvent", (void *)m_poll}, {"SDL_RenderReadPixels", (void *)m_read},
        {"SDL_GetRendererOutputSize", (void *)m_outsize}, {"SDL_GetRendererInfo", (void *)m_info},
        {"SDL_SetTextureBlendMode", (void *)m_blend}, {"SDL_SetTextureAlphaMod", (void *)m_alpha},
        {"SDL_SetTextureScaleMode", (void *)m_scale}, {"SDL_SetRenderDrawColor", (void *)m_color}, {"SDL_RenderClear", (void *)m_clear}};
    for (unsigned i = 0; i < sizeof t / sizeof t[0]; i++)
        if (!strcmp(t[i].n, n)) return t[i].f;
    return NULL;
}

#define CHECK(c, msg) do { if (c) printf("PASS %s\n", msg); else { printf("FAIL %s (line %d)\n", msg, __LINE__); fails++; } } while (0)
static int rect_is(SDL_Rect r, int x, int y, int w, int h) { return r.x == x && r.y == y && r.w == w && r.h == h; }

static SDL_Renderer *R = (SDL_Renderer *)1;
static SDL_Texture *top, *bottom, *cursor;
static u8 rows[512 * 384 * 4];

static void frame(int cx, int cy) /* one DraStic frame in its vertical mode, stylus at (cx, cy) of the bottom screen */
{
    SDL_Rect a = {0, 0, 256, 192}, b = {0, 192, 256, 192}, cs = {0, 0, 32, 32}, cd = {cx, 192 + cy, 32, 32};
    ndraws = 0;
    SDL_UpdateTexture(top, NULL, rows, 512);
    SDL_RenderCopy(R, top, NULL, &a);
    SDL_UpdateTexture(bottom, NULL, rows, 512);
    SDL_RenderCopy(R, bottom, NULL, &b);
    if (cx >= 0) SDL_RenderCopy(R, cursor, &cs, &cd);
    SDL_RenderPresent(R);
}

static void press(int button, int down)
{
    SDL_Event e;
    memset(&e, 0, sizeof e);
    e.type = down ? JOYBUTTONDOWN : JOYBUTTONUP;
    e.jbutton.button = (u8)button;
    queue[nq++] = e;
}

static void write_ppm(const char *dir, int v, int style)
{
    char p[512];
    snprintf(p, sizeof p, "%s/%02d_%s_bg%d.ppm", dir, v, VIEWS[v].name, style);
    FILE *f = fopen(p, "wb");
    if (!f) return;
    bg_render(bgpx, &VIEWS[v], style);
    fprintf(f, "P6 %d %d 255\n", W, H);
    for (int i = 0; i < W * H; i++) fputc(bgpx[i] >> 16 & 255, f), fputc(bgpx[i] >> 8 & 255, f), fputc(bgpx[i] & 255, f);
    fclose(f);
}

int main(int argc, char **argv)
{
    char state[512];
    snprintf(state, sizeof state, "%s", "kouki_drastic_test_state.txt");
    remove(state);
#ifdef _WIN32
    _putenv_s("KOUKI_DS_VIEW", state);
#else
    setenv("KOUKI_DS_VIEW", state, 1);
#endif

    /* DraStic's init: stylus texture, then the two screens with format 0, then its vertical mode */
    cursor = SDL_CreateTexture(R, 0x16762004u, 0, 32, 64);
    top = SDL_CreateTexture(R, 0, 1, 256, 192);
    bottom = SDL_CreateTexture(R, 0, 1, 256, 192);
    CHECK(((T *)top)->fmt == FMT_ARGB8888 && ((T *)bottom)->fmt == FMT_ARGB8888, "screens are ARGB8888 whatever DraStic asks (GLES2 has no 16-bit)");
    CHECK(((T *)cursor)->fmt == 0x16762004u, "other textures untouched");
    SDL_RenderSetLogicalSize(R, 256, 384);
    CHECK(logical_w == 640 && logical_h == 480, "game logical size 256x384 becomes the panel's 640x480");
    int gw, gh;
    SDL_RenderGetLogicalSize(R, &gw, &gh);
    CHECK(gw == 256 && gh == 384, "DraStic still reads back its own 256x384");

    rows[0] = 0x00, rows[1] = 0xf8; /* RGB565 pure red, little endian */
    frame(100, 50);
    CHECK(bad_pitch == 0, "16-bit rows of 512 bytes reach SDL as 32-bit rows of 1024");
    CHECK(last_px0 == 0xffff0000u, "converted: RGB565 red -> ARGB8888 red");
    u32 px2[2];
    unsigned short in2[2] = {0xffff, 0x07e0};
    rgb565_to_argb(in2, 4, px2, 2, 1);
    CHECK(px2[0] == 0xffffffffu && px2[1] == 0xff00ff00u, "RGB565 -> ARGB8888: white stays white, green exact");
    CHECK(presents == 1, "one present per frame");
    CHECK(ndraws == 4 && draws[0].t != (T *)top && rect_is(draws[0].d, 0, 0, 640, 480), "background first, over the whole panel");
    CHECK(draws[1].t == (T *)top && rect_is(draws[1].d, 160, 0, 320, 240), "view v1: top screen at 160,0 320x240");
    CHECK(draws[2].t == (T *)bottom && rect_is(draws[2].d, 160, 240, 320, 240), "view v1: bottom screen at 160,240 320x240");
    CHECK(draws[3].t == (T *)cursor && rect_is(draws[3].d, 285, 302, 40, 40), "stylus follows the bottom screen, scaled 1.25");
    CHECK(((T *)top)->scale == 1, "1.25x is smoothed");

    /* 32-bit rows: the screen texture is replaced */
    SDL_Texture *t32 = SDL_CreateTexture(R, FMT_ARGB8888, 1, 512, 384);
    SDL_UpdateTexture(t32, NULL, rows, 2048);
    CHECK(bad_pitch == 0, "32-bit rows (DraStic's 32-bit mode) go as they are");
    SDL_DestroyTexture(t32);

    /* keys: R2 next view (eaten), A passes, SELECT+R2 previous, R3 swap, SELECT+R3 background */
    SDL_Event e;
    press(BTN_R2, 1), press(BTN_R2, 0), press(1, 1);
    CHECK(SDL_PollEvent(&e) && e.jbutton.button == 1 && view == 6, "R2 = next view (h0); R2 never reaches DraStic, A does");
    frame(-1, 0);
    CHECK(rect_is(draws[1].d, 64, 144, 256, 192) && rect_is(draws[2].d, 320, 144, 256, 192), "view h0 side by side, 1x");
    CHECK(((T *)top)->scale == 0, "1x stays sharp");
    press(BTN_SELECT, 1), press(BTN_R2, 1), press(BTN_R2, 0), press(BTN_SELECT, 0);
    while (SDL_PollEvent(&e)) {}
    CHECK(view == 5, "SELECT+R2 = previous view");
    press(BTN_SELECT, 1), press(BTN_R3, 1), press(BTN_SELECT, 0);
    while (SDL_PollEvent(&e)) {}
    CHECK(bgs == 2 && swp == 0, "SELECT+R3 = next background");
    press(BTN_R3, 1);
    while (SDL_PollEvent(&e)) {}
    frame(-1, 0);
    CHECK(swp == 1 && draws[1].t == (T *)bottom && rect_is(draws[1].d, 160, 0, 320, 240), "R3 swaps: the bottom screen goes on top");

    /* transparent view: large screen first, the small one over it, see-through */
    view = 0, swp = 0;
    frame(-1, 0);
    CHECK(draws[1].t == (T *)top && rect_is(draws[1].d, 0, 0, 640, 480), "vh_t0: top screen fills the panel");
    CHECK(draws[2].t == (T *)bottom && rect_is(draws[2].d, 0, 0, 160, 120), "vh_t0: bottom screen small over it");
    CHECK(((T *)bottom)->alpha == 255 && ((T *)bottom)->blend == 0, "see-through only while drawn");

    /* single view: only one screen */
    view = 2;
    frame(-1, 0);
    CHECK(ndraws == 2 && draws[1].t == (T *)top && rect_is(draws[1].d, 64, 48, 512, 384), "s0: top screen alone, 2x");

    /* rotated view (book): 427x320 turned 90 degrees covers x 0-320, y 26-453 */
    view = 13;
    frame(0, 0);
    CHECK(draws[1].a == 90 && rect_is(draws[1].d, -53, 79, 427, 320), "hh0: top screen rotated into 0,26 320x427");
    CHECK(rect_is(draws[2].d, 267, 79, 427, 320), "hh0: bottom screen rotated into 320,26 320x427");
    CHECK(draws[3].a == 90 && draws[3].d.x == 640 && draws[3].d.y == 26, "hh0: stylus at the bottom screen's turned corner");

    /* the menu: not a game size, everything passes straight through */
    SDL_RenderSetLogicalSize(R, 800, 480);
    ndraws = 0;
    SDL_RenderCopy(R, cursor, NULL, NULL);
    press(BTN_R2, 1);
    CHECK(ndraws == 1 && SDL_PollEvent(&e) && e.jbutton.button == BTN_R2, "in DraStic's menu nothing is changed or eaten");

    /* saved for the next game */
    FILE *f = fopen(state, "r");
    char buf[64] = "";
    if (f) buf[fread(buf, 1, sizeof buf - 1, f)] = 0, fclose(f);
    CHECK(strstr(buf, "view 5") && strstr(buf, "bg 2") && strstr(buf, "swap 1"), "choice saved in KOUKI_DS_VIEW");
    remove(state);

    /* diagnosis: the 300th game frame saved once in KOUKI_DS_DUMP */
    SDL_RenderSetLogicalSize(R, 256, 384);
#ifdef _WIN32
    _putenv_s("KOUKI_DS_DUMP", ".");
#else
    setenv("KOUKI_DS_DUMP", ".", 1);
#endif
    remove("info.txt"), remove("panel.raw"), remove("rows_0.raw"), remove("rows_1.raw");
    for (int n = 0; n < 320; n++) frame(-1, 0);
    FILE *pf = fopen("panel.raw", "rb"), *rf = fopen("rows_0.raw", "rb"), *inf = fopen("info.txt", "r");
    long psz = 0, rsz = 0;
    char info[1024] = "";
    if (pf) fseek(pf, 0, SEEK_END), psz = ftell(pf), fclose(pf);
    if (rf) fseek(rf, 0, SEEK_END), rsz = ftell(rf), fclose(rf);
    if (inf) info[fread(info, 1, sizeof info - 1, inf)] = 0, fclose(inf);
    CHECK(psz == W * H * 4 && rsz == 512 * 192, "frame dump: panel.raw and DraStic's own rows_0.raw");
    CHECK(strstr(info, "renderer opengles2") && strstr(info, "pitch 512") && strstr(info, "frame 300"), "frame dump: info.txt");
    const char *first = strstr(info, "panel.raw");
    CHECK(first && !strstr(first + 1, "panel.raw"), "frame dump happens once");
    remove("info.txt"), remove("panel.raw"), remove("rows_0.raw"), remove("rows_1.raw");

    /* the table is Advanced Drastic's 640x480 layout.json, indices 0-14 */
    CHECK(NVIEWS == 15 && rect_is(VIEWS[12].s[1], 384, 144, 256, 192) && VIEWS[14].rot == 270, "15 views");

    if (argc > 1)
        for (int v = 0; v < NVIEWS; v++) write_ppm(argv[1], v, v == 0 ? 0 : 1 + v % (NSTYLES - 1));
    printf(fails ? "FAILED: %d\n" : "ALL PASS\n", fails);
    return fails != 0;
}
