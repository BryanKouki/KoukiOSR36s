/* UI strings by key ("settings.volume"), from assets/lang/<code>.json. */
#pragma once

enum { LANG_EN, LANG_PT_BR, LANG_ES, LANG_COUNT };
extern const char *const LANG_CODES[LANG_COUNT];
extern const char *const LANG_NAMES[LANG_COUNT]; /* each in its own language */

int lang_init(const char *data_dir); /* loads every language once; returns how many loaded */
void lang_set(int lang);
const char *T(const char *key); /* current language -> English -> the key itself */
