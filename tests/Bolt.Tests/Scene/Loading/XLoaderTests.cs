using System.Diagnostics;
using System.Numerics;
using System.Text;
using Bolt.Scene;
using Bolt.Scene.Geom;
using Bolt.Scene.Loading;
using Xunit.Abstractions;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// <see cref="ModelLoader"/> with the <c>.x</c> loader (loader_x.cpp, meshloader.cpp, bbblitz3d.cpp <c>bbLoadMesh</c>,
/// <c>bbLoadAnimMesh</c>, <c>collapseMesh</c>). Expected numbers were printed by real Blitz3D loading the same files
/// (confirmed on Blitz3D 1.98): <c>Oracle/x-*.txt</c>, made by <c>Oracle/xloader-probe.bb</c> and
/// <c>Oracle/xloader-synth.bb</c> through the oracle tool with a copy of the model's folder. Headless: textures are
/// decoded but have no GPU side.
/// </summary>
public sealed class XLoaderTests : IDisposable
{
    readonly World _world = new();
    readonly string _temp = Path.Combine(Path.GetTempPath(), "bolt-xloader-" + Guid.NewGuid().ToString("N"));
    readonly ITestOutputHelper _output;

    public XLoaderTests(ITestOutputHelper output)
    {
        _output = output;
        Directory.CreateDirectory(_temp);
    }

    public void Dispose()
    {
        _world.Dispose();
        try { Directory.Delete(_temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    /// <summary>Copies a corpus sample folder (with its textures) to a temporary folder; the model's path there.</summary>
    string CopySample(string folder, string file)
    {
        var source = Path.Combine(XCorpus.SamplesRoot!, folder);
        var target = Path.Combine(_temp, Path.GetFileName(folder));
        foreach (var path in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(target, Path.GetRelativePath(source, path));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(path, copy, overwrite: true);
        }
        return Path.Combine(target, file);
    }

    string Write(string name, string text)
    {
        var path = Path.Combine(_temp, name);
        File.WriteAllText(path, text, Encoding.Latin1);
        return path;
    }

    string CopyOracleFile(string name)
    {
        var path = Path.Combine(_temp, name);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Scene", "Loading", "Oracle", name), path, overwrite: true);
        return path;
    }

    // ---------------------------------------------------------------- the corpus models, against real Blitz3D

    [XSamplesTheory]
    [InlineData("teapot", "mak/teapot", "teapot.x")]
    [InlineData("car", "mak/driver", "car.x")]
    [InlineData("biplane", "mak/xfighter", "biplane.x")]
    [InlineData("castle", "mak/castle/castle", "CASTLE1.X")]
    [InlineData("robotic", "mak/anim/makbot", "mak_robotic.x")]
    [InlineData("running", "mak/anim/makbot", "mak_running.x")]
    [InlineData("747", "Hi-Toro/Death Island/msh", "747.X")]
    public void A_corpus_model_loads_as_on_Blitz3D(string name, string folder, string file)
    {
        var path = CopySample(folder, file);
        XLoaderProbe.AssertSameAsBlitz(XLoaderProbe.Expected($"x-{name}.txt"), XLoaderProbe.Corpus(_world, path), $"x-{name}.txt", _output);
    }

    [XSamplesFact]
    public void Mariorun_loads_as_on_Blitz3D_except_the_order_of_its_textured_surfaces()
    {
        // Real Blitz3D orders the surfaces of one mesh by comparing their render states byte by byte (meshloader.cpp
        // brush_map, brush.cpp operator<), which for textured brushes of one colour compares the texture canvases'
        // heap addresses: the head's brown, hatM, red and face surfaces come in an order no file data gives. Bolt
        // keeps those in the order the faces first use them; everything else matches, so the surface lists are
        // compared sorted (missing textures, which draw like no texture, still come first and merge).
        var path = CopySample("mak/castle/markio", "mariorun.x");
        var expected = XLoaderProbe.SurfacesUnordered(XLoaderProbe.Expected("x-mario.txt"));
        var actual = XLoaderProbe.SurfacesUnordered(XLoaderProbe.Corpus(_world, path).Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0));
        XLoaderProbe.AssertSameAsBlitz(expected, string.Join("\n", actual), "x-mario.txt (surfaces sorted)", _output);
    }

    // ---------------------------------------------------------------- small files, against real Blitz3D

    [Fact]
    public void Faces_materials_colours_normals_and_the_loader_matrix_as_on_Blitz3D()
    {
        // synth.x: a quad, a triangle, a pentagon and a two-index face (skipped) over seven vertices (one unused), three
        // coloured materials (surfaces come Blue, Green, Red: the byte order of their colours), texture coordinates,
        // vertex colours (one above 1), a frame matrix with rotation and scale, rotation, scale and position keys.
        // normals.x: one frame with two meshes, the first with normals, the second with a short normal list (so the
        // whole frame's normals are computed) and a short texture coordinate list (ignored).
        var synth = CopyOracleFile("synth.x");
        var normals = CopyOracleFile("normals.x");
        var o = new StringBuilder();
        XLoaderProbe.Synth(o, _world, synth, "synth.x");
        XLoaderProbe.Synth(o, _world, normals, "normals.x");
        _world.SetLoaderMatrix("x", new Matrix4x4(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, -1, 0, 0, 0, 0, 1));
        o.AppendLine("mirrored");
        XLoaderProbe.Synth(o, _world, synth, "synth.x");
        XLoaderProbe.Synth(o, _world, normals, "normals.x");
        _world.SetLoaderMatrix("x", new Matrix4x4(0, 1, 0, 0, 2, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1));
        o.AppendLine("swapped");
        XLoaderProbe.Synth(o, _world, synth, "synth.x");
        XLoaderProbe.AssertSameAsBlitz(XLoaderProbe.Expected("x-synth.txt"), o.ToString(), "x-synth.txt", _output);
    }

    const string Triangle = "Mesh M { 3; 0.0;0.0;0.0;, 1.0;0.0;0.0;, 0.0;1.0;0.0;; 1; 3; 0,1,2;; }";
    const string Keys = "AnimationSet { Animation { {A} AnimationKey { 2; 1; 5; 3; 1.0, 2.0, 3.0;;; } AnimationKey { 0; 1; 7; 4; 0.70710678, 0.70710678, 0.0, 0.0;;; } } }";

    [Theory]
    [InlineData("Material A { 1.0;0.0;0.0;1.0;; 0.0; 0.0;0.0;0.0;; 0.0;0.0;0.0;; }\nFrame A { " + Triangle + " }\n" + Keys, false)]
    [InlineData("Frame A { " + Triangle + " }\nMaterial A { 1.0;0.0;0.0;1.0;; 0.0; 0.0;0.0;0.0;; 0.0;0.0;0.0;; }\n" + Keys, true)]
    [InlineData("Frame Z { Frame A { " + Triangle + " } }\nMaterial A { 1.0;0.0;0.0;1.0;; 0.0; 0.0;0.0;0.0;; 0.0;0.0;0.0;; }\n" + Keys, true)]
    [InlineData("Mesh A { 3; 0.0;0.0;0.0;, 1.0;0.0;0.0;, 0.0;1.0;0.0;; 1; 3; 0,1,2;; }\nFrame A { " + Triangle + " }\n" + Keys, false)]
    public void An_animation_names_its_frame_by_the_first_object_of_that_name(string body, bool animated)
    {
        // Confirmed on Blitz3D 1.98: "len 0 ... pos 0 0 0 rot 0 0 0" when a Material or Mesh named A comes before
        // Frame A, "len 7 ... pos 1 2 3 rot -90 -180 180" otherwise (the pose at frame 0 takes each key list's first key).
        var root = ModelLoader.LoadAnimated(_world, Write("a.x", "xof 0302txt 0032\n" + body + "\n"))!;
        var a = root.FindByName("A")!;
        Assert.Equal(animated ? 7 : 0, LoadedAnimation.Of(root)!.Length);
        Assert.Equal(animated ? new Vector3(1, 2, 3) : Vector3.Zero, a.GetPosition());
        if (animated)
        {
            Assert.Equal(-90, a.Pitch(), 3);
            Assert.Equal(180, Math.Abs(a.Yaw()), 3);
            Assert.Equal(180, Math.Abs(a.Roll()), 3);
        }
        else
        {
            Assert.Equal(0, a.Pitch());
        }
    }

    [Theory]
    [InlineData("matfirst", true)]
    [InlineData("framefirst", false)]
    [InlineData("lower", false)]
    public void A_material_list_names_its_material_by_the_first_object_of_exactly_that_name(string kind, bool textured)
    {
        // Confirmed on Blitz3D 1.98: only matfirst's surface has the texture tex.bmp (the file is absent: its name is
        // kept); framefirst resolves { A } to the frame, lower's { a } finds nothing.
        const string material = "Material A { 1.0;0.0;0.0;1.0;; 0.0; 0.0;0.0;0.0;; 0.0;0.0;0.0;; TextureFilename { \"tex.bmp\"; } }";
        var mesh = $"Frame A {{ Mesh M {{ 3; 0.0;0.0;0.0;, 1.0;0.0;0.0;, 0.0;1.0;0.0;; 1; 3; 0,1,2;; MeshMaterialList {{ 1; 1; 0;; {{{(kind == "lower" ? "a" : "A")}}} }} }} }}";
        var text = kind == "matfirst" ? $"xof 0302txt 0032\n{material}\n{mesh}\n" : $"xof 0302txt 0032\n{mesh}\n{material}\n";
        var m = ModelLoader.Load(_world, Write(kind + ".x", text))!;
        Assert.Single(m.Surfaces);
        var tex = m.Surfaces[0].BrushState.GetTexture(0);
        Assert.Equal(textured ? "tex.bmp" : null, tex is null ? null : Path.GetFileName(tex.Name).ToLowerInvariant());
        if (tex is not null) Assert.Equal(0, tex.FrameCount);   // missing: no picture
    }

    [Fact]
    public void A_frame_name_of_80_characters_or_more_is_dropped_with_everything_in_the_frame()
    {
        // Confirmed on Blitz3D 1.98 (DirectX's GetName into an 80-byte buffer): "child 1 name len 79 children 1
        // surfaces 1", "child 2 name len 0 children 0 surfaces 0", "child 3 name len 0 children 0 surfaces 1".
        var mesh = "Mesh { 3; 0.0;0.0;0.0;, 1.0;0.0;0.0;, 0.0;1.0;0.0;; 1; 3; 0,1,2;; }";
        var text = $"xof 0302txt 0032\nFrame {new string('a', 79)} {{ {mesh} Frame inner79 {{ {mesh} }} }}\n" +
                   $"Frame {new string('b', 80)} {{ {mesh} Frame inner80 {{ {mesh} }} }}\nFrame {{ {mesh} }}\n";
        var root = ModelLoader.LoadAnimated(_world, Write("long.x", text))!;
        var children = root.Children.Cast<Model>().ToList();
        Assert.Equal([79, 0, 0], children.Select(c => c.Name.Length));
        Assert.Equal([1, 0, 0], children.Select(c => c.Children.Count));
        Assert.Equal([1, 0, 1], children.Select(c => c.Surfaces.Count));
    }

    [XSamplesFact]
    public void A_texture_in_a_subfolder_is_found_by_the_name_as_written()
    {
        // Confirmed on Blitz3D 1.98: Canyon.x (binary) writes "Textures\\Rock.bmp" with a doubled backslash; Blitz3D
        // first looks for rock.bmp next to the model, then for the name as written: surfaces "4785 1595 ...rock.bmp"
        // and "7305 2435 ...moss.bmp", 256 pixels wide.
        var path = CopySample("AGore/BirdDemo", "Canyon.x");
        var folder = Path.GetDirectoryName(path)!;   // Blitz3D resolves the written name from its current folder
        var m = ModelLoader.Load(_world, path, currentDirectory: folder)!;
        // The scene keeps each path in the case the file writes it (as World.Textures.Load does); Blitz3D's TextureName
        // is that path lower-cased (cachedtexture.cpp), which the TextureName command does.
        Assert.Equal([(4785, 1595, "Rock.bmp", 256), (7305, 2435, "Moss.bmp", 256)],
            m.Surfaces.Select(s => (s.VertexCount, s.TriangleCount, Path.GetFileName(s.BrushState.GetTexture(0)!.Name),
                s.BrushState.GetTexture(0)!.Width)));
        Assert.Equal(Path.Combine(folder, "Textures", "Rock.bmp"), m.Surfaces[0].BrushState.GetTexture(0)!.Name);
    }

    // ---------------------------------------------------------------- animation keys (no oracle read-back for keys)

    [XSamplesFact]
    public void The_robot_animation_has_the_keys_loader_x_builds()
    {
        // What loader_x.cpp's parseAnimKey builds (map<int,Quat> per key kind: one key per frame, the last written
        // wins): 58 animations, one per frame of the tree, 7505 rotation, 55 scale and 2483 position keys; frames 0 to
        // 415 (AnimLength 415, confirmed on Blitz3D 1.98).
        var path = CopySample("mak/anim/makbot", "mak_robotic.x");
        var root = ModelLoader.LoadAnimated(_world, path)!;
        var animation = LoadedAnimation.Of(root)!;
        Assert.Equal(415, animation.Length);
        Assert.Equal(root.SelfAndDescendantsForTest().Count(), animation.Nodes.Count);
        Assert.Same(root, animation.Nodes[0].Node);
        Assert.Equal(58, animation.Nodes.Count(n => n.Rotations.Count + n.Scales.Count + n.Positions.Count > 0));
        Assert.Equal(7505, animation.Nodes.Sum(n => n.Rotations.Count));
        Assert.Equal(55, animation.Nodes.Sum(n => n.Scales.Count));
        Assert.Equal(2483, animation.Nodes.Sum(n => n.Positions.Count));

        var bone = animation.Nodes.Single(n => n.Node.Name == "bone");
        Assert.Equal((415, 1, 416), (bone.Rotations.Count, bone.Scales.Count, bone.Positions.Count));
        Assert.Equal(0, bone.Rotations.Keys[0]);
        Assert.Equal(414, bone.Rotations.Keys[^1]);
        AssertQuat(new BQuat(0.031041f, new BVector(-0.037832f, 0.998801f, 0.001183f)), bone.Rotations.Values[0]);
        AssertQuat(new BQuat(-0.408015f, new BVector(-0.093760f, 0.908146f, -0.001609f)), bone.Rotations.Values[^1]);
        Assert.Equal(new BVector(0, 18.1835f, 0), bone.Positions.Values[0]);
        Assert.Equal(new BVector(0, 17.892712f, 0), bone.Positions[415]);
        Assert.Equal(new BVector(1, 1, 1), bone.Scales[0]);

        var thigh = animation.Nodes.Single(n => n.Node.Name == "bone_L_Thi");
        AssertQuat(new BQuat(-0.057430f, new BVector(0.071081f, 0.343864f, 0.934562f)), thigh.Rotations[0]);
        Assert.Equal(new BVector(-2.350431f, 2.426764f, 0.2475f), thigh.Positions[0]);

        // Box05 names a frame and, inside it, a mesh: the animation's { Box05 } is the frame (it comes first).
        var box = animation.Nodes.Single(n => n.Node.Name == "Box05");
        Assert.Equal(new BVector(1.796726f, 0.428402f, 1.261799f), box.Positions[0]);
    }

    static void AssertQuat(BQuat expected, BQuat actual)
    {
        Assert.Equal(expected.W, actual.W, 6);
        Assert.Equal(expected.V.X, actual.V.X, 6);
        Assert.Equal(expected.V.Y, actual.V.Y, 6);
        Assert.Equal(expected.V.Z, actual.V.Z, 6);
    }

    [Fact]
    public void Key_types_other_than_rotation_scale_and_position_still_extend_the_length()
    {
        // parseAnimKey raises anim_len for every key before looking at its type; a key of the wrong size is skipped.
        var text = "xof 0302txt 0032\nFrame A { " + Triangle + " }\nAnimationSet { Animation { {A} " +
                   "AnimationKey { 4; 1; 30; 16; 1.0,0.0,0.0,0.0, 0.0,1.0,0.0,0.0, 0.0,0.0,1.0,0.0, 0.0,0.0,0.0,1.0;;; } " +
                   "AnimationKey { 2; 2; 3; 2; 1.0, 2.0;;, 6; 3; 4.0, 5.0, 6.0;;; } " +
                   "AnimationKey { 2; 1; 6; 3; 7.0, 8.0, 9.0;;; } } }\n";
        var root = ModelLoader.LoadAnimated(_world, Write("k.x", text))!;
        var animation = LoadedAnimation.Of(root)!;
        Assert.Equal(30, animation.Length);
        var a = animation.Nodes.Single(n => n.Node.Name == "A");
        Assert.Equal([6], a.Positions.Keys);
        Assert.Equal(new BVector(7, 8, 9), a.Positions[6]);   // the later key of frame 6 replaced the earlier
        Assert.Empty(a.Rotations);
    }

    [Fact]
    public void Load_reads_no_animation_and_LoadAnimated_without_keys_has_length_0()
    {
        var path = Write("t.x", "xof 0302txt 0032\nFrame A { " + Triangle + " }\n" + Keys.Replace("{A}", "{A}") + "\n");
        var m = ModelLoader.Load(_world, path)!;
        Assert.Null(LoadedAnimation.Of(m));
        var plain = ModelLoader.LoadAnimated(_world, Write("p.x", "xof 0302txt 0032\n" + Triangle + "\n"))!;
        Assert.Equal(0, LoadedAnimation.Of(plain)!.Length);
    }

    // ---------------------------------------------------------------- entry points

    [Fact]
    public void A_missing_file_an_unknown_extension_and_a_broken_file_give_null()
    {
        using var failures = new LoaderFailures();
        Assert.Null(ModelLoader.Load(_world, Path.Combine(_temp, "missing.x")));
        Assert.Null(ModelLoader.LoadAnimated(_world, Path.Combine(_temp, "missing.x")));
        Assert.Null(ModelLoader.Load(_world, Write("model.obj", "xof 0302txt 0032\n" + Triangle)));
        Assert.Null(ModelLoader.Load(_world, Write("noextension", "xof 0302txt 0032\n" + Triangle)));
        Assert.Null(ModelLoader.Load(_world, Write("broken.x", "xof 0302txt 0032\nMesh { 3; 0.0;")));
        Assert.Empty(_world.Entities);
        failures.AssertNone();
    }

    [Fact]
    public void A_file_larger_than_the_cap_is_not_loaded_and_not_read()
    {
        // ModelLoader.MaxFileBytes (512 MB) for every format and for .md2; a file one byte longer is refused by its
        // length alone (the file here is only given that length, nothing is written to it).
        using var failures = new LoaderFailures();
        Assert.Equal(512L << 20, ModelLoader.MaxFileBytes);
        var small = Write("small.x", "xof 0302txt 0032\n" + Triangle + "\n");
        Assert.NotNull(ModelLoader.ReadFile(small, new FileInfo(small).Length));
        Assert.Null(ModelLoader.ReadFile(small, new FileInfo(small).Length - 1));
        Assert.Null(ModelLoader.ReadFile(Path.Combine(_temp, "missing.x")));
        foreach (var name in new[] { "big.x", "big.3ds", "big.b3d", "big.md2" })
        {
            var path = Path.Combine(_temp, name);
            using (var file = new FileStream(path, FileMode.Create))
                file.SetLength(ModelLoader.MaxFileBytes + 1);
            var before = GC.GetAllocatedBytesForCurrentThread();
            if (name.EndsWith(".md2", StringComparison.Ordinal))
            {
                Assert.Null(Md2Data.Load(path));
            }
            else
            {
                Assert.Null(ModelLoader.Load(_world, path));
                Assert.Null(ModelLoader.LoadAnimated(_world, path));
                Assert.Null(ModelLoader.Read(_world, path, LoadHints.AnimationOnly));
            }
            Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 1 << 20, name);
            File.Delete(path);
        }
        failures.AssertNone();
    }

    [Fact]
    public void The_extension_is_matched_ignoring_case_and_the_result_goes_under_the_parent()
    {
        var parent = _world.CreatePivot();
        var m = ModelLoader.Load(_world, Write("UPPER.X", "xof 0302txt 0032\n" + Triangle + "\n"), parent)!;
        Assert.Same(parent, m.Parent);
        var a = ModelLoader.LoadAnimated(_world, Write("Upper2.X", "xof 0302txt 0032\n" + Triangle + "\n"), parent)!;
        Assert.Same(parent, a.Parent);
        Assert.Equal(2, _world.Entities.Count(e => e is Model));
    }

    [Fact]
    public void The_loader_matrix_defaults_are_Blitz3Ds_and_unknown_extensions_have_none()
    {
        Assert.Equal(Matrix4x4.Identity, _world.GetLoaderMatrix("x"));
        Assert.Equal(new Matrix4x4(1, 0, 0, 0, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 0, 1), _world.GetLoaderMatrix("3ds"));
        Assert.Equal(Matrix4x4.Identity, _world.GetLoaderMatrix("b3d"));
        _world.SetLoaderMatrix("b3d", Matrix4x4.CreateScale(2));
        Assert.Equal(Matrix4x4.CreateScale(2), _world.GetLoaderMatrix("b3d"));
        Assert.Equal(Matrix4x4.Identity, _world.GetLoaderMatrix("B3D"));   // keys as given, as bbLoaderMatrix
    }

    [Fact]
    public void Material_textures_go_through_the_world_texture_filters()
    {
        // loader_x.cpp loads with flags 0, which texture.cpp's filterFile adds to: the default filter's colour and
        // mipmap, and a filter matching the name as written.
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Assets", "2x2.png"), Path.Combine(_temp, "masked_skin.png"));
        _world.Textures.AddFilter("masked", TextureFlags.Masked);
        var text = "xof 0302txt 0032\nMaterial A { 1.0;0.0;0.0;1.0;; 0.0; 0.0;0.0;0.0;; 0.0;0.0;0.0;; TextureFilename { \"MASKED_skin.png\"; } }\n" +
                   "Mesh M { 3; 0.0;0.0;0.0;, 1.0;0.0;0.0;, 0.0;1.0;0.0;; 1; 3; 0,1,2;; MeshMaterialList { 1; 1; 0;; {A} } }\n";
        var m = ModelLoader.Load(_world, Write("f.x", text))!;
        var tex = m.Surfaces[0].BrushState.GetTexture(0)!;
        Assert.Equal(1, tex.FrameCount);
        Assert.Equal(TextureFlags.Color | TextureFlags.Mipmap | TextureFlags.Masked | TextureFlags.Alpha, tex.Flags);
        Assert.Equal(Vector3.One, m.Surfaces[0].BrushState.Rgb);   // a texture turns the colour white
    }

    /// <summary>A 24-bit BMP of <paramref name="width"/> x <paramref name="height"/> grey pixels.</summary>
    static byte[] Bmp(int width, int height)
    {
        var stride = (width * 3 + 3) & ~3;
        var data = new byte[54 + stride * height];
        data[0] = (byte)'B'; data[1] = (byte)'M';
        BitConverter.TryWriteBytes(data.AsSpan(2), data.Length);
        BitConverter.TryWriteBytes(data.AsSpan(10), 54);
        BitConverter.TryWriteBytes(data.AsSpan(14), 40);
        BitConverter.TryWriteBytes(data.AsSpan(18), width);
        BitConverter.TryWriteBytes(data.AsSpan(22), height);
        BitConverter.TryWriteBytes(data.AsSpan(26), (short)1);
        BitConverter.TryWriteBytes(data.AsSpan(28), (short)24);
        BitConverter.TryWriteBytes(data.AsSpan(34), stride * height);
        data.AsSpan(54).Fill(128);
        return data;
    }

    [Theory]
    [InlineData(false, 100, 50)]
    [InlineData(true, 128, 64)]
    public void Model_textures_take_power_of_two_sides_when_asked_as_LoadTexture_does(bool powerOfTwo, int width, int height)
    {
        // Blitz3D (and Bolt's compatibility mode) stretch every texture to power-of-two sides, those a model names too:
        // a 100x50 picture is 128x64 there (confirmed on Blitz3D 1.98 through the commands, World3DLoadingTests). The
        // texture shares the cache entry of a LoadTexture of the same file with the same setting.
        File.WriteAllBytes(Path.Combine(_temp, "wide.bmp"), Bmp(100, 50));
        var text = "xof 0302txt 0032\nMaterial A { 1.0;1.0;1.0;1.0;; 0.0; 0.0;0.0;0.0;; 0.0;0.0;0.0;; TextureFilename { \"wide.bmp\"; } }\n" +
                   "Mesh M { 3; 0.0;0.0;0.0;, 1.0;0.0;0.0;, 0.0;1.0;0.0;; 1; 3; 0,1,2;; MeshMaterialList { 1; 1; 0;; {A} } }\n";
        var path = Write("w.x", text);
        var collapsed = ModelLoader.Load(_world, path, powerOfTwo: powerOfTwo)!;
        var animated = (Model)ModelLoader.LoadAnimated(_world, path, powerOfTwo: powerOfTwo)!;
        // a top-level mesh belongs to the unnamed root
        foreach (var tex in new[] { collapsed.Surfaces[0].BrushState.GetTexture(0)!, animated.Surfaces[0].BrushState.GetTexture(0)! })
            Assert.Equal((width, height), (tex.Width, tex.Height));
        var loaded = _world.Textures.Load(Path.Combine(_temp, "wide.bmp"), _world.Textures.Filter("wide.bmp", 0), powerOfTwo);
        Assert.Equal((width, height), (loaded.Width, loaded.Height));
    }

    // ---------------------------------------------------------------- Review Focus 1: broken and hostile files

    [Theory]
    [InlineData("4; 0,1,2,7;")]                    // a face index beyond the vertices
    [InlineData("3; 0,1,-1;")]                     // a negative one (DWORD 4294967295)
    public void A_face_naming_a_vertex_that_does_not_exist_fails_the_load(string face)
    {
        using var failures = new LoaderFailures();
        var text = $"xof 0302txt 0032\nFrame F {{ Mesh M {{ 3; 0.0;0.0;0.0;, 1.0;0.0;0.0;, 0.0;1.0;0.0;; 1; {face}; }} }}\n";
        Assert.Null(ModelLoader.Load(_world, Write("bad.x", text)));
        Assert.Null(ModelLoader.LoadAnimated(_world, Write("bad.x", text)));
        Assert.Empty(_world.Entities);
        failures.AssertNone();
    }

    [Theory]
    [InlineData("MeshMaterialList { 1; 1; 1;; Material { 1.0;1.0;1.0;1.0;; 0.0; 0.0;0.0;0.0;; 0.0;0.0;0.0;; } }")]   // index beyond the list
    [InlineData("MeshMaterialList { 0; 1; 0;; }")]                                                                  // index into no material...
    [InlineData("MeshMaterialList { 1; 3; 0, 0, 0;; Material { 1.0;1.0;1.0;1.0;; 0.0; 0.0;0.0;0.0;; 0.0;0.0;0.0;; } }")] // more indexes than faces
    [InlineData("MeshVertexColors { 3; 0; 1.0;1.0;1.0;1.0;;, 1; 1.0;1.0;1.0;1.0;;, 9; 1.0;1.0;1.0;1.0;;; }")]       // a colour for a vertex that does not exist
    public void A_mesh_whose_lists_point_out_of_range_fails_the_load_or_loads_as_loader_x_does(string child)
    {
        using var failures = new LoaderFailures();
        var text = $"xof 0302txt 0032\nMesh M {{ 3; 0.0;0.0;0.0;, 1.0;0.0;0.0;, 0.0;1.0;0.0;; 1; 3; 0,1,2;; {child} }}\n";
        var m = ModelLoader.Load(_world, Write("bad.x", text));
        if (child.Contains("{ 0; 1; 0;; }", StringComparison.Ordinal))
        {
            // ...is fine: with no material loader_x.cpp adds a default brush, index 0 names it
            Assert.NotNull(m);
            Assert.Equal(Vector3.One, m!.Surfaces[0].BrushState.Rgb);
            return;
        }
        Assert.Null(m);
        Assert.Empty(_world.Entities);
        failures.AssertNone();
    }

    [Fact]
    public void Every_truncation_of_a_model_gives_a_model_or_null_quickly()
    {
        using var failures = new LoaderFailures();
        var full = File.ReadAllBytes(CopyOracleFile("synth.x"));
        var watch = Stopwatch.StartNew();
        for (var n = 0; n < full.Length; n++)
        {
            var path = Path.Combine(_temp, "cut.x");
            File.WriteAllBytes(path, full[..n]);
            ModelLoader.Load(_world, path)?.Free();
            ModelLoader.LoadAnimated(_world, path)?.Free();
        }
        Assert.Empty(_world.Entities);
        Assert.True(watch.ElapsedMilliseconds < 20_000, $"{watch.ElapsedMilliseconds} ms");
        failures.AssertNone();
    }

    [Fact]
    public void Random_damage_never_throws()
    {
        using var failures = new LoaderFailures();
        var full = File.ReadAllBytes(CopyOracleFile("synth.x"));
        var random = new Random(4321);
        for (var i = 0; i < 300; i++)
        {
            var data = (byte[])full.Clone();
            for (var k = 0; k < 3; k++)
                data[16 + random.Next(data.Length - 16)] = (byte)random.Next(32, 127);
            var path = Path.Combine(_temp, "damaged.x");
            File.WriteAllBytes(path, data);
            ModelLoader.Load(_world, path)?.Free();
            ModelLoader.LoadAnimated(_world, path)?.Free();
        }
        Assert.Empty(_world.Entities);
        failures.AssertNone();
    }

    static string OneTriangle(int k, string normals = "") => string.Create(System.Globalization.CultureInfo.InvariantCulture,
        $"Mesh {{ 3; {k}.0;0.0;0.0;, {k}.5;0.0;0.0;, {k}.0;1.0;0.0;; 1; 3; 0,1,2;; {normals} }}\n");

    const string GivenNormals = "MeshNormals { 3; 1.0;0.0;0.0;, 1.0;0.0;0.0;, 1.0;0.0;0.0;; 1; 3; 0,1,2;; }";

    [Fact]
    public void Many_meshes_without_normals_in_one_frame_load_quickly()
    {
        // Normals are computed over the whole model once, after its last mesh without normals: computed after every
        // such mesh (as loader_x.cpp does, with the same result) 20,000 one-triangle meshes took minutes.
        using var failures = new LoaderFailures();
        var text = new StringBuilder("xof 0302txt 0032\n");
        for (var k = 0; k < 20_000; k++) text.Append(OneTriangle(k));
        text.Append("Frame F {\n");
        for (var k = 0; k < 20_000; k++) text.Append(OneTriangle(k));
        text.Append("}\n");
        var path = Write("many.x", text.ToString());
        var watch = Stopwatch.StartNew();
        var m = ModelLoader.Load(_world, path)!;
        Assert.True(watch.ElapsedMilliseconds < 20_000, $"{watch.ElapsedMilliseconds} ms");
        Assert.Equal(40_000, m.Surfaces.Sum(s => s.TriangleCount));
        Assert.Equal(new Vector3(0, 0, 1), m.Surfaces[0].GetNormal(0));
        Assert.Equal(new Vector3(0, 0, 1), m.Surfaces[0].GetNormal(m.Surfaces[0].VertexCount - 1));
        failures.AssertNone();
    }

    [Fact]
    public void Normals_are_computed_over_what_the_frame_holds_at_its_last_mesh_without_normals()
    {
        // loader_x.cpp calls updateNormals on the model after each mesh without normals: given normals of meshes read
        // before the last such mesh are replaced, those of meshes read after it are kept.
        var computed = new Vector3(0, 0, 1);
        var given = new Vector3(1, 0, 0);
        var m = ModelLoader.Load(_world, Write("n.x", "xof 0302txt 0032\nFrame F {\n" + OneTriangle(0, GivenNormals) + OneTriangle(1)
            + OneTriangle(2) + OneTriangle(3, GivenNormals) + "}\n" + OneTriangle(4, GivenNormals) + OneTriangle(5, GivenNormals)))!;
        var s = Assert.Single(m.Surfaces);
        // LoadMesh collapses children first: the frame's four triangles, then the root's two
        Assert.Equal([computed, computed, computed, given, given, given],
            Enumerable.Range(0, 6).Select(t => s.GetNormal(3 * t)));
    }

    [Fact]
    public void A_texture_named_by_many_meshes_is_decoded_once_for_the_read()
    {
        // A material list naming a textured material no face uses: the brush made for it is freed with the mesh, and
        // with it the last reference to the texture's frames, so the next mesh would decode the file again. The read
        // keeps one reference per texture until it ends; a file that cannot be decoded is tried once.
        File.WriteAllBytes(Path.Combine(_temp, "big.bmp"), Bmp(64, 64));
        File.WriteAllBytes(Path.Combine(_temp, "bad.bmp"), [1, 2, 3]);
        var context = new ModelReadContext(_world, Path.Combine(_temp, "m.x"), [], new BTransform(), LoadHints.None, null);
        var first = context.LoadTexture("big.bmp");
        Assert.Equal(1, first.FrameCount);
        first.Free();
        Assert.Equal(0, context.LoadTexture("bad.bmp").FrameCount);
        File.Delete(Path.Combine(_temp, "big.bmp"));
        File.WriteAllBytes(Path.Combine(_temp, "bad.bmp"), Bmp(4, 4));
        var second = context.LoadTexture("big.bmp");
        Assert.Equal(1, second.FrameCount);   // not read again
        second.Free();
        Assert.Equal(0, context.LoadTexture("bad.bmp").FrameCount);   // not tried again
        Assert.Equal(1, _world.Textures.ActiveCount);
        context.ReleaseTextures();
        Assert.Equal(0, _world.Textures.ActiveCount);
    }

    [Fact]
    public void A_load_leaves_no_texture_alive_beyond_what_the_model_uses()
    {
        File.WriteAllBytes(Path.Combine(_temp, "used.bmp"), Bmp(4, 4));
        File.WriteAllBytes(Path.Combine(_temp, "unused.bmp"), Bmp(4, 4));
        var text = "xof 0302txt 0032\nMaterial A { 1.0;0.0;0.0;1.0;; 0.0; 0.0;0.0;0.0;; 0.0;0.0;0.0;; TextureFilename { \"used.bmp\"; } }\n" +
                   "Material B { 1.0;0.0;0.0;1.0;; 0.0; 0.0;0.0;0.0;; 0.0;0.0;0.0;; TextureFilename { \"unused.bmp\"; } }\n" +
                   "Mesh M { 3; 0.0;0.0;0.0;, 1.0;0.0;0.0;, 0.0;1.0;0.0;; 1; 3; 0,1,2;; MeshMaterialList { 2; 1; 0;; {A} {B} } }\n";
        var m = ModelLoader.Load(_world, Write("t.x", text))!;
        Assert.Equal(1, _world.Textures.ActiveCount);
        m.Free();
        Assert.Equal(0, _world.Textures.ActiveCount);
        Assert.Null(ModelLoader.Load(_world, Write("broken.x", text.Replace("0,1,2", "0,1,9"))));
        Assert.Equal(0, _world.Textures.ActiveCount);
    }

    [Fact]
    public void A_texture_named_by_a_network_or_device_path_is_looked_for_only_beside_the_model()
    {
        // A name starting with two backslashes or slashes is not opened as written (a model could make the host
        // contact \\server\share); here the device form of a local path stands in for a network path.
        if (!OperatingSystem.IsWindows()) return;
        var other = Directory.CreateDirectory(Path.Combine(_temp, "other")).FullName;
        File.WriteAllBytes(Path.Combine(other, "far.bmp"), Bmp(4, 4));
        File.WriteAllBytes(Path.Combine(_temp, "near.bmp"), Bmp(4, 4));
        var context = new ModelReadContext(_world, Path.Combine(_temp, "m.x"), [], new BTransform(), LoadHints.None, null);
        try
        {
            var plain = context.LoadTexture(Path.Combine(other, "far.bmp"));
            Assert.Equal(1, plain.FrameCount);   // a full local path is used as written, as in Blitz3D
            Assert.True(File.Exists(@"\\?\" + Path.Combine(other, "far.bmp")));
            var device = context.LoadTexture(@"\\?\" + Path.Combine(other, "far.bmp"));
            Assert.Equal(0, device.FrameCount);
            var slashes = context.LoadTexture("//server/share/missing.bmp");
            Assert.Equal(0, slashes.FrameCount);
            Assert.Equal("//server/share/missing.bmp", slashes.Data.Name);   // kept as written, not resolved
            var beside = context.LoadTexture(@"\\server\share\near.bmp");
            Assert.Equal(1, beside.FrameCount);   // the file name alone, in the model's folder
            foreach (var t in new[] { plain, device, slashes, beside }) t.Free();
        }
        finally
        {
            context.ReleaseTextures();
        }
    }

    [Fact]
    public void A_huge_face_claim_is_refused_without_allocating_by_it()
    {
        using var failures = new LoaderFailures();
        var path = Write("huge.x", "xof 0302txt 0032\nMesh M { 3; 0.0;0.0;0.0;, 1.0;0.0;0.0;, 0.0;1.0;0.0;; 1; 2147483647; 0,1,2;; }\n");
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Null(ModelLoader.Load(_world, path));
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 4 << 20);
        failures.AssertNone();
    }
}

file static class EntityTreeExtensions
{
    public static IEnumerable<Entity> SelfAndDescendantsForTest(this Entity e) =>
        new[] { e }.Concat(e.Children.SelectMany(c => c.SelfAndDescendantsForTest()));
}
