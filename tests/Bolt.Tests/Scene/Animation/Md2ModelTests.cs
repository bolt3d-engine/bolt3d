using System.Globalization;
using System.Numerics;
using System.Text;
using Bolt.Scene;
using Bolt.Scene.Collision;
using Bolt.Scene.Geom;
using Bolt.Tests.Scene.Loading;

namespace Bolt.Tests.Scene.Animation;

/// <summary>
/// MD2 models (md2model.cpp, md2rep.cpp, the bbMD2 command bodies of bbblitz3d.cpp) without a graphics device: loading,
/// the animation clock against real Blitz3D (values confirmed on Blitz3D 1.98: <c>Oracle/md2-anim.bb</c> and
/// <c>.txt</c>, run with <c>dragon.md2</c>), the two frames and the blend factor a draw uses, copies, and bad input.
/// </summary>
public sealed class Md2ModelTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("bolt-md2-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    static string Dragon => Md2DataTests.CorpusFiles().First(f => Path.GetFileName(f) == "dragon.md2");

    static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);

    string Write(Md2Builder b, string name = "t.md2")
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllBytes(path, b.Build());
        return path;
    }

    // ------------------------------------------------------------------ against real Blitz3D

    static void S(StringBuilder o, Md2Model m, string tag) =>
        o.AppendLine($"{tag} t {F(m.Md2AnimTime)} a {(m.Md2Animating ? 1 : 0)} l {m.Md2AnimLength}");

    static void Run(World w, StringBuilder o, Md2Model m, string tag, int n, float e)
    {
        for (var i = 1; i <= n; i++)
        {
            w.Update(e);
            S(o, m, $"{tag} {i}");
        }
    }

    /// <summary><c>Oracle/md2-anim.bb</c> step by step: loop, ping-pong and one-shot both ways, swapped, clamped and
    /// out-of-range frames, speed 0, a sequence of one frame, modes 0, 4 and 5, the defaults, transitions (also during
    /// one, shorter than one update, negative, with speed 0), elapsed 0, negative and huge, a copy, a hidden model and a
    /// model under a hidden parent.</summary>
    [Md2DragonFact]
    public void The_animation_clock_runs_as_on_Blitz3D()
    {
        using var w = new World();
        var o = new StringBuilder();
        o.AppendLine("missing " + (w.LoadMd2(Path.Combine(_dir, "nothere.md2")) is null ? 0 : 1));
        var m = w.LoadMd2(Dragon)!;
        S(o, m, "load");
        w.Update(1); S(o, m, "load upd");
        m.AnimateMd2(1, 1, 0, 40); S(o, m, "loop");
        Run(w, o, m, "loop", 14, 3.7f);
        m.AnimateMd2(1, -1, 0, 40); S(o, m, "loopneg");
        Run(w, o, m, "loopneg", 6, 3.7f);
        m.AnimateMd2(1, 0.05f, 0, 40); S(o, m, "slow");
        Run(w, o, m, "slow", 5, 1);
        m.AnimateMd2(2, 1.5f, 40, 46); S(o, m, "pp");
        Run(w, o, m, "pp", 12, 1);
        m.AnimateMd2(2, -0.5f, 40, 46); S(o, m, "ppneg");
        Run(w, o, m, "ppneg", 8, 1);
        m.AnimateMd2(3, 1, 46, 54); S(o, m, "once");
        Run(w, o, m, "once", 10, 1);
        m.AnimateMd2(3, -1.25f, 46, 54); S(o, m, "onceneg");
        Run(w, o, m, "onceneg", 8, 1);
        m.AnimateMd2(1, 1, 10, 5); S(o, m, "swap");
        Run(w, o, m, "swap", 4, 2);
        m.AnimateMd2(1, 1, -5, 500); S(o, m, "clamp");
        Run(w, o, m, "clamp", 3, 100);
        m.AnimateMd2(1, 1, 500, 600); S(o, m, "beyond");
        Run(w, o, m, "beyond", 2, 1);
        m.AnimateMd2(1, 0, 10, 20); S(o, m, "speed0");
        Run(w, o, m, "speed0", 2, 1);
        m.AnimateMd2(1, 1, 7, 7); S(o, m, "len0");
        Run(w, o, m, "len0", 2, 1);
        m.AnimateMd2(0, 1, 0, 40); S(o, m, "mode0");
        Run(w, o, m, "mode0", 2, 1);
        m.AnimateMd2(5, 1, 0, 40); S(o, m, "mode5");
        Run(w, o, m, "mode5", 3, 15);
        m.AnimateMd2(4, -1, 0, 40); S(o, m, "mode4neg");
        Run(w, o, m, "mode4neg", 3, 1);
        m.AnimateMd2(); S(o, m, "default");
        Run(w, o, m, "default", 3, 100);
        m.AnimateMd2(1, 1, 0, 40); w.Update(5);
        m.AnimateMd2(1, 1, 40, 46, 4); S(o, m, "trans");
        Run(w, o, m, "trans", 7, 2.5f);
        m.AnimateMd2(1, 1, 0, 40, 3); w.Update(1);
        m.AnimateMd2(2, 2, 46, 54, 2.5f); S(o, m, "trans2");
        Run(w, o, m, "trans2", 5, 1);
        m.AnimateMd2(3, 1, 0, 10, 0.5f); S(o, m, "transhalf");
        Run(w, o, m, "transhalf", 3, 1);
        m.AnimateMd2(1, 1, 0, 10, -3); S(o, m, "transneg");
        Run(w, o, m, "transneg", 2, 1);
        m.AnimateMd2(1, 0, 5, 10, 3); S(o, m, "trans speed0");
        Run(w, o, m, "trans speed0", 4, 1);
        m.AnimateMd2(1, 1, 0, 40); S(o, m, "e");
        w.Update(0); S(o, m, "e0");
        w.Update(-2); S(o, m, "eneg");
        w.Update(-45); S(o, m, "eneg big");
        w.Update(1000); S(o, m, "e big");
        m.AnimateMd2(2, 1, 0, 40);
        w.Update(100); S(o, m, "pp big");
        w.Update(0.25f); S(o, m, "pp big2");
        m.AnimateMd2(1, 1, 0, 40); w.Update(7.5f);
        var c = m.Copy();
        S(o, c, "copy");
        w.Update(1); S(o, m, "orig"); S(o, c, "copy upd");
        c.AnimateMd2(1, 2, 40, 46); w.Update(1); S(o, m, "orig2"); S(o, c, "copy2");
        m.Hidden = true; w.Update(3); S(o, m, "hidden"); S(o, c, "copy3");
        m.Hidden = false; w.Update(3); S(o, m, "shown");
        var p = w.CreatePivot();
        var e = w.LoadMd2(Dragon, p)!;
        p.Hidden = true; e.AnimateMd2(1, 1, 0, 40); w.Update(2); S(o, e, "hidden parent");
        o.AppendLine($"anim {m.AnimLength} {F(m.AnimTime)} {(m.Animating ? 1 : 0)}");
        o.AppendLine("class " + (m is Md2Model ? "MD2" : "?"));
        AnimationProbe.AssertSameAsBlitz(AnimationProbe.Expected("md2-anim.txt"), o.ToString());
    }

    // ------------------------------------------------------------------ loading

    [Fact]
    public void Missing_unreadable_and_frameless_files_load_nothing()
    {
        using var w = new World();
        Assert.Null(w.LoadMd2(Path.Combine(_dir, "none.md2")));
        Assert.Null(w.LoadMd2(""));
        File.WriteAllBytes(Path.Combine(_dir, "junk.md2"), [1, 2, 3, 4, 5]);
        Assert.Null(w.LoadMd2(Path.Combine(_dir, "junk.md2")));
        // bbLoadMD2: a file with no frames is not valid (getValid), the command returns 0
        Assert.Null(w.LoadMd2(Write(new Md2Builder { Frames = [] }, "noframes.md2")));
        Assert.Empty(w.Entities);
    }

    [Fact]
    public void A_loaded_model_is_an_md2_model_with_no_surfaces_and_stands_still_at_frame_0()
    {
        using var w = new World();
        var p = w.CreatePivot();
        var m = w.LoadMd2(Write(new Md2Builder()), p)!;
        Assert.Same(p, m.Parent);
        Assert.False(m.IsMeshModel);
        Assert.Empty(m.Surfaces);
        Assert.Equal(2, m.Md2AnimLength);
        Assert.Equal(0, m.Md2AnimTime);
        Assert.False(m.Md2Animating);
        Assert.False(m.HasAnimation);   // the entity animator is another thing (AnimLength -1 on Blitz3D)
        Assert.Equal((0, 0, 0f), m.DrawnFrames);
    }

    [Fact]
    public void Engine_misuse_throws_the_usual_exceptions()
    {
        using var w = new World();
        Assert.Throws<ArgumentNullException>(() => w.LoadMd2(null!));
        var p = w.CreatePivot();
        p.Free();
        Assert.Throws<ObjectDisposedException>(() => w.LoadMd2(Write(new Md2Builder()), p));
        using var other = new World();
        Assert.Throws<ArgumentException>(() => w.LoadMd2(Write(new Md2Builder()), other.CreatePivot()));
        var m = w.LoadMd2(Write(new Md2Builder()))!;
        m.Free();
        Assert.Throws<ObjectDisposedException>(() => m.AnimateMd2());
        Assert.Throws<ObjectDisposedException>(() => _ = m.Md2AnimTime);
    }

    // ------------------------------------------------------------------ what a draw uses

    /// <summary>md2model.cpp animate: <c>render_a = floor(time)</c>, <c>render_b = a + 1</c>, wrapped to the first
    /// frame in loop mode when it reaches the last, <c>render_t = time - a</c>.</summary>
    [Fact]
    public void The_drawn_pair_of_frames_follows_the_time()
    {
        using var w = new World();
        var b = new Md2Builder();
        b.Frames.Add(b.Frames[0]);
        b.Frames.Add(b.Frames[1]);   // 4 frames
        var m = w.LoadMd2(Write(b))!;
        m.AnimateMd2(1, 0.75f, 0, 3);
        w.Update(1);
        Assert.Equal((0, 1, 0.75f), m.DrawnFrames);
        w.Update(2);   // 2.25
        Assert.Equal((2, 0, 0.25f), m.DrawnFrames);   // b would be the last frame (3): loop wraps it to the first
        m.AnimateMd2(2, 1, 0, 3);
        w.Update(2.5f);
        Assert.Equal((2, 3, 0.5f), m.DrawnFrames);   // ping-pong keeps the last frame
        m.AnimateMd2(1, 0, 1, 3);   // speed 0: frame "first", no blend
        Assert.Equal((1, 1, 0f), m.DrawnFrames);
    }

    /// <summary>md2rep.cpp <c>render( Model*, int a, int b, float t )</c>: the first frame's vertices and the second
    /// frame's positions and normals, blended by t; texture coordinates in set 0, set 1 zero, white.</summary>
    [Fact]
    public void A_draw_blends_from_frame_a_to_frame_b()
    {
        using var w = new World();
        var b = new Md2Builder();
        var m = w.LoadMd2(Write(b))!;
        var data = Bolt.Scene.Loading.Md2Data.Parse(b.Build())!;
        m.AnimateMd2(2, 0.25f, 0, 1);
        w.Update(1);
        var first = new Vertex3D[data.VertexCount];
        var second = new MorphTarget[data.VertexCount];
        var t = m.FillDrawFrames(first, second);
        Assert.Equal(0.25f, t);
        for (var v = 0; v < data.VertexCount; v++)
        {
            Assert.Equal(data.Position(0, v), first[v].Position);
            Assert.Equal(data.Normal(0, v), first[v].Normal);
            Assert.Equal(data.TexCoords[v], first[v].TexCoord0);
            Assert.Equal(Vector2.Zero, first[v].TexCoord1);
            Assert.Equal(Color.White, first[v].Color);
            Assert.Equal(data.Position(1, v), second[v].Position);
            Assert.Equal(data.Normal(1, v), second[v].Normal);
        }
    }

    /// <summary>md2model.cpp startMD2Anim with a transition: the pose being drawn is kept (<c>(b-a)*t+a</c> of the
    /// drawn pair), then each update moves the blend from it to the new first frame by 1/transition, whatever the
    /// elapsed time; a transition started during one first blends the kept pose further towards the frame it was
    /// heading for (<c>v += (frame - v) * trans_time</c>).</summary>
    [Fact]
    public void A_transition_blends_from_the_pose_it_started_in()
    {
        using var w = new World();
        var b = new Md2Builder();
        b.Frames.Add(b.Frames[0]);   // 3 frames: 0, 1, 0 again
        var m = w.LoadMd2(Write(b))!;
        var data = Bolt.Scene.Loading.Md2Data.Parse(b.Build())!;
        int n = data.VertexCount;
        var first = new Vertex3D[n];
        var second = new MorphTarget[n];

        m.AnimateMd2(1, 0.5f, 0, 2);
        w.Update(1);   // time 0.5: frames 0 and 1 at 0.5
        m.AnimateMd2(1, 1, 1, 2, 4);   // transition to frame 1 over 4 updates
        Assert.True(m.InTransition);
        var t = m.FillDrawFrames(first, second);
        Assert.Equal(0, t);
        for (var v = 0; v < n; v++)
        {
            var a = BVector.FromNumerics(data.Position(0, v));
            var c = BVector.FromNumerics(data.Position(1, v));
            Assert.Equal(((c - a) * 0.5f + a).ToNumerics(), first[v].Position);
            Assert.Equal(data.Position(1, v), second[v].Position);
        }
        w.Update(100);
        Assert.Equal(0.25f, m.FillDrawFrames(first, second));
        Assert.Equal(1, m.Md2AnimTime);

        // a second transition during the first: the kept pose moves 0.25 of the way to frame 1 first
        var kept = first.Select(v => BVector.FromNumerics(v.Position)).ToArray();
        m.AnimateMd2(1, 1, 0, 1, 2);
        m.FillDrawFrames(first, second);
        for (var v = 0; v < n; v++)
        {
            var target = BVector.FromNumerics(data.Position(1, v));
            Assert.Equal((kept[v] + (target - kept[v]) * 0.25f).ToNumerics(), first[v].Position);
            Assert.Equal(data.Position(0, v), second[v].Position);
        }
        w.Update(1);
        w.Update(1);   // 0.5 + 0.5: done
        Assert.False(m.InTransition);
        // the step that ends the blend also moves the time: 0 + 1 reaches the last frame, and loop mode wraps it to 0
        Assert.Equal(0, m.Md2AnimTime);
    }

    // ------------------------------------------------------------------ copies, freeing, bad numbers

    [Fact]
    public void A_copy_shares_the_frames_starts_stopped_at_frame_0_and_animates_on_its_own()
    {
        using var w = new World();
        var m = w.LoadMd2(Write(new Md2Builder()))!;
        var tex = WorldTexture.Create(4, 4);
        m.SetTexture(tex);
        m.AnimateMd2(2, 0.5f, 0, 1);
        w.Update(1);
        var c = m.Copy();
        Assert.IsType<Md2Model>(c);
        Assert.False(c.Md2Animating);
        Assert.Equal(0, c.Md2AnimTime);
        Assert.Equal((0, 0, 0f), c.DrawnFrames);
        Assert.Same(m.FrameData, c.FrameData);
        Assert.Same(tex, c.GetBrush().GetTexture(0));
        c.AnimateMd2(2, 0.25f, 0, 1);
        w.Update(1);
        Assert.Equal(0.25f, c.Md2AnimTime);
        Assert.Equal(1, m.Md2AnimTime);
        m.Free();
        w.Update(1);
        Assert.Equal(0.5f, c.Md2AnimTime);
        Assert.Equal(2, c.Md2AnimLength);
        tex.Free();
    }

    [Fact]
    public void Nan_and_huge_numbers_raise_no_exception_and_draw_existing_frames()
    {
        using var w = new World();
        var m = w.LoadMd2(Write(new Md2Builder()))!;
        var first = new Vertex3D[3];
        var second = new MorphTarget[3];
        foreach (var (speed, elapsed, trans) in new[] { (float.NaN, 1f, 0f), (1f, float.NaN, 0f), (1e30f, 1e30f, 0f),
                     (-1e30f, 3f, 0f), (1f, float.PositiveInfinity, 0f), (1f, 1f, float.NaN), (1f, 1f, 1e-30f), (1f, 1f, float.PositiveInfinity) })
        {
            foreach (var mode in new[] { 1, 2, 3, 0, 7, -1, 0x8000 })
            {
                m.AnimateMd2(mode, speed, 0, 1, trans);
                w.Update(elapsed);
                m.FillDrawFrames(first, second);
                m.AnimateMd2(mode, speed, int.MinValue, int.MaxValue, trans);
                w.Update(elapsed);
                w.Update(-elapsed);
                m.FillDrawFrames(first, second);
            }
        }
    }

    /// <summary>NaN as the Blitz3D 1.98 binary compares it on the x87 (<c>!anim_speed</c> and <c>anim_time&lt;anim_first</c>
    /// are true for NaN). Values confirmed on Blitz3D 1.98 with dragon.md2 (frames 10..20 there; probe
    /// <c>World3DLoading/md2-probe.bb</c> of Bolt.Blitz.SmokeTests): a NaN speed stops at once at the start (the first
    /// frame, the last for ping-pong and one-shot); a NaN elapsed time ends a one-shot or other mode at the first frame and
    /// leaves loop and ping-pong at NaN, animating; a NaN transition is no transition.</summary>
    [Fact]
    public void Nan_speeds_and_times_compare_as_on_Blitz3D()
    {
        using var w = new World();
        var m = w.LoadMd2(Write(new Md2Builder { Frames = [.. Enumerable.Repeat(new Md2Builder().Frames[0], 30)] }))!;
        string State() => $"{F(m.Md2AnimTime)} {(m.Md2Animating ? 1 : 0)}";

        m.AnimateMd2(1, float.NaN, 0, 20);
        Assert.Equal("0 0", State());
        w.Update(1);
        Assert.Equal("0 0", State());
        Assert.Equal((0, 0, 0f), m.DrawnFrames);
        m.AnimateMd2(3, float.NaN, 0, 20);
        Assert.Equal("20 0", State());
        m.AnimateMd2(2, float.NaN, 10, 20);
        w.Update(1);
        Assert.Equal("20 0", State());

        foreach (var (mode, speed) in new[] { (3, 1f), (3, -1f), (5, 1f) })
        {
            m.AnimateMd2(mode, speed, 10, 20);
            w.Update(float.NaN);
            Assert.Equal("10 0", State());
        }
        foreach (var mode in new[] { 1, 2 })
        {
            m.AnimateMd2(mode, 1, 10, 20);
            w.Update(float.NaN);
            Assert.Equal("NaN 1", State());
            w.Update(1);
            Assert.Equal("NaN 1", State());
        }

        m.AnimateMd2(1, 0, 5, 10, float.NaN);
        Assert.Equal("5 0", State());
        Assert.False(m.InTransition);
    }

    /// <summary>md2model.cpp render: one item drawing the model's frames with its render matrix and its brush, culled
    /// by the box around all frames.</summary>
    [Fact]
    public void A_model_in_view_queues_one_item_and_one_out_of_view_none()
    {
        using var w = new World();
        var cam = w.CreateCamera();
        cam.SetPosition(0, 0, -100);
        var m = w.LoadMd2(Write(new Md2Builder()))!;
        m.SetPosition(5, 0, 0);
        m.Alpha = 0.5f;
        var behind = w.LoadMd2(Write(new Md2Builder()))!;
        behind.SetPosition(0, 0, -300);
        var pass = Assert.Single(w.BuildRenderList(1, 320, 240).Cameras);
        var item = Assert.Single(pass.Items);
        Assert.Same(m, item.Entity);
        Assert.Same(m, item.Source);
        Assert.Equal(m.WorldMatrix, item.Transform);
        Assert.Equal(MaterialBlend.Alpha, item.Blend);
        Assert.Equal(0.5f, item.Alpha);
    }

    [Fact]
    public void A_hit_test_never_hits_an_md2_model()
    {
        using var w = new World();
        var m = w.LoadMd2(Write(new Md2Builder()))!;
        var r = HitResult.None;
        var q = new HitQuery(new BLine(new BVector(-1000, 0, 0), new BVector(2000, 0, 0)), 100, BTransform.Identity);
        Assert.False(m.TestHit(q, ref r));
    }
}
