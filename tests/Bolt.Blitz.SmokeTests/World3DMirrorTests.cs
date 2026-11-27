using Bolt.Blitz.Oracle;

namespace Bolt.Blitz.SmokeTests;

/// <summary>CreateMirror (bbblitz3d.cpp <c>bbCreateMirror</c>: debugParent, then a new Mirror under the parent): what a
/// program reads back (EntityClass of a mirror, of its copies and of a mirror under a parent; GetParent; CountChildren),
/// confirmed on Blitz3D 1.98 (BOLT_ORACLE=1 runs the program on it live). The error texts are Blitz3D's debug-mode ones,
/// always on in Bolt (the oracle runs the release build). Pictures of mirrors are in Bolt.SmokeTests' MirrorSmokeTests.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DMirrorTests
{
    static void Check(string expected, string source)
    {
        expected = expected.Replace("\r", "").TrimEnd('\n');
        Assert.Equal(expected, GraphicsRun.Run(source).Output.ReplaceLineEndings("\n").TrimEnd('\n'));
        if (Environment.GetEnvironmentVariable("BOLT_ORACLE") == "1")
        {
            Assert.True(Blitz3DOracle.IsAvailable, "BOLT_ORACLE=1 but real Blitz3D was not found.");
            Assert.Equal(expected, Blitz3DOracle.Run(source, drawText: true).ReplaceLineEndings("\n").TrimEnd('\n'));
        }
    }

    /// <summary>A mirror is a "Mirror", and so are its copies (mirror.h <c>clone</c>); it takes a parent and can be one.</summary>
    [Fact]
    public void EntityClass_of_mirrors_and_their_copies()
    {
        Check("""
            Mirror Mirror Mirror
            1 Mirror 1
            1 0 Mirror
            """, """
            Graphics3D 320,240,0,2
            m=CreateMirror() : c=CopyEntity(m) : cc=CopyEntity(c)
            Print EntityClass(m)+" "+EntityClass(c)+" "+EntityClass(cc)
            p=CreatePivot() : mp=CreateMirror(p)
            Print (GetParent(mp)=p)+" "+EntityClass(mp)+" "+CountChildren(p)
            s=CreateSphere(8,m) : Print (GetParent(s)=m)+" "+CountChildren(c)+" "+EntityClass(CopyEntity(mp,p))
            End
            """);
    }

    /// <summary>bbCreateMirror's debugParent; a mirror is neither a mesh nor a model (an Object in Blitz3D).</summary>
    [Theory]
    [InlineData("Graphics 160,120,0,2 : m=CreateMirror()", "3D Graphics mode not set")]
    [InlineData("Graphics3D 160,120,0,2 : m=CreateMirror(999)", "Parent entity does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : p=CreatePivot() : FreeEntity p : m=CreateMirror(p)", "Parent entity does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : Print CountSurfaces(CreateMirror())", "Entity is not a mesh")]
    [InlineData("Graphics3D 160,120,0,2 : s=CreateSurface(CreateMirror())", "Entity is not a mesh")]
    [InlineData("Graphics3D 160,120,0,2 : FlipMesh CreateMirror()", "Entity is not a mesh")]
    [InlineData("Graphics3D 160,120,0,2 : EntityColor CreateMirror(),255,0,0", "Entity is not a model")]
    public void Bad_mirror_arguments_are_errors(string source, string message) =>
        Assert.Equal(message, GraphicsRun.Fails(source).BlitzMessage);
}
