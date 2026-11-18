/* Game library: reads what EmulationStation already uses (es_systems.cfg, gamelist.xml, emuelec.conf)
 * and builds the launch command the same way ES does (emuelecRunEmu.sh). All in static memory. */
#ifndef KOUKI_LIBRARY_H
#define KOUKI_LIBRARY_H
#include <stdint.h>

#define MAX_SYSTEMS 128
#define MAX_GAMES 8192

typedef struct {
    char name[32], title[64], dir[256], dir2[256], ext[192], command[256]; /* dir2: second folder (goodluckOS TF-2) */
    char emulator[32], core[48]; /* default from es_systems.cfg (core default="true") */
    char media[24];
    int first, n; /* range in games[] */
} System;

typedef struct {
    uint32_t name, fname; /* offsets in the pool: title and full path */
    uint32_t hash;      /* FNV-1a of the file name (key of the label pack) */
    uint16_t sys_id;
} Game;

extern System systems[MAX_SYSTEMS];
extern int nsystems;
extern Game games[MAX_GAMES];
extern int ngames;
/* goodluckOS: the [ENTRY] applications of apps.puppy (Apps panel), without Reboot/Power off (power menu) and KoukiOS */
#define MAX_APPS 32
typedef struct { char name[48], command[480]; } App;
extern App lib_apps[MAX_APPS];
extern int lib_napps;
extern int lib_goodluck; /* 1 = goodluckOS (apps.puppy); 0 = EmuELEC (es_systems.cfg) */

const char *lib_str(uint32_t ofs);
uint32_t lib_hash(const char *s);
/* root: prefix that replaces "/storage" (PC: test folder; device: ""). data_dir: the KoukiOS folder. */
int lib_load(const char *root, const char *data_dir);
/* device path ("/storage/...", "/home/...") -> real path (on the PC, inside the test root) */
void lib_real(const char *fpath, char *out, int size);
/* Writes into `output` the shell command ES would run for game g; guid = SDL GUID of controller 1. */
int lib_command(int g, const char *guid, char *output, int size);
/* gamelist.xml <desc> of game g (re-reads the system's gamelist: only when Inspect opens); 0 = found */
int lib_desc(int g, char *out, int size);

#endif
