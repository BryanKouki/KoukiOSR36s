#include "gl.h"

#ifdef KOUKI_DESKTOP
#define X(T, n) T n;
KOUKI_GL_FUNCS(X)
#undef X

int gl_load(void)
{
    int missing = 0;
#define X(T, n)                                       \
    n = (T)SDL_GL_GetProcAddress(#n);                 \
    if (!n) {                                         \
        SDL_Log("GL: falta %s", #n);                  \
        missing++;                                      \
    }
    KOUKI_GL_FUNCS(X)
#undef X
    return missing;
}
#else
int gl_load(void) { return 0; }
#endif
