/* Carousel view of each platform: which games show and in which order. Every carousel lookup goes through here,
 * so sorting, hidden games, the Favorites platform and the platform order share one mechanism.
 * Per-game data (favorite, hidden, playtime, last played) and the platform order live in <data>/games.txt. */
#ifndef KOUKI_VIEW_H
#define KOUKI_VIEW_H
#include "library.h"
#include <stdint.h>

enum { SORT_TITLE, SORT_MOST_PLAYED, SORT_RECENT_PLAYED, SORT_RECENT_ADDED, NSORTS };

extern uint8_t game_fav[MAX_GAMES], game_hidden[MAX_GAMES];
extern uint32_t game_play_s[MAX_GAMES], game_last_t[MAX_GAMES];
extern int sys_favorites; /* index of the Favorites platform in systems[] */

void view_init(const char *data_dir); /* after lib_load: adds Favorites, reads games.txt, adds the last session's playtime */
void view_build(int sort);            /* after a change of sort, hidden or favorite */
int view_n(int sys);
int view_game(int sys, int pos);      /* pos wraps around */
int view_find(int sys, int game);     /* position of game in sys, or 0 */
void view_save(void);

int order_next(int sys, int dir, const uint8_t *off); /* next platform in the user's order, skipping off/empty ones */
int order_index(int i);               /* platform at position i of the user's order */
void order_move(int sys, int dir);    /* Settings > Platforms: L/R move the focused platform */

void playtime_start(int game);        /* before a launch: <data>/playing.txt */
void playtime_text(int game, char *out, int size); /* "1 h 05 min", "12 min" or "" */

#endif
