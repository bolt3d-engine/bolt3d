// SPIKE: throwaway. EGL and ANativeWindow by P/Invoke, enough for one OpenGL ES 3.0 context per surface.
using System.Runtime.InteropServices;

namespace BoltAndroid;

internal static unsafe class Egl
{
    const string Lib = "libEGL.so";
    public const int EGL_NONE = 0x3038, EGL_RED_SIZE = 0x3024, EGL_GREEN_SIZE = 0x3023, EGL_BLUE_SIZE = 0x3022,
        EGL_ALPHA_SIZE = 0x3021, EGL_DEPTH_SIZE = 0x3025, EGL_STENCIL_SIZE = 0x3026, EGL_RENDERABLE_TYPE = 0x3040,
        EGL_OPENGL_ES3_BIT = 0x0040, EGL_SURFACE_TYPE = 0x3033, EGL_WINDOW_BIT = 0x0004, EGL_PBUFFER_BIT = 0x0001,
        EGL_CONTEXT_CLIENT_VERSION = 0x3098, EGL_WIDTH = 0x3057, EGL_HEIGHT = 0x3056, EGL_NATIVE_VISUAL_ID = 0x302E;

    [DllImport(Lib)] public static extern nint eglGetDisplay(nint display);
    [DllImport(Lib)] public static extern int eglInitialize(nint display, int* major, int* minor);
    [DllImport(Lib)] public static extern int eglChooseConfig(nint display, int* attribs, nint* configs, int size, int* count);
    [DllImport(Lib)] public static extern int eglGetConfigAttrib(nint display, nint config, int attribute, int* value);
    [DllImport(Lib)] public static extern nint eglCreateContext(nint display, nint config, nint share, int* attribs);
    [DllImport(Lib)] public static extern nint eglCreateWindowSurface(nint display, nint config, nint window, int* attribs);
    [DllImport(Lib)] public static extern nint eglCreatePbufferSurface(nint display, nint config, int* attribs);
    [DllImport(Lib)] public static extern int eglMakeCurrent(nint display, nint draw, nint read, nint context);
    [DllImport(Lib)] public static extern int eglSwapBuffers(nint display, nint surface);
    [DllImport(Lib)] public static extern int eglSwapInterval(nint display, int interval);
    [DllImport(Lib)] public static extern int eglDestroySurface(nint display, nint surface);
    [DllImport(Lib)] public static extern int eglDestroyContext(nint display, nint context);
    [DllImport(Lib)] public static extern int eglQuerySurface(nint display, nint surface, int attribute, int* value);
    [DllImport(Lib)] public static extern int eglGetError();
    [DllImport(Lib)] public static extern nint eglGetProcAddress([MarshalAs(UnmanagedType.LPStr)] string name);

    [DllImport("libandroid.so")] public static extern nint ANativeWindow_fromSurface(nint env, nint surface);
    [DllImport("libandroid.so")] public static extern void ANativeWindow_release(nint window);
    [DllImport("libandroid.so")] public static extern int ANativeWindow_setBuffersGeometry(nint window, int w, int h, int format);

    static nint s_display, s_config;

    /// <summary>The display and one RGBA8888 config with depth 24 and stencil 8, for windows and pbuffers.</summary>
    public static (nint Display, nint Config) Setup()
    {
        if (s_display != 0) return (s_display, s_config);
        var display = eglGetDisplay(0);
        int major, minor;
        if (eglInitialize(display, &major, &minor) == 0) throw new InvalidOperationException($"eglInitialize: 0x{eglGetError():X}");
        int* attribs = stackalloc int[]
        {
            EGL_RENDERABLE_TYPE, EGL_OPENGL_ES3_BIT, EGL_SURFACE_TYPE, EGL_WINDOW_BIT | EGL_PBUFFER_BIT,
            EGL_RED_SIZE, 8, EGL_GREEN_SIZE, 8, EGL_BLUE_SIZE, 8, EGL_ALPHA_SIZE, 8,
            EGL_DEPTH_SIZE, 24, EGL_STENCIL_SIZE, 8, EGL_NONE,
        };
        nint config;
        int count;
        if (eglChooseConfig(display, attribs, &config, 1, &count) == 0 || count == 0)
            throw new InvalidOperationException($"eglChooseConfig: 0x{eglGetError():X}");
        s_display = display;
        s_config = config;
        return (display, config);
    }

    public static nint CreateContext(nint share)
    {
        var (display, config) = Setup();
        int* attribs = stackalloc int[] { EGL_CONTEXT_CLIENT_VERSION, 3, EGL_NONE };
        var context = eglCreateContext(display, config, share, attribs);
        if (context == 0) throw new InvalidOperationException($"eglCreateContext: 0x{eglGetError():X}");
        return context;
    }

    public static nint CreatePbuffer(int width, int height)
    {
        var (display, config) = Setup();
        int* attribs = stackalloc int[] { EGL_WIDTH, width, EGL_HEIGHT, height, EGL_NONE };
        var surface = eglCreatePbufferSurface(display, config, attribs);
        if (surface == 0) throw new InvalidOperationException($"eglCreatePbufferSurface: 0x{eglGetError():X}");
        return surface;
    }

    public static nint CreateWindowSurface(nint nativeWindow)
    {
        var (display, config) = Setup();
        int format;
        eglGetConfigAttrib(display, config, EGL_NATIVE_VISUAL_ID, &format);
        ANativeWindow_setBuffersGeometry(nativeWindow, 0, 0, format);
        var surface = eglCreateWindowSurface(display, config, nativeWindow, null);
        if (surface == 0) throw new InvalidOperationException($"eglCreateWindowSurface: 0x{eglGetError():X}");
        return surface;
    }

    public static (int W, int H) Size(nint surface)
    {
        int w, h;
        eglQuerySurface(s_display, surface, EGL_WIDTH, &w);
        eglQuerySurface(s_display, surface, EGL_HEIGHT, &h);
        return (w, h);
    }
}
