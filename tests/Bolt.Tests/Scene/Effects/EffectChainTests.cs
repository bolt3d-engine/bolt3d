using Bolt.Graphics.Gpu;
using Bolt.Scene;

namespace Bolt.Tests.Scene.Effects;

/// <summary>
/// Camera effects without a GPU: the camera's list (order, the same effect twice, several cameras and worlds, disposal,
/// a freed camera), and on the fake device which passes the chain makes, in which order, with which inputs, when shaders
/// and scratch targets are made and released, and what a render without enabled effects costs (nothing).
/// </summary>
[Collection("GraphicsDevice")]
public sealed class EffectChainTests
{
    const string Copy = "vec4 effect(vec2 uv) { return picture(uv); }";

    /// <summary>An effect of one pass; says when it runs.</summary>
    sealed class OnePass : Effect
    {
        readonly Action<EffectPass>? _before;

        public OnePass(string name = "", Action<EffectPass>? before = null, string body = Copy)
        {
            (Name, _before) = (name, before);
            Shader = CreateShader(body);
        }

        public string Name { get; }

        public EffectShader Shader { get; }

        public int Disposals { get; private set; }

        public EffectShader Make(string body) => CreateShader(body);

        protected override void Apply(EffectPass pass)
        {
            _before?.Invoke(pass);
            pass.Draw(Shader);
        }

        protected override void Dispose(bool disposing) => Disposals++;
    }

    /// <summary>An effect whose passes the test writes.</summary>
    sealed class Scripted : Effect
    {
        public Scripted(int shaders = 1)
        {
            Shaders = Enumerable.Range(0, shaders).Select(_ => CreateShader(Copy)).ToArray();
        }

        public EffectShader[] Shaders { get; }

        public Action<EffectPass, EffectShader[]> Script { get; set; } = (_, _) => { };

        public EffectShader Make(string body) => CreateShader(body);

        protected override void Apply(EffectPass pass) => Script(pass, Shaders);
    }

    static (World World, CameraEntity Camera) Scene()
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, 64, 64);
        var cam = w.CreateCamera();
        w.CreateCube().SetPosition(0, 0, 5);
        return (w, cam);
    }

    static int ShaderOf(FakeGpuDevice fake, string call) =>
        int.Parse(call[(call.IndexOf("shader=", StringComparison.Ordinal) + 7)..].Split(' ')[0]);

    /// <summary>The full-screen draws since <paramref name="from"/>: those with the full-screen vertex shader.</summary>
    static List<DrawCall> Passes(FakeGpuDevice fake, int from = 0) =>
        fake.DrawCalls.Skip(from).Where(d => fake.ShaderSources[d.Shader.Id].Vertex == ShaderPrelude.FullScreenVertex).ToList();

    // ---------------------------------------------------------------- the list

    [Fact]
    public void The_list_keeps_attach_order_and_ignores_an_effect_added_twice()
    {
        var (w, cam) = Scene();
        OnePass a = new("a"), b = new("b"), c = new("c");
        Assert.Empty(cam.Effects);
        Assert.Same(cam.Effects, cam.Effects);
        cam.Effects.Add(a);
        cam.Effects.Add(b);
        cam.Effects.Add(a);            // ignored
        cam.Effects.Insert(0, b);      // ignored
        cam.Effects.Insert(1, c);
        cam.Effects[0] = c;            // ignored: it is in the list already
        Assert.Equal([a, c, b], cam.Effects);
        Assert.True(cam.Effects.Remove(c));
        Assert.False(cam.Effects.Remove(c));
        cam.Effects[1] = c;
        Assert.Equal([a, c], cam.Effects);
        Assert.Throws<ArgumentNullException>(() => cam.Effects.Add(null!));
        cam.Effects.Clear();
        Assert.Empty(cam.Effects);
        w.Dispose();
    }

    [Fact]
    public void One_effect_may_be_on_several_cameras_and_worlds_and_disposing_it_removes_it_from_all()
    {
        var (w1, cam1) = Scene();
        var (w2, cam2) = Scene();
        var cam3 = w2.CreateCamera();
        OnePass shared = new("shared"), other = new("other"), last = new("last");
        cam1.Effects.Add(other);
        cam1.Effects.Add(shared);
        cam1.Effects.Add(last);
        cam2.Effects.Add(shared);
        cam3.Effects.Add(shared);
        cam3.Effects.Add(other);

        Assert.False(shared.IsDisposed);
        shared.Dispose();
        shared.Dispose();

        Assert.True(shared.IsDisposed);
        Assert.Equal(1, shared.Disposals);
        Assert.Equal([other, last], cam1.Effects);   // disposed in the middle of the list: the others keep their order
        Assert.Empty(cam2.Effects);
        Assert.Equal([other], cam3.Effects);
        Assert.Throws<ObjectDisposedException>(() => cam2.Effects.Add(shared));
        Assert.Throws<ObjectDisposedException>(() => cam1.Effects.Insert(0, shared));
        Assert.Throws<ObjectDisposedException>(() => cam1.Effects[0] = shared);
        Assert.Throws<ObjectDisposedException>(() => shared.Make(Copy));
        w1.Dispose();
        w2.Dispose();
    }

    [Fact]
    public void A_freed_camera_lets_go_of_its_effects()
    {
        var (w, cam) = Scene();
        var other = w.CreateCamera();
        var e = new OnePass();
        cam.Effects.Add(e);
        other.Effects.Add(e);
        var list = cam.Effects;

        cam.Free();

        Assert.Empty(list);
        Assert.Throws<ObjectDisposedException>(() => cam.Effects);
        Assert.Throws<ObjectDisposedException>(() => list.Add(e));
        Assert.Equal(1, e.CameraCount);
        w.Clear();   // frees the other camera
        Assert.Equal(0, e.CameraCount);
        e.Dispose();   // nothing left to detach from
        Assert.False(e.Enabled && !e.IsDisposed);
    }

    // ---------------------------------------------------------------- the renderer (fake device)

    [Fact]
    public void A_camera_without_an_enabled_effect_is_drawn_as_a_camera_without_effects()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        w.Render(tf.Frame);   // the mesh layer's programs are made
        w.ReleaseGraphics();
        var bare = Diagnostics.LiveGraphicsResources;
        w.Render(tf.Frame);
        fake.Calls.Clear();
        w.Render(tf.Frame);
        var before = fake.Calls.ToList();
        var live = Diagnostics.LiveGraphicsResources;

        var runs = 0;
        OnePass a = new("a", _ => runs++) { Enabled = false }, b = new("b", _ => runs++) { Enabled = false };
        _ = cam.Effects;   // an empty list
        fake.Calls.Clear();
        w.Render(tf.Frame);
        Assert.Equal(before, fake.Calls);

        cam.Effects.Add(a);
        cam.Effects.Add(b);
        fake.Calls.Clear();
        w.Render(tf.Frame);

        Assert.Equal(before, fake.Calls);
        Assert.Equal(0, runs);
        Assert.Null(w.Renderer!.ScenePicture);
        Assert.Equal(live, Diagnostics.LiveGraphicsResources);   // no picture, no scratch target, no shader

        b.Enabled = true;
        w.Render(tf.Frame);
        Assert.Equal(1, runs);
        Assert.NotNull(w.Renderer.ScenePicture);
        a.Dispose();
        b.Dispose();
        w.Dispose();
        Assert.Equal(bare, Diagnostics.LiveGraphicsResources);
    }

    [Fact]
    public void Enabled_effects_run_in_attach_order_each_reading_what_the_one_before_wrote()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        var order = new List<string>();
        OnePass a = new("a", _ => order.Add("a")), b = new("b", _ => order.Add("b")), c = new("c", _ => order.Add("c"));
        cam.Effects.Add(a);
        cam.Effects.Add(b);
        cam.Effects.Add(c);
        b.Enabled = false;
        Assert.DoesNotContain(fake.ShaderSources, s => s.Value.Vertex == ShaderPrelude.FullScreenVertex);   // nothing is compiled until an effect runs

        w.Render(tf.Frame);

        Assert.Equal(["a", "c"], order);
        var passes = Passes(fake);
        Assert.Equal(2, passes.Count);
        var picture = w.Renderer!.ScenePicture!;
        // two passes: the picture is back on the side it started on; the first pass read that side and wrote the other
        Assert.Equal(picture.Color.Handle.Id, passes[0].Textures[0].Id);
        Assert.Equal(picture.Next.Texture.Handle.Id, passes[1].Textures[0].Id);
        Assert.All(passes, p => Assert.Equal(picture.Depth.Handle.Id, p.Textures[1].Id));
        Assert.All(passes, p => Assert.Equal(2, p.TextureCount));
        Assert.NotEqual(passes[0].Shader.Id, passes[1].Shader.Id);

        // b enabled, a removed, c first
        order.Clear();
        b.Enabled = true;
        cam.Effects.Remove(c);
        cam.Effects.Insert(0, c);
        cam.Effects.Remove(a);
        var shaders = fake.Calls.Count(x => x == "CreateShader");
        w.Render(tf.Frame);
        Assert.Equal(["c", "b"], order);
        Assert.Equal(shaders + 1, fake.Calls.Count(x => x == "CreateShader"));   // b's; c's is kept

        // an effect disposed in the middle of the list while the chain runs is not run
        order.Clear();
        var killer = new OnePass("killer", _ => { order.Add("killer"); b.Dispose(); });
        cam.Effects.Insert(0, killer);
        w.Render(tf.Frame);
        Assert.Equal(["killer", "c"], order);
        Assert.Equal([killer, c], cam.Effects);

        foreach (var e in new[] { a, c, killer }) e.Dispose();
        w.Dispose();
    }

    [Fact]
    public void Every_pass_gets_the_built_in_inputs()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        cam.SetViewport(8, 4, 40, 20);
        cam.Near = 2;
        cam.Far = 500;
        w.Time = 2.5f;
        EffectPass? seen = null;
        var e = new OnePass("e", p =>
        {
            seen = p;
            Assert.Same(cam, p.Camera);
            Assert.Same(tf.Frame, p.Frame);
            Assert.Equal(new Rect(8, 4, 40, 20), p.Area);
            Assert.Equal(2.5f, p.Time);
            Assert.Same(w.Renderer!.ScenePicture!.Color, p.Picture);
            Assert.Same(w.Renderer.ScenePicture.Depth, p.Depth);
        });
        cam.Effects.Add(e);

        w.Render(tf.Frame);

        var pass = Assert.Single(Passes(fake));
        float[] U(string name) => fake.Uniforms[(pass.Shader.Id, name)];
        Assert.Equal([64f, 64f], U("uPictureSize"));
        Assert.Equal([2.5f], U("uTime"));
        Assert.Equal([2f, 500f], U("uDepthRange"));
        Assert.Equal([0f], U("uOrthographic"));
        Assert.Equal([1f], U("uKeepAlpha"));
        Assert.Equal([1f], U("uTexture0BottomUp"));
        // the camera's rectangle in the coordinates of vUv (the picture is stored bottom-up): x 8..48, y 40..60 from below
        Assert.Equal([8 / 64f, 40 / 64f, 40 / 64f, 20 / 64f], U("uViewport"));
        Assert.Equal([8.5f / 64, 40.5f / 64, 47.5f / 64, 59.5f / 64], U("uArea"));
        Assert.Equal([0f, 0f, 1f, 1f], U("uPassMap"));
        Assert.Equal(new Rect(8, 4, 40, 20), pass.State.Scissor);

        // an orthographic camera, and a shader that sets alpha itself
        cam.Projection = CameraProjection.Orthographic;
        e.Shader.KeepAlpha = false;
        w.Render(tf.Frame);
        Assert.Equal([1f], U("uOrthographic"));
        Assert.Equal([0f], U("uKeepAlpha"));

        // the pass is of no use outside Apply
        Assert.Throws<InvalidOperationException>(() => seen!.Draw(e.Shader));
        Assert.Throws<InvalidOperationException>(() => seen!.Picture);
        Assert.Throws<InvalidOperationException>(() => seen!.Scratch(2));
        e.Dispose();
        w.Dispose();
    }

    [Fact]
    public void An_effect_shader_is_the_prelude_the_header_the_body_and_a_main_that_keeps_alpha()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        const string body = "uniform float uAmount;\nvec4 effect(vec2 uv) { return picture(uv) * uAmount; }";
        var e = new OnePass("e", body: body);
        cam.Effects.Add(e);
        e.Shader.Compile();   // may be compiled ahead of its first pass
        e.Shader.Set("uAmount", 0.25f);

        w.Render(tf.Frame);

        var pass = Assert.Single(Passes(fake));
        var (vertex, fragment) = fake.ShaderSources[pass.Shader.Id];
        Assert.Equal(ShaderPrelude.FullScreenVertex, vertex);
        Assert.Equal(EffectShader.FragmentSource(body), fragment);
        Assert.StartsWith(ShaderPrelude.Fragment + EffectShader.Header, fragment);
        Assert.Contains("#line 1\n" + body + "\n", fragment);
        Assert.Contains("uKeepAlpha", fragment[fragment.IndexOf(body, StringComparison.Ordinal)..]);
        foreach (var name in new[] { "uTexture0", "uTexture1", "uPictureSize", "uTime", "uDepthRange", "float sceneDepth(vec2 uv)", "vec4 picture(vec2 uv)" })
            Assert.Contains(name, EffectShader.Header);
        Assert.Equal([0.25f], fake.Uniforms[(pass.Shader.Id, "uAmount")]);
        Assert.Single(fake.ShaderSources, s => s.Value.Vertex == ShaderPrelude.FullScreenVertex);   // compiled once
        e.Dispose();
        w.Dispose();
    }

    [Fact]
    public void Shaders_are_released_with_the_effect_with_the_worlds_graphics_and_with_the_device()
    {
        var first = new DeviceScope(out var fake);
        var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        var e = new Scripted(shaders: 2) { Script = (p, s) => { p.Draw(s[0]); p.Draw(s[1]); } };
        w.Render(tf.Frame);   // the mesh layer's programs are made and stay
        w.ReleaseGraphics();
        var live = Diagnostics.LiveGraphicsResources;
        cam.Effects.Add(e);
        w.Render(tf.Frame);
        var ids = Passes(fake).Select(p => p.Shader.Id).ToArray();
        Assert.Equal(2, ids.Distinct().Count());

        // the world's GPU objects released (before a graphics mode change): the shaders of its cameras' effects too
        w.ReleaseGraphics();
        Assert.Contains($"DestroyShader {ids[0]}", fake.Calls);
        Assert.Contains($"DestroyShader {ids[1]}", fake.Calls);
        Assert.Equal(live, Diagnostics.LiveGraphicsResources);
        var from = fake.DrawCalls.Count;
        w.Render(tf.Frame);   // made again
        var again = Passes(fake, from).Select(p => p.Shader.Id).ToArray();
        Assert.Equal(2, again.Length);
        Assert.Empty(again.Intersect(ids));

        // another device: the old programs are forgotten, not destroyed on the new device
        w.Dispose();   // the world goes; the effect is the program's and keeps its two programs
        Assert.Equal(live + 2, Diagnostics.LiveGraphicsResources);
        tf.Dispose();
        first.Dispose();
        using var second = new DeviceScope(out var fake2);
        using var tf2 = new TestFrame(fake2, 64, 64);
        e.Shaders[0].Compile();
        Assert.DoesNotContain(fake2.Calls, c => c.StartsWith("DestroyShader"));
        Assert.Equal(live + 2, Diagnostics.LiveGraphicsResources);   // one forgotten and made anew, one still to forget
        e.Dispose();
        Assert.Single(fake2.Calls, c => c.StartsWith("DestroyShader"));     // only the one of this device
        Assert.Equal(live, Diagnostics.LiveGraphicsResources);
        Assert.Throws<ObjectDisposedException>(() => e.Shaders[0].Compile());
        e.Shaders[0].Set("uAmount", 1f);   // ignored
    }

    [Fact]
    public void A_shader_that_does_not_compile_draws_nothing_and_the_world_warns_once()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        var warnings = new List<string>();
        w.Warning += (key, text) => warnings.Add(text);
        bool? drawn = null;
        var e = new Scripted { Script = (p, s) => { s[0].Set("uAmount", 1f); drawn = p.Draw(s[0]); } };
        cam.Effects.Add(e);
        w.Render(tf.Frame);   // the mesh layer's programs are made
        Assert.True(drawn);
        w.ReleaseGraphics();
        fake.ShaderFails = vertex => vertex == ShaderPrelude.FullScreenVertex;
        var from = fake.DrawCalls.Count;

        w.Render(tf.Frame);
        w.Render(tf.Frame);

        Assert.False(drawn);
        Assert.Empty(Passes(fake, from));
        var warning = Assert.Single(warnings);
        Assert.Contains("camera effect", warning);
        Assert.Contains("too many uniforms", warning);
        Assert.Equal(1, fake.Calls.Count(c => c == "CreateShader") - fake.ShaderSources.Count);   // tried once
        Assert.Throws<ShaderException>(() => e.Shaders[0].Compile());   // asked for by name, it says why
        e.Dispose();
        w.Dispose();
    }

    [Fact]
    public void Scratch_targets_are_the_cameras_rectangle_divided_kept_reused_and_released()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        cam.SetViewport(8, 4, 41, 20);
        w.Render(tf.Frame);   // the mesh layer's programs are made
        w.ReleaseGraphics();
        var live = Diagnostics.LiveGraphicsResources;
        RenderTarget? half = null, other = null, eighth = null;
        var e = new Scripted(shaders: 3)
        {
            Script = (p, s) =>
            {
                half = p.Scratch(2);
                other = p.Scratch(2, 1);
                eighth = p.Scratch(8);
                Assert.Same(half, p.Scratch(2));
                Assert.NotSame(half, other);
                Assert.Throws<ArgumentOutOfRangeException>(() => p.Scratch(3));
                Assert.Throws<ArgumentOutOfRangeException>(() => p.Scratch(0));
                Assert.Throws<ArgumentOutOfRangeException>(() => p.Scratch(2, 2));
                Assert.Throws<ArgumentException>(() => p.DrawInto(half, s[0], half.Texture));   // reads what it writes
                Assert.Throws<ArgumentNullException>(() => p.DrawInto(null!, s[0]));
                Assert.True(p.DrawInto(half, s[0]));               // the picture into a half-size target
                Assert.True(p.DrawInto(other, s[1], half.Texture)); // one scratch target into the other
                Assert.True(p.Draw(s[2], other.Texture));           // and back into the picture
            },
        };
        cam.Effects.Add(e);

        w.Render(tf.Frame);

        Assert.Equal((21, 10), (half!.Width, half.Height));   // rounded up
        Assert.Equal((21, 10), (other!.Width, other.Height));
        Assert.Equal((6, 3), (eighth!.Width, eighth.Height));
        Assert.False(half.HasDepth);
        var picture = w.Renderer!.ScenePicture!;
        var passes = Passes(fake);
        Assert.Equal(3, passes.Count);
        float[] U(int pass, string name) => fake.Uniforms[(passes[pass].Shader.Id, name)];
        // into a scratch target: the whole of it is written, and it stands for the camera's rectangle of the picture
        Assert.Equal(new Rect(0, 0, 21, 10), passes[0].State.Scissor);
        Assert.Equal([8 / 64f, 40 / 64f, 41 / 64f, 20 / 64f], U(0, "uPassMap"));
        Assert.Equal([0f], U(0, "uKeepAlpha"));
        Assert.Equal([picture.Next.Texture.Handle.Id, picture.Depth.Handle.Id], Ids(passes[0]));   // Next: one swap was made since
        Assert.Equal([picture.Next.Texture.Handle.Id, picture.Depth.Handle.Id, half.Texture.Handle.Id], Ids(passes[1]));
        Assert.Equal([0f, 0f, 1f, 1f], U(2, "uPassMap"));
        Assert.Equal([1f], U(2, "uKeepAlpha"));
        Assert.Equal(new Rect(8, 4, 41, 20), passes[2].State.Scissor);
        Assert.Equal(other.Texture.Handle.Id, passes[2].Textures[2].Id);
        Assert.Contains($"SetTarget {half.Handle.Id} 21x10", fake.Calls);
        Assert.Null(tf.Frame.Target);   // the frame is back on its own target

        // the next frames make nothing
        fake.Calls.Clear();
        w.Render(tf.Frame);
        w.Render(tf.Frame);
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("Create") || c.StartsWith("Destroy"));

        // many viewport sizes: the number of targets kept is bounded
        var first = half;
        for (var k = 1; k <= 20; k++)
        {
            cam.SetViewport(0, 0, 20 + k, 20);
            w.Render(tf.Frame);
        }
        Assert.True(first.IsDisposed);
        Assert.False(half.IsDisposed);
        Assert.InRange(w.Renderer.Effects.ScratchCount, 3, EffectChain.MaxScratchTargets);

        e.Dispose();
        w.Dispose();
        Assert.Equal(0, w.Renderer.Effects.ScratchCount);
        Assert.Equal(live, Diagnostics.LiveGraphicsResources);

        static int[] Ids(DrawCall d)
        {
            var ids = new int[d.TextureCount];
            for (var i = 0; i < ids.Length; i++) ids[i] = d.Textures[i].Id;
            return ids;
        }
    }

    [Fact]
    public void Effects_run_in_RenderTo_and_not_in_the_faces_of_a_cube_map()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        var runs = 0;
        var e = new OnePass("e", p => { runs++; Assert.Equal(new Rect(0, 0, 32, 16), p.Area); });
        cam.Effects.Add(e);
        var t = WorldTexture.Create(32, 16);
        var cube = WorldTexture.Create(16, 16, TextureFlags.Color | TextureFlags.CubeMap);

        cam.RenderTo(tf.Frame, t);
        Assert.Equal(1, runs);
        w.RenderCubeMap(tf.Frame, cube, new System.Numerics.Vector3(0, 0, 0), cam);
        Assert.Equal(1, runs);

        e.Dispose();
        w.Dispose();
        t.Free();
        cube.Free();
    }

    [Fact]
    public void An_effect_that_throws_leaves_the_frame_as_it_was_and_the_pass_closed()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        EffectPass? seen = null;
        var e = new Scripted
        {
            Script = (p, s) =>
            {
                seen = p;
                p.DrawInto(p.Scratch(4), s[0]);
                throw new InvalidOperationException("an effect failed");
            },
        };
        cam.Effects.Add(e);

        Assert.Throws<InvalidOperationException>(() => w.Render(tf.Frame));

        Assert.Null(tf.Frame.Target);
        Assert.Throws<InvalidOperationException>(() => seen!.Area);
        e.Script = (p, s) => p.Draw(s[0]);
        w.Render(tf.Frame);   // and the next render works
        e.Dispose();
        w.Dispose();
    }

    [Fact]
    public void Rendering_the_world_from_inside_an_effect_throws_and_leaves_the_outer_render_usable()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        var t = WorldTexture.Create(32, 16);
        var cube = WorldTexture.Create(16, 16, TextureFlags.Color | TextureFlags.CubeMap);
        var refused = new List<string>();
        void Refused(Action render)
        {
            var e = Assert.Throws<InvalidOperationException>(render);
            refused.Add(e.Message);
        }
        var drawn = 0;
        var effect = new Scripted
        {
            Script = (p, s) =>
            {
                Refused(() => w.Render(tf.Frame));
                Refused(() => cam.RenderTo(tf.Frame, t));
                Refused(() => w.RenderCubeMap(tf.Frame, cube, System.Numerics.Vector3.Zero));
                p.Draw(s[0]);   // the pass is still open and whole
                drawn++;
            },
        };
        cam.Effects.Add(effect);

        int before = fake.DrawCalls.Count;
        w.Render(tf.Frame);
        Assert.Equal(1, drawn);
        Assert.Equal(3, refused.Count);
        Assert.All(refused, m => Assert.Equal("The world cannot be rendered from inside a camera effect.", m));
        Assert.Null(tf.Frame.Target);
        Assert.Single(Passes(fake, before));

        // the next render, outside any effect, works and runs the effect again
        effect.Script = (p, s) => p.Draw(s[0]);
        w.Render(tf.Frame);
        cam.RenderTo(tf.Frame, t);
        Assert.Equal(3, Passes(fake, before).Count);

        effect.Dispose();
        w.Dispose();
        t.Free();
        cube.Free();
    }

    // ---------------------------------------------------------------- E1 review fixes

    [Fact]
    public void An_effect_that_disposes_itself_or_an_earlier_one_does_not_make_the_next_skip_a_render()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        var order = new List<string>();
        OnePass? once = null;
        once = new OnePass("once", _ => { order.Add("once"); once!.Dispose(); });
        var next = new OnePass("next", _ => order.Add("next"));
        cam.Effects.Add(once);
        cam.Effects.Add(next);

        w.Render(tf.Frame);
        Assert.Equal(["once", "next"], order);
        Assert.Equal([next], cam.Effects);

        order.Clear();
        var earlier = new OnePass("earlier", _ => order.Add("earlier"));
        var killer = new OnePass("killer", _ => { order.Add("killer"); earlier.Dispose(); });
        cam.Effects.Clear();
        cam.Effects.Add(earlier);
        cam.Effects.Add(killer);
        cam.Effects.Add(next);
        w.Render(tf.Frame);
        Assert.Equal(["earlier", "killer", "next"], order);

        // one removed further on by an effect before it still does not run in that render
        order.Clear();
        var later = new OnePass("later", _ => order.Add("later"));
        var remover = new OnePass("remover", _ => { order.Add("remover"); cam.Effects.Remove(later); });
        cam.Effects.Clear();
        cam.Effects.Add(remover);
        cam.Effects.Add(later);
        cam.Effects.Add(next);
        w.Render(tf.Frame);
        Assert.Equal(["remover", "next"], order);

        foreach (var e in new[] { next, killer, later, remover }) e.Dispose();
        w.Dispose();
    }

    [Fact]
    public void Draw_refuses_a_null_shader_and_the_texture_it_writes_and_Time_is_only_for_Apply()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        EffectPass? seen = null;
        var e = new Scripted
        {
            Script = (p, s) =>
            {
                seen = p;
                Assert.Throws<ArgumentNullException>(() => p.Draw(null!));
                var first = p.Picture;
                Assert.True(p.Draw(s[0]));
                // the picture read before that pass is the texture the next pass writes
                Assert.Throws<ArgumentException>(() => p.Draw(s[0], first));
                Assert.True(p.Draw(s[0], p.Picture));   // the picture so far may be read as an extra texture
            },
        };
        cam.Effects.Add(e);

        w.Render(tf.Frame);

        Assert.NotNull(seen);
        Assert.Throws<InvalidOperationException>(() => seen!.Time);
        Assert.Throws<InvalidOperationException>(() => seen!.View);
        Assert.Throws<InvalidOperationException>(() => seen!.Project(System.Numerics.Vector3.Zero, out _));
        e.Dispose();
        w.Dispose();
    }

    [Fact]
    public void An_effect_shader_sets_float_and_vector_arrays()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        foreach (var (name, length) in new[] { ("uK", 4), ("uP", 2), ("uQ", 2), ("uV", 2) })
            fake.UniformArrayLengths[name] = length;   // what the driver reports for the arrays below
        var e = new Scripted();
        var shader = e.Make("""
            uniform float uK[4];
            uniform vec2 uP[2];
            uniform vec3 uQ[2];
            uniform vec4 uV[2];
            vec4 effect(vec2 uv) { return picture(uv) * uK[0] + uV[1] + vec4(uP[1], uQ[1].x, 0.0); }
            """);
        e.Script = (p, _) =>
        {
            shader.Set("uK", [1f, 2f, 3f, 4f]);
            shader.Set("uP", [new System.Numerics.Vector2(1, 2), new System.Numerics.Vector2(3, 4)]);
            shader.Set("uQ", [System.Numerics.Vector3.One, new System.Numerics.Vector3(5, 6, 7)]);
            shader.Set("uV", [System.Numerics.Vector4.Zero, new System.Numerics.Vector4(5, 6, 7, 8)]);
            p.Draw(shader);
        };
        cam.Effects.Add(e);

        w.Render(tf.Frame);

        var id = Assert.Single(Passes(fake)).Shader.Id;
        Assert.Equal([1f, 2f, 3f, 4f], fake.Uniforms[(id, "uK")]);
        Assert.Equal([1f, 2f, 3f, 4f], fake.Uniforms[(id, "uP")]);
        Assert.Equal([1f, 1f, 1f, 5f, 6f, 7f], fake.Uniforms[(id, "uQ")]);
        Assert.Equal([0f, 0f, 0f, 0f, 5f, 6f, 7f, 8f], fake.Uniforms[(id, "uV")]);
        e.Dispose();
        w.Dispose();
    }

    [Fact]
    public void Attaching_an_effect_forgets_cameras_that_were_collected()
    {
        var e = new OnePass();
        AttachToWorldsThatAreDropped(e, 5);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var (w, cam) = Scene();
        cam.Effects.Add(e);
        Assert.Equal(1, e.CameraReferenceCount);
        e.Dispose();
        w.Dispose();

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void AttachToWorldsThatAreDropped(Effect effect, int count)
        {
            for (var i = 0; i < count; i++)
            {
                var (_, camera) = Scene();
                camera.Effects.Add(effect);
            }
        }
    }

    [Fact]
    public void The_pass_has_the_view_and_projection_the_picture_was_drawn_with_tween_included()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        cam.SetViewport(8, 4, 40, 20);
        cam.SetPosition(0, 0, 0);
        w.Capture();
        cam.SetPosition(4, 0, 0);
        System.Numerics.Matrix4x4 view = default, projection = default;
        System.Numerics.Vector2 ahead = default;
        bool aheadInFront = false, behindInFront = true, bottomUp = false;
        var e = new OnePass("e", p =>
        {
            (view, projection, bottomUp) = (p.View, p.Projection, p.Picture.IsBottomUp);
            ahead = p.Project(new System.Numerics.Vector3(2, 0, 10), out aheadInFront);
            p.Project(new System.Numerics.Vector3(2, 0, -10), out behindInFront);
        });
        cam.Effects.Add(e);

        w.Render(tf.Frame, tween: 0.5f);

        Assert.Equal(-2f, view.M41, 4);   // the camera half way: at x = 2
        Assert.True(aheadInFront);
        Assert.False(behindInFront);
        // straight ahead of the tweened camera: the middle of its viewport, (28, 14) from the target's top-left corner
        Assert.Equal(28f / 64, ahead.X, 4);
        Assert.Equal(bottomUp ? 1 - 14f / 64 : 14f / 64, ahead.Y, 4);
        Assert.Equal(1f, projection.M11, 4);   // zoom 1
        e.Dispose();
        w.Dispose();
    }

    [Fact]
    public void ProjectDirection_gives_the_point_at_infinity_wherever_the_camera_is()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        cam.SetViewport(8, 4, 40, 20);
        cam.SetPosition(100, -50, 30);   // a direction's place does not depend on where the camera is
        System.Numerics.Vector2 ahead = default, aside = default, point = default;
        bool aheadInFront = false, behindInFront = true, orthoInFront = true, bottomUp = false;
        var e = new OnePass("e", p =>
        {
            bottomUp = p.Picture.IsBottomUp;
            if (p.Camera.Projection == CameraProjection.Orthographic)
            {
                p.ProjectDirection(System.Numerics.Vector3.UnitZ, out orthoInFront);
                return;
            }
            ahead = p.ProjectDirection(new System.Numerics.Vector3(0, 0, 5), out aheadInFront);
            p.ProjectDirection(new System.Numerics.Vector3(0, 0, -1), out behindInFront);
            aside = p.ProjectDirection(new System.Numerics.Vector3(1, 0, 2), out _);
            // the same as a point far along that direction
            point = p.Project(new System.Numerics.Vector3(100 + 1000, -50, 30 + 2000), out _);
        });
        cam.Effects.Add(e);

        w.Render(tf.Frame);

        Assert.True(aheadInFront);
        Assert.False(behindInFront);
        Assert.Equal(28f / 64, ahead.X, 4);
        Assert.Equal(bottomUp ? 1 - 14f / 64 : 14f / 64, ahead.Y, 4);
        Assert.Equal(point.X, aside.X, 4);
        Assert.Equal(point.Y, aside.Y, 4);
        Assert.True(aside.X > ahead.X);

        cam.Projection = CameraProjection.Orthographic;
        w.Render(tf.Frame);
        Assert.False(orthoInFront);   // no point at infinity in an orthographic picture
        e.Dispose();
        w.Dispose();
    }

    [Fact]
    public void SceneDepth_is_scaled_by_the_camera_entitys_scale()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        cam.SetScale(2, 2, 2);
        var e = new OnePass();
        cam.Effects.Add(e);

        w.Render(tf.Frame);

        var id = Assert.Single(Passes(fake)).Shader.Id;
        Assert.Equal(2f, fake.Uniforms[(id, "uDepthScale")][0], 4);
        e.Dispose();
        w.Dispose();
    }
}
