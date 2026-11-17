/* 2D interface over the carousel: rounded boxes, bitmap text (Departure Mono, SIL OFL) and icons.
 * Everything goes in a single batch per frame, with fixed memory. Coordinates in pixels, origin at the top left. */
#ifndef KOUKI_UI_H
#define KOUKI_UI_H
#include <stdint.h>

enum { FONT_L, FONT_S }; /* 15 px (text) and 11 px (captions) */
/* icons from assets/icons.atlas (tools/gen_icones.py, same order) */
enum { ICO_JOYSTICK, ICO_BRUSH, ICO_MONITOR, ICO_SOUND, ICO_FLOPPY, ICO_INFO, ICO_PALETTE, ICO_PATTERN, ICO_GRADIENT,
       ICO_CUBE, ICO_DOWN, ICO_LEFT, ICO_RIGHT, ICO_GAMEPAD, ICO_CHART, ICO_CAROUSEL, ICO_POWER, ICO_RESTART };

int ui_init(const char *data_dir, int w, int h); /* 0 = ok */
void ui_begin(void);
void ui_font(int f);
/* rounded box: radius in px; colour RGBA 0xRRGGBBAA */
void ui_box(float x, float y, float w, float h, float radius, uint32_t color);
/* box with a flat colour up to fraction begin of the width and a gradient to color_end at the right edge (Socket toggles) */
void ui_box_grad(float x, float y, float w, float h, float radius, float begin, uint32_t color, uint32_t color_end);
/* outline only (3 px) of a rounded box: the focus cursor */
void ui_outline(float x, float y, float w, float h, float radius, uint32_t color);
/* UTF-8 text (ASCII + Latin-1) in the current font; returns the drawn width */
float ui_text(float x, float y, const char *s, uint32_t color);
float ui_width(const char *s);
int ui_height(void);
/* copies up to max characters (UTF-8), with "..." when cut; dst needs 4*max+4 bytes */
void ui_truncate(char *dst, const char *src, int max);
void ui_icon(float x, float y, int id, uint32_t color); /* 16x16 */
float ui_pill(float x, float y, const char *s, uint32_t bg, uint32_t letter);
/* controller button circle with the letter (small font) */
void ui_button(float x, float y, float d, const char *letter, uint32_t bg, uint32_t color);
/* footer button hint: translucent pill, button in the circle; colours 0xRRGGBB; returns the width */
float ui_hint(float x, float y, const char *btn, const char *action, float alpha, uint32_t bg, uint32_t dark, uint32_t letter);
/* closes the batch and draws (blend enabled by the caller) */
void ui_draw(void);

#endif
