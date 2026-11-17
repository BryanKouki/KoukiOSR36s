/* What depends on the system (full KoukiOS): ALSA mixer volume and power.
 * Same paths the system already uses: volstep.sh (amixer, Headphone control of card 0, real mute at 0%)
 * and doas /sbin/poweroff | /sbin/reboot (allowed for user player in /etc/doas.conf). */
#ifndef KOUKI_DEVICE_H
#define KOUKI_DEVICE_H

int vol_get(void);        /* 0..100; -1 = no known mixer (PC, factory system) */
void vol_set(int v);  /* 0 = real mute */
enum { POWER_OFF = 1, POWER_REBOOT };
void power_do(int action);   /* on the PC it only logs */

#endif
