/* Minimal PNG (deflate "stored", no compression) just for --screenshot mode. */
#include <stdio.h>
#include <stdint.h>
#include <string.h>

static uint32_t crc_tab[256];

static uint32_t crc(uint32_t c, const uint8_t *p, size_t n)
{
    if (!crc_tab[1])
        for (uint32_t i = 0; i < 256; i++) {
            uint32_t k = i;
            for (int j = 0; j < 8; j++) k = (k & 1) ? 0xEDB88320u ^ (k >> 1) : k >> 1;
            crc_tab[i] = k;
        }
    c = ~c;
    while (n--) c = crc_tab[(c ^ *p++) & 0xFF] ^ (c >> 8);
    return ~c;
}

static void be32(uint8_t *p, uint32_t v) { p[0] = v >> 24; p[1] = v >> 16; p[2] = v >> 8; p[3] = v; }

static void chunk(FILE *f, const char *kind, const uint8_t *d, uint32_t n)
{
    uint8_t h[8];
    be32(h, n);
    memcpy(h + 4, kind, 4);
    fwrite(h, 1, 8, f);
    if (n) fwrite(d, 1, n, f);
    uint32_t c = crc(crc(0, (const uint8_t *)kind, 4), d, n);
    be32(h, c);
    fwrite(h, 1, 4, f);
}

/* rgba bottom-up (as glReadPixels); writes RGB top-down. */
int png_write(const char *path, const uint8_t *rgba, int w, int h, uint8_t *tmp, size_t tmp_size)
{
    size_t row = (size_t)w * 3 + 1, raw = row * (size_t)h;
    size_t nblk = (raw + 65534) / 65535, z = 2 + raw + nblk * 5 + 4;
    if (raw + z > tmp_size) return -1;
    uint8_t *r = tmp, *o = tmp + raw;
    for (int y = 0; y < h; y++) {
        const uint8_t *s = rgba + (size_t)(h - 1 - y) * w * 4;
        uint8_t *d = r + y * row;
        *d++ = 0;
        for (int x = 0; x < w; x++, s += 4) { *d++ = s[0]; *d++ = s[1]; *d++ = s[2]; }
    }
    size_t k = 0;
    o[k++] = 0x78; o[k++] = 0x01;
    uint32_t a = 1, b = 0;
    for (size_t i = 0; i < raw; i += 65535) {
        size_t n = raw - i < 65535 ? raw - i : 65535;
        o[k++] = (i + n == raw);
        o[k++] = n & 0xFF; o[k++] = n >> 8; o[k++] = ~n & 0xFF; o[k++] = (~n >> 8) & 0xFF;
        memcpy(o + k, r + i, n);
        k += n;
        for (size_t j = 0; j < n; j++) { a = (a + r[i + j]) % 65521; b = (b + a) % 65521; }
    }
    be32(o + k, (b << 16) | a);
    k += 4;
    FILE *f = fopen(path, "wb");
    if (!f) return -2;
    fwrite("\x89PNG\r\n\x1a\n", 1, 8, f);
    uint8_t ihdr[13];
    be32(ihdr, w); be32(ihdr + 4, h);
    ihdr[8] = 8; ihdr[9] = 2; ihdr[10] = ihdr[11] = ihdr[12] = 0;
    chunk(f, "IHDR", ihdr, 13);
    chunk(f, "IDAT", o, (uint32_t)k);
    chunk(f, "IEND", NULL, 0);
    fclose(f);
    return 0;
}
