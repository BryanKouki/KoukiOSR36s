/* GLES2 on both targets.
 * Device: links straight to libGLESv2 (libMali). Desktop (Windows): pointers loaded through SDL. */
#ifndef KOUKI_GL_H
#define KOUKI_GL_H

#ifdef KOUKI_DESKTOP
#define GL_GLES_PROTOTYPES 0
#endif
#include <SDL.h>
/* copies of the Khronos headers shipped with SDL (both targets, no system dependency) */
#include <SDL_opengles2_khrplatform.h>
#include <SDL_opengles2_gl2platform.h>
#include <SDL_opengles2_gl2.h>
#include <SDL_opengles2_gl2ext.h>

#define KOUKI_GL_FUNCS(X)                                                           \
    X(PFNGLACTIVETEXTUREPROC, glActiveTexture)                                      \
    X(PFNGLATTACHSHADERPROC, glAttachShader)                                        \
    X(PFNGLBINDATTRIBLOCATIONPROC, glBindAttribLocation)                            \
    X(PFNGLBINDBUFFERPROC, glBindBuffer)                                            \
    X(PFNGLBINDFRAMEBUFFERPROC, glBindFramebuffer)                                  \
    X(PFNGLBINDRENDERBUFFERPROC, glBindRenderbuffer)                                \
    X(PFNGLBINDTEXTUREPROC, glBindTexture)                                          \
    X(PFNGLBLENDFUNCPROC, glBlendFunc)                                              \
    X(PFNGLBUFFERDATAPROC, glBufferData)                                            \
    X(PFNGLBUFFERSUBDATAPROC, glBufferSubData)                                      \
    X(PFNGLCHECKFRAMEBUFFERSTATUSPROC, glCheckFramebufferStatus)                    \
    X(PFNGLCLEARPROC, glClear)                                                      \
    X(PFNGLCLEARCOLORPROC, glClearColor)                                            \
    X(PFNGLCOMPILESHADERPROC, glCompileShader)                                      \
    X(PFNGLCREATEPROGRAMPROC, glCreateProgram)                                      \
    X(PFNGLCREATESHADERPROC, glCreateShader)                                        \
    X(PFNGLCULLFACEPROC, glCullFace)                                                \
    X(PFNGLDEPTHFUNCPROC, glDepthFunc)                                              \
    X(PFNGLDEPTHMASKPROC, glDepthMask)                                              \
    X(PFNGLDISABLEPROC, glDisable)                                                  \
    X(PFNGLDISABLEVERTEXATTRIBARRAYPROC, glDisableVertexAttribArray)                \
    X(PFNGLDRAWARRAYSPROC, glDrawArrays)                                            \
    X(PFNGLDRAWELEMENTSPROC, glDrawElements)                                        \
    X(PFNGLENABLEPROC, glEnable)                                                    \
    X(PFNGLENABLEVERTEXATTRIBARRAYPROC, glEnableVertexAttribArray)                  \
    X(PFNGLFINISHPROC, glFinish)                                                    \
    X(PFNGLFRAMEBUFFERRENDERBUFFERPROC, glFramebufferRenderbuffer)                  \
    X(PFNGLFRAMEBUFFERTEXTURE2DPROC, glFramebufferTexture2D)                        \
    X(PFNGLGENBUFFERSPROC, glGenBuffers)                                            \
    X(PFNGLGENFRAMEBUFFERSPROC, glGenFramebuffers)                                  \
    X(PFNGLGENRENDERBUFFERSPROC, glGenRenderbuffers)                                \
    X(PFNGLGENTEXTURESPROC, glGenTextures)                                          \
    X(PFNGLGETERRORPROC, glGetError)                                                \
    X(PFNGLGETPROGRAMINFOLOGPROC, glGetProgramInfoLog)                              \
    X(PFNGLGETPROGRAMIVPROC, glGetProgramiv)                                        \
    X(PFNGLGETSHADERINFOLOGPROC, glGetShaderInfoLog)                                \
    X(PFNGLGETSHADERIVPROC, glGetShaderiv)                                          \
    X(PFNGLGETSTRINGPROC, glGetString)                                              \
    X(PFNGLGETUNIFORMLOCATIONPROC, glGetUniformLocation)                            \
    X(PFNGLLINKPROGRAMPROC, glLinkProgram)                                          \
    X(PFNGLPIXELSTOREIPROC, glPixelStorei)                                          \
    X(PFNGLPOLYGONOFFSETPROC, glPolygonOffset)                                      \
    X(PFNGLREADPIXELSPROC, glReadPixels)                                            \
    X(PFNGLRENDERBUFFERSTORAGEPROC, glRenderbufferStorage)                          \
    X(PFNGLSCISSORPROC, glScissor)                                                  \
    X(PFNGLSHADERSOURCEPROC, glShaderSource)                                        \
    X(PFNGLTEXSUBIMAGE2DPROC, glTexSubImage2D)                                      \
    X(PFNGLTEXIMAGE2DPROC, glTexImage2D)                                            \
    X(PFNGLTEXPARAMETERIPROC, glTexParameteri)                                      \
    X(PFNGLUNIFORM1FPROC, glUniform1f)                                              \
    X(PFNGLUNIFORM1IPROC, glUniform1i)                                              \
    X(PFNGLUNIFORM2FPROC, glUniform2f)                                              \
    X(PFNGLUNIFORM3FPROC, glUniform3f)                                              \
    X(PFNGLUNIFORM4FPROC, glUniform4f)                                              \
    X(PFNGLUNIFORMMATRIX4FVPROC, glUniformMatrix4fv)                                \
    X(PFNGLUSEPROGRAMPROC, glUseProgram)                                            \
    X(PFNGLVERTEXATTRIBPOINTERPROC, glVertexAttribPointer)                          \
    X(PFNGLVIEWPORTPROC, glViewport)

#ifdef KOUKI_DESKTOP
#define X(T, n) extern T n;
KOUKI_GL_FUNCS(X)
#undef X
#endif

int gl_load(void); /* 0 = ok */

#endif
