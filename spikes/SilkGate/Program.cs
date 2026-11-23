// Throwaway dependency-gate spike. Not part of the engine.
using System.Diagnostics;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using StbImageSharp;
using StbImageWriteSharp;
using StbTrueTypeSharp;

var failures = new List<string>();
void Check(string name, bool ok, string detail)
{
    Console.WriteLine($"[{(ok ? "PASS" : "FAIL")}] {name}: {detail}");
    if (!ok) failures.Add(name);
}

try { StbGate(); } catch (Exception e) { Check("Stb gate", false, e.ToString()); }
try { SilkGate(); } catch (Exception e) { Check("Silk gate", false, e.ToString()); }

Console.WriteLine(failures.Count == 0 ? "ALL GATES PASSED" : "FAILED: " + string.Join(", ", failures));
return failures.Count == 0 ? 0 : 1;

void StbGate()
{
    const int w = 8, h = 4;
    var rgba = new byte[w * h * 4];
    for (int i = 0; i < w * h; i++)
    {
        rgba[i * 4] = (byte)(i * 8); rgba[i * 4 + 1] = 128; rgba[i * 4 + 2] = 255; rgba[i * 4 + 3] = 255;
    }
    var writer = new ImageWriter();
    foreach (var (ext, write) in new (string, Action<Stream>)[]
    {
        ("bmp", s => writer.WriteBmp(rgba, w, h, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, s)),
        ("png", s => writer.WritePng(rgba, w, h, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, s)),
        ("jpg", s => writer.WriteJpg(rgba, w, h, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, s, 90)),
    })
    {
        using var ms = new MemoryStream();
        write(ms);
        ms.Position = 0;
        var img = ImageResult.FromStream(ms, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        Check($"Decode {ext}", img.Width == w && img.Height == h, $"{img.Width}x{img.Height}, {ms.Length} bytes encoded");
    }

    var font = File.ReadAllBytes("C:/Windows/Fonts/arial.ttf");
    const int pw = 512, ph = 512, first = 32, count = 95;
    var pixels = new byte[pw * ph];
    var baked = new StbTrueType.stbtt_bakedchar[count];
    int rows;
    unsafe
    {
        fixed (byte* f = font)
        fixed (byte* p = pixels)
        fixed (StbTrueType.stbtt_bakedchar* c = baked)
            rows = StbTrueType.stbtt_BakeFontBitmap(f, 0, 32f, p, pw, ph, first, count, c);
    }
    int nonZero = pixels.Count(b => b != 0);
    Check("Bake TrueType", rows > 0 && nonZero > 0, $"{count} glyphs into {pw}x{ph}, rows used={rows}, non-zero pixels={nonZero}, 'A' box={baked['A' - first].x0},{baked['A' - first].y0}-{baked['A' - first].x1},{baked['A' - first].y1}");
}

void SilkGate()
{
    var opts = WindowOptions.Default with
    {
        Size = new Vector2D<int>(640, 360),
        Title = "SilkGate",
        API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.ForwardCompatible, new APIVersion(3, 3)),
        VSync = true,
    };
    using var win = Window.Create(opts);
    win.Initialize();
    var gl = GL.GetApi(win);
    string version = gl.GetStringS(StringName.Version);
    Console.WriteLine($"GL_VERSION: {version}");
    Console.WriteLine($"GL_RENDERER: {gl.GetStringS(StringName.Renderer)}");
    Check("OpenGL 3.3 core", ParseOk(version), version);

    using var input = win.CreateInput();
    Console.WriteLine($"Keyboards={input.Keyboards.Count} Mice={input.Mice.Count} Gamepads={input.Gamepads.Count} Joysticks={input.Joysticks.Count}");
    foreach (var g in input.Gamepads) Console.WriteLine($"  gamepad: {g.Name}");
    foreach (var k in input.Keyboards) { Console.WriteLine($"  keyboard: {k.Name}"); k.KeyDown += (_, key, _) => Console.WriteLine($"key down {key}"); }
    foreach (var m in input.Mice) { Console.WriteLine($"  mouse: {m.Name}"); m.MouseMove += (_, p) => Console.WriteLine($"mouse {p}"); }
    input.ConnectionChanged += (d, c) => Console.WriteLine($"{(c ? "connected" : "disconnected")}: {d.Name}");
    Check("Input context", input.Keyboards.Count >= 1 && input.Mice.Count >= 1, $"keyboards={input.Keyboards.Count}, mice={input.Mice.Count}, gamepads={input.Gamepads.Count}");

    // Hidden window sharing the first window's context.
    var hiddenOpts = opts with { IsVisible = false, Title = "SilkGateHidden", SharedContext = win.GLContext };
    using var hidden = Window.Create(hiddenOpts);
    hidden.Initialize();
    var gl2 = GL.GetApi(hidden);
    hidden.MakeCurrent();
    uint tex = gl2.GenTexture();
    gl2.BindTexture(TextureTarget.Texture2D, tex);
    var px = new byte[] { 255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 255, 255, 255, 255 };
    unsafe { fixed (byte* p = px) gl2.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, 2, 2, 0, PixelFormat.Rgba, PixelType.UnsignedByte, p); }
    gl2.Finish();

    win.MakeCurrent();
    gl.BindTexture(TextureTarget.Texture2D, tex);
    gl.GetTexLevelParameter(TextureTarget.Texture2D, 0, GetTextureParameter.TextureWidth, out int tw);
    gl.GetTexLevelParameter(TextureTarget.Texture2D, 0, GetTextureParameter.TextureHeight, out int th);
    Check("Shared context texture", gl.GetError() == GLEnum.NoError && tw == 2 && th == 2 && gl.IsTexture(tex), $"texture {tex} created in hidden ctx, bound in visible ctx, size {tw}x{th}");

    win.MakeCurrent();
    var sw = Stopwatch.StartNew();
    int frames = 0;
    byte[] center = new byte[4];
    while (sw.Elapsed.TotalSeconds < 2 && !win.IsClosing)
    {
        win.DoEvents();
        gl.ClearColor(1f, 0f, 0f, 1f);
        gl.Clear(ClearBufferMask.ColorBufferBit);
        unsafe { fixed (byte* p = center) gl.ReadPixels(320, 180, 1, 1, PixelFormat.Rgba, PixelType.UnsignedByte, p); }
        win.SwapBuffers();
        frames++;
    }
    Check("Clear red", center[0] == 255 && center[1] == 0 && center[2] == 0, $"{frames} frames in 2s, read-back centre pixel RGBA={center[0]},{center[1]},{center[2]},{center[3]}");
    gl.DeleteTexture(tex);
}

static bool ParseOk(string v)
{
    var parts = v.Split(' ')[0].Split('.');
    return int.TryParse(parts[0], out var maj) && int.TryParse(parts[1], out var min) && (maj > 3 || (maj == 3 && min >= 3));
}
