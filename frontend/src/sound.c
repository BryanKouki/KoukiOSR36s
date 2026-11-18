#include "sound.h"
#include <SDL.h>
#include <dirent.h>
#include <math.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
/* MP3: dr_mp3 v0.7.5 (public domain / MIT-0, github.com/mackron/dr_libs), compiled only here */
#pragma GCC diagnostic push
#pragma GCC diagnostic ignored "-Wsign-compare"
#pragma GCC diagnostic ignored "-Wimplicit-fallthrough"
#define DR_MP3_IMPLEMENTATION
#define DR_MP3_NO_SIMD /* smaller and predictable on the Cortex-A7; music is a background task */
#include "third_party/dr_mp3.h"
#pragma GCC diagnostic pop

#define RATE 22050
#define MAXA (RATE / 4) /* up to 250 ms per sound */
#define PI 3.14159265f

static int16_t swatches[NSOUNDS][MAXA];
static int size[NSOUNDS], generated;
static SDL_AudioDeviceID dev;
static const int16_t *playing;
static int remaining, gain = 92; /* 0..256; default = volume 6 */

/* background music: every file in <data>/background-menu, in name order; after the last one it starts again from the first.
 * Off by default (Settings > Audio). Streamed from the card and converted by SDL_AudioStream.
 * MP3 (dr_mp3) and 16-bit PCM WAV. */
#define MAX_TRACKS 64
static char music_dir[300], tracks[MAX_TRACKS][128];
static int ntracks, scanned, music_on, music_gain, shuffle_on;
static uint8_t track_on[MAX_TRACKS];
static int play_order[MAX_TRACKS], nplay, play_i; /* the enabled tracks, in name or random order */
static char off_names[MAX_TRACKS][128];           /* tracks the user turned off (config.txt "track_off") */
static int noff, lv_master = 10, lv_effects = 6, lv_music = 6, lv_mute;
static SDL_AudioStream *ms; /* track format -> device format */
static FILE *mf;  /* WAV being played */
static long mf_left;
static drmp3 mp3; /* MP3 being played */
static int mp3_open;

static void close_track(void)
{
    if (mf) { fclose(mf); mf = NULL; }
    if (mp3_open) { drmp3_uninit(&mp3); mp3_open = 0; }
    if (ms) { SDL_FreeAudioStream(ms); ms = NULL; }
    mf_left = 0;
}

static int open_track(void) /* next track of the list; 0 = playing */
{
    for (int tries = 0; tries < nplay; tries++) {
        close_track();
        char path[512];
        snprintf(path, sizeof path, "%s/%s", music_dir, tracks[play_order[play_i]]);
        if (++play_i >= nplay) { /* after the last one, back to the first (a new random order in Random mode) */
            play_i = 0;
            for (int i = nplay - 1; shuffle_on && i > 0; i--) { int j = rand() % (i + 1), t = play_order[i]; play_order[i] = play_order[j]; play_order[j] = t; }
        }
        const char *x = strrchr(path, '.');
        if (x && !SDL_strcasecmp(x, ".mp3")) {
            if (drmp3_init_file(&mp3, path, NULL) && mp3.channels >= 1 && mp3.channels <= 2) {
                mp3_open = 1;
                ms = SDL_NewAudioStream(AUDIO_S16SYS, (Uint8)mp3.channels, (int)mp3.sampleRate, AUDIO_S16SYS, 1, RATE);
                if (ms) { SDL_LogDebug(SDL_LOG_CATEGORY_APPLICATION, "music: playing %s", path); return 0; }
            }
            SDL_Log("music: skipped %s (unreadable MP3)", path);
            continue;
        }
        mf = fopen(path, "rb");
        unsigned char h[12], ck[8];
        int ch = 0, rate = 0, bits = 0;
        if (!mf || fread(h, 1, 12, mf) != 12 || memcmp(h, "RIFF", 4) || memcmp(h + 8, "WAVE", 4)) continue;
        while (fread(ck, 1, 8, mf) == 8) { /* chunks until "data" */
            long sz = ck[4] | ck[5] << 8 | ck[6] << 16 | (long)ck[7] << 24;
            if (!memcmp(ck, "fmt ", 4)) {
                unsigned char f[16];
                if (sz < 16 || fread(f, 1, 16, mf) != 16) break;
                ch = f[2] | f[3] << 8;
                rate = f[4] | f[5] << 8 | f[6] << 16 | f[7] << 24;
                bits = f[14] | f[15] << 8;
                fseek(mf, sz - 16 + (sz & 1), SEEK_CUR);
            } else if (!memcmp(ck, "data", 4)) {
                if (bits != 16 || ch < 1 || ch > 2 || rate < 8000) break;
                ms = SDL_NewAudioStream(AUDIO_S16LSB, (Uint8)ch, rate, AUDIO_S16SYS, 1, RATE);
                mf_left = sz;
                if (ms) { SDL_LogDebug(SDL_LOG_CATEGORY_APPLICATION, "music: playing %s", path); return 0; }
                break;
            } else fseek(mf, sz + (sz & 1), SEEK_CUR);
        }
        SDL_Log("music: skipped %s (not 16-bit PCM WAV)", path);
    }
    close_track();
    return -1;
}

/* next chunk of the current track as 16-bit PCM; 0 = end of the track */
static int track_read(unsigned char *raw, int max)
{
    if (mp3_open) {
        int frames = max / (2 * (int)mp3.channels);
        return (int)drmp3_read_pcm_frames_s16(&mp3, (drmp3_uint64)frames, (drmp3_int16 *)raw) * 2 * (int)mp3.channels;
    }
    size_t want = mf_left < (long)max ? (size_t)mf_left : (size_t)max, rd = mf && want ? fread(raw, 1, want, mf) : 0;
    mf_left = rd ? mf_left - (long)rd : 0;
    return (int)rd;
}

static void callback(void *u, Uint8 *stream, int len)
{
    int16_t *o = (int16_t *)stream;
    int n = len / 2, k = 0;
    static int16_t mus[2048];
    int got = 0;
    if (music_on && nplay && n <= 2048) {
        while (got < n) {
            if (!ms && open_track()) { nplay = 0; break; } /* nothing playable: stop trying */
            int r = SDL_AudioStreamGet(ms, mus + got, (n - got) * 2);
            if (r > 0) { got += r / 2; continue; }
            static unsigned char raw[4096];
            int rd = track_read(raw, sizeof raw);
            if (rd > 0) { SDL_AudioStreamPut(ms, raw, rd); continue; }
            SDL_AudioStreamFlush(ms); /* end of the track: drain what is left, then the next one */
            if (SDL_AudioStreamAvailable(ms) > 0) continue;
            if (open_track()) { nplay = 0; break; }
        }
    }
    for (; k < n; k++) {
        int v = k < got ? (mus[k] * music_gain) >> 8 : 0;
        if (remaining > 0) { v += (*playing++ * gain) >> 8; remaining--; }
        o[k] = (int16_t)(v > 32767 ? 32767 : v < -32768 ? -32768 : v);
    }
    (void)u;
}

void snd_music_dir(const char *data_dir) { snprintf(music_dir, sizeof music_dir, "%s/background-menu", data_dir); }

static int quad(int v) { return v * v * 256 / 100; } /* 0..10 -> 0..256: quadratic, the ear perceives it better */

static void apply_levels(void)
{
    int m = lv_mute ? 0 : lv_master;
    gain = quad(m * lv_effects) / 100;
    music_gain = quad(m * lv_music) / 100;
}

static void scan(void) /* the folder's tracks; names turned off stay off */
{
    ntracks = 0;
    DIR *d = opendir(music_dir);
    struct dirent *e;
    while (d && (e = readdir(d)) && ntracks < MAX_TRACKS) {
        const char *x = strrchr(e->d_name, '.');
        if (x && (!SDL_strcasecmp(x, ".mp3") || !SDL_strcasecmp(x, ".wav")) && strlen(e->d_name) < sizeof tracks[0])
            strcpy(tracks[ntracks++], e->d_name);
    }
    if (d) closedir(d);
    qsort(tracks, (size_t)ntracks, sizeof tracks[0], (int (*)(const void *, const void *))strcmp);
    for (int i = 0; i < ntracks; i++) {
        track_on[i] = 1;
        for (int k = 0; k < noff; k++) if (!strcmp(off_names[k], tracks[i])) track_on[i] = 0;
    }
    scanned = 1;
    SDL_Log("music: %d tracks in %s", ntracks, music_dir);
}

static void rebuild_order(void)
{
    nplay = 0;
    for (int i = 0; i < ntracks; i++) if (track_on[i]) play_order[nplay++] = i;
    for (int i = nplay - 1; shuffle_on && i > 0; i--) { int j = rand() % (i + 1), t = play_order[i]; play_order[i] = play_order[j]; play_order[j] = t; }
    play_i = 0;
    close_track();
}

void snd_levels(int master, int effects, int music, int mute_all)
{
    if (dev) SDL_LockAudioDevice(dev);
    lv_master = master; lv_effects = effects; lv_music = music; lv_mute = mute_all;
    apply_levels();
    if (dev) SDL_UnlockAudioDevice(dev);
}

void snd_music(int on, int shuffle)
{
    if (dev) SDL_LockAudioDevice(dev);
    int was = music_on, order = shuffle != shuffle_on;
    music_on = on;
    shuffle_on = shuffle;
    if (music_on && !was) scan(); /* (re)reads the folder: tracks added from the PC show up */
    if (music_on && (!was || order)) rebuild_order();
    if (!music_on) close_track();
    if (dev) SDL_UnlockAudioDevice(dev);
}

int snd_tracks(void)
{
    if (!scanned) { if (dev) SDL_LockAudioDevice(dev); scan(); if (dev) SDL_UnlockAudioDevice(dev); }
    return ntracks;
}
const char *snd_track_name(int i) { return i >= 0 && i < ntracks ? tracks[i] : ""; }
int snd_track_on(int i) { return i >= 0 && i < ntracks && track_on[i]; }

void snd_track_toggle(int i)
{
    if (i < 0 || i >= ntracks) return;
    if (dev) SDL_LockAudioDevice(dev);
    track_on[i] ^= 1;
    int k = 0;
    while (k < noff && strcmp(off_names[k], tracks[i])) k++;
    if (!track_on[i] && k == noff && noff < MAX_TRACKS) strcpy(off_names[noff++], tracks[i]);
    if (track_on[i] && k < noff) off_names[k][0] = 0; /* on again: forgotten */
    if (music_on) rebuild_order();
    if (dev) SDL_UnlockAudioDevice(dev);
}

void snd_track_off(const char *name)
{
    if (noff < MAX_TRACKS && strlen(name) < sizeof off_names[0]) strcpy(off_names[noff++], name);
}
int snd_off_count(void) { return noff; }
const char *snd_off_name(int i) { return i >= 0 && i < noff ? off_names[i] : ""; }

/* durations in s: navigate, back, confirm, error, snap, open */
static const float DUR[NSOUNDS] = {0.025f, 0.08f, 0.15f, 0.2f, 0.14f, 0.07f};

static void generate(void)
{
    uint32_t seed = 12345;
    for (int s = 0; s < NSOUNDS; s++) {
        int n = (int)(DUR[s] * RATE);
        float phase = 0;
        size[s] = n;
        for (int i = 0; i < n; i++) {
            float t = (float)i / RATE, v = 0, f = 0, env = 0;
            switch (s) {
            case SND_NAVIGATE: f = 1900; env = expf(-t / 0.006f) * 0.35f; break;          /* short click */
            case SND_BACK: f = 700 - 4000 * t; env = expf(-t / 0.03f) * 0.4f; break;   /* goes down */
            case SND_CONFIRM: f = t < 0.06f ? 880 : 1320; env = expf(-(t < 0.06f ? t : t - 0.06f) / 0.035f) * 0.35f; break;
            case SND_ERROR: f = 170; env = fmodf(t, 0.1f) < 0.07f ? expf(-fmodf(t, 0.1f) / 0.05f) * 0.18f : 0; break;
            case SND_SNAP: f = 120 - 350 * t; env = expf(-t / 0.04f) * 0.5f; break;  /* low thud */
            case SND_OPEN: f = 450 + 7000 * t; env = sinf(PI * t / DUR[SND_OPEN]) * 0.25f; break;
            }
            phase = fmodf(phase + 2 * PI * f / RATE, 2 * PI);
            if (s == SND_CONFIRM) v = asinf(sinf(phase)) * (2 / PI) * env;      /* triangle */
            else if (s == SND_ERROR) v = (phase < PI ? 1.0f : -1.0f) * env;         /* square */
            else v = sinf(phase) * env;
            if (s == SND_SNAP) { /* + noise click at the start */
                seed = seed * 1664525u + 1013904223u;
                v += ((float)((seed >> 9) & 0xFFFF) / 32768.0f - 1) * expf(-t / 0.006f) * 0.3f;
            }
            if (i > n - 32) v *= (float)(n - i) / 32; /* no click at the end */
            swatches[s][i] = (int16_t)(fmaxf(-1, fminf(1, v)) * 32000);
        }
    }
    generated = 1;
}

void snd_init(void)
{
    if (dev) return;
    if (!generated) generate();
    if (SDL_InitSubSystem(SDL_INIT_AUDIO)) { SDL_Log("sound: %s", SDL_GetError()); return; }
    SDL_AudioSpec q, r;
    SDL_zero(q);
    q.freq = RATE;
    q.format = AUDIO_S16SYS;
    q.channels = 1;
    q.samples = 512; /* ~23 ms */
    q.callback = callback;
    dev = SDL_OpenAudioDevice(NULL, 0, &q, &r, 0);
    if (!dev) { SDL_Log("sound: %s", SDL_GetError()); SDL_QuitSubSystem(SDL_INIT_AUDIO); return; }
    SDL_PauseAudioDevice(dev, 0);
}


void snd_play(int s)
{
    if (!dev || !gain || s < 0 || s >= NSOUNDS) return;
    SDL_LockAudioDevice(dev);
    playing = swatches[s];
    remaining = size[s];
    SDL_UnlockAudioDevice(dev);
}

void snd_close(void)
{
    if (!dev) return;
    SDL_CloseAudioDevice(dev);
    dev = 0;
    remaining = 0;
    close_track(); /* the music stops when a game starts */
    SDL_QuitSubSystem(SDL_INIT_AUDIO);
}
