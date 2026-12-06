using System.Numerics;
using System.Text.Json.Nodes;
using Bolt.Scene;
using Bolt.Scene.Geom;
using Bolt.Scene.Loading;
using Xunit.Abstractions;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// glTF animations as animation sequences (<see cref="GltfAnimations"/>): animation i of the file is sequence i of the
/// entity <c>LoadAnimMesh</c> returns, sampled at 60 frames a second. The fixture's keys are written in glTF's
/// right-handed space; what is expected of them is worked out here with plain System.Numerics from the glTF 2.0
/// specification's own formulas, in glTF's space, and only then mirrored in X, so that the tests do not check the
/// loader's conversion with itself. Headless.
/// </summary>
public sealed class GltfAnimationTests(ITestOutputHelper output) : IDisposable
{
    readonly World _world = new();
    readonly string _temp = Path.Combine(Path.GetTempPath(), "bolt-gltf-animation-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        _world.Dispose();
        try { Directory.Delete(_temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    // ---------------------------------------------------------------- the fixture

    const int Hip = 0, Knee = 1;

    /// <summary>Rest transforms in glTF's space: the hip is placed, the knee above it turned about X.</summary>
    static readonly Vector3 HipRest = new(0.5f, 2, 0);
    static readonly Vector3 KneeRestTranslation = new(0, 1, 0);
    static readonly Quaternion KneeRest = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.5f);

    /// <summary>90 degrees about +Z in glTF's space.</summary>
    static readonly Quaternion Quarter = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);

    static float[] Flat(params Quaternion[] qs) => [.. qs.SelectMany(q => new[] { q.X, q.Y, q.Z, q.W })];

    /// <summary>"hip" &gt; "knee" &gt; "hat". Animation "walk": the knee's rotation, linear, identity at 0 s and a
    /// quarter turn about +Z at 1 s. Animation "wave": the hip's translation, step, (0,0,0) at 0 s, (1,0,0) at 0.5 s,
    /// (2,0,0) at 2 s. Nothing moves the hat.</summary>
    static GltfWriter Walker()
    {
        var w = new GltfWriter();
        w.AddNode("hip", t: HipRest);
        w.AddNode("knee", Hip, t: KneeRestTranslation, r: KneeRest);
        w.AddNode("hat", Knee);
        w.AddAnimation("walk", new GltfWriter.Channel(Knee, "rotation", [0, 1], Flat(Quaternion.Identity, Quarter)));
        w.AddAnimation("wave", new GltfWriter.Channel(Hip, "translation", [0, 0.5f, 2], [0, 0, 0, 1, 0, 0, 2, 0, 0], "STEP"));
        return w;
    }

    /// <summary>One node "n" with the given channels (on node 0) in one animation.</summary>
    static GltfWriter OneNode(params GltfWriter.Channel[] channels)
    {
        var w = new GltfWriter();
        w.AddNode("n");
        w.AddAnimation("a", channels);
        return w;
    }

    static Vector3 Mirror(Vector3 v) => new(-v.X, v.Y, v.Z);

    static void AssertNear(Vector3 expected, Vector3 actual, float tolerance = 1e-4f) =>
        Assert.True(Vector3.Distance(expected, actual) <= tolerance, $"expected {expected}, got {actual}");

    /// <summary>Where <paramref name="e"/>'s own rotation turns each axis, against where <paramref name="gltf"/>
    /// turns it in glTF's space, mirrored in and out.</summary>
    static void AssertRotation(Quaternion gltf, Entity e)
    {
        foreach (var axis in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
            AssertNear(Mirror(Vector3.Transform(Mirror(axis), gltf)), (e.LocalRotation * BVector.FromNumerics(axis)).ToNumerics());
    }

    // ---------------------------------------------------------------- loading

    Entity Load(GltfWriter w, string name = "model") =>
        ModelLoader.LoadAnimated(_world, w.WriteGltf(_temp, name)) ?? throw new Xunit.Sdk.XunitException(name + " did not load");

    /// <summary>The file is refused: null, exactly one problem sentence (returned), nothing left in the world.</summary>
    string Refused(GltfWriter w)
    {
        using var failures = new LoaderFailures();
        using var problems = new LoaderProblems();
        Assert.Null(ModelLoader.LoadAnimated(_world, w.WriteGltf(_temp, "refused")));
        failures.AssertNone();
        Assert.Empty(_world.Entities);
        var sentence = Assert.Single(problems.Seen);
        output.WriteLine(sentence);
        return sentence;
    }

    /// <summary>Poses the last frame of <paramref name="sequence"/> (played backwards one-shot: posed at its end at
    /// once; <c>SetAnimTime</c> would wrap the length to 0).</summary>
    static void PoseEnd(Entity e, int sequence) => Assert.True(e.Animate(3, -1, sequence));

    static Entity Child(Entity root, string name) => root.FindByName(name) ?? throw new Xunit.Sdk.XunitException(name + " not found");

    // ---------------------------------------------------------------- sequences

    [Fact]
    public void TwoAnimations_AreTwoSequencesWithLengths()
    {
        var e = Load(Walker());
        Assert.Equal(2, e.AnimSeqCount);
        e.Animate(1, 1, 0);
        Assert.Equal(60, e.AnimLength);
        e.Animate(1, 1, 1);
        Assert.Equal(120, e.AnimLength);
    }

    [Fact]
    public void Linear_HalfWay()
    {
        var e = Load(Walker());
        e.SetAnimTime(30, 0);
        // glTF: the knee turned by the slerp half way, applied in glTF's space to the mirrored axis, mirrored back
        var halfWay = Quaternion.Slerp(Quaternion.Identity, Quarter, 0.5f);
        var expected = Mirror(Vector3.Transform(Mirror(Vector3.UnitX), halfWay));
        var knee = Child(e, "knee");
        AssertNear(expected, (knee.LocalRotation * new BVector(1, 0, 0)).ToNumerics());
        AssertRotation(halfWay, knee);
    }

    [Fact]
    public void Step_HoldsUntilTheNextKey()
    {
        var e = Load(Walker());
        var hip = Child(e, "hip");
        e.SetAnimTime(29, 1);
        Assert.Equal(0f, hip.LocalPosition.X, 5);
        e.SetAnimTime(30, 1);
        Assert.Equal(-1f, hip.LocalPosition.X, 5);
        e.SetAnimTime(119, 1);
        Assert.Equal(-1f, hip.LocalPosition.X, 5);
        PoseEnd(e, 1);
        Assert.Equal(-2f, hip.LocalPosition.X, 5);
    }

    [Fact]
    public void CubicSpline_MatchesTheSpecFormula()
    {
        // two keys 0.5 s apart (a time step other than 1, which the tangents are scaled by)
        Vector3 inTangent0 = new(9, 9, 9), value0 = new(0, 1, 0), outTangent0 = new(2, 0, 1);
        Vector3 inTangent1 = new(-4, 0, 3), value1 = new(1, 0, 2), outTangent1 = new(7, 7, 7);
        const float Step = 0.5f;
        var e = Load(OneNode(new GltfWriter.Channel(0, "translation", [0, Step],
            [.. new[] { inTangent0, value0, outTangent0, inTangent1, value1, outTangent1 }.SelectMany(v => new[] { v.X, v.Y, v.Z })],
            "CUBICSPLINE")));
        var n = Child(e, "n");
        Assert.True(e.Animate(1, 1, 0));
        Assert.Equal(30, e.AnimLength);

        // glTF 2.0, Appendix C: p(t) = (2s3 - 3s2 + 1) v_k + td (s3 - 2s2 + s) b_k + (-2s3 + 3s2) v_k+1 + td (s3 - s2) a_k+1
        static Vector3 Hermite(float s, float td, Vector3 v0, Vector3 b0, Vector3 v1, Vector3 a1)
        {
            float s2 = s * s, s3 = s2 * s;
            return (2 * s3 - 3 * s2 + 1) * v0 + td * (s3 - 2 * s2 + s) * b0 + (-2 * s3 + 3 * s2) * v1 + td * (s3 - s2) * a1;
        }
        foreach (var frame in new[] { 0, 15, 30 })
        {
            var t = frame / 60f;
            var expected = Hermite(t / Step, Step, value0, outTangent0, value1, inTangent1);
            if (frame == 30)
                PoseEnd(e, 0);
            else
                e.SetAnimTime(frame, 0);
            AssertNear(Mirror(expected), n.LocalPosition.ToNumerics());
        }
    }

    [Fact]
    public void RestKeys_SwitchingSequencesPutsTheOtherNodeBack()
    {
        var e = Load(Walker());
        var (hip, knee) = (Child(e, "hip"), Child(e, "knee"));

        PoseEnd(e, 0);
        AssertRotation(Quarter, knee);
        e.SetAnimTime(0, 1);
        AssertRotation(KneeRest, knee);

        PoseEnd(e, 1);
        AssertNear(new Vector3(-2, 0, 0), hip.LocalPosition.ToNumerics());
        e.SetAnimTime(0, 0);
        AssertNear(Mirror(HipRest), hip.LocalPosition.ToNumerics());
        // only the moved properties have rest keys: the knee's translation was never touched
        AssertNear(Mirror(KneeRestTranslation), knee.LocalPosition.ToNumerics());
    }

    [Fact]
    public void UnanimatedNode_HasNoKeys()
    {
        var e = Load(Walker());
        var hat = Child(e, "hat");
        hat.SetPosition(5, 6, 7);
        hat.Turn(10, 20, 30);
        var turned = hat.LocalRotation;
        e.SetAnimTime(30, 0);
        e.SetAnimTime(60, 1);
        PoseEnd(e, 0);
        AssertNear(new Vector3(5, 6, 7), hat.LocalPosition.ToNumerics());
        Assert.Equal(turned.W, hat.LocalRotation.W);
        Assert.Equal(turned.V, hat.LocalRotation.V);
    }

    [Fact]
    public void FirstKeyAfterZero_HoldsTheFirstValue()
    {
        var e = Load(OneNode(new GltfWriter.Channel(0, "translation", [0.5f, 1], [1, 0, 0, 3, 0, 0])));
        var n = Child(e, "n");
        foreach (var frame in new[] { 0, 15, 29, 30 })
        {
            e.SetAnimTime(frame, 0);
            Assert.Equal(-1f, n.LocalPosition.X, 5);
        }
        e.SetAnimTime(45, 0);
        Assert.Equal(-2f, n.LocalPosition.X, 5);
        Assert.True(e.Animate(1, 1, 0));
        Assert.Equal(60, e.AnimLength);
    }

    [Fact]
    public void ChannelsOfDifferentLength_HoldTheirLastValue()
    {
        var w = new GltfWriter();
        w.AddNode("short");
        w.AddNode("long");
        w.AddAnimation("a",
            new GltfWriter.Channel(0, "translation", [0, 1], [0, 0, 0, 1, 0, 0]),
            new GltfWriter.Channel(1, "scale", [0, 2], [1, 1, 1, 3, 1, 1]));
        var e = Load(w);
        var (shortNode, longNode) = (Child(e, "short"), Child(e, "long"));
        e.SetAnimTime(90, 0);
        Assert.Equal(-1f, shortNode.LocalPosition.X, 5);
        Assert.Equal(2.5f, longNode.LocalScale.X, 5);
        PoseEnd(e, 0);
        Assert.Equal(120, e.AnimLength);
        Assert.Equal(-1f, shortNode.LocalPosition.X, 5);
        Assert.Equal(3f, longNode.LocalScale.X, 5);
    }

    [Fact]
    public void Length_KeyAtAWholeFrame_IsThatFrame()
    {
        // 0.1 s is 6 frames, though 0.1 as a float is slightly more
        var e = Load(OneNode(new GltfWriter.Channel(0, "translation", [0, 0.1f], [0, 0, 0, 1, 0, 0])));
        e.Animate(1, 1, 0);
        Assert.Equal(6, e.AnimLength);
    }

    [Fact]
    public void NoAnimations_OneSequenceOfLengthZero()
    {
        var w = new GltfWriter();
        w.AddNode("n", t: new Vector3(1, 2, 3));
        var e = Load(w);
        Assert.Equal(1, e.AnimSeqCount);
        e.Animate(1, 1, 0);
        Assert.Equal(0, e.AnimLength);
        AssertNear(new Vector3(-1, 2, 3), Child(e, "n").LocalPosition.ToNumerics());
    }

    [Fact]
    public void ExtractAnimSeq_FromAGltfSequence()
    {
        var e = Load(Walker());
        Assert.Equal(2, e.ExtractAnimSeq(0, 30, 0));
        e.Animate(1, 1, 2);
        Assert.Equal(30, e.AnimLength);
        e.SetAnimTime(15, 2);
        AssertRotation(Quaternion.Slerp(Quaternion.Identity, Quarter, 0.25f), Child(e, "knee"));
    }

    [Fact]
    public void LoadAnimSeq_FromASecondFile_ByName_WithRestKeys()
    {
        var e = Load(Walker());
        e.SetPosition(4, 0, 0);

        // the same rig, one animation moving only the hip; a second "hip" later in the file moves further
        var w = new GltfWriter();
        w.AddNode("hip", t: HipRest);
        w.AddNode("knee", Hip, t: KneeRestTranslation, r: KneeRest);
        w.AddNode("hat", Knee);
        var otherHip = w.AddNode("hip");
        w.AddAnimation("slide",
            new GltfWriter.Channel(Hip, "translation", [0, 1], [0, 0, 0, 3, 0, 0]),
            new GltfWriter.Channel(otherHip, "translation", [0, 1], [0, 0, 0, 9, 0, 0]));
        var path = w.WriteGltf(_temp, "slide");

        Assert.Equal(2, e.LoadAnimSeq(path));
        Assert.Equal(3, e.AnimSeqCount);
        var (hip, knee) = (Child(e, "hip"), Child(e, "knee"));
        PoseEnd(e, 0);
        AssertRotation(Quarter, knee);
        e.SetAnimTime(0, 2);
        AssertRotation(KneeRest, knee);   // the rest key the animation file gives every node
        AssertNear(Mirror(KneeRestTranslation), knee.LocalPosition.ToNumerics());
        AssertNear(Vector3.Zero, hip.LocalPosition.ToNumerics());
        PoseEnd(e, 2);
        AssertNear(new Vector3(-3, 0, 0), hip.LocalPosition.ToNumerics());   // the first "hip" of the file
        // the root, which the program places, has no keys
        AssertNear(new Vector3(4, 0, 0), e.LocalPosition.ToNumerics());
    }

    [Fact]
    public void Copy_PlaysOnItsOwnEntities()
    {
        var e = Load(Walker());
        var copy = e.Copy();
        Assert.Equal(2, copy.AnimSeqCount);
        copy.SetAnimTime(30, 1);
        Assert.Equal(-1f, Child(copy, "hip").LocalPosition.X, 5);
        AssertNear(Mirror(HipRest), Child(e, "hip").LocalPosition.ToNumerics());
    }

    [Fact]
    public void ChannelOnANodeOutsideTheScene_IsIgnored()
    {
        var w = new GltfWriter();
        w.AddNode("n");
        var loose = w.AddNode("loose");
        ((JsonArray)w.Json["scenes"]![0]!["nodes"]!).RemoveAt(1);
        w.AddAnimation("a",
            new GltfWriter.Channel(0, "translation", [0, 1], [0, 0, 0, 1, 0, 0]),
            new GltfWriter.Channel(loose, "translation", [0, 5], [0, 0, 0, 1, 0, 0]));
        using var problems = new LoaderProblems();
        var e = Load(w);
        Assert.Empty(problems.Seen);
        Assert.Null(e.FindByName("loose"));
        e.Animate(1, 1, 0);
        Assert.Equal(60, e.AnimLength);
    }

    // ---------------------------------------------------------------- refused and ignored

    [Fact]
    public void TooLong_IsRefused()
    {
        var w = OneNode(new GltfWriter.Channel(0, "translation", [0, 3601], [0, 0, 0, 1, 0, 0]));
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Contains("frames", Refused(w));
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 16 << 20);
    }

    [Fact]
    public void TooManyKeys_IsRefused()
    {
        // 78 nodes moved for 216,001 frames each (two keys, an hour apart): more than 2^24 keys, written in a few KB
        const int Nodes = 78;
        var w = new GltfWriter();
        for (var n = 0; n < Nodes; n++) w.AddNode("n" + n);
        w.AddAnimation("a", [.. Enumerable.Range(0, Nodes)
            .Select(n => new GltfWriter.Channel(n, "translation", [0, 3600], [0, 0, 0, 1, 0, 0]))]);
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Contains("keys", Refused(w));
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 16 << 20);
    }

    [Fact]
    public void ManyEmptyAnimations_OverManyNodes_AreRefused()
    {
        // each sequence holds a key list for every entity: 1,001 entities x 17,000 animations of one key is above 2^24
        var w = new GltfWriter();
        for (var n = 0; n < 1000; n++) w.AddNode("n" + n);
        for (var a = 0; a < 17_000; a++) w.AddAnimation("a" + a, new GltfWriter.Channel(0, "translation", [0], [0, 0, 0]));
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Contains("keys", Refused(w));
        output.WriteLine($"{(GC.GetAllocatedBytesForCurrentThread() - before) >> 20} MB allocated");
    }

    [Fact]
    public void TwoChannelsOnOneProperty_TheLaterCounts()
    {
        var e = Load(OneNode(
            new GltfWriter.Channel(0, "translation", [0, 2], [0, 0, 0, 5, 0, 0]),
            new GltfWriter.Channel(0, "translation", [0, 1], [0, 0, 0, 1, 0, 0])));
        PoseEnd(e, 0);
        Assert.Equal(60, e.AnimLength);
        Assert.Equal(-1f, Child(e, "n").LocalPosition.X, 5);
    }

    [Fact]
    public void WeightsChannel_IsIgnored()
    {
        var w = OneNode(
            new GltfWriter.Channel(0, "weights", [0, 10], [0, 1]),
            new GltfWriter.Channel(0, "translation", [0, 1], [0, 0, 0, 1, 0, 0]));
        using var problems = new LoaderProblems();
        var e = Load(w);
        Assert.Empty(problems.Seen);
        e.Animate(1, 1, 0);
        Assert.Equal(60, e.AnimLength);
    }

    [Fact]
    public void NonFiniteKey_IsRefused()
    {
        Refused(OneNode(new GltfWriter.Channel(0, "translation", [0, 1], [0, 0, 0, float.NaN, 0, 0])));
        Refused(OneNode(new GltfWriter.Channel(0, "rotation", [0, 1], [0, 0, 0, 1, 0, float.PositiveInfinity, 0, 1])));
        Refused(OneNode(new GltfWriter.Channel(0, "translation", [0, float.PositiveInfinity], [0, 0, 0, 1, 0, 0])));
        Refused(OneNode(new GltfWriter.Channel(0, "translation", [0, float.NaN], [0, 0, 0, 1, 0, 0])));
    }

    [Fact]
    public void NegativeOrDecreasingTimes_AreRefused()
    {
        Refused(OneNode(new GltfWriter.Channel(0, "translation", [-1, 1], [0, 0, 0, 1, 0, 0])));
        Refused(OneNode(new GltfWriter.Channel(0, "translation", [1, 0.5f], [0, 0, 0, 1, 0, 0])));
    }

    [Fact]
    public void AccessorsOfTheWrongShape_AreRefused()
    {
        // a cubic spline without its tangents
        Refused(OneNode(new GltfWriter.Channel(0, "translation", [0, 1], [0, 0, 0, 1, 0, 0], "CUBICSPLINE")));
        // more values than keys
        Refused(OneNode(new GltfWriter.Channel(0, "translation", [0, 1], [0, 0, 0, 1, 0, 0, 2, 0, 0])));
        // no key at all
        Refused(OneNode(new GltfWriter.Channel(0, "translation", [], [])));

        // a rotation given three numbers a key, a scale two, key times two
        var w = OneNode(new GltfWriter.Channel(0, "rotation", [0, 1], Flat(Quaternion.Identity, Quarter)));
        ((JsonObject)w.Json["accessors"]![1]!)["type"] = "VEC3";
        Refused(w);
        w = OneNode(new GltfWriter.Channel(0, "scale", [0, 1], [1, 1, 1, 2, 2, 2]));
        ((JsonObject)w.Json["accessors"]![1]!)["type"] = "VEC2";
        ((JsonObject)w.Json["accessors"]![1]!)["count"] = 2;
        Refused(w);
        w = OneNode(new GltfWriter.Channel(0, "translation", [0, 1, 2, 3], [0, 0, 0, 1, 0, 0]));
        ((JsonObject)w.Json["accessors"]![0]!)["type"] = "VEC2";
        ((JsonObject)w.Json["accessors"]![0]!)["count"] = 2;
        Refused(w);
    }

    [Fact]
    public void ZeroRotation_IsRefused() =>
        Refused(OneNode(new GltfWriter.Channel(0, "rotation", [0, 1], [0, 0, 0, 1, 0, 0, 0, 0])));

    [Fact]
    public void LoadMesh_HasNoAnimation()
    {
        var collapsed = ModelLoader.Load(_world, Walker().WriteGltf(_temp, "collapsed"))!;
        Assert.Null(collapsed.Animator);
    }

    // ---------------------------------------------------------------- the read's sentences and files

    /// <summary>The sentence saying why a file is refused is written even after the per-file cap of other sentences
    /// has been reached.</summary>
    [Fact]
    public void Refusal_IsSaidAfterTheCapOfOtherSentences()
    {
        var path = Path.Combine(_temp, "broken.gltf");
        var context = new ModelReadContext(_world, path, "not json"u8.ToArray(), BTransform.Identity, LoadHints.None, null);
        var reading = new GltfLoader.Reading(context);
        using var problems = new LoaderProblems();
        for (var i = 0; i < GltfLimits.MaxSentences; i++) reading.Report("sentence " + i);
        Assert.Null(reading.File());
        context.FreeAll();
        context.ReleaseTextures();
        Assert.Equal(GltfLimits.MaxSentences + 1, problems.Seen.Count);
        Assert.Contains("JSON", problems.Seen[^1]);
    }

    /// <summary><c>LoadAnimSeq</c>'s read opens the buffers, where the keys are, but no image file.</summary>
    [Fact]
    public void AnimationOnly_OpensNoImageFile()
    {
        var w = Walker();
        w.AddImage(GltfWriter.Png(1, 1, (_, _) => new Color(255, 0, 0, 255)), "absent.png");
        var path = w.WriteGltf(_temp, "imaged");
        File.Delete(Path.Combine(_temp, "absent.png"));
        var bytes = File.ReadAllBytes(path);

        (Model? Root, GltfLoader.Reading Reading) Read(LoadHints hints)
        {
            var context = new ModelReadContext(_world, path, bytes, BTransform.Identity, hints, null);
            var reading = new GltfLoader.Reading(context);
            var root = reading.File();
            context.ReleaseTextures();
            return (root, reading);
        }

        using var problems = new LoaderProblems();
        var (root, reading) = Read(LoadHints.AnimationOnly);
        Assert.NotNull(root);
        Assert.Equal(2, root.AnimSeqCount);
        Assert.DoesNotContain("absent.png", reading.NotServed.Keys);
        Assert.Empty(problems.Seen);
        root.Free();

        // without the hint the same file asks for the image (control)
        var (full, fullReading) = Read(LoadHints.None);
        Assert.Contains("absent.png", fullReading.NotServed.Keys);
        full!.Free();
    }
}
