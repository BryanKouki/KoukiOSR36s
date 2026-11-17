#!/bin/sh
# Fase 0: coleta SOMENTE LEITURA do sistema do R36S (dArkOS/ArkOS).
# Uso:
#   no aparelho (SSH):   sh phase0_collect.sh > fase0.txt
#   offline no PC:       sh tools/phase0_collect.sh docs/system/rootfs > docs/system/fase0.txt
# O argumento é a raiz do sistema copiado (partição ext4 do cartão ou dump). Sem argumento = "/".
# Não escreve nada fora do stdout, não instala nada, não mexe em ROMs/saves/BIOS.

R="${1:-}"
R="${R%/}"
VIVO=0; [ -z "$R" ] && VIVO=1

sec() { printf '\n===== %s =====\n' "$1"; }
show() { for f in "$@"; do [ -f "$R$f" ] && { printf -- '--- %s\n' "$f"; cat "$R$f"; }; done; }
run() { [ "$VIVO" = 1 ] && { printf -- '$ %s\n' "$*"; sh -c "$*" 2>&1; }; }
achar() { find "$R$1" -maxdepth "${3:-4}" -name "$2" 2>/dev/null | sed "s|^$R||"; }

sec "SO / versão"
show /etc/os-release /etc/issue /usr/share/plymouth/themes/text.plymouth/text.plymouth
achar /usr/share/plymouth "*.plymouth" 3
achar / ".ark*" 2; achar /home "*version*" 3
run uname -a
run cat /proc/device-tree/model

sec "glibc"
run "ldd --version | head -1"
achar /lib "libc.so.6" 3; achar /usr/lib "libc-*.so" 3; achar /lib "libc-*.so" 3

sec "SDL2"
achar /usr/lib "libSDL2*" 3; achar /usr/local/lib "libSDL2*" 3
run "sdl2-config --version"

sec "GPU / GLES / EGL (Mali blob ou Panfrost?)"
achar /usr/lib "libMali*" 3; achar /usr/lib "libmali*" 3
achar /usr/lib "libEGL*" 3; achar /usr/lib "libGLESv2*" 3; achar /usr/lib "libgbm*" 3
achar /usr/lib "*panfrost*" 5; achar /lib/modules "*panfrost*" 6; achar /lib/modules "*mali*" 6
run "ls -l /dev/dri /dev/mali* 2>&1"
run "lsmod | grep -iE 'mali|panfrost|bifrost'"
run "command -v es2_info kmscube eglinfo glmark2-es2-drm"

sec "Memória / CPU / térmico"
run "free -m"
run "cat /sys/devices/system/cpu/cpu0/cpufreq/scaling_governor /sys/devices/system/cpu/cpu0/cpufreq/scaling_available_frequencies"
run "cat /sys/class/devfreq/*/governor /sys/class/devfreq/*/available_frequencies"
run "cat /sys/class/thermal/thermal_zone*/temp"
show /usr/local/bin/perfmax /usr/local/bin/perfnorm /usr/local/bin/perfmax.pic

sec "Entrada (controles)"
run "cat /proc/bus/input/devices"
achar /opt "*.gptk" 4; achar /home "gamecontrollerdb*" 4; achar /opt "gamecontrollerdb*" 4

sec "EmuELEC (sistema de fábrica do GA36)"
show /etc/os-release /storage/.config/emuelec/configs/emuelec.conf
achar /usr/config/emulationstation/scripts "*.sh" 2
achar /usr/bin "*.sh" 1 | head -80
show /usr/bin/emustation-config /usr/bin/emuelecRunEmu.sh /usr/bin/mount_romfs.sh
achar /usr/lib/systemd/system "*.service" 1

sec "EmulationStation: sistemas"
show /etc/emulationstation/es_systems.cfg /usr/config/emulationstation/es_systems.cfg /storage/.config/emulationstation/es_systems.cfg
for d in /home/ark/.emulationstation /root/.emulationstation /storage/.emulationstation /storage/.config/emulationstation; do
  show "$d/es_systems.cfg" "$d/es_settings.cfg" "$d/es_input.cfg"
  achar "$d" "*.cfg" 2; achar "$d/custom_systems" "*" 2
done

sec "EmulationStation: como é iniciado (boot)"
achar /etc/systemd/system "*emulation*" 3; achar /lib/systemd/system "*emulation*" 3
achar /etc/systemd/system "*.service" 2
show /etc/systemd/system/emulationstation.service /lib/systemd/system/emulationstation.service
achar /usr/bin/emulationstation "*" 1
show /usr/bin/emulationstation/emulationstation.sh /usr/bin/emulationstation/emulationstation.sh.es
show /etc/rc.local /home/ark/.profile /home/ark/.bashrc
achar /etc/profile.d "*.sh" 1

sec "Lançamento de jogo (runcommand / perfmax / retroarch)"
grep -h '<command>' "$R/etc/emulationstation/es_systems.cfg" 2>/dev/null | sed 's/^[ \t]*//' | sort -u
achar /usr/local/bin "*" 1
achar /opt "retroarch*" 2; achar /home/ark/.config/retroarch "retroarch.cfg" 1

sec "Options > Tools (onde instalar o item)"
achar /opt/system "*" 2
achar /roms/tools "*" 2

sec "ROMs / mídia / gamelist (só nomes, amostra)"
for d in /roms /roms2 /storage/roms; do
  [ -d "$R$d" ] && { printf -- '--- %s\n' "$d"; ls "$R$d" 2>/dev/null | head -60; }
done
achar /roms "gamelist.xml" 3 | head -40
achar /home/ark/.emulationstation "gamelist.xml" 4 | head -40
G=$(achar /roms "gamelist.xml" 3 | head -1); [ -n "$G" ] && { printf -- '--- amostra %s\n' "$G"; head -40 "$R$G"; }
for m in images media downloaded_images boxart; do achar /roms "$m" 2 | head -10; done

sec "Partições / montagem"
run "lsblk -o NAME,SIZE,FSTYPE,MOUNTPOINT,LABEL"
run "df -h"
show /etc/fstab

sec "Fim"
