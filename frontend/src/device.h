/* What depends on the system (full KoukiOS): ALSA mixer volume and power.
 * Same paths the system already uses: volstep.sh (amixer, Headphone control of card 0, real mute at 0%)
 * and doas /sbin/poweroff | /sbin/reboot (allowed for user player in /etc/doas.conf). */
#ifndef KOUKI_DEVICE_H
#define KOUKI_DEVICE_H

int vol_get(void);        /* 0..100; -1 = no known mixer (PC, factory system) */
void vol_set(int v);  /* 0 = real mute */
enum { POWER_OFF = 1, POWER_REBOOT };
void power_do(int action);   /* on the PC it only logs */

/* clock: no battery-backed clock is read at boot. <data>/clock keeps the last known time (launcher.sh puts it back,
 * fake-hwclock style); clock_set needs root (doas date, allowed by the KoukiOS patch). */
void clock_init(const char *data_dir);
void clock_save(void);          /* only when the clock looks right (after 2020) */
int clock_set(long long utc);   /* 0 = done */
void clock_sync_net(void);      /* thread: if a network is up, the time from an HTTP Date header */
void device_record(const char *data_dir, const char *gpu, int w, int h, int hz); /* <data>/device.txt for KoukiOS Manager */

#endif
