/* KoukiOS crash report for DSperate on the R36S (ARMv7). Linked into the dsperate binary by build_dsperate.py.
 *
 * Installed before main (constructor), so DSperate's own JIT fault handler (cpu/jit/runtime.cpp) records it as the
 * "previous handler" and passes on every SIGBUS/SIGSEGV that is not one of its fastmem sites. It writes to stderr
 * (koukios/game.log): signal, si_code (BUS_ADRALN = misaligned, BUS_ADRERR = no such address/page), fault address,
 * pc/lr/sp, the instruction word at pc, and the /proc/self/maps lines that hold pc, lr and the address. Then the
 * default action runs, so the exit code stays 128 + signal. Only write(2)/open/read: nothing that can deadlock. */
#define _GNU_SOURCE
#include <fcntl.h>
#include <signal.h>
#include <stdint.h>
#include <string.h>
#include <ucontext.h>
#include <unistd.h>

static void out(const char *s) { (void)!write(2, s, strlen(s)); }

static void hex(const char *label, uintptr_t v)
{
    char b[32];
    int n = 0;
    b[n++] = ' ';
    for (int i = 0; label[i] && n < 12; i++) b[n++] = label[i];
    b[n++] = '=';
    b[n++] = '0';
    b[n++] = 'x';
    for (int s = (int)sizeof v * 8 - 4; s >= 0; s -= 4) b[n++] = "0123456789abcdef"[(v >> s) & 15];
    b[n] = 0;
    out(b);
}

static char maps[65536];

static int readable(uintptr_t a, int len) /* is [a, a+len) in a readable mapping (from /proc/self/maps)? */
{
    for (const char *l = maps; *l;) {
        uintptr_t lo = 0, hi = 0;
        const char *p = l;
        while (*p && *p != '-') { lo = lo * 16 + (uintptr_t)(*p <= '9' ? *p - '0' : (*p | 32) - 'a' + 10); p++; }
        if (*p) p++;
        while (*p && *p != ' ') { hi = hi * 16 + (uintptr_t)(*p <= '9' ? *p - '0' : (*p | 32) - 'a' + 10); p++; }
        if (a >= lo && a + (uintptr_t)len <= hi) return p[1] == 'r';
        const char *e = strchr(l, '\n');
        if (!e) break;
        l = e + 1;
    }
    return 0;
}

static void map_line(const char *what, uintptr_t a) /* the maps line that contains a */
{
    for (const char *l = maps; *l;) {
        uintptr_t lo = 0, hi = 0;
        const char *p = l;
        while (*p && *p != '-') { lo = lo * 16 + (uintptr_t)(*p <= '9' ? *p - '0' : (*p | 32) - 'a' + 10); p++; }
        if (*p) p++;
        while (*p && *p != ' ') { hi = hi * 16 + (uintptr_t)(*p <= '9' ? *p - '0' : (*p | 32) - 'a' + 10); p++; }
        const char *e = strchr(l, '\n');
        if (a >= lo && a < hi) {
            out("crash: ");
            out(what);
            out(" in ");
            (void)!write(2, l, e ? (size_t)(e - l) : strlen(l));
            out("\n");
            return;
        }
        if (!e) break;
        l = e + 1;
    }
    out("crash: ");
    out(what);
    out(" in no mapping\n");
}

static void on_fault(int sig, siginfo_t *si, void *uctx)
{
    ucontext_t *uc = (ucontext_t *)uctx;
    int fd = open("/proc/self/maps", O_RDONLY);
    ssize_t n = fd >= 0 ? read(fd, maps, sizeof maps - 1) : 0;
    if (fd >= 0) close(fd);
    maps[n > 0 ? n : 0] = 0;
    out(sig == SIGBUS ? "crash: SIGBUS" : "crash: SIGSEGV");
    out(si->si_code == BUS_ADRALN && sig == SIGBUS ? " (BUS_ADRALN: misaligned access)"
        : si->si_code == BUS_ADRERR && sig == SIGBUS ? " (BUS_ADRERR: address/page does not exist)"
        : si->si_code == BUS_OBJERR && sig == SIGBUS ? " (BUS_OBJERR)"
        : si->si_code == SEGV_MAPERR && sig == SIGSEGV ? " (SEGV_MAPERR: unmapped)"
        : si->si_code == SEGV_ACCERR && sig == SIGSEGV ? " (SEGV_ACCERR: no permission)" : " (other code)");
    hex("code", (uintptr_t)si->si_code);
    hex("addr", (uintptr_t)si->si_addr);
#if defined(__arm__)
    uintptr_t pc = uc->uc_mcontext.arm_pc, lr = uc->uc_mcontext.arm_lr;
    hex("pc", pc);
    hex("lr", lr);
    hex("sp", uc->uc_mcontext.arm_sp);
    hex("cpsr", uc->uc_mcontext.arm_cpsr);
    hex("r0", uc->uc_mcontext.arm_r0);
    hex("r1", uc->uc_mcontext.arm_r1);
    hex("r2", uc->uc_mcontext.arm_r2);
    hex("r3", uc->uc_mcontext.arm_r3);
    if (readable(pc & ~(uintptr_t)1, 4)) hex("insn", (uc->uc_mcontext.arm_cpsr & 0x20) ? *(const uint16_t *)(pc & ~(uintptr_t)1)
                                                                                          : *(const uint32_t *)pc);
    out("\n");
    map_line("pc", pc);
    map_line("lr", lr);
#else
    out("\n");
#endif
    map_line("addr", (uintptr_t)si->si_addr);
    signal(sig, SIG_DFL); /* returns: the instruction runs again and the default action ends the process */
}

__attribute__((constructor)) static void koukios_crashlog_install(void)
{
    struct sigaction sa;
    memset(&sa, 0, sizeof sa);
    sa.sa_sigaction = on_fault;
    sa.sa_flags = SA_SIGINFO;
    sigemptyset(&sa.sa_mask);
    sigaction(SIGBUS, &sa, NULL);
    sigaction(SIGSEGV, &sa, NULL);
}
