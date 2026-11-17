#define _DEFAULT_SOURCE /* popen() with -std=c11 */
#include "device.h"
#include "library.h"
#include <SDL.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

/* shortcut: only the full KoukiOS has a known mixer (Headphone, card 0); the factory system handles volume itself */
int vol_get(void)
{
#ifdef KOUKI_DESKTOP
    return -1;
#else
    if (!lib_goodluck) return -1;
    FILE *p = popen("amixer -c 0 sget Headphone 2>/dev/null", "r");
    if (!p) return -1;
    char l[256];
    int v = -1, muted = 0;
    while (fgets(l, sizeof l, p)) {
        char *c = strchr(l, '[');
        if (c && v < 0 && strchr(c, '%')) v = atoi(c + 1);
        if (strstr(l, "[off]")) muted = 1;
    }
    pclose(p);
    return v < 0 ? -1 : muted ? 0 : v;
#endif
}

void vol_set(int v)
{
    v = v < 0 ? 0 : v > 100 ? 100 : v;
    char cmd[96];
    if (v == 0) snprintf(cmd, sizeof cmd, "amixer -q -c 0 sset Headphone 0%% mute");
    else snprintf(cmd, sizeof cmd, "amixer -q -c 0 sset Headphone %d%% unmute", v);
    SDL_Log("system volume: %d%%", v);
#ifndef KOUKI_DESKTOP
    if (lib_goodluck && system(cmd) != 0) SDL_Log("amixer failed: %s", cmd);
#else
    (void)cmd;
#endif
}

void power_do(int action)
{
    const char *cmd = action == POWER_REBOOT ? "doas /sbin/reboot" : "doas /sbin/poweroff";
    SDL_Log("power: %s", cmd);
#ifndef KOUKI_DESKTOP
    if (!lib_goodluck) cmd = action == POWER_REBOOT ? "reboot" : "poweroff"; /* factory system: runs as root */
    if (system(cmd) != 0) SDL_Log("power: the command failed");
#endif
}
