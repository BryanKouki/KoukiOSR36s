#include "ui.h"
#include "gl.h"
#include <stdio.h>
#include <string.h>

/* Single batch with three cheap shaders (the Mali-400 is limited by pixels painted):
 *   TEXT  atlas alpha x colour;  SOLID  colour only (interpolated: gives the toggles' gradient);
 *   CORNER  distance to a rounded rectangle (antialias), only on corners and small boxes.
 * Big boxes become 9 slices: 4 CORNER corners + SOLID centre and edges. Consecutive runs of the same type
 * go out in one draw call each, in the order requested (overlap stays correct). */
typedef struct { float x, y, u, v; uint8_t color[4]; float bw, bh, br; } Vu;
enum { T_TEXT, T_SOLID, T_CORNER };
#define MAX_QUADS 4096
static Vu vs[MAX_QUADS * 6];
static uint8_t kind[MAX_QUADS];
static int nv;
static GLuint vb, prog[3], tex;

typedef struct { int cw, ch, av, cols, y0; } Atlas;
static Atlas at[3];
static int aw, ah, selected;

static const char *VS =
    "attribute vec2 a_pos; attribute vec2 a_uv; attribute vec4 a_color; attribute vec3 a_box;\n"
    "uniform vec2 u_screen; varying vec2 v_uv; varying lowp vec4 v_color; varying vec3 v_box;\n"
    "void main(){ v_uv = a_uv; v_color = a_color; v_box = a_box;\n"
    "  gl_Position = vec4(a_pos.x*u_screen.x - 1.0, 1.0 - a_pos.y*u_screen.y, 0.0, 1.0); }\n";
static const char *FS[3] = {
    "uniform sampler2D u_tex; varying vec2 v_uv; varying lowp vec4 v_color; varying vec3 v_box;\n"
    "void main(){ gl_FragColor = vec4(v_color.rgb, v_color.a*texture2D(u_tex, v_uv).a); }\n",
    "varying vec2 v_uv; varying lowp vec4 v_color; varying vec3 v_box;\n"
    "void main(){ gl_FragColor = v_color; }\n",
    /* negative radius: outline only (3 px, inside) */
    "varying vec2 v_uv; varying lowp vec4 v_color; varying vec3 v_box;\n"
    "void main(){ float r = abs(v_box.z); vec2 q = abs(v_uv) - (v_box.xy - r);\n"
    "  float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;\n"
    "  if (v_box.z < 0.0) d = abs(d + 1.5) - 1.5;\n"
    "  gl_FragColor = vec4(v_color.rgb, v_color.a*clamp(0.5 - d, 0.0, 1.0)); }\n",
};

extern GLuint kouki_program(const char *vs, const char *fs, const char *const *attribs, int n);

/* reads a KFNT .atlas into px (width aw) starting at row y0 */
static int read_atlas(const char *fpath, Atlas *a, uint8_t *px, int width, int y0, int max_h)
{
    static uint8_t fname[64 * 1024];
    FILE *f = fopen(fpath, "rb");
    if (!f) { SDL_Log("falta %s", fpath); return -1; }
    size_t n = fread(fname, 1, sizeof fname, f);
    fclose(f);
    if (n < 12 || memcmp(fname, "KFNT", 4)) return -1;
    a->cw = fname[4]; a->ch = fname[5]; a->av = fname[6];
    a->cols = fname[8] | (fname[9] << 8);
    int line_i = fname[10] | (fname[11] << 8), w = a->cols * a->cw, h = line_i * a->ch;
    if (w > width || y0 + h > max_h || 12 + (size_t)(w * h + 1) / 2 > n) return -1;
    for (int i = 0; i < w * h; i++) {
        int b = fname[12 + i / 2];
        px[(y0 + i / w) * width + i % w] = (uint8_t)(((i & 1) ? b >> 4 : b & 15) * 17);
    }
    a->y0 = y0;
    return h;
}

int ui_init(const char *data_dir, int w, int h)
{
    static uint8_t px[256 * 512];
    static const char *const FILES[3] = {"font.atlas", "font_s.atlas", "icons.atlas"};
    char fpath[512];
    aw = 256;
    int y = 0;
    memset(px, 0, sizeof px);
    for (int i = 0; i < 3; i++) {
        snprintf(fpath, sizeof fpath, "%s/assets/%s", data_dir, FILES[i]);
        int hh = read_atlas(fpath, &at[i], px, aw, y, 512);
        if (hh < 0) return -1;
        y += hh;
    }
    ah = 512;
    glGenTextures(1, &tex);
    glBindTexture(GL_TEXTURE_2D, tex);
    glPixelStorei(GL_UNPACK_ALIGNMENT, 1);
    glTexImage2D(GL_TEXTURE_2D, 0, GL_ALPHA, aw, ah, 0, GL_ALPHA, GL_UNSIGNED_BYTE, px);
    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MIN_FILTER, GL_NEAREST);
    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MAG_FILTER, GL_NEAREST);
    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_WRAP_S, GL_CLAMP_TO_EDGE);
    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_WRAP_T, GL_CLAMP_TO_EDGE);
    static const char *const attribs[] = {"a_pos", "a_uv", "a_color", "a_box"};
    for (int i = 0; i < 3; i++) {
        prog[i] = kouki_program(VS, FS[i], attribs, 4);
        glUseProgram(prog[i]);
        glUniform2f(glGetUniformLocation(prog[i], "u_screen"), 2.0f / w, 2.0f / h);
        if (i == T_TEXT) glUniform1i(glGetUniformLocation(prog[i], "u_tex"), 0);
    }
    glGenBuffers(1, &vb);
    glBindBuffer(GL_ARRAY_BUFFER, vb);
    glBufferData(GL_ARRAY_BUFFER, sizeof vs, NULL, GL_DYNAMIC_DRAW);
    selected = FONT_L;
    return 0;
}

void ui_begin(void) { nv = 0; selected = FONT_L; }
void ui_font(int f) { selected = f == FONT_S ? FONT_S : FONT_L; }
int ui_height(void) { return at[selected].ch; }

static void color4(uint8_t *c, uint32_t color) { c[0] = (uint8_t)(color >> 24); c[1] = (uint8_t)(color >> 16); c[2] = (uint8_t)(color >> 8); c[3] = (uint8_t)color; }

static void quad(int t, float x0, float y0, float x1, float y1, float u0, float v0, float u1, float v1, uint32_t ce, uint32_t cd, float bw, float bh, float br)
{
    if (nv + 6 > MAX_QUADS * 6 || x1 <= x0 || y1 <= y0) return;
    Vu c[4] = {{x0, y0, u0, v0, {0}, bw, bh, br}, {x1, y0, u1, v0, {0}, bw, bh, br},
               {x1, y1, u1, v1, {0}, bw, bh, br}, {x0, y1, u0, v1, {0}, bw, bh, br}};
    color4(c[0].color, ce); color4(c[3].color, ce);
    color4(c[1].color, cd); color4(c[2].color, cd);
    static const int ord[6] = {0, 1, 2, 0, 2, 3};
    kind[nv / 6] = (uint8_t)t;
    for (int i = 0; i < 6; i++) vs[nv++] = c[ord[i]];
}

/* box (x, y, w, h, radius) with colour c0 up to fraction begin of the width and a gradient to c1 at the right edge */
static struct { float x, w, begin; uint32_t c0, c1; } gr;
static uint32_t color_at(float x)
{
    float xm = gr.x + gr.w * gr.begin;
    if (x <= xm || gr.c0 == gr.c1) return gr.c0;
    float t = (x - xm) / (gr.x + gr.w - xm);
    uint32_t r = 0;
    for (int s = 0; s < 32; s += 8) {
        float a = (float)((gr.c0 >> s) & 255), b = (float)((gr.c1 >> s) & 255);
        r |= (uint32_t)(a + (b - a) * t + 0.5f) << s;
    }
    return r;
}

/* a rectangle [x0,x1]x[y0,y1] of the box, of type t, with uv from the centre (cx, cy); split at the gradient start */
static void slice(int t, float x0, float y0, float x1, float y1, float cx, float cy, float hw, float hh, float r)
{
    float xm = gr.x + gr.w * gr.begin;
    if (gr.c0 != gr.c1 && xm > x0 && xm < x1) {
        slice(t, x0, y0, xm, y1, cx, cy, hw, hh, r);
        slice(t, xm, y0, x1, y1, cx, cy, hw, hh, r);
        return;
    }
    quad(t, x0, y0, x1, y1, x0 - cx, y0 - cy, x1 - cx, y1 - cy, color_at(x0), color_at(x1), hw, hh, r);
}

static void box(float x, float y, float w, float h, float radius, float begin, uint32_t c0, uint32_t c1, int ring)
{
    if ((c0 & 0xFF) == 0 && (c1 & 0xFF) == 0) return;
    float hw = w * 0.5f, hh = h * 0.5f, cx = x + hw, cy = y + hh;
    if (radius > hh) radius = hh;
    if (radius > hw) radius = hw;
    if (ring && radius < 0.5f) radius = 0.5f;
    gr.x = x; gr.w = w; gr.begin = begin; gr.c0 = c0; gr.c1 = c1;
    float k = radius + 1.5f, br = ring ? -radius : radius;
    if (radius < 0.5f && !ring) { slice(T_SOLID, x, y, x + w, y + h, cx, cy, hw, hh, br); return; }
    if (w < 2 * k + 2 || h < 2 * k + 2) { slice(T_CORNER, x, y, x + w, y + h, cx, cy, hw, hh, br); return; }
    /* 4 corners with the distance (antialias) */
    slice(T_CORNER, x, y, x + k, y + k, cx, cy, hw, hh, br);
    slice(T_CORNER, x + w - k, y, x + w, y + k, cx, cy, hw, hh, br);
    slice(T_CORNER, x, y + h - k, x + k, y + h, cx, cy, hw, hh, br);
    slice(T_CORNER, x + w - k, y + h - k, x + w, y + h, cx, cy, hw, hh, br);
    if (ring) { /* 3 px outline: only the edge strips */
        slice(T_SOLID, x + k, y, x + w - k, y + 3, cx, cy, hw, hh, br);
        slice(T_SOLID, x + k, y + h - 3, x + w - k, y + h, cx, cy, hw, hh, br);
        slice(T_SOLID, x, y + k, x + 3, y + h - k, cx, cy, hw, hh, br);
        slice(T_SOLID, x + w - 3, y + k, x + w, y + h - k, cx, cy, hw, hh, br);
        return;
    }
    slice(T_SOLID, x + k, y, x + w - k, y + h, cx, cy, hw, hh, br); /* middle column, full height */
    slice(T_SOLID, x, y + k, x + k, y + h - k, cx, cy, hw, hh, br);
    slice(T_SOLID, x + w - k, y + k, x + w, y + h - k, cx, cy, hw, hh, br);
}

void ui_box(float x, float y, float w, float h, float radius, uint32_t color) { box(x, y, w, h, radius, 1, color, color, 0); }
void ui_box_grad(float x, float y, float w, float h, float radius, float begin, uint32_t color, uint32_t color_end) { box(x, y, w, h, radius, begin, color, color_end, 0); }
void ui_outline(float x, float y, float w, float h, float radius, uint32_t color) { box(x, y, w, h, radius, 1, color, color, 1); }

/* next code (Latin-1) of a UTF-8 string; unknown becomes '?' */
static int next_one(const char **s)
{
    const uint8_t *p = (const uint8_t *)*s;
    int c = *p++;
    if (c >= 0xC0 && c < 0xE0 && (*p & 0xC0) == 0x80) c = ((c & 0x1F) << 6) | (*p++ & 0x3F);
    else if (c >= 0x80) { while ((*p & 0xC0) == 0x80) p++; c = '?'; }
    *s = (const char *)p;
    return c;
}

static int slot_index(int c)
{
    if (c >= 32 && c <= 126) return c - 32;
    if (c >= 160 && c <= 255) return 95 + c - 160;
    return '?' - 32;
}

static void glyph(const Atlas *a, int g, float x, float y, uint32_t color)
{
    float u = (float)((g % a->cols) * a->cw) / aw, v = (float)(a->y0 + (g / a->cols) * a->ch) / ah;
    quad(T_TEXT, x, y, x + a->cw, y + a->ch, u, v, u + (float)a->cw / aw, v + (float)a->ch / ah, color, color, -1, 0, 0);
}

float ui_width(const char *s)
{
    int n = 0;
    while (*s) { next_one(&s); n++; }
    return (float)(n * at[selected].av);
}

void ui_truncate(char *dst, const char *src, int max)
{
    int n = 0;
    const char *p = src;
    while (*p && n < max) { p++; while ((*p & 0xC0) == 0x80) p++; n++; }
    size_t l = (size_t)(p - src);
    memcpy(dst, src, l);
    strcpy(dst + l, *p ? "..." : "");
}

float ui_text(float x, float y, const char *s, uint32_t color)
{
    const Atlas *a = &at[selected];
    float x0 = x;
    x = (float)(int)x;
    y = (float)(int)y;
    while (*s) {
        int c = next_one(&s);
        if (c != ' ') glyph(a, slot_index(c), x, y, color); /* a space does not become a quad */
        x += a->av;
    }
    return x - x0;
}

void ui_icon(float x, float y, int id, uint32_t color) { glyph(&at[2], id, (float)(int)x, (float)(int)y, color); }

float ui_pill(float x, float y, const char *s, uint32_t bg, uint32_t letter)
{
    float w = ui_width(s) + 16, h = (float)at[selected].ch + 6;
    ui_box(x, y, w, h, 7, bg);
    ui_text(x + 8, y + 3, s, letter);
    return w;
}

/* button width: a circle for one letter (A, B, X, Y, L, R); a pill for SELECT/START */
static float button_width(float d, const char *letter)
{
    int f = selected;
    ui_font(FONT_S);
    float w = ui_width(letter) + 10;
    ui_font(f);
    return w > d ? w : d;
}

void ui_button(float x, float y, float d, const char *letter, uint32_t bg, uint32_t color)
{
    float w = button_width(d, letter);
    ui_box(x, y, w, d, d * 0.5f, bg);
    int f = selected;
    ui_font(FONT_S);
    ui_text(x + (w - ui_width(letter)) * 0.5f, y + (d - (float)at[FONT_S].ch) * 0.5f, letter, color);
    ui_font(f);
}

float ui_hint(float x, float y, const char *btn, const char *action, float alpha, uint32_t bg, uint32_t dark, uint32_t letter)
{
    uint32_t a = (uint32_t)(alpha * 255.0f) & 0xFF;
    float h = (float)at[FONT_L].ch + 6, d = h - 10, wb = button_width(d, btn), w = 6 + wb + 6 + ui_width(action) + 10;
    ui_box(x, y, w, h, 6, (bg << 8) | (a * 0xCC / 255)); /* translucent pill, as in Socket */
    ui_button(x + 6, y + 5, d, btn, (dark << 8) | a, 0xFFFFFF00 | a);
    ui_text(x + 6 + wb + 6, y + 3, action, (letter << 8) | a);
    return w;
}

void ui_draw(void)
{
    if (!nv) return;
    glActiveTexture(GL_TEXTURE0);
    glBindTexture(GL_TEXTURE_2D, tex);
    glBindBuffer(GL_ARRAY_BUFFER, vb);
    glBufferSubData(GL_ARRAY_BUFFER, 0, nv * (GLsizeiptr)sizeof(Vu), vs);
    glEnableVertexAttribArray(1);
    glEnableVertexAttribArray(2);
    glEnableVertexAttribArray(3);
    glVertexAttribPointer(0, 2, GL_FLOAT, GL_FALSE, sizeof(Vu), (void *)0);
    glVertexAttribPointer(1, 2, GL_FLOAT, GL_FALSE, sizeof(Vu), (void *)8);
    glVertexAttribPointer(2, 4, GL_UNSIGNED_BYTE, GL_TRUE, sizeof(Vu), (void *)16);
    glVertexAttribPointer(3, 3, GL_FLOAT, GL_FALSE, sizeof(Vu), (void *)20);
    int nq = nv / 6, begin = 0, used = -1;
    for (int q = 1; q <= nq; q++) /* consecutive runs of the same type: one draw call each */
        if (q == nq || kind[q] != kind[begin]) {
            if (kind[begin] != used) glUseProgram(prog[used = kind[begin]]);
            glDrawArrays(GL_TRIANGLES, begin * 6, (q - begin) * 6);
            begin = q;
        }
    glDisableVertexAttribArray(3);
    glDisableVertexAttribArray(2);
    glDisableVertexAttribArray(1);
}
