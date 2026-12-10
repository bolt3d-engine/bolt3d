using System.Numerics;
using System.Text.Json.Nodes;
using Bolt.Tests.Scene.Loading;

namespace Bolt.Blitz.SmokeTests;

/// <summary>
/// glTF files through the Blitz commands (LoadAnimMesh, LoadMesh, FindChild, CountChildren, Animate, AnimLength,
/// SetAnimTime), and the debug line a refused file gives. Bolt-only: real Blitz3D cannot load glTF. The program writes
/// nothing itself: the test writes the files with the loader tests' <see cref="GltfWriter"/>.
/// </summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DGltfTests : IDisposable
{
    readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    static readonly Vector3[] TrianglePositions = [new(0, 0, 0), new(1, 0, 0), new(0, 1, 0)];

    /// <summary>A triangle mesh with a material of its own colour, so that two of them make two surfaces.</summary>
    static int Triangle(GltfWriter w, float red)
    {
        var material = w.AddMaterial(new JsonObject
        {
            ["pbrMetallicRoughness"] = new JsonObject { ["baseColorFactor"] = new JsonArray(red, 0.5f, 0.5f, 1f) },
        });
        return w.AddMesh(new GltfWriter.Primitive(
            new Dictionary<string, int> { ["POSITION"] = w.AddAccessor<Vector3>(TrianglePositions, "VEC3", GltfWriter.Float) },
            w.AddAccessor<ushort>([0, 1, 2], "SCALAR", GltfWriter.UnsignedShort), material));
    }

    /// <summary>Two roots: "hip" (a triangle) &gt; "knee" &gt; "hat", and "lamp" (another triangle). Animation "walk": the
    /// knee turns over 1 s, linear; "wave": the hip at (0,0,0), (1,0,0) from 0.5 s, (2,0,0) at 2 s, step.</summary>
    static GltfWriter Walker()
    {
        var w = new GltfWriter();
        var hip = w.AddNode("hip", t: new Vector3(0.5f, 2, 0));
        var knee = w.AddNode("knee", hip, t: new Vector3(0, 1, 0));
        w.AddNode("hat", knee);
        var lamp = w.AddNode("lamp", t: new Vector3(3, 0, 0));
        w.SetMesh(hip, Triangle(w, 1));
        w.SetMesh(lamp, Triangle(w, 0));
        var quarter = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);
        w.AddAnimation("walk", new GltfWriter.Channel(knee, "rotation", [0, 1], [0, 0, 0, 1, quarter.X, quarter.Y, quarter.Z, quarter.W]));
        w.AddAnimation("wave", new GltfWriter.Channel(hip, "translation", [0, 0.5f, 2], [0, 0, 0, 1, 0, 0, 2, 0, 0], "STEP"));
        return w;
    }

    [Fact]
    public void A_gltf_tree_loads_animates_and_collapses_and_a_broken_file_gives_0_with_one_debug_line()
    {
        Walker().WriteGlb(_temp.Path, "walker");
        var whole = File.ReadAllBytes(Walker().WriteGlb(_temp.Path, "broken"));
        File.WriteAllBytes(_temp["broken.glb"], whole[..(whole.Length / 2)]);

        var log = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(log));
        string output;
        try
        {
            output = GraphicsRun.RunWith("""
                Graphics3D 320,240,0,2
                m=LoadAnimMesh("walker.glb")
                Print (m<>0)+" "+CountChildren(m)+" "+EntityName(FindChild(m,"knee"))
                Animate m,1,1,1
                Print AnimLength(m)
                SetAnimTime m,45,1
                Print EntityX(FindChild(m,"hip"))
                s=LoadMesh("walker.glb")
                Print (s<>0)+" "+CountSurfaces(s)
                Print LoadMesh("broken.glb")+" "+LoadMesh("broken.glb")
                """, o => o.WorkingDirectory = _temp.Path, null).Output;
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }

        // two roots; "wave" is 2 s at 60 frames a second; at 0.75 s the hip is at glTF's (1,0,0), mirrored in X
        Assert.Equal("1 2 knee\n120\n-1.0\n1 2\n0 0\n", output);
        var line = Assert.Single(log.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries));
        Assert.StartsWith("LoadMesh \"broken.glb\": ", line);   // the shape of the OBJ loader's line
        Assert.Contains("bytes long", line);   // the reason the file was refused
    }
}
