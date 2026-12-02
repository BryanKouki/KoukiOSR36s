"""Builds the brand patch that turns the goodluckOS image into KoukiOS (name, logos, USB, setup).

Each replacement has the SAME size as the original file and only touches its data blocks in the system's ext4
partition: no metadata (inode, size, checksum) changes. KoukiOS Studio applies the patch while writing the card, and
only if the SHA-256 of each original chunk matches (another goodluckOS version: nothing is applied).

Output: KoukiOS/system/brand/brand.bin ("KMRC" v1: n x [u64 offset, u32 size, sha256 of the original, new bytes])
        KoukiOS/system/brand/logo-64.png, logo-316.png (the cat in white outline, transparent background)
Usage:  python KoukiOS/system/tools/brand_koukios.py <goodluckOS image.img> [--apply copy.img]
"""
import hashlib
import io
import os
import shutil
import struct
import sys

from PIL import Image, ImageChops, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
SYSTEM_DIR = os.path.dirname(HERE)
KOUKI = os.path.dirname(SYSTEM_DIR)
OUTPUT = os.path.join(SYSTEM_DIR, "brand")
SECTOR_BYTES = 512


# ---------- minimal ext4 reader (extents, no inline_data) ----------
class Ext4:
    def __init__(self, f, start_):
        self.f, self.base = f, start_
        sb = self.read(1024, 1024)
        assert struct.unpack_from("<H", sb, 0x38)[0] == 0xEF53, "not ext4"
        incompat = struct.unpack_from("<I", sb, 0x60)[0]
        assert not incompat & 0x8000, "inline_data not supported"
        self.bs = 1024 << struct.unpack_from("<I", sb, 0x18)[0]
        self.ipg = struct.unpack_from("<I", sb, 0x28)[0]
        self.isz = struct.unpack_from("<H", sb, 0x58)[0]
        bit64 = incompat & 0x80
        dsz = struct.unpack_from("<H", sb, 0xFE)[0] if bit64 else 32
        gdt = (struct.unpack_from("<I", sb, 0x14)[0] + 1) * self.bs
        self.tabela = {}
        self._gdt, self._dsz, self._bit64 = gdt, dsz, bit64

    def read(self, ofs, n):
        self.f.seek(self.base + ofs)
        return self.f.read(n)

    def inode_table(self, group_):
        d = self.read(self._gdt + group_ * self._dsz, self._dsz)
        t = struct.unpack_from("<I", d, 8)[0]
        if self._bit64:
            t |= struct.unpack_from("<I", d, 0x28)[0] << 32
        return t

    def inode(self, n):
        g, i = divmod(n - 1, self.ipg)
        return self.read(self.inode_table(g) * self.bs + i * self.isz, self.isz)

    def chunks(self, ino):
        """[(offset in the partition, size)] of the file's data, in order."""
        size = struct.unpack_from("<I", ino, 4)[0] | struct.unpack_from("<I", ino, 0x6C)[0] << 32
        assert struct.unpack_from("<I", ino, 0x20)[0] & 0x80000, "file without extents"
        blocos = []

        def walk(no):
            magic, n, _max, depth_ = struct.unpack_from("<HHHH", no, 0)
            assert magic == 0xF30A
            for k in range(n):
                e = 12 + 12 * k
                if depth_ == 0:
                    lblk, ln, hi, lo = struct.unpack_from("<IHHI", no, e)
                    if ln > 32768:
                        ln -= 32768  # uninitialized: the file reads zeros there; we do not use it
                    blocos.append((lblk, (hi << 32) | lo, ln))
                else:
                    _lblk, lo, hi = struct.unpack_from("<IIH", no, e)
                    walk(self.read(((hi << 32) | lo) * self.bs, self.bs))

        walk(ino[0x28:0x28 + 60])
        blocos.sort()
        output, pos = [], 0
        for lblk, phys, ln in blocos:
            assert lblk * self.bs == pos, "sparse file"
            n = min(ln * self.bs, size - pos)
            if n > 0:
                output.append((phys * self.bs, n))
            pos += ln * self.bs
        return output, size

    def data(self, ino):
        tr, _ = self.chunks(ino)
        return b"".join(self.read(o, n) for o, n in tr)

    def find(self, path_, depth_=0):
        """Inode number of the absolute path (follows symbolic links)."""
        assert depth_ < 8, "links demais"
        n, parts_ = 2, [p for p in path_.split("/") if p]
        for i, name_ in enumerate(parts_):
            d = self.data(self.inode(n))
            hit, o = None, 0
            while o + 8 <= len(d):
                ino, rec, nl = struct.unpack_from("<IHB", d, o)
                if rec < 8:
                    break
                if ino and d[o + 8:o + 8 + nl].decode("utf-8", "replace") == name_:
                    hit = ino
                    break
                o += rec
            assert hit, f"not found: {path_}"
            n = hit
            ino = self.inode(n)
            if struct.unpack_from("<H", ino, 0)[0] & 0xF000 == 0xA000:  # symbolic link
                size = struct.unpack_from("<I", ino, 4)[0]
                target = (ino[0x28:0x28 + size] if size < 60 else self.data(ino)[:size]).decode()
                parent = "/" + "/".join(parts_[:i])
                target = target if target.startswith("/") else os.path.normpath(parent + "/" + target).replace("\\", "/")
                return self.find(target + "/" + "/".join(parts_[i + 1:]), depth_ + 1)
        return n


# ---------- replacements (always the same size) ----------
def same_size(new, old):
    assert len(new) == len(old), (len(new), len(old))
    return new


# /etc/init.d/S90backlight (root, at boot, before appd starts the launcher), rewritten in the same 601 bytes: the
# brightness exactly as goodluckOS does it, plus the charger check. Plugging the charger into the powered-off handheld
# makes the AXP223 start the board, and goodluckOS then started everything. The AXP's register 00h (regmap debugfs)
# says why: bit 0 = the power-on came from ACIN/VBUS, bits 7/5 = ACIN/VBUS present (c5 read on the device after a
# charger power-on). Both: KoukiOS powers off again (it keeps charging), at once with -f: a plain poweroff only asks
# BusyBox init, which acts on it after every boot script has run (the carousel was already up). sync and the HOME
# partition unmounted first; nothing else has written yet. power_supply/*/online is no use: the battery's says
# "present". What was read goes to koukios/boot_source; koukios/charge_boot (an empty file) turns the check off.
# Tested by system/tools/test_s90.py
S90 = """#!/bin/sh
B=/sys/class/backlight/backlight/brightness
F=/var/lib/display/brightness
K=/home/player/koukios
D=/sys/kernel/debug
case "$1" in
start)
chgrp video $B;chmod 664 $B;mkdir -p ${F%/*}
if [ -r $F ];then cat $F >$B;else echo 5 >$B;fi
mount -t debugfs d $D 2>/dev/null
for d in $D/regmap/*;do grep -qs axp $d/name&&r=$(sed -n 's/^00: //p' $d/registers);done
echo "${r:-?}" >$K/boot_source
[ -n "$r" ]&&[ $((0x$r&1&&0x$r&160)) = 1 ]&&[ ! -f $K/charge_boot ]&&{ sync;umount ${K%/*};poweroff -f;};;
stop)mkdir -p ${F%/*};cat $B >$F.tmp&&mv $F.tmp $F;;
esac
"""


def text_padded(text_, size):
    """Text + a '#' comment line filling up to the original size."""
    b = text_.encode()
    missing = size - len(b)
    assert missing == 0 or missing >= 2, f"no room: {missing}"
    return b + (b"#" + b" " * (missing - 2) + b"\n" if missing else b"")


def swap(d, a, b, times=None):
    assert len(a) == len(b), (a, b)
    n = d.count(a)
    assert n and (times is None or n == times), (a, n)
    return d.replace(a, b)


def png_exact(img, size):
    """PNG with exactly `size` bytes: padded with a private ancillary chunk ('kpAd'), which readers ignore."""
    variants = [(img, n) for n in (9, 6, 3, 1)]
    variants += [(img.quantize(c, method=Image.Quantize.FASTOCTREE), 9) for c in (32, 16)]  # palette with alpha: much smaller
    for im, level in variants:
        m = io.BytesIO()
        im.save(m, "PNG", optimize=level == 9, compress_level=level)
        d = m.getvalue()
        missing = size - len(d)
        if missing == 0:
            return d
        if missing >= 12:
            body = b"kpAd" + b"\0" * (missing - 12)
            bloco = struct.pack(">I", missing - 12) + body + struct.pack(">I", __import__("zlib").crc32(body))
            return d[:-12] + bloco + d[-12:]  # before IEND
    raise AssertionError(f"logo bigger than the original ({len(d)} > {size})")


def logo(side_, wall_=False):
    """KoukiOS cat in white outline over transparent (from system/boot/cat_original.jpg)."""
    g = Image.open(os.path.join(SYSTEM_DIR, "boot", "cat_original.jpg")).convert("L")
    mask = g.point(lambda v: 255 if v < 128 else 0)
    box_ = mask.getbbox()
    mask = mask.crop(box_)
    w, h = mask.size
    thick = max(3, w // 90)
    border = ImageChops.subtract(mask, mask.filter(ImageFilter.MinFilter(2 * thick + 1)))
    # the straight cut on the right (the cat peeking) does not become a line
    if not wall_:
        border.paste(0, (w - 2 * thick - 2, 0, w, h))
    else:  # the straight edge becomes the wall the cat peeks from, top to bottom: the ear disappears behind it, not looking cut
        border.paste(255, (w - thick, 0, w, h))
    q = max(w, h) + 4 * thick
    frame_ = Image.new("L", (q, q), 0)
    frame_.paste(border, ((q - w) // 2, (q - h) // 2))
    alpha = frame_.resize((side_, side_), Image.LANCZOS)
    img = Image.new("RGBA", (side_, side_), (230, 230, 230, 0))
    img.putalpha(alpha)
    return img


def version():
    v = os.path.join(KOUKI, "installer", "card_goodluck", "koukios", "VERSAO.txt")
    return open(v).read().strip() if os.path.exists(v) else "0.2.2"


def swaps(fs):
    v = version()
    os.makedirs(OUTPUT, exist_ok=True)
    logos = {}
    for side_ in (64, 316):
        logos[side_] = logo(side_)
        logos[side_].save(os.path.join(OUTPUT, f"logo-{side_}.png"))
    return {
        "/etc/os-release": lambda d: text_padded(
            f'NAME="KoukiOS"\nID=koukios\nVERSION="{v}"\nPRETTY_NAME="KoukiOS {v}"\n', len(d)),
        "/etc/hostname": lambda d: text_padded("KoukiOS\n", len(d)),
        "/etc/hosts": lambda d: swap(d, b"goodluckOS", b"KoukiOS   ", 1),
        "/etc/issue": lambda d: same_size(text_padded("Bem-vindo ao KoukiOS\n", len(d)), d),
        "/etc/init.d/S30usb-gadget": lambda d: swap(d, b'echo "goodluckOS"  >', b'echo "KoukiOS"     >', 1),
        "/etc/umtprd/umtprd.conf": lambda d: swap(d, b'"goodluckOS"', b'"KoukiOS"   ', 2),
        "/usr/share/puppy/apps.puppy": lambda d: swap(d, b"Learn how to use goodluckOS", b"Learn how to use KoukiOS   ", 1),
        "/usr/bin/glos-setup": lambda d: swap(d, b"goodluckOS Setup\0", b"KoukiOS Setup\0\0\0\0", 1),
        "/usr/share/icons/glos-logo-sm.png": lambda d: png_exact(logos[64], len(d)),
        "/usr/share/icons/glos-logo.png": lambda d: png_exact(logos[316], len(d)),
        # short tap on the power button: KoukiOS power menu (koukios/power.sh; in a game, turns the screen off as before)
        "/etc/triggerhappy/triggers.d/power.conf": lambda d: text_padded("KEY_POWER 0 sh /home/player/koukios/power.sh\n", len(d)),
        # powered on by plugging the charger in: off again (S90 above)
        "/etc/init.d/S90backlight": lambda d: text_padded(S90, len(d)),
        # volume keys: koukios/v.sh (mute also turns the amp off, the level survives a reboot); same length, 4 lines
        "/etc/triggerhappy/triggers.d/volume.conf": lambda d: swap(d, b"/usr/local/bin/volstep.sh", b"/home/player/koukios/v.sh", 4),
        # clock: player may run date as root (Settings > System > Date and time; launcher.sh restores the saved time).
        # Takes the place of the duplicate "/usr/bin/evsieve" rule (Puppy and apps.puppy call plain "evsieve", still allowed)
        "/etc/doas.conf": lambda d: swap(d, b"permit nopass player as root cmd /usr/bin/evsieve\n",
                                         b"permit nopass player as root cmd date #          \n", 1),
    }


def main():
    img = sys.argv[1]
    with open(img, "rb") as f:
        mbr = f.read(512)
        start_ = None
        for i in range(4):
            e = mbr[446 + 16 * i:462 + 16 * i]
            if e[4] == 0x83:
                start_ = struct.unpack_from("<I", e, 8)[0] * SECTOR_BYTES
                break
        assert start_ is not None, "no ext4 partition (is this the goodluckOS image?)"
        fs = Ext4(f, start_)
        entries = []
        for path_, make in swaps(fs).items():
            ino = fs.inode(fs.find(path_))
            tr, size = fs.chunks(ino)
            old = fs.data(ino)
            new = make(old)
            assert len(new) == size
            pos = 0
            for o, n in tr:
                if old[pos:pos + n] != new[pos:pos + n]:
                    entries.append((start_ + o, hashlib.sha256(old[pos:pos + n]).digest(), new[pos:pos + n]))
                pos += n
            print(f"{path_}: {size} B in {len(tr)} chunk(s)")
    with open(os.path.join(OUTPUT, "brand.bin"), "wb") as o:
        o.write(b"KMRC" + struct.pack("<II", 1, len(entries)))
        for ofs, sha, new in entries:
            o.write(struct.pack("<QI", ofs, len(new)) + sha + new)
    print(f"brand.bin: {len(entries)} chunks, {os.path.getsize(os.path.join(OUTPUT, 'brand.bin'))} B")

    if "--apply" in sys.argv:  # patched copy, to check by reading it back
        copy_ = sys.argv[sys.argv.index("--apply") + 1]
        shutil.copyfile(img, copy_)
        with open(copy_, "r+b") as c:
            for ofs, sha, new in entries:
                c.seek(ofs)
                assert hashlib.sha256(c.read(len(new))).digest() == sha
                c.seek(ofs)
                c.write(new)
            c.seek(0)
            fs2 = Ext4(c, start_)
            for path_ in swaps(fs2):
                print(f"  conferido {path_}: {fs2.data(fs2.inode(fs2.find(path_)))[:40]!r}")


if __name__ == "__main__":
    main()
