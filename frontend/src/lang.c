/* Translations: flat JSON {"key": "text", ...} per language in <data>/assets/lang/<code>.json.
 * Every language is loaded at start into its own pool, so switching is instant and the pointers T() returned
 * stay valid. Lookup: open-addressing hash per language. Missing key -> English -> the key itself. */
#include "lang.h"
#include <SDL.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>

#define MAX_KEYS 512
#define SLOTS 1024 /* > MAX_KEYS: probing always ends */
#define POOL (48 * 1024)

const char *const LANG_CODES[LANG_COUNT] = {"en", "pt-BR", "es"};
const char *const LANG_NAMES[LANG_COUNT] = {"English", "Português (Brasil)", "Español"};

static char pool[LANG_COUNT][POOL];
static const char *keys[LANG_COUNT][MAX_KEYS], *vals[LANG_COUNT][MAX_KEYS];
static int16_t slot[LANG_COUNT][SLOTS];
static int count[LANG_COUNT], current = LANG_PT_BR;

static uint32_t fnv(const char *s)
{
    uint32_t h = 2166136261u;
    while (*s) h = (h ^ (uint8_t)*s++) * 16777619u;
    return h;
}

static void put(int l, const char *k, const char *v)
{
    for (uint32_t i = fnv(k);; i++) {
        int16_t *s = &slot[l][i & (SLOTS - 1)];
        if (!*s) {
            if (count[l] >= MAX_KEYS) return;
            keys[l][count[l]] = k;
            vals[l][count[l]] = v;
            *s = (int16_t)++count[l];
            return;
        }
        if (!strcmp(keys[l][*s - 1], k)) { vals[l][*s - 1] = v; return; }
    }
}

static const char *get(int l, const char *k)
{
    for (uint32_t i = fnv(k);; i++) {
        int16_t s = slot[l][i & (SLOTS - 1)];
        if (!s) return NULL;
        if (!strcmp(keys[l][s - 1], k)) return vals[l][s - 1];
    }
}

/* *p on the opening quote; decodes \" \\ \/ \n \t \uXXXX (BMP) in place and leaves *p after the closing quote */
static char *json_str(char **p)
{
    char *s = ++*p, *o = s;
    while (**p && **p != '"') {
        char c = *(*p)++;
        if (c == '\\' && **p) {
            c = *(*p)++;
            if (c == 'n') c = '\n';
            else if (c == 't') c = '\t';
            else if (c == 'u') {
                unsigned u = 0;
                for (int i = 0; i < 4 && **p; i++) {
                    char h = *(*p)++;
                    u = u * 16 + (unsigned)(h <= '9' ? h - '0' : (h | 32) - 'a' + 10);
                }
                if (u < 0x80) *o++ = (char)u;
                else if (u < 0x800) { *o++ = (char)(0xC0 | u >> 6); *o++ = (char)(0x80 | (u & 63)); }
                else { *o++ = (char)(0xE0 | u >> 12); *o++ = (char)(0x80 | ((u >> 6) & 63)); *o++ = (char)(0x80 | (u & 63)); }
                continue;
            }
        }
        *o++ = c;
    }
    if (**p) (*p)++;
    *o = 0; /* o never passes the closing quote, already consumed */
    return s;
}

static int load(int l, const char *dir)
{
    char path[512];
    snprintf(path, sizeof path, "%s/assets/lang/%s.json", dir, LANG_CODES[l]);
    FILE *f = fopen(path, "rb");
    if (!f) { SDL_Log("lang: missing %s", path); return 0; }
    size_t n = fread(pool[l], 1, POOL - 1, f);
    fclose(f);
    pool[l][n] = 0;
    char *p = pool[l];
    while ((p = strchr(p, '"'))) {
        char *k = json_str(&p);
        if (!(p = strchr(p, ':')) || !(p = strchr(p, '"'))) break;
        put(l, k, json_str(&p));
    }
    SDL_Log("lang: %s %d keys", LANG_CODES[l], count[l]);
    return count[l] > 0;
}

int lang_init(const char *data_dir)
{
    int ok = 0;
    for (int l = 0; l < LANG_COUNT; l++) ok += load(l, data_dir);
    return ok;
}

void lang_set(int lang) { current = lang >= 0 && lang < LANG_COUNT ? lang : LANG_EN; }

const char *T(const char *key)
{
    const char *v = get(current, key);
    if (!v) v = get(LANG_EN, key);
    return v ? v : key;
}
