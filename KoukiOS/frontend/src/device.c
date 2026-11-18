#define _DEFAULT_SOURCE /* popen() with -std=c11 */
#include "device.h"
#include "library.h"
#include <SDL.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>
#include <unistd.h>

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
    char cmd[128];
    /* koukios/v.sh (same as the volume keys): at 0% also turns the amp off (no hiss) and keeps the level for the next boot */
    if (access("/home/player/koukios/v.sh", R_OK) == 0) snprintf(cmd, sizeof cmd, "sh /home/player/koukios/v.sh set %d", v);
    else if (v == 0) snprintf(cmd, sizeof cmd, "amixer -q -c 0 sset Headphone 0%% mute");
    else snprintf(cmd, sizeof cmd, "amixer -q -c 0 sset Headphone %d%% unmute", v);
    SDL_Log("system volume: %d%%", v);
#ifndef KOUKI_DESKTOP
    if (lib_goodluck && system(cmd) != 0) SDL_Log("amixer failed: %s", cmd);
#else
    (void)cmd;
#endif
}

static char clock_path[512];
#define CLOCK_VALID 1577836800LL /* 2020-01-01: before that the clock was not set */

void clock_init(const char *data_dir) { snprintf(clock_path, sizeof clock_path, "%s/clock", data_dir); }

void clock_save(void)
{
    long long now = (long long)time(NULL);
    if (!clock_path[0] || now < CLOCK_VALID) return;
    FILE *f = fopen(clock_path, "w");
    if (f) { fprintf(f, "%lld\n", now); fclose(f); }
}

int clock_set(long long utc)
{
    time_t t = (time_t)utc;
    struct tm *g = gmtime(&t);
    if (!g) return -1;
    char cmd[96];
    snprintf(cmd, sizeof cmd, "%sdate -u -s '%04d-%02d-%02d %02d:%02d:%02d' >/dev/null 2>&1", lib_goodluck ? "doas " : "",
             g->tm_year + 1900, g->tm_mon + 1, g->tm_mday, g->tm_hour, g->tm_min, g->tm_sec);
    SDL_Log("clock: %s", cmd);
#ifdef KOUKI_DESKTOP
    return 0;
#else
    int r = system(cmd);
    if (r != 0) { SDL_Log("clock: date failed (%d): without the KoukiOS patch on the card, doas does not allow it", r); return -1; }
    clock_save();
    return 0;
#endif
}

/* days from 1970-01-01 to y-m-d (proleptic Gregorian), for the HTTP date (UTC): no timegm() in C11 */
static long long days_from_civil(int y, int m, int d)
{
    y -= m <= 2;
    int era = (y >= 0 ? y : y - 399) / 400, yoe = y - era * 400, doy = (153 * (m + (m > 2 ? -3 : 9)) + 2) / 5 + d - 1;
    return (long long)era * 146097 + yoe * 365 + yoe / 4 - yoe / 100 + doy - 719468;
}

/* "Date: Wed, 18 Nov 2026 12:34:56 GMT" -> unix time; -1 if it is not that */
long long http_date(const char *l)
{
    static const char *const MON = "JanFebMarAprMayJunJulAugSepOctNovDec";
    char mon[4] = "";
    int d, y, h, mi, s;
    const char *c = strstr(l, "Date:");
    if (!c || !(c = strchr(c, ',')) || sscanf(c + 1, "%d %3s %d %d:%d:%d", &d, mon, &y, &h, &mi, &s) != 6) return -1;
    const char *p = strstr(MON, mon);
    if (!p || strlen(mon) != 3 || y < 2020) return -1;
    return days_from_civil(y, (int)(p - MON) / 3 + 1, d) * 86400 + h * 3600 + mi * 60 + s;
}

static int net_up(void)
{
#ifdef KOUKI_DESKTOP
    return 0;
#else
    FILE *p = popen("cat /sys/class/net/*/operstate 2>/dev/null", "r");
    char l[32];
    int up = 0, n = 0;
    while (p && fgets(l, sizeof l, p)) { n++; up |= !strncmp(l, "up", 2); }
    if (p) pclose(p);
    return up && n > 0;
#endif
}

static int sync_thread(void *u)
{
    (void)u;
    if (!net_up()) return 0;
    /* plain HTTP (busybox wget has no TLS here): only the Date header of a captive-portal check page is read */
    FILE *p = popen("wget -q -S -T 5 -O /dev/null http://detectportal.firefox.com/success.txt 2>&1", "r");
    char l[256];
    long long t = -1;
    while (p && fgets(l, sizeof l, p))
        if (t < 0) t = http_date(l);
    if (p) pclose(p);
    long long now = (long long)time(NULL);
    SDL_Log("clock: network time %s", t > 0 ? "received" : "not available");
    if (t > 0 && (t - now > 30 || now - t > 30)) clock_set(t);
    return 0;
}

void clock_sync_net(void)
{
    SDL_Thread *th = SDL_CreateThread(sync_thread, "clock", NULL);
    if (th) SDL_DetachThread(th);
}

void power_do(int action)
{
    const char *cmd = action == POWER_REBOOT ? "doas /sbin/reboot" : "doas /sbin/poweroff";
    SDL_Log("power: %s", cmd);
    clock_save();
#ifndef KOUKI_DESKTOP
    if (!lib_goodluck) cmd = action == POWER_REBOOT ? "reboot" : "poweroff"; /* factory system: runs as root */
    if (system(cmd) != 0) SDL_Log("power: the command failed");
#endif
}

/* <data>/device.txt: what this device is, for KoukiOS Manager (Settings tab: which emulators run at full speed).
 * key=value lines; rewritten only when something changed (no SD write at every start). */
static void first_line(const char *path, const char *key, char *out, int size)
{
    out[0] = 0;
    FILE *f = fopen(path, "r");
    char l[256];
    while (f && fgets(l, sizeof l, f)) {
        if (key && strncmp(l, key, strlen(key))) continue;
        const char *v = key ? strchr(l, ':') : l;
        if (!v) continue;
        v += key ? 1 : 0;
        while (*v == ' ' || *v == '\t') v++;
        snprintf(out, size, "%s", v);
        out[strcspn(out, "\r\n")] = 0;
        break;
    }
    if (f) fclose(f);
}

void device_record(const char *data_dir, const char *gpu, int w, int h, int hz)
{
    char model[128], soc[128], mhz[32], mem[64], txt[1024], old[1024] = "", path[512];
    first_line("/proc/device-tree/model", NULL, model, sizeof model);
    first_line("/proc/cpuinfo", "Hardware", soc, sizeof soc);
    if (!soc[0]) first_line("/proc/device-tree/compatible", NULL, soc, sizeof soc);
    first_line("/sys/devices/system/cpu/cpu0/cpufreq/cpuinfo_max_freq", NULL, mhz, sizeof mhz);
    first_line("/proc/meminfo", "MemTotal", mem, sizeof mem);
    int cores = 0;
    FILE *f = fopen("/proc/cpuinfo", "r");
    char l[256];
    while (f && fgets(l, sizeof l, f)) cores += !strncmp(l, "processor", 9);
    if (f) fclose(f);
    snprintf(txt, sizeof txt,
             "# KoukiOS: this device, for KoukiOS Manager (written by the carousel when it changes)\n"
             "model=%s\nsoc=%s\ncpu_cores=%d\ncpu_max_mhz=%d\nram_mb=%ld\ngpu=%s\nscreen=%dx%d@%dHz\nsystem=%s\n",
             model[0] ? model : "unknown", soc[0] ? soc : "unknown", cores, atoi(mhz) / 1000, atol(mem) / 1024, gpu ? gpu : "unknown",
             w, h, hz, lib_goodluck ? "koukios-full" : "factory+koukios");
    snprintf(path, sizeof path, "%s/device.txt", data_dir);
    f = fopen(path, "r");
    if (f) { size_t n = fread(old, 1, sizeof old - 1, f); old[n] = 0; fclose(f); }
    if (!strcmp(old, txt)) return;
    f = fopen(path, "w");
    if (f) { fputs(txt, f); fclose(f); }
}
