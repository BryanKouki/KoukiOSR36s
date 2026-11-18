/* Save manager (RetroArch): lists the card's saves and states, backs them up and sends them to the trash.
 * Nothing is deleted for good. Same format as KoukiOS Studio (windows/app/Saves.cs):
 *   backup: <data>/saves_backup/<YYYYMMDD-HHMMSS>/<path relative to the partition>
 *   trash:  <data>/saves_trash/<YYYYMMDD-HHMMSS>/<path relative to the partition>
 * Partition = /storage/roms (EmuELEC) or /home/player (goodluckOS). */
#ifndef KOUKI_SAVES_H
#define KOUKI_SAVES_H
#include <stdint.h>

#define MAX_SAVES 512
typedef struct {
    char rel[200];  /* relative to the partition, with '/' */
    char batch[24];  /* in the trash: the date folder; "" = save in use */
    char stem[96];  /* ROM name without extension */
    char kind[12];  /* "save", "state", "state 3", "auto" */
    uint32_t size;
    int game;       /* index in games[] or -1 */
} Save;
extern Save saves[MAX_SAVES];
extern int nsaves;

void saves_init(const char *data_dir);
int saves_list(void);          /* in use first (by name), then the trash; returns nsaves */
int saves_backup(int i);         /* i < 0: all in use; 0 = ok */
int saves_to_trash(int i);   /* 0 = ok; the list is rebuilt */
int saves_restore(int i);      /* from the trash back to its place; a save already there goes to the trash first */
const char *saves_msg(void);     /* result of the last action, for the screen */
/* 1 if the name is a save/state; kind (12 B) and stem (size) filled in */
int saves_kind(const char *name, char *kind, char *stem, int size);

#endif
