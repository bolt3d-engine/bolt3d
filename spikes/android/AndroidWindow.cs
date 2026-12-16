// SPIKE: throwaway. A Silk.NET window over an Android surface (or a pbuffer for Bolt's hidden device window), so that
// Bolt's Window class runs unchanged apart from three small hooks.
using Silk.NET.Core;
using Silk.NET.Core.Contexts;
using Silk.NET.Maths;
using Silk.NET.Windowing;

namespace BoltAndroid;

internal sealed class AndroidPlatform : IWindowPlatform
{
    public static readonly AndroidPlatform Instance = new();
    public bool IsViewOnly => false;
    public bool IsApplicable => true;
    public IView GetView(ViewOptions? opts = null) => throw new NotSupportedException();
    public IWindow CreateWindow(WindowOptions opts) => new AndroidWindow(opts);
    public IMonitor GetMainMonitor() => null;
    public IEnumerable<IMonitor> GetMonitors() => [];
    public bool IsSourceOfView(IView view) => view is AndroidWindow;
    public void ClearContexts() { }
}

internal sealed unsafe class AndroidWindow : IWindow, IGLContext
{
    readonly WindowOptions _options;
    readonly bool _hidden;   // Bolt's device window: a 16x16 pbuffer
    nint _context, _surface;
    int _generation = -1;
    Vector2D<int> _size;
    bool _closing, _initialized;
    readonly System.Diagnostics.Stopwatch _time = System.Diagnostics.Stopwatch.StartNew();

    public static AndroidWindow Hidden { get; private set; }
    public static AndroidWindow Main { get; private set; }

    public AndroidWindow(WindowOptions options)
    {
        _options = options;
        _hidden = !options.IsVisible && options.SharedContext is null;
        _size = options.Size;
        VSync = options.VSync;
        Title = options.Title;
    }

    public void Initialize()
    {
        var share = (_options.SharedContext as AndroidWindow)?._context ?? 0;
        _context = Egl.CreateContext(share);
        if (_hidden)
        {
            _surface = Egl.CreatePbuffer(16, 16);
            _size = new(16, 16);
            Hidden = this;
        }
        else
        {
            Main = this;
            AttachSurface();
        }
        MakeCurrent();
        _initialized = true;
        Load?.Invoke();
    }

    /// <summary>Waits for the activity's surface and draws into it.</summary>
    void AttachSurface()
    {
        var (window, generation) = Screen.Wait();
        _surface = Egl.CreateWindowSurface(window);
        _generation = generation;
        var (w, h) = Egl.Size(_surface);
        bool changed = w != _size.X || h != _size.Y;
        _size = new(w, h);
        if (_initialized) MakeCurrent();
        if (changed && _initialized)
        {
            Resize?.Invoke(_size);
            FramebufferResize?.Invoke(_size);
        }
    }

    /// <summary>The surface went (app in the background) or changed: let go of it and wait for the next.</summary>
    void CheckSurface()
    {
        if (_hidden || Screen.Generation == _generation) return;
        var (display, _) = Egl.Setup();
        Egl.eglMakeCurrent(display, 0, 0, 0);
        Egl.eglDestroySurface(display, _surface);
        _surface = 0;
        FocusChanged?.Invoke(false);
        Screen.Released(_generation);
        AttachSurface();
        FocusChanged?.Invoke(true);
    }

    // IGLContext
    public nint Handle => _context;
    public IGLContextSource Source => this;
    public bool IsCurrent => true;
    public nint GetProcAddress(string proc, int? slot = null)
    {
        var p = Egl.eglGetProcAddress(proc);
        if (p == 0) NativeLibraryTryGet(proc, out p);
        return p;
    }
    public bool TryGetProcAddress(string proc, out nint addr, int? slot = null) => (addr = GetProcAddress(proc, slot)) != 0;
    static nint s_gles;
    static void NativeLibraryTryGet(string proc, out nint p)
    {
        if (s_gles == 0) s_gles = System.Runtime.InteropServices.NativeLibrary.Load("libGLESv3.so");
        System.Runtime.InteropServices.NativeLibrary.TryGetExport(s_gles, proc, out p);
    }
    public void SwapInterval(int interval) => Egl.eglSwapInterval(Egl.Setup().Display, interval);
    public void SwapBuffers()
    {
        CheckSurface();
        Egl.eglSwapBuffers(Egl.Setup().Display, _surface);
    }
    public void MakeCurrent() => Egl.eglMakeCurrent(Egl.Setup().Display, _surface, _surface, _context);
    public void Clear() => Egl.eglMakeCurrent(Egl.Setup().Display, 0, 0, 0);

    // IGLContextSource
    public IGLContext GLContext => this;

    // IView / IWindow
    public void DoEvents()
    {
        CheckSurface();
        if (!_hidden) AndroidInput.Pump(this);
    }
    public void ContinueEvents() { }
    public void Reset() { }
    public void Focus() { }
    public void Close() => _closing = true;
    public void DoRender() => Render?.Invoke(0);
    public void DoUpdate() => Update?.Invoke(0);
    public void Run(Action onFrame) => throw new NotSupportedException();
    public object Invoke(Delegate d, params object[] args) => d.DynamicInvoke(args);
    public Vector2D<int> PointToClient(Vector2D<int> point) => point;
    public Vector2D<int> PointToScreen(Vector2D<int> point) => point;
    public Vector2D<int> PointToFramebuffer(Vector2D<int> point) => point;
    public void Dispose()
    {
        var (display, _) = Egl.Setup();
        Egl.eglMakeCurrent(display, 0, 0, 0);
        if (_surface != 0) Egl.eglDestroySurface(display, _surface);
        if (_context != 0) Egl.eglDestroyContext(display, _context);
        _surface = _context = 0;
    }

    public bool IsClosing { get => _closing; set => _closing = value; }
    public double Time => _time.Elapsed.TotalSeconds;
    public Vector2D<int> FramebufferSize => _size;
    public bool IsInitialized => _initialized;
    public INativeWindow Native => null;
    public IVkSurface VkSurface => null;
    public int? PreferredDepthBufferBits => 24;
    public int? PreferredStencilBufferBits => 8;
    public Vector4D<int>? PreferredBitDepth => null;
    public int? Samples => null;
    public GraphicsAPI API => _options.API;
    public VideoMode VideoMode => VideoMode.Default;
    public bool ShouldSwapAutomatically { get; set; }
    public bool IsEventDriven { get; set; }
    public bool IsContextControlDisabled { get; set; }
    public bool VSync { get; set; }
    public double FramesPerSecond { get; set; }
    public double UpdatesPerSecond { get; set; }
    public Vector2D<int> Size { get => _size; set { } }
    public Vector2D<int> Position { get; set; }
    public string Title { get; set; }
    public WindowState WindowState { get; set; } = WindowState.Fullscreen;
    public WindowBorder WindowBorder { get; set; }
    public bool IsVisible { get; set; } = true;
    public bool TopMost { get; set; }
    public bool TransparentFramebuffer => false;
    public Rectangle<int> BorderSize => default;
    public IWindowHost Parent => null;
    public IMonitor Monitor { get => null; set { } }
    public IGLContext SharedContext => (_options.SharedContext as AndroidWindow);
    public string WindowClass => "bolt";
    public Silk.NET.Core.RawImage? Icon => null;

    public IWindow CreateWindow(WindowOptions opts) => new AndroidWindow(opts);
    public void SetWindowIcon(ReadOnlySpan<RawImage> icons) { }

    public event Action<Vector2D<int>> Resize;
    public event Action<Vector2D<int>> FramebufferResize;
    public event Action Closing;
    public event Action<bool> FocusChanged;
    public event Action Load;
    public event Action<double> Update;
    public event Action<double> Render;
    public event Action<Vector2D<int>> Move;
    public event Action<WindowState> StateChanged;
    public event Action<string[]> FileDrop;
}
