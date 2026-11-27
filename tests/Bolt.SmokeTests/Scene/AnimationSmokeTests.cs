using System.Numerics;
using Bolt.Scene;
using Bolt.Scene.Loading;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// Animated meshes on the real GPU: a skinned <c>.b3d</c> strip bent by its bones (the generated <c>bend.b3d</c> of the
/// loader tests, linked into this project) and the <c>dragon.md2</c> of Blitz3D's samples morphing between frames
/// (skipped without the Blitz3D corpus). Pictures are checked against this project's baselines, never against Blitz3D.
/// Opens a window on screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class AnimationSmokeTests(GpuFixture fixture)
{
    private const int Width = 160, Height = 120;

    private static readonly Color Red = new(255, 0, 0), Green = new(0, 255, 0);

    private static string Bend => Path.Combine(AppContext.BaseDirectory, "Scene", "Models", "bend.b3d");

    private Color[] Render(World w)
    {
        using var rt = RenderTarget.Create(Width, Height, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        w.Render(f);
        var pixels = new Color[Width * Height];
        f.ReadPixels(0, 0, Width, Height, pixels);
        return pixels;
    }

    private static Color At(Color[] pixels, CameraEntity cam, Vector3 point)
    {
        var p = cam.Project(point) ?? throw new InvalidOperationException($"{point} is not in view");
        return pixels[(int)p.Y * Width + (int)p.X];
    }

    private static bool IsRed(Color c) => c.R > 200 && c.G < 60 && c.B < 60;

    private static bool IsGreen(Color c) => c.G > 200 && c.R < 60 && c.B < 60;

    private static bool IsBlack(Color c) => c.R < 20 && c.G < 20 && c.B < 20;

    // ------------------------------------------------------------------ bones

    /// <summary>The 1x4 strip stands from (0,0) to (1,4); at frame 10 bone0 has turned it and bone1 (bound at y 2)
    /// has folded its upper half, so its tip (rows 3-4, on bone1 alone) is drawn where bone1 carries it, and the place
    /// it stood in the bind pose is empty. A copy beside it, never animated, keeps standing straight; its own
    /// animation moves only its own strip.</summary>
    [Theory]
    [InlineData(LightingMode.PerVertex)]
    [InlineData(LightingMode.PerPixel)]
    public void A_skinned_strip_bends_on_screen_and_a_copy_bends_on_its_own(LightingMode mode) => GpuThread.Run(() =>
    {
        using var w = new World { Lighting = mode };
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.SetPosition(1.5f, 2, -9);
        var strip = (Model)ModelLoader.LoadAnimated(w, Bend)!;
        strip.Color = Red;
        strip.Effects = MaterialEffects.FullBright | MaterialEffects.TwoSided;
        var copy = strip.Copy();
        copy.SetPosition(2.5f, 0, 0);
        copy.Color = Green;
        var bone1 = strip.FindByName("bone1")!;
        var copyBone1 = copy.FindByName("bone1")!;

        strip.SetAnimTime(0);
        var bind = Render(w);
        Assert.True(IsRed(At(bind, cam, new Vector3(0.5f, 3.8f, 0))), "the strip's tip stands up in the bind pose");
        Assert.True(IsGreen(At(bind, cam, new Vector3(3, 3.8f, 0))), "the copy's tip stands up too");

        strip.SetAnimTime(10);
        var bent = Render(w);
        var tip = Entity.TFormPoint(new Vector3(0.5f, 1.8f, 0), bone1, null);   // bind (0.5, 3.8) on bone1, bound at y 2
        Assert.True(IsRed(At(bent, cam, tip)), $"the bent tip is drawn at {tip}");
        Assert.True(IsBlack(At(bent, cam, new Vector3(0.5f, 3.8f, 0))), "the bind-pose tip place is empty");
        Assert.True(IsGreen(At(bent, cam, new Vector3(3, 3.8f, 0))), "the copy has not moved");
        PictureBaseline.Check($"skin-bend-{(mode == LightingMode.PerVertex ? "per-vertex" : "per-pixel")}", bent, Width, Height);

        strip.SetAnimTime(0);
        copy.SetAnimTime(10);
        var copyBent = Render(w);
        var copyTip = Entity.TFormPoint(new Vector3(0.5f, 1.8f, 0), copyBone1, null);
        Assert.True(IsGreen(At(copyBent, cam, copyTip)), $"the copy's bent tip is drawn at {copyTip}");
        Assert.True(IsRed(At(copyBent, cam, new Vector3(0.5f, 3.8f, 0))), "the original stands up again");
    });

    // ------------------------------------------------------------------ MD2

    private static string? Corpus(params string[] parts) => MakFile(["dragon", "model", .. parts]);

    /// <summary>A file of the corpus's <c>_release/samples/mak</c> folder, or null when it is not there.</summary>
    private static string? MakFile(params string[] parts)
    {
        var env = Environment.GetEnvironmentVariable("BOLT_CORPUS_DIR");
        var root = !string.IsNullOrWhiteSpace(env)
            ? env
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Bolt", "corpus",
                "6beb288cb5962393684a59a4a44ac11524894939");
        var path = Path.Combine([root, "_release", "samples", "mak", .. parts]);
        return File.Exists(path) ? path : null;
    }

    public sealed class DragonFactAttribute : FactAttribute
    {
        public DragonFactAttribute()
        {
            if (Corpus("dragon.md2") is null || Corpus("dragon.bmp") is null)
                Skip = "dragon.md2 is not in the Blitz3D corpus (BOLT_CORPUS_DIR or %LOCALAPPDATA%/Bolt/corpus)";
        }
    }

    /// <summary>The dragon of samples/mak/dragon with its skin, turned as that sample turns it, lit by one light from
    /// above the camera, seen from <paramref name="distance"/> in front.</summary>
    private static (World World, Md2Model Dragon, WorldTexture Skin) DragonScene(float distance = 80)
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.SetPosition(0, 25, -distance);
        var light = w.CreateLight();
        light.Turn(30, 20, 0);
        var skin = WorldTexture.Load(Corpus("dragon.bmp")!, TextureFlags.Color);
        var dragon = w.LoadMd2(Corpus("dragon.md2")!)!;
        dragon.SetTexture(skin);
        dragon.SetPosition(0, 25, 0);
        dragon.Turn(0, 150, 0);
        return (w, dragon, skin);
    }

    private static int Differing(Color[] a, Color[] b) =>
        a.Zip(b).Count(p => Math.Abs(p.First.R - p.Second.R) > 8 || Math.Abs(p.First.G - p.Second.G) > 8 || Math.Abs(p.First.B - p.Second.B) > 8);

    /// <summary>Frame 0 as loaded; 10.5 halfway between frames 10 and 11 (loop at speed 10.5, one update); 40 with
    /// speed 0 (startMD2Anim draws the first frame alone). The three pictures differ from one another.</summary>
    [DragonFact]
    public void The_dragon_morphs_between_frames() => GpuThread.Run(() =>
    {
        var (w, dragon, skin) = DragonScene();
        using var _w = w;
        Assert.Equal(200, dragon.Md2AnimLength);
        var frame0 = Render(w);
        Assert.True(frame0.Count(c => !IsBlack(c)) > 1500, "the dragon covers part of the picture");
        PictureBaseline.Check("md2-dragon-0", frame0, Width, Height);

        dragon.AnimateMd2(1, 10.5f, 0, 199);
        w.Update(1);
        Assert.Equal(10.5f, dragon.Md2AnimTime);
        var frame105 = Render(w);
        PictureBaseline.Check("md2-dragon-10.5", frame105, Width, Height);

        dragon.AnimateMd2(1, 0, 40, 199);
        var frame40 = Render(w);
        PictureBaseline.Check("md2-dragon-40", frame40, Width, Height);

        Assert.True(Differing(frame0, frame105) > 50, "frame 10.5 differs from frame 0");
        Assert.True(Differing(frame105, frame40) > 50, "frame 10.5 differs from frame 40");
        skin.Free();
    });

    /// <summary>A copy shares the frames (and the engine mesh) but has its own clock: drawn in one render with the
    /// original at frame 40, it is still at frame 0, each where it would be drawn alone.</summary>
    [DragonFact]
    public void A_copy_of_the_dragon_animates_on_its_own() => GpuThread.Run(() =>
    {
        var (w, dragon, skin) = DragonScene(distance: 220);
        using var _w = w;
        dragon.SetPosition(-100, 25, 0);
        var copy = dragon.Copy();
        copy.SetPosition(100, 25, 0);
        dragon.AnimateMd2(1, 0, 40, 199);

        copy.Hidden = true;
        var left = Render(w);
        copy.Hidden = false;
        dragon.Hidden = true;
        var right = Render(w);
        dragon.Hidden = false;
        var both = Render(w);

        // the background is exactly black; anything else is a dragon
        var expected = left.Zip(right).Select(p => p.First is { R: 0, G: 0, B: 0 } ? p.Second : p.First).ToArray();
        Assert.Equal(0, Differing(expected, both));

        // the copy really was at frame 0: at frame 40 it looks otherwise
        Assert.False(copy.Md2Animating);
        Assert.Equal(0, copy.Md2AnimTime);
        copy.AnimateMd2(1, 0, 40, 199);
        dragon.Hidden = true;
        var right40 = Render(w);
        Assert.True(Differing(right, right40) > 50, "the copy drawn at frame 40 differs from its frame 0");
        skin.Free();
    });

    /// <summary>The union of two pictures drawn alone, the background being exactly black.</summary>
    private static Color[] Union(Color[] a, Color[] b) =>
        a.Zip(b).Select(p => p.First is { R: 0, G: 0, B: 0 } ? p.Second : p.First).ToArray();

    /// <summary>Two dragons between the same two frames (10 and 11, so the shared mesh is filled once) at different
    /// blends, 0.25 and 0.75, in one render: each blend is the draw's own.</summary>
    [DragonFact]
    public void Two_copies_on_the_same_frames_draw_with_their_own_blend() => GpuThread.Run(() =>
    {
        var (w, dragon, skin) = DragonScene(distance: 220);
        using var _w = w;
        dragon.SetPosition(-100, 25, 0);
        var copy = dragon.Copy();
        copy.SetPosition(100, 25, 0);
        dragon.AnimateMd2(1, 10.25f, 0, 199);
        copy.AnimateMd2(1, 10.75f, 0, 199);
        w.Update(1);
        Assert.Equal((10, 11, 0.25f), dragon.DrawnFrames);
        Assert.Equal((10, 11, 0.75f), copy.DrawnFrames);

        copy.Hidden = true;
        var left = Render(w);
        copy.Hidden = false;
        dragon.Hidden = true;
        var right = Render(w);
        dragon.Hidden = false;
        var both = Render(w);
        Assert.Equal(0, Differing(Union(left, right), both));

        // the copy's blend shows: at frames 10 and 11 with blend 0.25 it looks otherwise
        copy.AnimateMd2(1, 10.25f, 0, 199);
        w.Update(1);
        Assert.Equal((10, 11, 0.25f), copy.DrawnFrames);
        dragon.Hidden = true;
        var rightLater = Render(w);
        Assert.True(Differing(right, rightLater) > 20, "a different blend draws a different pose");
        skin.Free();
    });

    /// <summary>A transition from frame 0 to frame 40 over 4 updates: drawn at its start it is the frame-0 pose exactly
    /// (the kept pose at blend 0); half way it is neither frame 0 nor frame 40; once it ends the model plays from 40.</summary>
    [DragonFact]
    public void A_transition_is_drawn_from_the_kept_pose_to_the_new_frame() => GpuThread.Run(() =>
    {
        var (w, dragon, skin) = DragonScene();
        using var _w = w;
        var frame0 = Render(w);
        dragon.AnimateMd2(1, 0, 40, 199);
        var frame40 = Render(w);
        dragon.AnimateMd2(1, 0, 0, 199);   // back to frame 0
        dragon.AnimateMd2(1, 1, 40, 46, 4);
        Assert.True(dragon.InTransition);
        Assert.Equal(0, Differing(frame0, Render(w)));
        w.Update(1);
        w.Update(1);   // blend 0.5
        var half = Render(w);
        Assert.True(Differing(half, frame0) > 50, "half way is not frame 0");
        Assert.True(Differing(half, frame40) > 50, "half way is not frame 40");
        w.Update(1);
        w.Update(1);   // the blend ends and the time moves on to 41
        Assert.False(dragon.InTransition);
        Assert.Equal(41, dragon.Md2AnimTime);
        skin.Free();
    });

    /// <summary>A bent strip standing on a mirror (MirrorScale 1): the reflection shows the same pose, its bent tip
    /// mirrored through y = 0, and nothing where the bind-pose tip would be reflected.</summary>
    [Fact]
    public void A_mirror_reflects_a_skinned_model_in_its_pose() => GpuThread.Run(() =>
    {
        using var w = new World { MirrorScale = 1 };
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.SetPosition(0.5f, 0.5f, -12);
        w.CreateMirror();
        var strip = (Model)ModelLoader.LoadAnimated(w, Bend)!;
        strip.Color = Red;
        strip.Effects = MaterialEffects.FullBright | MaterialEffects.TwoSided;
        strip.SetPosition(0, 1, 0);
        strip.SetAnimTime(10);
        var pixels = Render(w);
        var tip = Entity.TFormPoint(new Vector3(0.5f, 1.8f, 0), strip.FindByName("bone1")!, null);
        Assert.True(IsRed(At(pixels, cam, tip)), $"the bent tip at {tip}");
        var mirrored = tip with { Y = -tip.Y };
        Assert.True(IsRed(At(pixels, cam, mirrored)), $"the reflected bent tip at {mirrored}");
        Assert.False(IsRed(At(pixels, cam, new Vector3(0.5f, -4.8f, 0))), "no reflection of the bind-pose tip");
    });

    /// <summary>RenderCubeMap draws skinned and MD2 models in their current pose: the face looking at each changes
    /// when its pose changes.</summary>
    [DragonFact]
    public void A_cube_map_shows_animated_models_in_their_pose() => GpuThread.Run(() =>
    {
        var (w, dragon, skin) = DragonScene();
        using var _w = w;
        var strip = (Model)ModelLoader.LoadAnimated(w, Bend)!;
        strip.Color = Red;
        strip.Effects = MaterialEffects.FullBright | MaterialEffects.TwoSided;
        strip.SetPosition(-0.5f, 23, -45);   // just behind the cube map's centre
        var cube = WorldTexture.Create(64, 64, TextureFlags.Color | TextureFlags.CubeMap);
        var at = new Vector3(0, 25, -40);   // between the camera and the dragon: the dragon is in the Forward face
        Color[] Faces(CubeFace face)
        {
            using var rt = RenderTarget.Create(Width, Height, depth: true);
            using var f = fixture.Window.BeginFrame(Color.Black);
            f.SetTarget(rt);
            w.RenderCubeMap(f, cube, at);
            return cube.GetFacePixels(0, face);
        }
        var dragon0 = Faces(CubeFace.Forward);
        var strip0 = Faces(CubeFace.Backward);
        Assert.True(dragon0.Count(c => !IsBlack(c)) > 50, "the dragon is in the Forward face");
        Assert.True(strip0.Count(IsRed) > 20, "the strip is in the Backward face");
        dragon.AnimateMd2(1, 0, 40, 199);
        strip.SetAnimTime(10);
        Assert.True(Differing(dragon0, Faces(CubeFace.Forward)) > 20, "the dragon's new pose shows");
        Assert.True(Differing(strip0, Faces(CubeFace.Backward)) > 20, "the strip's new pose shows");
        cube.Free();
        skin.Free();
    });

    /// <summary>A skinned surface cleared and refilled while its skinned engine mesh exists: the mesh is made again
    /// from the new vertices, which have no bones and so follow the model (surface.cpp's new vertices), not the bones
    /// loaded for the vertices that had those indices. The bent strip's surface becomes one quad where the tip stood
    /// in the bind pose: it is drawn there, and nothing where bone1 carried the old tip.</summary>
    [Fact]
    public void A_skinned_surface_cleared_and_refilled_is_drawn_from_its_new_vertices() => GpuThread.Run(() =>
    {
        using var w = new World();
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.SetPosition(1.5f, 2, -9);
        var strip = (Model)ModelLoader.LoadAnimated(w, Bend)!;
        strip.Color = Red;
        strip.Effects = MaterialEffects.FullBright | MaterialEffects.TwoSided;
        strip.SetAnimTime(10);
        var bentTip = Entity.TFormPoint(new Vector3(0.5f, 1.8f, 0), strip.FindByName("bone1")!, null);
        var bindTip = Entity.TFormPoint(new Vector3(0.5f, 3.5f, 0), strip, null);
        var bent = Render(w);
        Assert.True(IsRed(At(bent, cam, bentTip)), $"the bent tip is drawn at {bentTip}");
        Assert.True(IsBlack(At(bent, cam, bindTip)), $"nothing at {bindTip} while bent");
        var surface = Assert.Single(strip.Surfaces);
        var before = surface.GpuSkin;
        Assert.NotNull(before?.Mesh);

        surface.Clear();
        surface.AddVertex(0, 3, 0);
        surface.AddVertex(1, 3, 0);
        surface.AddVertex(1, 4, 0);
        surface.AddVertex(0, 4, 0);
        surface.AddTriangle(0, 2, 1);
        surface.AddTriangle(0, 3, 2);
        var refilled = Render(w);
        Assert.True(IsRed(At(refilled, cam, bindTip)), $"the new quad is drawn with the model at {bindTip}");
        Assert.True(IsBlack(At(refilled, cam, bentTip)), $"the old tip at {bentTip} is gone");
        Assert.Equal(Width * Height - refilled.Count(IsBlack), refilled.Count(IsRed));
        var after = surface.GpuSkin;
        Assert.NotSame(before, after);
        Assert.NotNull(after?.Mesh);   // still drawn through a skinned mesh
        Assert.Equal(2, after!.Triangles);
        Assert.Equal(1, after.Bones);   // every vertex on bone 0, the model
        Assert.True(before!.Mesh!.IsDisposed, "the mesh of the old vertices is disposed");

        // and it goes on following the model, not the bones
        strip.SetAnimTime(0);
        Assert.True(IsRed(At(Render(w), cam, Entity.TFormPoint(new Vector3(0.5f, 3.5f, 0), strip, null))), "drawn in the bind pose too");
    });

    /// <summary>A vertex named in the chunk of bone 200 with weight 0 (a skin of 210 bones) and in bone 5's with weight
    /// 1 is drawn skinned by bone 5, with no exception from the mesh layer's 128-bone check.</summary>
    [Fact]
    public void A_zero_weight_bone_above_127_draws_without_an_exception() => GpuThread.Run(() =>
    {
        using var w = new World();
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.SetPosition(0, 0, -5);
        var cube = w.CreateCube();
        cube.Color = Red;
        cube.Effects = MaterialEffects.FullBright;
        var surfaces = cube.Surfaces
            .Select(s => Enumerable.Repeat(new LoadedVertexBones(5, 200, 255, 255, 1, 0, 0, 0), s.VertexCount).ToArray())
            .ToList();
        var bones = new List<Entity> { cube };
        for (var i = 1; i < 210; i++) bones.Add(cube);
        LoadedSkin.Attach(cube, new LoadedSkin(bones, Enumerable.Repeat(Bolt.Scene.Geom.BTransform.Identity, 210).ToList(), surfaces));
        var pixels = Render(w);
        Assert.True(IsRed(pixels[60 * Width + 80]), "the cube is drawn");
        Assert.NotNull(cube.Surfaces[0].GpuSkin?.Mesh);   // skinned, not drawn unskinned
    });

    // ------------------------------------------------------------------ an animated .x

    public sealed class RobotFactAttribute : FactAttribute
    {
        public RobotFactAttribute()
        {
            if (MakFile("anim", "makbot", "mak_robotic.x") is null)
                Skip = "mak_robotic.x is not in the Blitz3D corpus (BOLT_CORPUS_DIR or %LOCALAPPDATA%/Bolt/corpus)";
        }
    }

    /// <summary>The robot of samples/mak/anim (<c>mak_robotic.x</c>, a hierarchy of 58 frames animated by keys, with its
    /// three textures), loaded with its animation, placed as that sample places it, lit as that sample lights it, at
    /// frames 0, 100 and 250 by SetAnimTime. The model is read from the corpus folder (loading only reads files). The
    /// three pictures differ from one another.</summary>
    [RobotFact]
    public void The_x_robot_at_fixed_frames_looks_as_recorded() => GpuThread.Run(() =>
    {
        using var w = new World();
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.SetPosition(0, 0, -50);
        var light = w.CreateLight();
        light.Turn(45, 45, 0);
        var robot = ModelLoader.LoadAnimated(w, MakFile("anim", "makbot", "mak_robotic.x")!, powerOfTwo: true)!;
        robot.SetPosition(0, -15, 0);
        Assert.Equal(415, robot.AnimLength);
        var pictures = new List<Color[]>();
        foreach (var frame in new[] { 0, 100, 250 })
        {
            robot.SetAnimTime(frame);
            var pixels = Render(w);
            Assert.True(pixels.Count(c => !IsBlack(c)) > 800, $"the robot covers part of the picture at frame {frame}");
            PictureBaseline.Check($"x-robot-{frame}", pixels, Width, Height);
            pictures.Add(pixels);
        }
        Assert.True(Differing(pictures[0], pictures[1]) > 50, "frame 100 differs from frame 0");
        Assert.True(Differing(pictures[1], pictures[2]) > 50, "frame 250 differs from frame 100");
    });
}
