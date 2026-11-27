using System.Numerics;
using System.Text;
using Bolt.Scene;
using Bolt.Scene.Collision;
using Bolt.Scene.Loading;
using Bolt.Tests.Scene.Loading;
using static Bolt.Tests.Scene.Animation.AnimationProbe;

namespace Bolt.Tests.Scene.Animation;

/// <summary>
/// Keys, sequences and the animator (ports of blitz3d/animation.cpp, animator.cpp, the animation parts of object.cpp
/// and the animation command bodies of bbblitz3d.cpp) against real Blitz3D 1.98. Each probe test repeats a Blitz
/// program of <c>Oracle/</c> step by step on the scene layer and compares every printed line with what real Blitz3D
/// printed: values confirmed on Blitz3D 1.98 (tools/BlitzOracle, 2026-11-27).
/// </summary>
public sealed class AnimatorTests : IDisposable
{
    readonly World _world = new();
    readonly string _temp = Path.Combine(Path.GetTempPath(), "bolt-anim-" + Guid.NewGuid().ToString("N"));

    public AnimatorTests() => Directory.CreateDirectory(_temp);

    public void Dispose()
    {
        _world.Dispose();
        try { Directory.Delete(_temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    /// <summary>A tree for <see cref="Animator.AddSeqs"/>: a root with children named <paramref name="names"/>, each
    /// with one position key at frame 0 holding x = its index + 1, in one sequence of 10 frames.</summary>
    Entity Keyed(params string[] names)
    {
        var root = _world.CreatePivot();
        for (var i = 0; i < names.Length; i++)
        {
            var child = _world.CreatePivot(root);
            child.Name = names[i];
            child.SetPosition(i + 1, 0, 0);
            child.SetAnimKey(0);
        }
        root.AddAnimSeq(10);
        return root;
    }

    [Fact]
    public void AddSeqs_takes_the_keys_of_the_first_live_entity_of_each_name()
    {
        // animator.cpp addSeqs: per entity, the first entity of the source with exactly the same name; none: no keys.
        // A freed source entity is skipped (see Animator).
        var source = Keyed("a", "b", "a", "B", "c", "c");
        source.Children[4].Free();   // the first "c": the second (x = 6) is now the first live one
        var target = Keyed("a", "B", "b", "c", "none");
        target.Animator!.AddSeqs(source.Animator!);
        Assert.Equal(2, target.AnimSeqCount);
        target.SetAnimTime(0, 1);
        Assert.Equal([1f, 4f, 2f, 6f, 5f], target.Children.Select(c => c.GetPosition().X));   // "none" keeps its place
    }

    [Fact]
    public void AddSeqs_over_many_entities_is_quick()
    {
        // 30,000 entities each way, all names different: found through one table of names, not by comparing every
        // name with every name (900 million comparisons per sequence).
        var names = Enumerable.Range(0, 30_000).Select(i => "n" + i).ToArray();
        var source = Keyed(names);
        Array.Reverse(names);
        var target = Keyed(names);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        target.Animator!.AddSeqs(source.Animator!);
        Assert.True(watch.ElapsedMilliseconds < 1000, $"{watch.ElapsedMilliseconds} ms");
        target.SetAnimTime(0, 1);
        Assert.Equal(30_000f, target.Children[0].GetPosition().X);
    }

    // ---------------------------------------------------------------- Oracle/anim-modes.bb

    [Fact]
    public void Manual_keys_play_in_every_mode_speed_and_transition_as_on_Blitz3D()
    {
        var o = new StringBuilder();
        var w = _world;
        var none = w.CreatePivot();
        Show(o, none, "none");
        none.Free();
        Show(o, Make(w), "made");
        float[] speeds = [1, 0.5f, -1];
        string[] speedText = ["1.0", "0.5", "-1.0"];
        string[] elapsedText = ["1.0", "4.5", "8.0", "11.5"];
        for (var trans = 0; trans <= 10; trans += 10)
            for (var mode = 1; mode <= 3; mode++)
                for (var si = 0; si <= 2; si++)
                {
                    var p = Make(w);
                    p.Animate(mode, speeds[si], 0, trans);
                    var tag = $"m{mode} v{speedText[si]} tr{trans}";
                    Show(o, p, tag + " start");
                    for (var i = 0; i <= 29; i++)
                    {
                        var e = (i % 4) * 3.5f + 1;
                        w.Update(e);
                        Show(o, p, tag + " e" + elapsedText[i % 4]);
                    }
                    p.Free();
                }
        AssertSameAsBlitz(Expected("anim-modes.txt"), o.ToString());
    }

    // ---------------------------------------------------------------- Oracle/anim-edges.bb

    [Fact]
    public void Stops_odd_modes_odd_times_extracted_and_added_sequences_as_on_Blitz3D()
    {
        var o = new StringBuilder();
        var w = _world;
        var p = Make(w);
        float[] ts = [-10, 0, 15.5f, 30, 59.999f, 60, 75, 120, -60, -0.5f, 29.75f];
        string[] tsText = ["-10.0", "0.0", "15.5", "30.0", "59.999", "60.0", "75.0", "120.0", "-60.0", "-0.5", "29.75"];
        for (var i = 0; i < ts.Length; i++)
        {
            p.SetAnimTime(ts[i]);
            Show(o, p, "sat " + tsText[i]);
        }
        w.Update(5); Show(o, p, "sat upd");
        p.Animate(1); w.Update(5); Show(o, p, "play");
        p.Animate(0); Show(o, p, "stop0"); w.Update(5); Show(o, p, "stop0 upd");
        p.Animate(1); w.Update(5); p.Animate(0, 0); Show(o, p, "stop00"); w.Update(5); Show(o, p, "stop00 upd");
        p.Animate(0, 1, 0, 0); Show(o, p, "m0 v1"); w.Update(5); Show(o, p, "m0 v1 upd");
        p.Animate(1); w.Update(40);
        p.Animate(0, 1, 0, 10); Show(o, p, "m0 v1 tr10");
        for (var i = 1; i <= 4; i++) { w.Update(4); Show(o, p, "m0 v1 tr10 upd"); }
        p.Animate(1); w.Update(40);
        p.Animate(1, 0, 0, 0); Show(o, p, "m1 v0"); w.Update(5); Show(o, p, "m1 v0 upd");
        p.Animate(1); w.Update(40);
        p.Animate(1, 0, 0, 10); Show(o, p, "m1 v0 tr10");
        for (var i = 1; i <= 4; i++) { w.Update(4); Show(o, p, "m1 v0 tr10 upd"); }
        p.Animate(1, 1); w.Update(7); Show(o, p, "loop e7");
        w.Update(0); Show(o, p, "loop e0");
        w.Update(-5); Show(o, p, "loop e-5");
        w.Update(-70); Show(o, p, "loop e-70");
        p.Animate(3, 1); w.Update(10); Show(o, p, "once e10"); w.Update(-15); Show(o, p, "once e-15"); w.Update(5); Show(o, p, "once after");
        p.Animate(3, -1); w.Update(10); Show(o, p, "once- e10"); w.Update(-15); Show(o, p, "once- e-15");
        p.Animate(3, 1); w.Update(55); Show(o, p, "once e55"); w.Update(5); Show(o, p, "once end"); w.Update(5); Show(o, p, "once after end");
        p.Animate(2, 1); w.Update(50); Show(o, p, "pp e50"); w.Update(-80); Show(o, p, "pp e-80"); w.Update(200); Show(o, p, "pp e200");
        p.Animate(2, 1); w.Update(60); Show(o, p, "pp e60"); w.Update(60); Show(o, p, "pp e60b"); w.Update(1); Show(o, p, "pp e1");
        p.Animate(1, 1); w.Update(60); Show(o, p, "loop e60");
        p.Animate(1, 1, 0, 100);
        for (var i = 1; i <= 12; i++) { w.Update(10); Show(o, p, "tr100"); }
        p.Animate(1, 1); w.Update(40);
        p.Animate(2, -1, 0, 10);
        for (var i = 1; i <= 12; i++) { w.Update(1); Show(o, p, "pp- tr10"); }
        p.Animate(1, 1, 0, -5); Show(o, p, "trneg");
        w.Update(3); Show(o, p, "trneg upd");
        p.Animate(1, 1, 0, 10); w.Update(0); Show(o, p, "tr e0"); w.Update(-3); Show(o, p, "tr e-3"); w.Update(4); Show(o, p, "tr e4");
        p.Animate(1, 1, 5); Show(o, p, "seq5");
        p.Animate(2, 1, -1); Show(o, p, "seq-1");
        p.SetAnimTime(10, -1); Show(o, p, "sat seq-1");
        p.SetAnimTime(10, 7); Show(o, p, "sat seq7");
        var s = p.ExtractAnimSeq(10, 40); o.AppendLine("extract " + s);
        p.Animate(1, 1, s); Show(o, p, "ex start");
        for (var i = 1; i <= 6; i++) { w.Update(7); Show(o, p, "ex"); }
        var s2 = p.ExtractAnimSeq(40, 10); o.AppendLine("extract " + s2);
        p.SetAnimTime(5, s2); Show(o, p, "ex2 sat");
        p.Animate(1, 1, s2); Show(o, p, "ex2 start"); w.Update(3); Show(o, p, "ex2 upd");
        p.Animate(3, 1, s2); w.Update(3); Show(o, p, "ex2 once");
        var s3 = p.ExtractAnimSeq(5, 15, s); o.AppendLine("extract " + s3);
        p.Animate(1, 1, s3);
        for (var i = 1; i <= 3; i++) { w.Update(4); Show(o, p, "ex3"); }
        var s4 = p.ExtractAnimSeq(-5, 70); o.AppendLine("extract " + s4);
        p.SetAnimTime(3, s4); Show(o, p, "ex4 sat 3"); p.SetAnimTime(7, s4); Show(o, p, "ex4 sat 7"); p.SetAnimTime(72, s4); Show(o, p, "ex4 sat 72");
        p.SetPosition(0, 0, 0); p.SetAnimKey(0, true, false, false);
        p.SetPosition(0, 20, 0); p.SetAnimKey(20, true, false, false);
        p.SetRotation(0, 33, 0); p.SetScale(1, 1, 7); p.SetPosition(1, 1, 1);
        var n = p.AddAnimSeq(20); o.AppendLine("add " + n);
        Show(o, p, "added");
        p.Animate(1, 1, 0); w.Update(10); Show(o, p, "seq0 e10");
        p.Animate(1, 1, n, 10);
        for (var i = 1; i <= 6; i++) { w.Update(3); Show(o, p, "posonly tr10"); }
        p.Hidden = true; w.Update(5); p.Hidden = false; Show(o, p, "hidden");
        p.Animate(1, 1, 0); w.Update(10);
        p.SetAnimTime(20, n); Show(o, p, "sat during"); w.Update(5); Show(o, p, "sat during upd");
        p.Animate(1, 1, 0, 10); w.Update(3); p.SetAnimTime(20, n); Show(o, p, "sat in tr"); w.Update(5); Show(o, p, "sat in tr upd");
        var q = w.CreatePivot();
        var z = q.AddAnimSeq(0); o.AppendLine("zero " + z);
        Show(o, q, "zero");
        q.Animate(); Show(o, q, "zero animate"); w.Update(1); Show(o, q, "zero upd");
        q.SetAnimTime(5); Show(o, q, "zero sat");
        q.Animate(2); w.Update(1); Show(o, q, "zero pp");
        q.Animate(3); w.Update(1); Show(o, q, "zero once");
        var r = w.CreatePivot();
        r.SetAnimKey(5); r.SetPosition(4, 0, 0); r.SetAnimKey(15);
        r.SetPosition(9, 9, 9); r.AddAnimSeq(20);
        for (var i = 0; i <= 20; i += 4) { r.SetAnimTime(i); Show(o, r, "r5-15"); }
        r.SetAnimTime(10.75f); Show(o, r, "r10.75");
        r.SetAnimTime(-0.5f); Show(o, r, "r-0.5");
        r.SetRotation(0, 0, 0); r.SetPosition(0, 0, 0);
        r.SetAnimKey(0, false, true, false); r.Turn(0, 170, 0); r.SetAnimKey(10, false, true, false); r.Turn(0, 170, 0); r.SetAnimKey(20, false, true, false);
        var k = r.AddAnimSeq(20);
        for (var i = 0; i <= 20; i += 5) { r.SetAnimTime(i, k); Show(o, r, "rot"); }
        r.SetAnimTime(7.5f, k); Show(o, r, "rot 7.5");
        AssertSameAsBlitz(Expected("anim-edges.txt"), o.ToString());
    }

    // ---------------------------------------------------------------- Oracle/anim-tree.bb

    [Fact]
    public void Trees_copies_and_pending_keys_as_on_Blitz3D()
    {
        var o = new StringBuilder();
        var w = _world;
        var q = w.CreatePivot();
        var k = w.CreatePivot(q);
        k.Name = "kid";
        k.SetAnimKey(0);
        k.SetPosition(0, 4, 0); k.Turn(0, 0, 40); k.SetAnimKey(10);
        q.SetPosition(1, 2, 3); q.SetAnimKey(0); q.SetPosition(3, 2, 1); q.SetAnimKey(10);
        var n = q.AddAnimSeq(10); o.AppendLine("tree seq " + n);
        Show(o, q, "q"); Show(o, k, "k");
        q.Animate(1, 1); w.Update(2.5f); Show(o, q, "q"); Show(o, k, "k");
        var c = q.Copy();
        var ck = c.Children[0];
        Show(o, c, "c"); Show(o, ck, "ck");
        w.Update(2); Show(o, q, "q"); Show(o, k, "k"); Show(o, c, "c"); Show(o, ck, "ck");
        c.Animate(1, 0.5f); w.Update(2); Show(o, q, "q"); Show(o, k, "k"); Show(o, c, "c"); Show(o, ck, "ck");
        var p = Make(w); p.Animate(1, 1); w.Update(20); p.Animate(2, -1, 0, 10); w.Update(3);
        var d = p.Copy();
        Show(o, p, "p"); Show(o, d, "d");
        w.Update(2); Show(o, p, "p"); Show(o, d, "d");
        d.Animate(1, 1, 0, 4);
        for (var i = 1; i <= 3; i++) { w.Update(2); Show(o, p, "p"); Show(o, d, "d"); }
        var u = w.CreatePivot(); u.SetAnimKey(0); u.SetPosition(5, 0, 0); u.SetAnimKey(10);
        var v = u.Copy(); v.SetPosition(0, 0, 0); v.AddAnimSeq(10); v.Animate(); w.Update(5); Show(o, v, "pending copy");
        u.AddAnimSeq(10); u.Animate(); w.Update(5); Show(o, u, "pending orig");
        var x0 = w.CreatePivot(); x0.SetAnimKey(0); x0.SetPosition(5, 0, 0); x0.SetAnimKey(10); x0.AddAnimSeq(10);
        x0.SetAnimKey(0); x0.SetPosition(0, 5, 0); x0.SetAnimKey(10);
        x0.Animate(); w.Update(5); Show(o, x0, "pending later");
        var x = x0.Copy(); x.AddAnimSeq(10); x.Animate(1, 1, 1); w.Update(5); Show(o, x, "pending later copy");
        x0.AddAnimSeq(10); x0.Animate(1, 1, 1); w.Update(5); Show(o, x0, "pending later orig");
        var g = w.CreatePivot();
        var h = w.CreatePivot();
        h.SetAnimKey(0); h.SetPosition(0, 0, 8); h.SetAnimKey(10);
        g.AddAnimSeq(10); h.SetParent(g);
        g.Animate(); w.Update(5); Show(o, h, "late child");
        h.AddAnimSeq(10); h.Animate(); w.Update(5); Show(o, h, "late child own");
        AssertSameAsBlitz(Expected("anim-tree.txt"), o.ToString());
    }

    // ---------------------------------------------------------------- Oracle/anim-time.bb

    [Fact]
    public void Times_of_zero_length_sequences_huge_times_and_unknown_modes_as_on_Blitz3D()
    {
        var o = new StringBuilder();
        var w = _world;
        var q = w.CreatePivot();
        q.SetPosition(2, 0, 0); q.SetAnimKey(-5); q.SetPosition(4, 0, 0); q.SetAnimKey(0); q.SetPosition(6, 0, 0); q.SetAnimKey(10);
        q.AddAnimSeq(0);
        q.SetAnimTime(5); Show(o, q, "nan sat");
        q.SetPosition(0, 0, 0); q.Animate(); w.Update(1); Show(o, q, "nan loop");
        q.SetPosition(0, 0, 0); q.AddAnimSeq(20); q.SetAnimTime(5, 0); Show(o, q, "nan seq0");
        var p = Make(w);
        p.SetAnimTime(3000000000.0f); Show(o, p, "huge");
        p.SetAnimTime(-2500000.25f); Show(o, p, "neg big");
        p.Animate(1, 1); w.Update(1000000.5f); Show(o, p, "big e");
        var q2 = w.CreatePivot();
        q2.SetPosition(1, 0, 0); q2.SetAnimKey(int.MinValue); q2.SetPosition(2, 0, 0); q2.SetAnimKey(0); q2.SetPosition(3, 0, 0); q2.SetAnimKey(int.MaxValue);
        q2.AddAnimSeq(0);
        q2.SetAnimTime(5); Show(o, q2, "nan ext");
        var r = w.CreatePivot();
        r.SetPosition(1, 0, 0); r.SetAnimKey(-20); r.SetPosition(2, 0, 0); r.SetAnimKey(-10);
        r.AddAnimSeq(0);
        r.SetAnimTime(5); Show(o, r, "nan neg");
        var p2 = Make(w);
        p2.Animate(5); w.Update(10000000000.0f); Show(o, p2, "mode5 big");
        p2.Animate(5); w.Update(-10000000000.0f); Show(o, p2, "mode5 negbig");
        p2.Animate(5); w.Update(45); Show(o, p2, "mode5 45"); w.Update(30); Show(o, p2, "mode5 75");
        p2.Animate(-1); w.Update(45); Show(o, p2, "mode-1");
        var q3 = w.CreatePivot();
        q3.SetPosition(0, 0, 0); q3.SetAnimKey(-10); q3.SetPosition(10, 0, 0); q3.SetAnimKey(0); q3.SetPosition(10, 0, 0); q3.SetAnimKey(10);
        q3.AddAnimSeq(10);
        q3.Animate(5); w.Update(-0.5f); Show(o, q3, "trunc");
        q3.Animate(5); w.Update(-2147483648.0f); Show(o, q3, "intmin");
        q3.Animate(5); w.Update(-2147483904.0f); Show(o, q3, "below intmin");
        AssertSameAsBlitz(Expected("anim-time.txt"), o.ToString());
    }

    // ---------------------------------------------------------------- Oracle/anim-nan.bb

    [Fact]
    public void NaN_speed_transition_and_elapsed_as_on_Blitz3D()
    {
        // Real Blitz3D's x87 code takes "!speed", "trans<=0", "_trans_time<1" and the one-shot "_time<0" as true for NaN.
        var o = new StringBuilder();
        var w = _world;
        var nan = float.NaN;
        o.AppendLine("nan NaN");
        var p = Make(w);
        p.Animate(1, nan); Show(o, p, "speed nan"); w.Update(5); Show(o, p, "speed nan upd");
        p.Animate(3, nan); Show(o, p, "once speed nan"); w.Update(5); Show(o, p, "once speed nan upd");
        p.Animate(0, nan); Show(o, p, "m0 speed nan"); w.Update(5); Show(o, p, "m0 speed nan upd");
        p.Animate(1, 1); w.Update(10);
        p.Animate(1, 1, 0, nan); Show(o, p, "trans nan"); w.Update(5); Show(o, p, "trans nan upd"); w.Update(5); Show(o, p, "trans nan upd2");
        p.Animate(1, 0, 0, nan); Show(o, p, "trans nan v0"); w.Update(5); Show(o, p, "trans nan v0 upd");
        p.Animate(1, 1); w.Update(10); w.Update(nan); Show(o, p, "loop e nan"); w.Update(5); Show(o, p, "loop e nan then 5");
        p.Animate(2, 1); w.Update(10); w.Update(nan); Show(o, p, "pp e nan"); w.Update(5); Show(o, p, "pp e nan then 5");
        p.Animate(3, 1); w.Update(10); w.Update(nan); Show(o, p, "once e nan"); w.Update(5); Show(o, p, "once e nan then 5");
        p.Animate(1, 1, 0, 10); w.Update(2); w.Update(nan); Show(o, p, "tr e nan"); w.Update(5); Show(o, p, "tr e nan then 5");
        p.SetAnimTime(nan); Show(o, p, "sat nan");
        p.Animate(1, 1); w.Update(10);
        p.Animate(1, nan, 0, 10); Show(o, p, "tr10 speed nan"); w.Update(5); Show(o, p, "tr10 speed nan upd");
        w.Update(10); Show(o, p, "tr10 speed nan end"); w.Update(5); Show(o, p, "tr10 speed nan after");
        AssertSameAsBlitz(Expected("anim-nan.txt"), o.ToString());
    }

    // ---------------------------------------------------------------- Oracle/anim-robot.bb

    static readonly string[] RobotNodes = ["bone", "bone_Pelvi", "bone_L_Thi", "bone_R_Cal", "bone_Head", "bone_L_Han", "eye", "Box05", "bod"];

    static void ShowA(StringBuilder o, Entity e, string tag) =>
        o.AppendLine($"{tag} t {e.AnimTime.ToString("R", System.Globalization.CultureInfo.InvariantCulture)} s {e.AnimSeq} a {(e.Animating ? 1 : 0)} l {e.AnimLength}");

    static void ShowN(StringBuilder o, Entity m, string tag)
    {
        static string F(float v) => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        foreach (var name in RobotNodes)
        {
            var e = m.FindByName(name)!;
            var p = e.GetPosition();
            var g = e.GetPosition(global: true);
            o.AppendLine($"{tag} {name} p {F(p.X)} {F(p.Y)} {F(p.Z)} r {F(e.Pitch())} {F(e.Yaw())} {F(e.Roll())} g {F(g.X)} {F(g.Y)} {F(g.Z)}");
        }
    }

    string CopyMakbot()
    {
        var source = Path.Combine(XCorpus.SamplesRoot!, "mak", "anim", "makbot");
        foreach (var f in Directory.EnumerateFiles(source))
            File.Copy(f, Path.Combine(_temp, Path.GetFileName(f)), overwrite: true);
        return _temp;
    }

    [XSamplesFact]
    public void A_loaded_model_plays_loads_a_sequence_and_copies_as_on_Blitz3D()
    {
        var dir = CopyMakbot();
        var o = new StringBuilder();
        var w = _world;
        var m = ModelLoader.LoadAnimated(w, Path.Combine(dir, "mak_robotic.x"))!;
        ShowA(o, m, "loaded"); ShowN(o, m, "loaded");
        foreach (var f in new[] { 0, 10, 25 })
        {
            m.SetAnimTime(f); ShowA(o, m, "sat" + f); ShowN(o, m, "sat" + f);
        }
        m.SetAnimTime(0);
        m.Animate(1, 1, 0);
        w.Update(10); ShowA(o, m, "play10"); ShowN(o, m, "play10");
        w.Update(15); ShowA(o, m, "play25"); ShowN(o, m, "play25");
        w.Update(400); ShowA(o, m, "play425"); ShowN(o, m, "play425");
        var n = m.LoadAnimSeq(Path.Combine(dir, "mak_running.x")); o.AppendLine("seq " + n);
        ShowA(o, m, "afterload");
        m.SetAnimTime(0, n); ShowA(o, m, "run sat0"); ShowN(o, m, "run sat0");
        m.SetAnimTime(10, n); ShowA(o, m, "run sat10"); ShowN(o, m, "run sat10");
        m.SetAnimTime(25, n); ShowA(o, m, "run sat25"); ShowN(o, m, "run sat25");
        m.Animate(1, 1, 2); ShowA(o, m, "seq2");
        m.Animate(1, 1, n); w.Update(10); ShowA(o, m, "run10"); ShowN(o, m, "run10"); w.Update(15); ShowA(o, m, "run25"); ShowN(o, m, "run25");
        m.Animate(2, 0.5f, 0, 10); w.Update(4); ShowA(o, m, "tr4"); ShowN(o, m, "tr4");
        var c = m.Copy();
        ShowA(o, c, "copy"); ShowN(o, c, "copy");
        w.Update(4); ShowA(o, m, "orig8"); ShowN(o, m, "orig8"); ShowA(o, c, "copy8"); ShowN(o, c, "copy8");
        c.Animate(1, 1, n, 5); w.Update(3); ShowA(o, m, "orig11"); ShowN(o, m, "orig11"); ShowA(o, c, "copy11"); ShowN(o, c, "copy11");
        w.Update(3); ShowA(o, m, "orig14"); ShowN(o, m, "orig14"); ShowA(o, c, "copy14"); ShowN(o, c, "copy14");
        var n2 = m.LoadAnimSeq(Path.Combine(dir, "missing.x")); o.AppendLine("missing " + n2);
        var n3 = m.LoadAnimSeq(Path.Combine(dir, "mak_running.3DS")); o.AppendLine("3ds " + n3);
        var p = w.CreatePivot();
        o.AppendLine("pivot " + p.LoadAnimSeq(Path.Combine(dir, "mak_running.x")));
        p.AddAnimSeq(5);
        o.AppendLine("pivot2 " + p.LoadAnimSeq(Path.Combine(dir, "mak_running.x")) + " " + p.AnimLength);
        p.SetAnimTime(10, 1); ShowA(o, p, "pivot sat");
        AssertSameAsBlitz(Expected("anim-robot.txt"), o.ToString());
    }

    // ---------------------------------------------------------------- Oracle/anim-robot3ds.bb

    static void ShowN(StringBuilder o, Entity m, string tag, string[] names)
    {
        static string F(float v) => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        foreach (var name in names)
        {
            if (m.FindByName(name) is not { } e)
            {
                o.AppendLine($"{tag} {name} missing");
                continue;
            }
            var p = e.GetPosition();
            var g = e.GetPosition(global: true);
            o.AppendLine($"{tag} {name} p {F(p.X)} {F(p.Y)} {F(p.Z)} r {F(e.Pitch())} {F(e.Yaw())} {F(e.Roll())} g {F(g.X)} {F(g.Y)} {F(g.Z)}");
        }
    }

    [XSamplesFact]
    public void A_3ds_model_and_3ds_sequences_play_as_on_Blitz3D()
    {
        // .x and .3DS name the robot's nodes differently ("bone_L_Thi" / "bone L Thi"): a sequence from the other
        // format moves only the nodes whose names agree (bone, eye, Box05, bod...).
        string[] xn = ["bone", "bone_Pelvi", "bone_L_Thi", "bone_R_Cal", "bone_Head", "eye", "Box05", "bod"];
        string[] tn = ["bone", "bone Pelvi", "bone L Thi", "bone R Cal", "bone Head", "eye", "Box05", "bod"];
        var dir = CopyMakbot();
        var o = new StringBuilder();
        var w = _world;
        var m = ModelLoader.LoadAnimated(w, Path.Combine(dir, "mak_robotic.x"))!;
        var n = m.LoadAnimSeq(Path.Combine(dir, "mak_running.3DS")); o.AppendLine("x+3ds seq " + n);
        ShowA(o, m, "x+3ds");
        m.SetAnimTime(0, n); ShowA(o, m, "x3 sat0"); ShowN(o, m, "x3 sat0", xn);
        m.SetAnimTime(10, n); ShowA(o, m, "x3 sat10"); ShowN(o, m, "x3 sat10", xn);
        m.Free();
        m = ModelLoader.LoadAnimated(w, Path.Combine(dir, "mak_robotic.3DS"))!;
        ShowA(o, m, "3ds loaded"); ShowN(o, m, "3ds loaded", tn);
        foreach (var f in new[] { 0, 10, 25 })
        {
            m.SetAnimTime(f); ShowA(o, m, "3ds sat" + f); ShowN(o, m, "3ds sat" + f, tn);
        }
        m.Animate(2, 1, 0); w.Update(7.5f); ShowA(o, m, "3ds play"); ShowN(o, m, "3ds play", tn);
        n = m.LoadAnimSeq(Path.Combine(dir, "mak_running.3DS")); o.AppendLine("3ds seq " + n);
        m.SetAnimTime(0, n); ShowA(o, m, "run sat0"); ShowN(o, m, "run sat0", tn);
        m.SetAnimTime(10, n); ShowA(o, m, "run sat10"); ShowN(o, m, "run sat10", tn);
        m.Animate(1, 0.5f, n, 10); w.Update(5); ShowA(o, m, "run tr5"); ShowN(o, m, "run tr5", tn);
        w.Update(10); ShowA(o, m, "run tr15"); ShowN(o, m, "run tr15", tn);
        n = m.LoadAnimSeq(Path.Combine(dir, "mak_running.x")); o.AppendLine("3ds+x seq " + n);
        m.SetAnimTime(10, n); ShowA(o, m, "3x sat10"); ShowN(o, m, "3x sat10", tn);
        AssertSameAsBlitz(Expected("anim-robot3ds.txt"), o.ToString());
    }

    [XSamplesFact]
    public void A_child_of_a_loaded_model_has_no_animation_of_its_own()
    {
        // Blitz3D: Animate on such a child stops with "Entity has no animation" (only the root has an animator).
        var dir = CopyMakbot();
        var m = ModelLoader.LoadAnimated(_world, Path.Combine(dir, "mak_robotic.x"))!;
        var bone = m.FindByName("bone")!;
        Assert.False(bone.HasAnimation);
        Assert.False(bone.Animate());
        Assert.True(m.HasAnimation);
        Assert.Equal(1, m.AnimSeqCount);
        Assert.Equal(415, m.AnimLength);
    }

    [XSamplesFact]
    public void LoadAnimSeq_frees_what_it_read_and_leaves_no_entity_behind()
    {
        var dir = CopyMakbot();
        var m = ModelLoader.LoadAnimated(_world, Path.Combine(dir, "mak_robotic.x"))!;
        var roots = _world.Roots.Count;
        Assert.Equal(1, m.LoadAnimSeq(Path.Combine(dir, "mak_running.x")));
        Assert.Equal(roots, _world.Roots.Count);

        // the read LoadAnimSeq makes: nodes with names and keys, no geometry
        var t = ModelLoader.Read(_world, Path.Combine(dir, "mak_running.x"), LoadHints.AnimationOnly)!;
        Assert.True(t.HasAnimation);
        Assert.All(t.SelfAndDescendants(), e => Assert.Empty(((Model)e).Surfaces));
        Assert.NotNull(t.FindByName("bone_Head"));
        t.Free();
    }

    // ---------------------------------------------------------------- without the oracle

    [Fact]
    public void Without_an_animation_the_reads_are_minus_one_and_the_calls_report_it()
    {
        // Confirmed on Blitz3D 1.98: ExtractAnimSeq, LoadAnimSeq, AnimSeq, AnimTime, AnimLength, Animating of a plain
        // pivot print "-1 -1 -1 -1.0 -1 0"; Animate and SetAnimTime stop with a runtime error ("Entity has no
        // animation", "Entity has not animation"): here they return false.
        var p = _world.CreatePivot();
        Assert.Equal(-1, p.ExtractAnimSeq(0, 10));
        Assert.Equal(-1, p.LoadAnimSeq(Path.Combine(_temp, "none.x")));
        Assert.Equal(-1, p.AnimSeq);
        Assert.Equal(-1f, p.AnimTime);
        Assert.Equal(-1, p.AnimLength);
        Assert.False(p.Animating);
        Assert.False(p.HasAnimation);
        Assert.Equal(0, p.AnimSeqCount);
        Assert.False(p.Animate());
        Assert.False(p.SetAnimTime(3));
        p.SetAnimKey(0);   // keys alone make no animation
        Assert.False(p.HasAnimation);
    }

    [Fact]
    public void Sequence_numbers_that_crash_Blitz3D_are_ignored()
    {
        // Real Blitz3D 1.98 stops with a runtime error dialog (its animator reads past its lists) for SetAnimTime with
        // the sequence number equal to the count, and for ExtractAnimSeq from a sequence that does not exist. The
        // command layer raises an error for these (AnimSeqCount tells it); the scene layer changes nothing.
        var p = Make(_world);
        p.Animate(1);
        _world.Update(5);
        var before = p.GetPosition();
        Assert.True(p.SetAnimTime(10, 1));
        Assert.Equal(before, p.GetPosition());
        Assert.True(p.Animating);
        Assert.Equal(5f, p.AnimTime);
        Assert.Equal(-1, p.ExtractAnimSeq(0, 10, 3));
        Assert.Equal(-1, p.ExtractAnimSeq(0, 10, -1));
        Assert.Equal(1, p.AnimSeqCount);
    }

    [Fact]
    public void Freeing_an_animated_child_mid_play_and_copying_afterwards_is_safe()
    {
        // Review Focus 2. Blitz3D's animator keeps a dangling pointer to a freed child (undefined behaviour); here the
        // freed child is skipped, and the rest of the tree goes on.
        var w = _world;
        var q = w.CreatePivot();
        var a = w.CreatePivot(q);
        var b = w.CreatePivot(q);
        a.SetAnimKey(0); b.SetAnimKey(0);
        a.SetPosition(10, 0, 0); b.SetPosition(0, 10, 0);
        a.SetAnimKey(10); b.SetAnimKey(10);
        q.AddAnimSeq(10);
        q.Animate(1, 1, 0, 4);
        w.Update(2);
        a.Free();
        w.Update(3);   // the transition ends (0.5 + 0.75) and the time then advances by the whole 3
        Assert.Equal(new Vector3(0, 3, 0), b.GetPosition());
        var c = q.Copy();
        Assert.Single(c.Children);
        c.Animate(1, 1, 0, 0);
        w.Update(5);
        Assert.Equal(new Vector3(0, 5, 0), c.Children[0].GetPosition());
        Assert.Equal(new Vector3(0, 8, 0), b.GetPosition());   // the original goes on from 3
        q.Free();
        w.Update(1);
        Assert.Equal(new Vector3(0, 6, 0), c.Children[0].GetPosition());
        c.LoadAnimSeq(Path.Combine(_temp, "missing.x"));
        c.AddAnimSeq(3);
        Assert.Equal(2, c.AnimSeqCount);
    }

    [Fact]
    public void A_copy_made_after_a_child_was_freed_never_drives_an_earlier_copys_nodes()
    {
        // Review finding: the freed child's last copy belongs to the first copy; a later copy's animator must not
        // take it over (Blitz3D reads deleted memory here).
        var w = _world;
        var q = w.CreatePivot();
        var k = w.CreatePivot(q);
        k.SetAnimKey(0); k.SetPosition(0, 10, 0); k.SetAnimKey(10);
        q.AddAnimSeq(10);
        var c1 = q.Copy();
        var c1k = c1.Children[0];
        c1k.SetPosition(5, 5, 5);
        k.Free();
        Assert.Null(k.LastCopy);
        var c2 = q.Copy();
        c2.Animate(1, 1);
        w.Update(3);
        Assert.Equal(new Vector3(5, 5, 5), c1k.GetPosition());
        Assert.Null(c2.Animator!.Objects[1]);

        // a child copied on its own, then freed: copying the root afterwards must not animate that standalone copy
        var r = w.CreatePivot();
        var rk = w.CreatePivot(r);
        rk.SetAnimKey(0); rk.SetPosition(0, 10, 0); rk.SetAnimKey(10);
        r.AddAnimSeq(10);
        var alone = rk.Copy();
        alone.SetPosition(7, 7, 7);
        rk.Free();
        var c3 = r.Copy();
        c3.Animate(1, 1);
        w.Update(4);
        Assert.Equal(new Vector3(7, 7, 7), alone.GetPosition());
    }

    [Fact]
    public void A_copy_mid_transition_does_not_move_the_originals_nodes()
    {
        var w = _world;
        var q = w.CreatePivot();
        var k = w.CreatePivot(q);
        k.SetAnimKey(0); k.SetPosition(0, 10, 0); k.SetAnimKey(10);
        q.AddAnimSeq(10);
        q.Animate(1, 1, 0, 0);
        w.Update(4);
        q.Animate(1, -1, 0, 8);
        w.Update(2);
        var c = q.Copy();
        var ck = c.Children[0];
        var kBefore = k.GetPosition();
        c.Animate(1, 1, 0, 0);
        k.SetPosition(7, 7, 7);
        q.Animate(0, 0);   // stop the original; only the copy moves now
        w.Update(3);
        Assert.Equal(new Vector3(7, 7, 7), k.GetPosition());
        Assert.Equal(new Vector3(0, 3, 0), ck.GetPosition());
        Assert.NotEqual(kBefore, ck.GetPosition());
    }

    [Fact]
    public void Animation_advances_at_the_entitys_turn_before_its_collide_step()
    {
        var w = _world;
        var p = Make(w);
        p.Animate(1, 1);
        var seen = new List<Vector3>();
        w.Collider = new Watch(p, seen);
        w.Update(30);
        Assert.Equal(new Vector3(10, 0, 0), seen.Single());
    }

    sealed class Watch(Entity watched, List<Vector3> seen) : ICollider
    {
        public void Begin(IReadOnlyList<Entity> enabled) { }
        public void Collide(Entity entity, float elapsed) { if (entity == watched) seen.Add(entity.GetPosition()); }
        public void End() { }
    }

    [Fact]
    public void Capture_tweens_an_animated_entity_between_two_updates()
    {
        // object.cpp beginRender: the animator keeps no captured state of its own; the local transform captured by
        // World.Capture and the animated one are interpolated.
        var w = _world;
        var r = w.CreatePivot();
        r.SetAnimKey(0); r.SetPosition(10, 0, 0); r.SetAnimKey(10);
        r.AddAnimSeq(10);
        r.Animate(1, 1);
        w.Update(2);
        w.Capture();
        w.Update(4);
        Assert.Equal(new Vector3(4, 0, 0), r.TweenedLocalTform(0.5f).V.ToNumerics());
        Assert.Equal(new Vector3(6, 0, 0), r.TweenedLocalTform(1).V.ToNumerics());
    }

    [Fact]
    public void SetAnimKey_flags_choose_which_keys_are_set()
    {
        var w = _world;
        var p = w.CreatePivot();
        p.SetAnimKey(0);
        p.SetPosition(10, 0, 0); p.SetScale(3, 3, 3); p.SetRotation(0, 90, 0);
        p.SetAnimKey(10, position: false, rotation: false, scale: true);
        p.AddAnimSeq(10);
        p.SetAnimTime(5);
        Assert.Equal(new Vector3(0, 0, 0), p.GetPosition());   // a position key at 0 only
        Assert.Equal(new Vector3(2, 2, 2), p.GetScale());
        Assert.Equal(0f, p.Yaw());
    }
}
