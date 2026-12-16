using System.Runtime.CompilerServices;
using Bolt.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The Milestone 5 commands together in Blitz programs (task I1): the combination scenes
/// <c>EffectScenes/combo-forest.bb</c> and <c>combo-water.bb</c> (whose pictures are baselines of
/// <see cref="World3DEffectSceneTests"/>) each show every one of their parts, and two split-screen cameras with
/// different camera effects draw each half as that camera alone would. Every check compares two runs of a program that
/// differ in one line. Bolt-only: Blitz3D has none of these commands.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DCombinationTests
{
    static string Folder([CallerFilePath] string thisFile = "") => Path.Combine(RepositoryFolders.SourceFolder(thisFile), "EffectScenes");

    static string Scene(string name) => File.ReadAllText(Path.Combine(Folder(), name + ".bb"));

    /// <summary>The display as the program ends (320 x 240).</summary>
    static Color[] Picture(string source)
    {
        var (host, output) = GraphicsRun.RunWith(source, o => o.WorkingDirectory = Folder(), h => h.CaptureDisplayAtEnd = true);
        Assert.Equal("", output);
        Assert.True(host.EndedByEnd, "the program did not end by End");
        var (width, height, pixels) = host.DisplayAtEnd!.Value;
        Assert.Equal((Width, Height), (width, height));
        return pixels;
    }

    const int Width = 320, Height = 240;

    /// <summary><paramref name="source"/> with <paramref name="line"/> (which it must have) replaced.</summary>
    static string Without(string source, string line, string by = "")
    {
        Assert.Contains(line, source);
        return source.Replace(line, by);
    }

    /// <summary>How many pixels in columns <paramref name="x0"/> to <paramref name="x1"/> (exclusive) differ by more
    /// than <paramref name="tolerance"/> in a channel.</summary>
    static int Differing(Color[] a, Color[] b, int x0 = 0, int x1 = Width, int tolerance = 4)
    {
        var n = 0;
        for (var y = 0; y < Height; y++)
            for (var x = x0; x < x1; x++)
            {
                Color p = a[y * Width + x], q = b[y * Width + x];
                if (Math.Abs(p.R - q.R) > tolerance || Math.Abs(p.G - q.G) > tolerance || Math.Abs(p.B - q.B) > tolerance) n++;
            }
        return n;
    }

    /// <summary>combo-forest.bb: the 300 instances draw what 300 plain copies (CopyEntity) draw, shadows included; the
    /// shadows and the god rays each change the picture.</summary>
    [Fact]
    public void The_forest_shows_its_instances_shadows_and_god_rays()
    {
        var source = Scene("combo-forest");
        var forest = Picture(source);
        var copies = Picture(Without(source, "t=CopyEntityInstance(trunk)", "t=CopyEntity(trunk)"));
        Assert.Equal(0, Differing(forest, copies));
        var unshadowed = Differing(forest, Picture(Without(source, "LightShadows sun,1")));
        Assert.True(unshadowed > 5000, $"the shadows changed {unshadowed} pixels");
        var noRays = Differing(forest, Picture(Without(source, "AddCameraEffect cam,rays")));
        Assert.True(noRays > 20000, $"the god rays changed {noRays} pixels");
    }

    /// <summary>combo-water.bb: each of three of the water's parts (what is behind it, the reflection and the ripples)
    /// changes the picture; the fourth, the fresnel, is <see cref="The_waters_reflection_is_faint_near_and_strong_far"/>.</summary>
    [Theory]
    [InlineData("EntityTexture water,st,0,0", 20000)]
    [InlineData("EntityTexture water,refl,0,1", 20000)]
    [InlineData("EntityTexture water,ripples,0,2", 3000)]
    public void The_water_shows_each_of_its_parts(string line, int atLeast)
    {
        var source = Scene("combo-water");
        var differ = Differing(Picture(source), Picture(Without(source, line)));
        Assert.True(differ >= atLeast, $"without \"{line}\" {differ} pixels changed");
    }

    /// <summary>combo-water.bb's fresnel (<c>TextureFresnel refl,0.15,2</c>): of what the full-strength reflection adds
    /// over the water without it, the fresnel takes away most in a band near the bottom of the picture (looking steeply
    /// down at the water, strength about 0.2) and little in a band just below the horizon (grazing, about 0.8). A
    /// strength that did not follow the angle would take away the same share in both.</summary>
    [Fact]
    public void The_waters_reflection_is_faint_near_and_strong_far()
    {
        var source = Scene("combo-water");
        var withFresnel = Picture(source);
        var full = Picture(Without(source, "TextureFresnel refl,0.15,2"));
        var none = Picture(Without(source, "EntityTexture water,refl,0,1"));
        // the share of the reflection's change that the fresnel removes, over rows y0..y1 (exclusive)
        double Removed(int y0, int y1)
        {
            double removed = 0, added = 0;
            for (var y = y0; y < y1; y++)
                for (var x = 0; x < Width; x++)
                {
                    int i = y * Width + x;
                    int Diff(Color a, Color b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
                    removed += Diff(full[i], withFresnel[i]);
                    added += Diff(full[i], none[i]);
                }
            Assert.True(added > 20 * Width * (y1 - y0), $"rows {y0}..{y1}: the reflection changes too little ({added})");
            return removed / added;
        }
        var near = Removed(220, 240);
        var far = Removed(91, 101);
        Assert.True(near > 0.6 && far < 0.4, $"the fresnel removed {near:0.00} of the reflection near and {far:0.00} far");
    }

    /// <summary>Two cameras side by side, the left blurred and the right glowing, see the same scene: each half is what
    /// that camera draws when the other has no effect, and differs from what it draws without its own.</summary>
    [Fact]
    public void Two_split_screen_cameras_with_different_effects_do_not_leak_into_each_other()
    {
        const string Program = """
            Graphics3D 320,240,0,2
            left=CreateCamera()
            CameraViewport left,0,0,160,240
            PositionEntity left,0,1,-6
            CameraClsColor left,70,110,160
            right=CreateCamera()
            CameraViewport right,160,0,160,240
            PositionEntity right,0,1,-6
            CameraClsColor right,70,110,160
            light=CreateLight()
            RotateEntity light,45,30,0
            ground=CreatePlane()
            PositionEntity ground,0,-1.5,0
            EntityColor ground,90,140,60
            For i=0 To 3
                box=CreateCube()
                PositionEntity box,-1.8+i*1.2,-0.5+(i Mod 2)*0.6,i*0.4
                ScaleEntity box,0.4,0.4,0.4
                EntityColor box,255,255-i*40,200
                EntityFX box,1
            Next
            blur=CreateBlur()
            BlurRadius blur,6
            glow=CreateGlow()
            GlowThreshold glow,0.6
            GlowRadius glow,16
            AddCameraEffect left,blur
            AddCameraEffect right,glow
            RenderWorld
            End
            """;
        var both = Picture(Program);
        var leftOnly = Picture(Without(Program, "AddCameraEffect right,glow"));
        var rightOnly = Picture(Without(Program, "AddCameraEffect left,blur"));
        Assert.Equal(0, Differing(both, leftOnly, 0, 160, tolerance: 1));
        Assert.Equal(0, Differing(both, rightOnly, 160, 320, tolerance: 1));
        var blurred = Differing(both, rightOnly, 0, 160);
        var glowing = Differing(both, leftOnly, 160, 320);
        Assert.True(blurred > 500 && glowing > 500, $"the blur changed {blurred} pixels of the left half, the glow {glowing} of the right");
    }
}
