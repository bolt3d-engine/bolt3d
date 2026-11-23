# Milestone 0, Track A: Engine Foundations Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A C# library that opens a window, reads input, and draws pixel-exact 2D shapes, images and text through a public low-level drawing layer, on OpenGL via Silk.NET.

**Architecture:** One package, `Bolt`. All OpenGL goes through an internal interface, `IGpuDevice`, with a real implementation over Silk.NET and a recording fake for tests. Public resources (`Texture`, `Shader`, `Geometry`, `RenderTarget`, `Font`) and the per-frame `Frame` object are written only against that interface. 2D drawing is a batcher on top of the public draw path.

**Tech Stack:** .NET 10, C#, Silk.NET 2.23.0 (`Silk.NET.Windowing`, `Silk.NET.Input`, `Silk.NET.OpenGL`), StbImageSharp, StbTrueTypeSharp, xUnit.

**Spec:** `docs/superpowers/specs/2026-11-23-blitz-engine-design.md` (sections "Architecture", "Milestone 0 in detail / Track A", "Testing"). Read it before starting.

**Sibling plan:** `docs/superpowers/plans/2026-11-23-m0-compiler-front-end.md` is independent of this one except that it needs Task 1 of this plan (the repository and solution) to exist.

## Global Constraints

- Target framework `net10.0`. Windows only for now; do not add Windows-only API calls or path assumptions.
- OpenGL 3.3 core profile. Built-in shaders use `#version 330 core` and nothing that OpenGL ES 3.0 cannot express.
- All Silk.NET types stay inside `src/Bolt/Graphics/Gpu/OpenGl/`, `src/Bolt/Window.cs` and `src/Bolt/Input/SilkInput.cs`. No Silk.NET type appears in any public signature.
- Public API is safe C#: no pointers in public signatures. `AllowUnsafeBlocks` is on for internals.
- Vector and matrix types are `System.Numerics`.
- All coordinates are physical pixels, origin top-left, Y down. Texture row 0 is the top row; texture coordinate (0,0) is the top-left of the image.
- Colours are 8-bit, written as given, no gamma conversion. Alpha is straight. Default blend is alpha blending.
- 2D is pixel-exact: whole-number coordinates land on exact pixels, no antialiasing, textures default to nearest filtering.
- Failures a user can cause throw exceptions whose message says what to do.
- **Dependency gaps:** if a library is missing or broken for something a task needs, stop that task and report to the owner with options. Write no workaround first. Unrelated tasks continue.
- Namespace root and package name: `Bolt` (working name).
- Commit after every task with the message given.

## Review Focus

1. A key pressed and released between two frames: `WasPressed` must be true for exactly one frame. (Test in Task 3.)
2. More 2D drawing in one frame than the batch buffers hold: everything is still drawn, in order. (Test in Task 6.)
3. Text containing a newline or a character outside the baked range: newline starts a new line; unknown characters draw as `?`; nothing throws. (Test in Task 8.)
4. Loading a missing or corrupt image or font: the exception names the path and says what was wrong. (Tests in Tasks 5 and 8.)
5. Window minimised or resized to zero size: no exception; the frame is skipped and the loop keeps running. (Test in Task 10.)

---

## File Structure

```
Bolt.sln
Directory.Build.props            net10.0, nullable, implicit usings, warnings as errors
.gitignore                       standard dotnet
src/Bolt/
  Bolt.csproj
  Color.cs  Rect.cs
  Diagnostics.cs                 runtime switch, log sink
  Window.cs  Frame.cs
  Input/  ButtonState.cs  Key.cs  MouseButton.cs  GamepadButton.cs  GamepadAxis.cs
          Keyboard.cs  Mouse.cs  Gamepad.cs  SilkInput.cs
  Graphics/
    GraphicsDevice.cs            process-wide holder of the current IGpuDevice
    GraphicsResource.cs          base class: dispose, leak queue
    Texture.cs  RenderTarget.cs  Shader.cs  Geometry.cs
    VertexLayout.cs  RenderState.cs  TextureEnums.cs
    Batcher.cs  Vertex2D.cs  BuiltInShaders.cs
    Gpu/  IGpuDevice.cs  GpuTypes.cs
          OpenGl/GlDevice.cs
  Text/  Font.cs  Assets/ProggyClean.ttf (embedded resource)
tests/Bolt.Tests/                unit tests, no GPU; contains FakeGpuDevice.cs
tests/Bolt.SmokeTests/           real window; trait Category=Gpu
samples/HelloWindow/  samples/Shapes/  samples/Sprite/  samples/Text/
spikes/SilkGate/                 throwaway, Task 1
```

---

### Task 1: Repository, solution and dependency gates

**Files:**
- Create: `.gitignore`, `Directory.Build.props`, `Bolt.sln`, `src/Bolt/Bolt.csproj`, `tests/Bolt.Tests/Bolt.Tests.csproj`, `spikes/SilkGate/SilkGate.csproj`, `spikes/SilkGate/Program.cs`, `docs/reports/m0-gates.md`

**Interfaces:**
- Produces: a building solution; `Bolt.csproj` with `InternalsVisibleTo` for `Bolt.Tests` and `Bolt.SmokeTests`; a gate report.

- [ ] **Step 1:** `git init`; create `.gitignore` (dotnet template), `Directory.Build.props` (`TargetFramework=net10.0`, `Nullable=enable`, `ImplicitUsings=enable`, `TreatWarningsAsErrors=true`, `LangVersion=latest`), the solution, the `Bolt` class library (`AllowUnsafeBlocks=true`) and the `Bolt.Tests` xUnit project referencing it.
- [ ] **Step 2:** Add packages to `Bolt`: `Silk.NET.Windowing`, `Silk.NET.Input`, `Silk.NET.OpenGL` at `2.23.0`; `StbImageSharp` and `StbTrueTypeSharp` at their latest stable versions. Record the resolved versions in `docs/reports/m0-gates.md`.
- [ ] **Step 3:** Run `dotnet build`. Expected: build succeeded, 0 warnings.
- [ ] **Step 4: Silk.NET gate.** In `spikes/SilkGate`, write a console program that: creates a Silk.NET window requesting OpenGL 3.3 core; creates a second, invisible window whose context is shared with the first; prints `GL_VERSION`; clears to red and swaps for two seconds while printing any key press, mouse move and connected gamepad name. Run it. Pass means: version string starts with `3.3` or higher, the window is red, key and mouse events print, and a texture created in the hidden context can be bound in the visible one.
- [ ] **Step 5: Stb gate.** In the same spike, decode one BMP, one PNG and one JPG with StbImageSharp and bake ASCII glyphs from any TrueType file with StbTrueTypeSharp; print the dimensions. Pass means all four succeed.
- [ ] **Step 6:** Write the outcome of each gate (pass or fail, with the output) to `docs/reports/m0-gates.md`. **If any gate fails, stop here and report to the owner.**
- [ ] **Step 7:** Commit: `chore: solution scaffolding and dependency gates`.

---

### Task 2: Color and Rect

**Files:**
- Create: `src/Bolt/Color.cs`, `src/Bolt/Rect.cs`
- Test: `tests/Bolt.Tests/ColorTests.cs`, `tests/Bolt.Tests/RectTests.cs`

**Interfaces:**
- Produces:
  - `public readonly record struct Color(byte R, byte G, byte B, byte A = 255)` with `static Color FromRgba(uint rgba)`, `uint ToRgba()`, `Color WithAlpha(byte a)`, and static constants `White, Black, Transparent(0,0,0,0), Red(255,0,0), Green(0,255,0), Blue(0,0,255), Yellow(255,255,0), Magenta(255,0,255), Cyan(0,255,255), Gray(128,128,128)`. Layout is sequential, 4 bytes, order R G B A.
  - `public readonly record struct Rect(float X, float Y, float Width, float Height)` with `Left, Top, Right, Bottom`, `bool Contains(Vector2 p)` (right and bottom edges exclusive), `Rect? Intersect(Rect other)` (null when empty).

- [ ] **Step 1: Write failing tests**

```csharp
[Fact] public void Color_is_four_bytes_rgba() {
    Assert.Equal(4, Unsafe.SizeOf<Color>());
    Assert.Equal(0x11223344u, new Color(0x11, 0x22, 0x33, 0x44).ToRgba());
    Assert.Equal(new Color(0x11, 0x22, 0x33, 0x44), Color.FromRgba(0x11223344u));
}
[Fact] public void Color_default_alpha_is_opaque() => Assert.Equal(255, new Color(1, 2, 3).A);
[Fact] public void Rect_contains_excludes_right_and_bottom() {
    var r = new Rect(10, 10, 5, 5);
    Assert.True(r.Contains(new(10, 10))); Assert.True(r.Contains(new(14.9f, 14.9f)));
    Assert.False(r.Contains(new(15, 10))); Assert.False(r.Contains(new(10, 15)));
}
[Fact] public void Rect_intersect() {
    Assert.Equal(new Rect(5, 5, 5, 5), new Rect(0, 0, 10, 10).Intersect(new Rect(5, 5, 10, 10)));
    Assert.Null(new Rect(0, 0, 1, 1).Intersect(new Rect(5, 5, 1, 1)));
}
```

- [ ] **Step 2:** Run `dotnet test tests/Bolt.Tests`. Expected: compile failure, types missing.
- [ ] **Step 3:** Implement both types.
- [ ] **Step 4:** Run `dotnet test tests/Bolt.Tests`. Expected: all pass.
- [ ] **Step 5:** Commit: `feat: Color and Rect`.

---

### Task 3: Input state

**Files:**
- Create: `src/Bolt/Input/ButtonState.cs`, `Key.cs`, `MouseButton.cs`, `GamepadButton.cs`, `GamepadAxis.cs`, `Keyboard.cs`, `Mouse.cs`, `Gamepad.cs`
- Test: `tests/Bolt.Tests/Input/ButtonStateTests.cs`, `tests/Bolt.Tests/Input/MouseTests.cs`

**Interfaces:**
- Produces:
  - `internal sealed class ButtonState(int capacity)`: `void Set(int code, bool down)`, `void Advance()`, `bool IsDown(int code)`, `bool WasPressed(int code)`, `bool WasReleased(int code)`. Codes outside `0..capacity-1` are ignored by `Set` and read as up.
  - `public enum Key`, `MouseButton`, `GamepadButton`, `GamepadAxis`: member names and numeric values copied from `Silk.NET.Input.Key`, `MouseButton`, `ButtonName`, and axis order `LeftX, LeftY, RightX, RightY, LeftTrigger, RightTrigger`, so the Silk layer can cast.
  - `public sealed class Keyboard`: `bool IsDown(Key)`, `WasPressed(Key)`, `WasReleased(Key)`; internal `ButtonState State`.
  - `public sealed class Mouse`: `Vector2 Position`, `Vector2 Delta`, `float Wheel` (this frame's scroll), `IsDown/WasPressed/WasReleased(MouseButton)`; internal `void SetPosition(Vector2)`, `void AddWheel(float)`, `void Advance()`.
  - `public sealed class Gamepad`: `bool IsConnected`, `string Name`, `IsDown/WasPressed/WasReleased(GamepadButton)`, `float Axis(GamepadAxis)`.
- Semantics: `Advance()` is called once per frame, after the frame is presented and before new events are polled. `WasPressed` is true during the frame in which the press event arrived, even if a release arrived in the same poll. `WasReleased` likewise. `IsDown` reflects the latest event.

- [ ] **Step 1: Write failing tests**

```csharp
[Fact] public void Press_is_reported_for_one_frame() {
    var s = new ButtonState(16);
    s.Set(3, true);
    Assert.True(s.IsDown(3)); Assert.True(s.WasPressed(3));
    s.Advance();
    Assert.True(s.IsDown(3)); Assert.False(s.WasPressed(3));
}
[Fact] public void Tap_within_one_poll_is_still_a_press_and_a_release() {
    var s = new ButtonState(16);
    s.Set(3, true); s.Set(3, false);
    Assert.False(s.IsDown(3)); Assert.True(s.WasPressed(3)); Assert.True(s.WasReleased(3));
    s.Advance();
    Assert.False(s.WasPressed(3)); Assert.False(s.WasReleased(3));
}
[Fact] public void Out_of_range_codes_are_ignored() {
    var s = new ButtonState(4); s.Set(99, true); s.Set(-1, true);
    Assert.False(s.IsDown(99)); Assert.False(s.IsDown(-1));
}
[Fact] public void Mouse_delta_and_wheel_reset_each_frame() {
    var m = new Mouse(); m.SetPosition(new(10, 10)); m.Advance();
    m.SetPosition(new(13, 8)); m.AddWheel(1); m.AddWheel(1);
    Assert.Equal(new Vector2(3, -2), m.Delta); Assert.Equal(2f, m.Wheel);
    m.Advance();
    Assert.Equal(Vector2.Zero, m.Delta); Assert.Equal(0f, m.Wheel);
}
```

- [ ] **Step 2:** Run `dotnet test tests/Bolt.Tests --filter "FullyQualifiedName~Input"`. Expected: compile failure.
- [ ] **Step 3:** Implement. `ButtonState` keeps three bit arrays: down, pressed-this-frame, released-this-frame; `Advance` clears the last two.
- [ ] **Step 4:** Run the same command. Expected: pass.
- [ ] **Step 5:** Commit: `feat: polled input state`.

---

### Task 4: The GPU seam, fake device, device holder and diagnostics

**Files:**
- Create: `src/Bolt/Graphics/Gpu/IGpuDevice.cs`, `GpuTypes.cs`, `src/Bolt/Graphics/GraphicsDevice.cs`, `GraphicsResource.cs`, `RenderState.cs`, `TextureEnums.cs`, `VertexLayout.cs`, `src/Bolt/Diagnostics.cs`
- Test: `tests/Bolt.Tests/FakeGpuDevice.cs`, `tests/Bolt.Tests/Graphics/GraphicsResourceTests.cs`, `tests/Bolt.Tests/Graphics/VertexLayoutTests.cs`

**Interfaces:**
- Produces (public):

```csharp
public enum TextureFilter { Nearest, Linear }
public enum TextureWrap { Clamp, Repeat }
public enum BlendMode { None, Alpha, Additive, Multiply }
public enum DepthMode { None, Test, TestAndWrite }
public enum CullMode { None, Back, Front }
public readonly record struct RenderState(BlendMode Blend = BlendMode.Alpha, DepthMode Depth = DepthMode.None,
                                          CullMode Cull = CullMode.None, Rect? Scissor = null);
public enum VertexFormat { Float1, Float2, Float3, Float4, Byte4Normalized }   // sizes 4, 8, 12, 16, 4 bytes
public readonly record struct VertexElement(string Name, VertexFormat Format);
public sealed class VertexLayout { public VertexLayout(params VertexElement[] elements);
    public IReadOnlyList<VertexElement> Elements { get; } public int Stride { get; } public int OffsetOf(int index); }
public static class Diagnostics { public static bool Enabled { get; set; }   // default Debugger.IsAttached
    public static Action<string> Log { get; set; } }                         // default writes to Console.Error
public abstract class GraphicsResource : IDisposable { public bool IsDisposed { get; } public void Dispose(); }
```

- Produces (internal):

```csharp
internal readonly record struct GpuHandle(int Id) { public bool IsValid => Id != 0; }
internal readonly record struct TextureDesc(int Width, int Height, TextureFilter Filter, TextureWrap Wrap);
internal enum BufferKind { Vertex, Index }
internal enum UniformKind { Int1, Float1, Float2, Float3, Float4, Matrix4 }
[InlineArray(8)] internal struct TextureSlots { private GpuHandle _e0; }
internal struct DrawCall { public GpuHandle VertexBuffer, IndexBuffer, Shader; public VertexLayout Layout;
    public RenderState State; public int IndexStart, IndexCount; public TextureSlots Textures; public int TextureCount; }

internal interface IGpuDevice : IDisposable {
    GpuHandle CreateTexture(in TextureDesc desc, ReadOnlySpan<byte> rgba);        // empty span = uninitialised
    void UpdateTexture(GpuHandle texture, int x, int y, int width, int height, ReadOnlySpan<byte> rgba);
    void SetTextureSampling(GpuHandle texture, TextureFilter filter, TextureWrap wrap);
    void GenerateMipmaps(GpuHandle texture);
    void DestroyTexture(GpuHandle texture);
    GpuHandle CreateShader(string vertexSource, string fragmentSource);           // throws ShaderException
    void SetUniform(GpuHandle shader, string name, UniformKind kind, ReadOnlySpan<float> values);
    void DestroyShader(GpuHandle shader);
    GpuHandle CreateBuffer(BufferKind kind, int sizeInBytes, bool dynamic);
    void UpdateBuffer(GpuHandle buffer, ReadOnlySpan<byte> data);                 // may grow the buffer
    void DestroyBuffer(GpuHandle buffer);
    GpuHandle CreateRenderTarget(GpuHandle colorTexture, bool withDepth);
    void DestroyRenderTarget(GpuHandle target);
    void SetTarget(GpuHandle target, int width, int height);                      // default handle = window
    void Clear(Color color, bool clearDepth);
    void Draw(in DrawCall call);
    void ReadPixels(int x, int y, int width, int height, Span<byte> rgba);        // current target, top-left origin
}

internal static class GraphicsDevice {
    public static IGpuDevice? Current { get; }
    public static IGpuDevice Require();              // throws InvalidOperationException("Create a Window before creating graphics resources.")
    public static void Set(IGpuDevice? device);      // records the calling thread as the graphics thread
    public static void CheckThread();                // when Diagnostics.Enabled and thread differs: throws InvalidOperationException
    public static void EnqueueLeak(Action free, string description);
    public static void DrainLeaks();                 // runs queued frees; logs each description when Diagnostics.Enabled
}
public sealed class ShaderException(string message) : Exception(message);
```

- Samplers in shaders are named `uTexture0` … `uTexture7`; the device binds them to texture units at shader creation.
- `GraphicsResource`: derived classes implement `protected abstract void Free(IGpuDevice device)` and `protected abstract string Describe()`. `Dispose` calls `Free` once. The finalizer calls `GraphicsDevice.EnqueueLeak` and never touches the GPU. `protected void ThrowIfDisposed()` throws `ObjectDisposedException` naming the type.
- `FakeGpuDevice` (test project): implements `IGpuDevice`, hands out increasing handle ids, and records every call as a line of text in `public List<string> Calls`, e.g. `CreateTexture 4x4 Nearest Clamp`, `Draw vb=1 ib=2 shader=3 tex=[5] blend=Alpha indices=0+6`. It keeps the last bytes passed to `UpdateBuffer` per handle in `public Dictionary<int, byte[]> BufferData`, the bytes of the most recent `CreateTexture` or `UpdateTexture` in `public byte[] LastTexturePixels`, and uniforms in `public Dictionary<(int shader, string name), float[]> Uniforms`.

- [ ] **Step 1: Write failing tests**

```csharp
[Fact] public void Layout_computes_stride_and_offsets() {
    var l = new VertexLayout(new("aPosition", VertexFormat.Float3), new("aTexCoord", VertexFormat.Float2), new("aColor", VertexFormat.Byte4Normalized));
    Assert.Equal(24, l.Stride); Assert.Equal(0, l.OffsetOf(0)); Assert.Equal(12, l.OffsetOf(1)); Assert.Equal(20, l.OffsetOf(2));
}
[Fact] public void Require_without_device_explains_what_to_do() {
    GraphicsDevice.Set(null);
    var ex = Assert.Throws<InvalidOperationException>(() => GraphicsDevice.Require());
    Assert.Contains("Create a Window", ex.Message);
}
[Fact] public void Dispose_frees_once_and_use_after_dispose_throws() {
    using var _ = new DeviceScope(out var fake);          // test helper: Set(fake) now, Set(null) on dispose
    var r = new TestResource(); r.Dispose(); r.Dispose();
    Assert.Equal(1, r.FreeCount);
    Assert.Throws<ObjectDisposedException>(() => r.Touch());
}
[Fact] public void Leaked_resource_is_freed_on_drain_and_reported_only_when_enabled() {
    using var _ = new DeviceScope(out var fake);
    var log = new List<string>(); Diagnostics.Log = log.Add;
    var freed = 0;
    Diagnostics.Enabled = false; GraphicsDevice.EnqueueLeak(() => freed++, "Texture 4x4"); GraphicsDevice.DrainLeaks();
    Assert.Equal(1, freed); Assert.Empty(log);
    Diagnostics.Enabled = true; GraphicsDevice.EnqueueLeak(() => freed++, "Texture 4x4"); GraphicsDevice.DrainLeaks();
    Assert.Equal(2, freed); Assert.Contains("Texture 4x4", Assert.Single(log));
}
```

Mark the test collection non-parallel (`[Collection("GraphicsDevice")]` with `DisableParallelization`), since the device holder is static.

- [ ] **Step 2:** Run `dotnet test tests/Bolt.Tests --filter "FullyQualifiedName~Graphics"`. Expected: compile failure.
- [ ] **Step 3:** Implement the files above and `FakeGpuDevice`, `DeviceScope`, `TestResource` in the test project.
- [ ] **Step 4:** Run the same command. Expected: pass.
- [ ] **Step 5:** Commit: `feat: internal GPU seam, device holder, resource base, diagnostics`.

---

### Task 5: Public resources: Texture, RenderTarget, Shader, Geometry

**Files:**
- Create: `src/Bolt/Graphics/Texture.cs`, `RenderTarget.cs`, `Shader.cs`, `Geometry.cs`
- Test: `tests/Bolt.Tests/Graphics/TextureTests.cs`, `ShaderTests.cs`, `GeometryTests.cs`, `tests/Bolt.Tests/Assets/2x2.png` (red, green / blue, white), `tests/Bolt.Tests/Assets/corrupt.png` (ten bytes of text)

**Interfaces:**
- Consumes: Task 4.
- Produces:

```csharp
public sealed class Texture : GraphicsResource {
    public static Texture Load(string path);                         // BMP, PNG, JPG via StbImageSharp, forced to RGBA
    public static Texture Create(int width, int height, ReadOnlySpan<Color> pixels = default);
    public int Width { get; } public int Height { get; }
    public TextureFilter Filter { get; set; }                        // default Nearest
    public TextureWrap Wrap { get; set; }                            // default Clamp
    public void SetPixels(int x, int y, int width, int height, ReadOnlySpan<Color> pixels);
    public void GenerateMipmaps();
    internal GpuHandle Handle { get; }
}
public sealed class RenderTarget : GraphicsResource {
    public static RenderTarget Create(int width, int height, bool depth = false);
    public Texture Texture { get; } public int Width { get; } public int Height { get; }
    internal GpuHandle Handle { get; }
}
public sealed class Shader : GraphicsResource {
    public static Shader Create(string vertexSource, string fragmentSource);
    public static Shader Load(string vertexPath, string fragmentPath);
    public void Set(string name, int value); public void Set(string name, float value);
    public void Set(string name, Vector2 value); public void Set(string name, Vector3 value);
    public void Set(string name, Vector4 value); public void Set(string name, Color value);   // as 0..1 floats
    public void Set(string name, Matrix4x4 value);
    internal GpuHandle Handle { get; }
}
public sealed class Geometry : GraphicsResource {
    public static Geometry Create<T>(VertexLayout layout, ReadOnlySpan<T> vertices, ReadOnlySpan<uint> indices, bool dynamic = false) where T : unmanaged;
    public void Update<T>(ReadOnlySpan<T> vertices, ReadOnlySpan<uint> indices) where T : unmanaged;
    public VertexLayout Layout { get; } public int IndexCount { get; }
    internal GpuHandle VertexBuffer { get; } internal GpuHandle IndexBuffer { get; }
}
```

- Errors: `Texture.Load` on a missing file throws `FileNotFoundException` whose message contains the full path. On an undecodable file throws `InvalidDataException` with message `"'{path}' is not a BMP, PNG or JPG image that could be decoded."`. `Create` with `pixels.Length` neither 0 nor `width*height` throws `ArgumentException`. Width or height below 1 throws `ArgumentOutOfRangeException`. `Geometry.Create` where `sizeof(T) != layout.Stride` throws `ArgumentException` naming both sizes.

- [ ] **Step 1: Write failing tests** (each inside a `DeviceScope`)

```csharp
[Fact] public void Load_decodes_png_to_rgba_top_row_first() {
    using var t = Texture.Load(Asset("2x2.png"));
    Assert.Equal((2, 2), (t.Width, t.Height));
    Assert.Contains("CreateTexture 2x2 Nearest Clamp", fake.Calls);
    Assert.Equal(new byte[] { 255,0,0,255,  0,255,0,255,  0,0,255,255,  255,255,255,255 }, fake.LastTexturePixels);
}
[Fact] public void Load_missing_file_names_the_path() {
    var ex = Assert.Throws<FileNotFoundException>(() => Texture.Load("nope/missing.png"));
    Assert.Contains(Path.GetFullPath("nope/missing.png"), ex.Message);
}
[Fact] public void Load_corrupt_file_says_so() {
    var ex = Assert.Throws<InvalidDataException>(() => Texture.Load(Asset("corrupt.png")));
    Assert.Contains("corrupt.png", ex.Message); Assert.Contains("could be decoded", ex.Message);
}
[Fact] public void Create_rejects_wrong_pixel_count() =>
    Assert.Throws<ArgumentException>(() => Texture.Create(2, 2, new Color[3]));
[Fact] public void Changing_filter_reaches_the_device() {
    using var t = Texture.Create(1, 1); t.Filter = TextureFilter.Linear;
    Assert.Contains("SetTextureSampling 1 Linear Clamp", fake.Calls);
}
[Fact] public void Shader_set_color_sends_normalised_floats() {
    using var s = Shader.Create("v", "f"); s.Set("uTint", new Color(255, 0, 0, 255));
    Assert.Equal(new float[] { 1, 0, 0, 1 }, fake.Uniforms[(s.Handle.Id, "uTint")]);
}
[Fact] public void Geometry_rejects_vertex_size_mismatch() {
    var layout = new VertexLayout(new("aPosition", VertexFormat.Float3));
    Assert.Throws<ArgumentException>(() => Geometry.Create<Vector2>(layout, new Vector2[3], new uint[] { 0, 1, 2 }));
}
[Fact] public void Render_target_owns_a_texture_of_the_same_size() {
    using var rt = RenderTarget.Create(8, 4, depth: true);
    Assert.Equal((8, 4), (rt.Texture.Width, rt.Texture.Height));
    Assert.Contains(fake.Calls, c => c.StartsWith("CreateRenderTarget") && c.EndsWith("depth=True"));
}
```

- [ ] **Step 2:** Run `dotnet test tests/Bolt.Tests --filter "FullyQualifiedName~Graphics"`. Expected: compile failure.
- [ ] **Step 3:** Implement the four classes. Every public member calls `ThrowIfDisposed()` and `GraphicsDevice.CheckThread()`.
- [ ] **Step 4:** Run the same command. Expected: pass.
- [ ] **Step 5:** Commit: `feat: Texture, RenderTarget, Shader, Geometry`.

---

### Task 6: The 2D batcher

**Files:**
- Create: `src/Bolt/Graphics/Vertex2D.cs`, `Batcher.cs`, `BuiltInShaders.cs`
- Test: `tests/Bolt.Tests/Graphics/BatcherTests.cs`

**Interfaces:**
- Consumes: Task 4.
- Produces:

```csharp
[StructLayout(LayoutKind.Sequential)]
internal struct Vertex2D { public Vector3 Position; public Vector2 TexCoord; public Color Color;
    public static readonly VertexLayout Layout; }        // aPosition Float3, aTexCoord Float2, aColor Byte4Normalized; 24 bytes
internal static class BuiltInShaders { public const string Sprite2DVertex; public const string Sprite2DFragment; }
internal sealed class Batcher : IDisposable {
    public Batcher(IGpuDevice device, int maxVertices = 16384, int maxIndices = 24576);   // creates shader, white 1x1 texture, two dynamic buffers
    public GpuHandle WhiteTexture { get; }
    public void SetProjection(int width, int height);     // uniform uProjection: orthographic, (0,0) top-left, (width,height) bottom-right
    public void AddTriangle(in Vertex2D a, in Vertex2D b, in Vertex2D c, GpuHandle texture, BlendMode blend, Rect? scissor);
    public void AddQuad(in Vertex2D topLeft, in Vertex2D topRight, in Vertex2D bottomRight, in Vertex2D bottomLeft, GpuHandle texture, BlendMode blend, Rect? scissor);
    public void Flush();
    public int PendingCommands { get; }
}
```

- Behaviour: consecutive adds with the same texture, blend and scissor share one command. A change in any of the three starts a new command. `Flush` does one `UpdateBuffer` for vertices, one for indices, then one `Draw` per command, in order, and empties the batch. An add that would exceed either capacity flushes first. Vertex and index storage is unmanaged memory (`NativeMemory`), freed in `Dispose`; no managed allocation in `Add*` or `Flush`.
- Shader source (exact):

```glsl
// Sprite2DVertex
#version 330 core
layout(location = 0) in vec3 aPosition;
layout(location = 1) in vec2 aTexCoord;
layout(location = 2) in vec4 aColor;
uniform mat4 uProjection;
out vec2 vTexCoord; out vec4 vColor;
void main() { vTexCoord = aTexCoord; vColor = aColor; gl_Position = uProjection * vec4(aPosition, 1.0); }
// Sprite2DFragment
#version 330 core
in vec2 vTexCoord; in vec4 vColor;
uniform sampler2D uTexture0;
out vec4 fragColor;
void main() { fragColor = texture(uTexture0, vTexCoord) * vColor; }
```

- [ ] **Step 1: Write failing tests**

```csharp
static Vertex2D V(float x, float y) => new() { Position = new(x, y, 0), Color = Color.White };

[Fact] public void Same_state_shares_one_draw() {
    var b = new Batcher(fake);
    b.AddQuad(V(0,0), V(1,0), V(1,1), V(0,1), b.WhiteTexture, BlendMode.Alpha, null);
    b.AddQuad(V(2,0), V(3,0), V(3,1), V(2,1), b.WhiteTexture, BlendMode.Alpha, null);
    Assert.Equal(1, b.PendingCommands);
    b.Flush();
    Assert.Single(fake.Calls, c => c.StartsWith("Draw") && c.EndsWith("indices=0+12"));
}
[Fact] public void Texture_blend_or_scissor_change_starts_a_new_command() {
    var b = new Batcher(fake); var other = new GpuHandle(99);
    b.AddQuad(V(0,0), V(1,0), V(1,1), V(0,1), b.WhiteTexture, BlendMode.Alpha, null);
    b.AddQuad(V(0,0), V(1,0), V(1,1), V(0,1), other, BlendMode.Alpha, null);
    b.AddQuad(V(0,0), V(1,0), V(1,1), V(0,1), other, BlendMode.Additive, null);
    b.AddQuad(V(0,0), V(1,0), V(1,1), V(0,1), other, BlendMode.Additive, new Rect(0, 0, 4, 4));
    Assert.Equal(4, b.PendingCommands);
}
[Fact] public void Quad_indices_are_two_triangles() {
    var b = new Batcher(fake);
    b.AddQuad(V(0,0), V(1,0), V(1,1), V(0,1), b.WhiteTexture, BlendMode.Alpha, null); b.Flush();
    Assert.Equal(new uint[] { 0, 1, 2, 0, 2, 3 }, fake.LastIndexData());
}
[Fact] public void Overflow_flushes_and_keeps_everything_in_order() {
    var b = new Batcher(fake, maxVertices: 8, maxIndices: 12);          // room for two quads
    for (var i = 0; i < 5; i++) b.AddQuad(V(i,0), V(i+1,0), V(i+1,1), V(i,1), b.WhiteTexture, BlendMode.Alpha, null);
    b.Flush();
    var draws = fake.Calls.Where(c => c.StartsWith("Draw")).ToList();
    Assert.Equal(3, draws.Count);                                       // 2 + 2 + 1 quads
    Assert.EndsWith("indices=0+6", draws[2]);
    Assert.Equal(new float[] { 0, 2, 4 }, fake.FirstVertexXOfEachVertexUpload());
}
[Fact] public void Flush_with_nothing_pending_draws_nothing() {
    var b = new Batcher(fake); b.Flush();
    Assert.DoesNotContain(fake.Calls, c => c.StartsWith("Draw"));
}
[Fact] public void Projection_maps_pixels_to_clip_space() {
    var b = new Batcher(fake); b.SetProjection(200, 100);
    var m = fake.LastMatrix("uProjection");
    Assert.Equal(new Vector4(-1, 1, 0, 1), Vector4.Transform(new Vector4(0, 0, 0, 1), m));
    Assert.Equal(new Vector4(1, -1, 0, 1), Vector4.Transform(new Vector4(200, 100, 0, 1), m));
}
```

Add the small helpers used above (`LastIndexData`, `FirstVertexXOfEachVertexUpload`, `LastMatrix`) to `FakeGpuDevice`.

- [ ] **Step 2:** Run `dotnet test tests/Bolt.Tests --filter "FullyQualifiedName~BatcherTests"`. Expected: compile failure.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run the same command. Expected: pass.
- [ ] **Step 5:** Commit: `feat: 2D batcher`.

---

### Task 7: Frame: shapes, textures and the public draw call

**Files:**
- Create: `src/Bolt/Frame.cs`
- Test: `tests/Bolt.Tests/FrameShapeTests.cs`, `tests/Bolt.Tests/FrameTextureTests.cs`, `tests/Bolt.Tests/FrameDrawTests.cs`

**Interfaces:**
- Consumes: Tasks 4, 5, 6.
- Produces:

```csharp
public sealed class Frame : IDisposable {
    internal Frame(IGpuDevice device, Batcher batcher, Action onEnd);   // onEnd is called by Dispose after the final flush
    internal void Begin(int width, int height, Color? clear);
    public int Width { get; } public int Height { get; }
    public BlendMode Blend { get; set; }          // default Alpha, reset by Begin
    public Rect? Scissor { get; set; }            // default null, reset by Begin
    public void Clear(Color color);
    public void SetTarget(RenderTarget? target);  // null = the window; flushes first
    public void DrawRectangle(Rect rect, Color color);
    public void DrawRectangleLines(Rect rect, Color color);
    public void DrawLine(Vector2 from, Vector2 to, Color color);
    public void DrawTriangle(Vector2 a, Vector2 b, Vector2 c, Color color);
    public void DrawTriangleLines(Vector2 a, Vector2 b, Vector2 c, Color color);
    public void DrawOval(Rect bounds, Color color);
    public void DrawOvalLines(Rect bounds, Color color);
    public void DrawCircle(Vector2 center, float radius, Color color);
    public void DrawCircleLines(Vector2 center, float radius, Color color);
    public void DrawTexture(Texture texture, Vector2 position);
    public void DrawTexture(Texture texture, Vector2 position, Color tint);
    public void DrawTexture(Texture texture, Rect source, Rect destination, float rotationDegrees = 0, Vector2 origin = default, Color? tint = null);
    public void Draw(Geometry geometry, Shader shader, in RenderState state, ReadOnlySpan<Texture> textures = default, int indexStart = 0, int indexCount = -1);
    internal Color ReadPixel(int x, int y);       // flushes first
    public void Dispose();                        // flush, then onEnd
}
```

- Pixel rules (these are the contract Blitz's 2D commands will rely on):
  - `DrawRectangle(new Rect(10, 10, 5, 5))` is the quad with corners (10,10) and (15,15): it fills exactly pixels 10..14 in each axis.
  - `DrawRectangleLines` draws four filled rectangles, each one pixel thick, inside the rect: its outer edge equals the filled rectangle's edge.
  - `DrawLine(from, to)` covers both end pixels. Horizontal and vertical lines are a one-pixel-thick filled rectangle from `min` to `max + 1` along the line. Any other line is a quad one pixel wide centred on the segment between the pixel centres `from + 0.5` and `to + 0.5`, extended by half a pixel at each end.
  - `DrawOval` is a triangle fan whose segment count is `max(12, ceil((width + height) / 4))`; it stays inside `bounds`. Exact oval pixel coverage is not pinned in this milestone. `DrawCircle(center, r)` is `DrawOval(new Rect(center.X - r, center.Y - r, 2r, 2r))`.
  - `DrawTexture(texture, position)` draws the whole texture at its own size with its top-left at `position`, tint white.
  - In the long overload, `origin` is in destination pixels relative to the destination's top-left; the quad rotates clockwise on screen around that point, and `destination.X, Y` is where the origin lands. A negative source width or height flips the image.
  - `Draw(...)` flushes the batcher, then issues one device draw. `indexCount = -1` means to the end. More than 8 textures throws `ArgumentException`.
  - `Width` and `Height` are the current target's size; `SetTarget` updates them and the batcher projection.

- [ ] **Step 1: Write failing tests** (a `TestFrame` helper builds `Frame` over the fake and calls `Begin(100, 100, null)`; `fake.Quads()` decodes uploaded vertices into `(Vector2 min, Vector2 max, Color color)` per quad)

```csharp
[Fact] public void Rectangle_covers_exact_pixels() {
    f.DrawRectangle(new Rect(10, 10, 5, 5), Color.Red); f.Dispose();
    var q = Assert.Single(fake.Quads());
    Assert.Equal((new Vector2(10, 10), new Vector2(15, 15), Color.Red), q);
}
[Fact] public void Horizontal_line_includes_both_end_pixels() {
    f.DrawLine(new(10, 10), new(14, 10), Color.White); f.Dispose();
    var q = Assert.Single(fake.Quads());
    Assert.Equal((new Vector2(10, 10), new Vector2(15, 11)), (q.min, q.max));
}
[Fact] public void Line_drawn_backwards_covers_the_same_pixels() {
    f.DrawLine(new(14, 10), new(10, 10), Color.White); f.Dispose();
    var q = Assert.Single(fake.Quads());
    Assert.Equal((new Vector2(10, 10), new Vector2(15, 11)), (q.min, q.max));
}
[Fact] public void Rectangle_outline_stays_inside_the_rectangle() {
    f.DrawRectangleLines(new Rect(10, 10, 5, 5), Color.White); f.Dispose();
    var quads = fake.Quads(); Assert.Equal(4, quads.Count);
    Assert.All(quads, q => { Assert.True(q.min.X >= 10 && q.min.Y >= 10 && q.max.X <= 15 && q.max.Y <= 15); });
}
[Fact] public void Texture_draws_at_its_own_size_with_full_uvs() {
    using var t = Texture.Create(8, 4); f.DrawTexture(t, new Vector2(3, 5)); f.Dispose();
    var q = Assert.Single(fake.Quads());
    Assert.Equal((new Vector2(3, 5), new Vector2(11, 9)), (q.min, q.max));
    Assert.Equal((new Vector2(0, 0), new Vector2(1, 1)), fake.QuadUvs()[0]);
    Assert.Contains(fake.Calls, c => c.StartsWith("Draw") && c.Contains($"tex=[{t.Handle.Id}]"));
}
[Fact] public void Shapes_and_a_texture_split_into_ordered_draws() {
    using var t = Texture.Create(1, 1);
    f.DrawRectangle(new Rect(0, 0, 1, 1), Color.Red); f.DrawTexture(t, Vector2.Zero); f.DrawRectangle(new Rect(0, 0, 1, 1), Color.Red);
    f.Dispose();
    Assert.Equal(3, fake.Calls.Count(c => c.StartsWith("Draw")));
}
[Fact] public void Rotation_of_90_degrees_turns_right_to_down() {
    using var t = Texture.Create(10, 10);
    f.DrawTexture(t, new Rect(0, 0, 10, 10), new Rect(50, 50, 10, 10), rotationDegrees: 90);
    f.Dispose();
    var topRight = fake.QuadCorners()[0][1];                 // corner order: TL, TR, BR, BL
    Assert.Equal(50, topRight.X, 3); Assert.Equal(60, topRight.Y, 3);
}
[Fact] public void Custom_draw_flushes_pending_2d_first() {
    using var g = Geometry.Create<Vector3>(new VertexLayout(new("aPosition", VertexFormat.Float3)), new Vector3[3], new uint[] { 0, 1, 2 });
    using var s = Shader.Create("v", "f");
    f.DrawRectangle(new Rect(0, 0, 1, 1), Color.Red); f.Draw(g, s, new RenderState(Depth: DepthMode.TestAndWrite));
    f.Dispose();
    var draws = fake.Calls.Where(c => c.StartsWith("Draw")).ToList();
    Assert.Equal(2, draws.Count); Assert.Contains($"shader={s.Handle.Id}", draws[1]); Assert.EndsWith("indices=0+3", draws[1]);
}
[Fact] public void Drawing_a_disposed_texture_throws() {
    var t = Texture.Create(1, 1); t.Dispose();
    Assert.Throws<ObjectDisposedException>(() => f.DrawTexture(t, Vector2.Zero));
}
[Fact] public void Dispose_calls_on_end_once_after_flushing() { /* onEnd counter == 1, and the last recorded call before it is a Draw */ }
```

- [ ] **Step 2:** Run `dotnet test tests/Bolt.Tests --filter "FullyQualifiedName~Frame"`. Expected: compile failure.
- [ ] **Step 3:** Implement `Frame`.
- [ ] **Step 4:** Run the same command. Expected: pass.
- [ ] **Step 5:** Commit: `feat: Frame with 2D shapes, textures and raw draw`.

---

### Task 8: Fonts and text

**Files:**
- Create: `src/Bolt/Text/Font.cs`, `src/Bolt/Text/Assets/ProggyClean.ttf` (from the Dear ImGui repository, `misc/fonts/ProggyClean.ttf`, MIT; add its licence text as `src/Bolt/Text/Assets/ProggyClean.LICENSE.txt`)
- Modify: `src/Bolt/Bolt.csproj` (embed the font), `src/Bolt/Frame.cs` (add `DrawText`)
- Test: `tests/Bolt.Tests/Text/FontTests.cs`

**Interfaces:**
- Consumes: Tasks 5, 7.
- Produces:

```csharp
public sealed class Font : GraphicsResource {
    public static Font Load(string path, float size);     // TrueType; size is pixel height
    public static Font Default { get; }                   // ProggyClean at 13 px, created on first use, owned by the library
    public float Size { get; } public float LineHeight { get; }
    public Vector2 MeasureText(string text);
    internal Texture Atlas { get; }
    internal bool TryGetGlyph(char c, out Glyph glyph);   // Glyph: Rect Source, Vector2 Offset, float Advance
}
// added to Frame
public void DrawText(Font font, string text, Vector2 position, Color color);
public void DrawText(string text, Vector2 position, Color color);    // Font.Default
```

- Behaviour: characters U+0020 to U+00FF are baked into one atlas texture at load. `position` is the top-left of the first line. Each glyph quad is placed at whole-pixel coordinates (round after adding the pen position). `\n` moves the pen to the line start and down by `LineHeight`; `\r` is ignored. A character with no glyph is drawn and measured as `?`. `MeasureText` returns the widest line's advance and `lines * LineHeight`. An empty or null string draws nothing and measures `(0, 0)`.
- Errors: missing file → `FileNotFoundException` containing the full path; not a readable TrueType file → `InvalidDataException("'{path}' is not a TrueType font that could be read.")`; `size <= 0` → `ArgumentOutOfRangeException`.

- [ ] **Step 1: Write failing tests**

```csharp
[Fact] public void Default_font_measures_monospace_text() {
    var f = Font.Default;
    Assert.Equal(f.MeasureText("a").X * 3, f.MeasureText("abc").X, 3);
    Assert.Equal(f.LineHeight, f.MeasureText("abc").Y, 3);
}
[Fact] public void Newline_adds_a_line_and_width_is_the_widest_line() {
    var f = Font.Default; var m = f.MeasureText("abcd\nab");
    Assert.Equal(f.MeasureText("abcd").X, m.X, 3); Assert.Equal(f.LineHeight * 2, m.Y, 3);
}
[Fact] public void Unknown_character_measures_as_question_mark() =>
    Assert.Equal(Font.Default.MeasureText("?").X, Font.Default.MeasureText("中").X, 3);
[Fact] public void Empty_and_null_text_measure_zero() {
    Assert.Equal(Vector2.Zero, Font.Default.MeasureText("")); Assert.Equal(Vector2.Zero, Font.Default.MeasureText(null!));
}
[Fact] public void Draw_text_emits_one_quad_per_visible_glyph_at_whole_pixels() {
    frame.DrawText("ab c\n中", new Vector2(10.4f, 20.6f), Color.White); frame.Dispose();
    var quads = fake.Quads();
    Assert.Equal(4, quads.Count);                                              // a, b, c, ?   (space draws nothing)
    Assert.All(quads, q => { Assert.Equal(MathF.Round(q.min.X), q.min.X); Assert.Equal(MathF.Round(q.min.Y), q.min.Y); });
    Assert.True(quads[3].min.Y >= quads[0].min.Y + Font.Default.LineHeight - 1);
    Assert.Single(fake.Calls, c => c.StartsWith("Draw"));                      // one atlas, one draw
}
[Fact] public void Load_rejects_non_font_file() {
    var ex = Assert.Throws<InvalidDataException>(() => Font.Load(Asset("corrupt.png"), 16));
    Assert.Contains("corrupt.png", ex.Message);
}
[Fact] public void Load_rejects_bad_size() => Assert.Throws<ArgumentOutOfRangeException>(() => Font.Load(Asset("any.ttf"), 0));
```

- [ ] **Step 2:** Run `dotnet test tests/Bolt.Tests --filter "FullyQualifiedName~FontTests"`. Expected: compile failure.
- [ ] **Step 3:** Implement with StbTrueTypeSharp. Atlas is a white RGBA texture with coverage in alpha, nearest filtering.
- [ ] **Step 4:** Run the same command. Expected: pass.
- [ ] **Step 5:** Commit: `feat: Font and DrawText`.

---

### Task 9: The OpenGL device

**Files:**
- Create: `src/Bolt/Graphics/Gpu/OpenGl/GlDevice.cs` (split into partial files by area if it passes about 400 lines: `GlDevice.Textures.cs`, `GlDevice.Shaders.cs`, `GlDevice.Draw.cs`)

**Interfaces:**
- Consumes: `IGpuDevice` and types from Task 4.
- Produces: `internal sealed class GlDevice : IGpuDevice` with constructor `GlDevice(Silk.NET.OpenGL.GL gl)` and `internal void ContextChanged(object contextKey)`, `internal void ContextClosed(object contextKey)`.

Requirements the interface does not state:

- Handles are the device's own ids mapped to GL names; a default `GpuHandle` as target means framebuffer 0.
- **Vertex array objects and framebuffer objects are not shared between OpenGL contexts; textures, buffers and shaders are.** Keep VAOs and FBOs in a cache keyed by `(contextKey, object)`, built on first use in that context and deleted in `ContextClosed`. `ContextChanged` is called by `Window` whenever it makes a context current.
- Top-left origin everywhere: `UpdateTexture` and `CreateTexture` take row 0 as the top row; scissor rectangles and `ReadPixels` take top-left coordinates and are converted for the current target's height. A render target's texture drawn with `DrawTexture` must appear the right way up; `ReadPixels` on a render target and on the window must agree with what was drawn at those coordinates. Choose one mechanism (flip in the projection for render targets, or flip on read and on sample) and apply it consistently.
- Blend modes: `None` disabled; `Alpha` = `SRC_ALPHA, ONE_MINUS_SRC_ALPHA`; `Additive` = `SRC_ALPHA, ONE`; `Multiply` = `DST_COLOR, ZERO`.
- Depth: `None` disabled; `Test` = `LEQUAL`, no write; `TestAndWrite` = `LEQUAL`, write. Cull: front face is clockwise in the top-left coordinate system the public API uses.
- Vertex attributes are bound to locations by their index in the layout. `Byte4Normalized` is normalised unsigned bytes.
- `CreateShader` failure throws `ShaderException` whose message contains the stage (`vertex`, `fragment` or `link`) and the driver's info log.
- `SetUniform` on a name the shader does not have is ignored silently.
- State is cached; redundant GL calls are skipped. Pixel unpack and pack alignment are 1.
- The default framebuffer is created without sRGB conversion (`GL_FRAMEBUFFER_SRGB` disabled).

This task has no unit tests; it is proven by Task 11's smoke tests, which must be green before this task is considered done.

- [ ] **Step 1:** Implement `GlDevice`.
- [ ] **Step 2:** Run `dotnet build`. Expected: succeeded, 0 warnings.
- [ ] **Step 3:** Commit: `feat: OpenGL implementation of the GPU seam`.

---

### Task 10: Window, frame loop, timing and input wiring

**Files:**
- Create: `src/Bolt/Window.cs`, `src/Bolt/Input/SilkInput.cs`
- Test: `tests/Bolt.Tests/FrameClockTests.cs`; create `src/Bolt/FrameClock.cs`

**Interfaces:**
- Consumes: everything above.
- Produces:

```csharp
internal sealed class FrameClock {                         // pure, testable
    public void Tick(double nowSeconds);                   // call once per presented frame
    public float DeltaTime { get; }                        // 0 on the first tick; otherwise now - previous, clamped to 0.25
    public double Time { get; }                            // seconds since the first tick
    public int Fps { get; }                                // frames counted in the last whole second; 0 during the first second
}
public sealed class Window : IDisposable {
    public Window(int width, int height, string title, bool vsync = true, bool resizable = false);
    public bool IsOpen { get; }                            // false after the close button, Close() or Dispose()
    public void Close();
    public string Title { get; set; }
    public int Width { get; } public int Height { get; }   // framebuffer size in physical pixels
    public bool VSync { get; set; }
    public int TargetFps { get; set; }                     // 0 = no limit; otherwise Dispose of the frame waits to hold the rate
    public float DeltaTime { get; } public double Time { get; } public int Fps { get; }
    public Keyboard Keyboard { get; } public Mouse Mouse { get; } public IReadOnlyList<Gamepad> Gamepads { get; }
    public event Action<int, int>? Resized;
    public Frame BeginFrame();                             // no clear
    public Frame BeginFrame(Color clear);
    public void Dispose();
}
```

- Behaviour:
  - The first `Window` creates the process-wide device: an invisible Silk.NET window with an OpenGL 3.3 core context, a `GlDevice` on it, and `GraphicsDevice.Set(device)`. That hidden context and the device live until process exit. Every `Window` creates its own visible Silk.NET window whose context shares with the hidden one, makes it current and calls `GlDevice.ContextChanged`. Disposing a `Window` calls `ContextClosed` and leaves the device and all resources alive.
  - `Window` owns one `Batcher` and one reusable `Frame`; `BeginFrame` returns that same instance (no allocation per frame). Calling `BeginFrame` while a frame is open throws `InvalidOperationException("The previous frame is still open. Dispose it before beginning another.")`.
  - End of frame (the `onEnd` passed to `Frame`): swap buffers; `GraphicsDevice.DrainLeaks()`; hold `TargetFps` if set; `FrameClock.Tick`; advance keyboard, mouse and gamepads; poll window events (which fills in the next frame's input and may clear `IsOpen`).
  - The constructor polls events once so input and size are valid before the first frame.
  - Mouse position is in the same physical pixels as `Width` and `Height`.
  - If the framebuffer is 0 wide or high (minimised), `BeginFrame` returns a frame whose draws are discarded and whose end still polls events and ticks the clock; nothing throws.
  - `SilkInput` holds all `Silk.NET.Input` code: it subscribes to key, mouse and gamepad events and writes into the `ButtonState`, `Mouse` and `Gamepad` objects, casting enums.

- [ ] **Step 1: Write failing tests**

```csharp
[Fact] public void First_tick_has_zero_delta() { var c = new FrameClock(); c.Tick(100); Assert.Equal(0f, c.DeltaTime); Assert.Equal(0d, c.Time); }
[Fact] public void Delta_is_the_gap_between_ticks() { var c = new FrameClock(); c.Tick(100); c.Tick(100.016); Assert.Equal(0.016f, c.DeltaTime, 4); Assert.Equal(0.016, c.Time, 4); }
[Fact] public void A_long_stall_is_clamped() { var c = new FrameClock(); c.Tick(0); c.Tick(5); Assert.Equal(0.25f, c.DeltaTime); }
[Fact] public void Fps_counts_frames_per_whole_second() {
    var c = new FrameClock(); for (var i = 0; i <= 120; i++) c.Tick(i / 60.0);
    Assert.Equal(60, c.Fps);
}
```

- [ ] **Step 2:** Run `dotnet test tests/Bolt.Tests --filter "FullyQualifiedName~FrameClockTests"`. Expected: compile failure.
- [ ] **Step 3:** Implement `FrameClock`, then `SilkInput` and `Window`.
- [ ] **Step 4:** Run `dotnet test tests/Bolt.Tests`. Expected: every unit test in the project passes.
- [ ] **Step 5:** Commit: `feat: Window, frame loop, timing, input wiring`.

---

### Task 11: Smoke tests, samples and README

**Files:**
- Create: `tests/Bolt.SmokeTests/Bolt.SmokeTests.csproj`, `tests/Bolt.SmokeTests/RenderingSmokeTests.cs`, `samples/HelloWindow/Program.cs`, `samples/Shapes/Program.cs`, `samples/Sprite/Program.cs` (+ `ship.png`, a 32x32 image drawn for this project), `samples/Text/Program.cs`, one `.csproj` per sample, `README.md`

**Interfaces:**
- Consumes: the whole public API; `Frame.ReadPixel` (internal, visible to `Bolt.SmokeTests`).

- [ ] **Step 1: Write the smoke tests.** All in one non-parallel collection with `[Trait("Category", "Gpu")]`, sharing one 64x64 window via a fixture. `Near(expected, actual)` passes when every channel differs by at most 2.

```csharp
[Fact] public void Clear_fills_the_window() { using var f = w.BeginFrame(new Color(10, 20, 30)); Near(new Color(10, 20, 30), f.ReadPixel(0, 0)); Near(new Color(10, 20, 30), f.ReadPixel(63, 63)); }
[Fact] public void Rectangle_edges_are_exact() {
    using var f = w.BeginFrame(Color.Black); f.DrawRectangle(new Rect(10, 10, 5, 5), Color.Red);
    Near(Color.Red, f.ReadPixel(10, 10)); Near(Color.Red, f.ReadPixel(14, 14));
    Near(Color.Black, f.ReadPixel(9, 10)); Near(Color.Black, f.ReadPixel(15, 14)); Near(Color.Black, f.ReadPixel(10, 15));
}
[Fact] public void Horizontal_line_is_one_pixel_thick_and_includes_both_ends() {
    using var f = w.BeginFrame(Color.Black); f.DrawLine(new(10, 20), new(14, 20), Color.White);
    Near(Color.White, f.ReadPixel(10, 20)); Near(Color.White, f.ReadPixel(14, 20));
    Near(Color.Black, f.ReadPixel(9, 20)); Near(Color.Black, f.ReadPixel(15, 20)); Near(Color.Black, f.ReadPixel(12, 19)); Near(Color.Black, f.ReadPixel(12, 21));
}
[Fact] public void Texture_is_upright_and_unfiltered() {
    using var t = Texture.Create(2, 2, new[] { Color.Red, Color.Green, Color.Blue, Color.White });
    using var f = w.BeginFrame(Color.Black); f.DrawTexture(t, new Rect(0, 0, 2, 2), new Rect(20, 20, 20, 20));
    Near(Color.Red, f.ReadPixel(21, 21)); Near(Color.Green, f.ReadPixel(38, 21)); Near(Color.Blue, f.ReadPixel(21, 38)); Near(Color.White, f.ReadPixel(38, 38));
    Near(Color.Red, f.ReadPixel(29, 29));                                      // nearest: no blending at the seam
}
[Fact] public void Alpha_blending_is_straight_alpha() {
    using var f = w.BeginFrame(Color.Black); f.DrawRectangle(new Rect(0, 0, 8, 8), new Color(255, 255, 255, 128));
    Near(new Color(128, 128, 128), f.ReadPixel(4, 4));
}
[Fact] public void Render_target_round_trip_is_upright() {
    using var rt = RenderTarget.Create(16, 16);
    using var f = w.BeginFrame(Color.Black);
    f.SetTarget(rt); f.Clear(Color.Blue); f.DrawRectangle(new Rect(0, 0, 8, 8), Color.Red);
    Near(Color.Red, f.ReadPixel(0, 0)); Near(Color.Blue, f.ReadPixel(15, 15));
    f.SetTarget(null); f.DrawTexture(rt.Texture, new Vector2(40, 40));
    Near(Color.Red, f.ReadPixel(41, 41)); Near(Color.Blue, f.ReadPixel(54, 54));
}
[Fact] public void Scissor_clips_in_top_left_coordinates() {
    using var f = w.BeginFrame(Color.Black); f.Scissor = new Rect(0, 0, 4, 4); f.DrawRectangle(new Rect(0, 0, 64, 64), Color.Red);
    Near(Color.Red, f.ReadPixel(3, 3)); Near(Color.Black, f.ReadPixel(4, 4)); Near(Color.Black, f.ReadPixel(3, 60));
}
[Fact] public void Text_puts_ink_on_screen() {
    using var f = w.BeginFrame(Color.Black); f.DrawText("H", new Vector2(4, 4), Color.White);
    var lit = 0; for (var y = 4; y < 20; y++) for (var x = 4; x < 16; x++) if (f.ReadPixel(x, y).R > 200) lit++;
    Assert.InRange(lit, 8, 120);
}
[Fact] public void Custom_shader_geometry_with_depth_draws_the_nearer_triangle() {
    /* Two overlapping full-screen triangles through Frame.Draw with a user shader that outputs a uniform colour,
       red at z=0.2 drawn first, green at z=0.8 drawn second, on a RenderTarget created with depth: true,
       state DepthMode.TestAndWrite. Assert the centre pixel is red. */
}
[Fact] public void Multiple_textures_reach_a_custom_shader() {
    /* User shader outputs texture(uTexture0,uv) + texture(uTexture1,uv); bind a 1x1 red and a 1x1 blue texture;
       assert the centre pixel is magenta. */
}
[Fact] public void Mipmapped_linear_texture_averages_when_minified() {
    /* 2x2 black/white checker, GenerateMipmaps, Filter = Linear, drawn into a 1x1 destination; assert the pixel is mid grey (100..155). */
}
[Fact] public void A_second_window_after_disposing_the_first_can_use_old_textures() {
    /* Own windows, not the fixture: create window A, create a red 1x1 texture, dispose A, create window B,
       draw the texture, assert red. */
}
[Fact] public void Bad_shader_reports_the_stage_and_log() {
    var ex = Assert.Throws<ShaderException>(() => Shader.Create("#version 330 core\nvoid main(){ nonsense }", "#version 330 core\nvoid main(){}"));
    Assert.Contains("vertex", ex.Message);
}
```

- [ ] **Step 2:** Run `dotnet test tests/Bolt.SmokeTests`. Expected: all pass. Fix `GlDevice` or `Window` until they do; a failure here that traces to Silk.NET itself is a dependency gap (stop and report).
- [ ] **Step 3: Minimised-window check (Review Focus 5).** Add a smoke test that creates a resizable window, minimises it through the internal Silk handle, runs three `BeginFrame`/`Dispose` cycles with a draw call in each, and asserts no exception and `IsOpen` still true. Run it. Expected: pass.
- [ ] **Step 4: Samples.** Each is a console project referencing `Bolt`, at most about 30 lines, written in the spec's top-to-bottom style:
  - `HelloWindow`: 1280x720 window titled "Hello", clear to cornflower blue `(100, 149, 237)`, Escape closes.
  - `Shapes`: one of every shape method, filled and outlined, in different colours.
  - `Sprite`: loads `ship.png`, moves it with the arrow keys at 200 pixels per second using `DeltaTime`, rotates with Q and E.
  - `Text`: draws the frame rate with the default font at (10, 10) and a multi-line string.
- [ ] **Step 5:** Run each sample (`dotnet run --project samples/HelloWindow`, and so on) and confirm by eye that it does what its description says. Record "seen working" per sample in `docs/reports/m0-gates.md`.
- [ ] **Step 6:** Write `README.md`: what the project is (two sentences from the spec's intent), the hello-window program, how to build and test (`dotnet build`, `dotnet test tests/Bolt.Tests`, `dotnet test tests/Bolt.SmokeTests`), and a "status: Milestone 0, Windows only" line.
- [ ] **Step 7:** Run `dotnet build` and both test projects one last time. Expected: 0 warnings, all tests pass.
- [ ] **Step 8:** Commit: `feat: smoke tests, samples, README`.
