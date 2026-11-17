"""Extracts the factory image (read-only) into original/extraido/.

Usage (on the PC): python extract_original.py <r36s.img> <dest> [p7] [p8] [p2] [p6]
Needs: PySquashfsImage, lzallright, ext4. Never writes to the image.
Symlinks and special files do not become files on Windows: they are listed in _links.txt.
"""
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(__file__))  # nosso lzo.py

SECTOR = 512


def partitions(img):
    with open(img, "rb") as f:
        mbr = f.read(512)
        out = {}
        for i in range(4):
            e = mbr[446 + 16 * i:462 + 16 * i]
            t, (s, n) = e[4], struct.unpack("<II", e[8:16])
            if t in (5, 0xF, 0x85):
                cur, k = s, 5
                while True:
                    f.seek(cur * SECTOR)
                    b = f.read(512)
                    s1, n1 = struct.unpack("<II", b[454:462])
                    out[f"p{k}"] = (cur + s1, n1)
                    k += 1
                    if b[466] == 0:
                        break
                    cur = s + struct.unpack("<I", b[470:474])[0]
            elif t:
                out[f"p{i + 1}"] = (s, n)
    return out


def safe(name_):
    # names invalid on Windows
    for c in '<>:"\\|?*':
        name_ = name_.replace(c, "_")
    return name_


def extract_squashfs(img, part_start, dest_):
    from PySquashfsImage import SquashFsImage
    with open(img, "rb") as f:
        f.seek(part_start * SECTOR)
        bloco = f.read(4 * 1024 * 1024)
    off = bloco.find(b"hsqs")
    assert off >= 0, "squashfs not found in p7"
    off += part_start * SECTOR
    print(f"squashfs at byte {off}")
    links = []
    with SquashFsImage.from_file(img, offset=off) as sq:
        for it in sq:
            p = os.path.join(dest_, *[safe(x) for x in it.path.strip("/").split("/") if x])
            if it.is_dir:
                os.makedirs(p, exist_ok=True)
            elif it.is_symlink:
                links.append(f"{it.path} -> {it.readlink()}")
            elif it.is_file:
                os.makedirs(os.path.dirname(p), exist_ok=True)
                with open(p, "wb") as o:
                    for part_ in it.iter_bytes():
                        o.write(part_)
            else:
                links.append(f"{it.path} (especial)")
    with open(os.path.join(dest_, "_links.txt"), "w", encoding="utf-8") as o:
        o.write("\n".join(links))
    return len(links)


def extract_ext4(img, part_start, dest_, skip=("swapfile",)):
    import ext4
    links = []
    with open(img, "rb") as f:
        vol = ext4.Volume(f, offset=part_start * SECTOR)

        def walk(inode, rel):
            for dirent, _type in inode.opendir():
                name_ = dirent.name_bytes.decode("utf-8", "replace")
                if name_ in (".", "..") or name_ in skip:
                    continue
                child = vol.inodes[dirent.inode]
                path_ = rel + "/" + name_
                p = os.path.join(dest_, *[safe(x) for x in path_.strip("/").split("/")])
                if isinstance(child, ext4.Directory):
                    os.makedirs(p, exist_ok=True)
                    walk(child, path_)
                elif isinstance(child, ext4.File):
                    with open(p, "wb") as o:
                        o.write(child.open().read())
                elif isinstance(child, ext4.SymbolicLink):
                    links.append(f"{path_} -> {child.readlink().decode(errors='replace')}")
                else:
                    links.append(f"{path_} (especial)")

        os.makedirs(dest_, exist_ok=True)
        walk(vol.root, "")
    with open(os.path.join(dest_, "_links.txt"), "w", encoding="utf-8") as o:
        o.write("\n".join(links))
    return len(links)


def copy_raw(img, start_, n, fname):
    with open(img, "rb") as f, open(fname, "wb") as o:
        f.seek(start_ * SECTOR)
        remaining = n * SECTOR
        while remaining:
            b = f.read(min(remaining, 8 << 20))
            o.write(b)
            remaining -= len(b)


if __name__ == "__main__":
    img, dest = sys.argv[1], sys.argv[2]
    which = sys.argv[3:] or ["p7", "p8", "p2", "p6"]
    parts = partitions(img)
    print(parts)
    if "p7" in which:
        print("links p7:", extract_squashfs(img, parts["p7"][0], os.path.join(dest, "p7-system")))
    if "p8" in which:
        print("links p8:", extract_ext4(img, parts["p8"][0], os.path.join(dest, "p8-storage")))
    if "p2" in which:  # boot FAT16: stored raw (7-Zip/mounting opens it later)
        copy_raw(img, *parts["p2"], os.path.join(dest, "p2-boot", "p2.fat16.bin"))
    if "p6" in which:
        copy_raw(img, *parts["p6"], os.path.join(dest, "p6-kernel", "p6.boot.img"))
