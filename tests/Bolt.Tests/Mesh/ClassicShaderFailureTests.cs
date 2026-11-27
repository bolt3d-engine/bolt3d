using System.Numerics;
using System.Runtime.CompilerServices;

namespace Bolt.Tests.Mesh;

/// <summary>
/// What <see cref="Frame.DrawMesh"/> does when one of the mesh layer's programs made on first use (skinned, morphed,
/// cube) fails to compile or link on the device, and what the shader keeps hold of between draws.
/// </summary>
[Collection("GraphicsDevice")]
public class ClassicShaderFailureTests : IDisposable
{
    private readonly DeviceScope _scope;
    private readonly FakeGpuDevice _fake;
    private readonly TestFrame _tf;
    private readonly List<string> _log = new();

    public ClassicShaderFailureTests()
    {
        _scope = new DeviceScope(out _fake);
        _fake.UniformArrayLengths["uBones"] = 3 * Bolt.Mesh.MaxBones;
        _fake.UniformArrayLengths["uLayerInfo"] = 8;
        _tf = new TestFrame(_fake);
        Diagnostics.Enabled = true;
        Diagnostics.Log = _log.Add;
    }

    public void Dispose()
    {
        _tf.Dispose();
        _scope.Dispose();
    }

    private static Vertex3D V(float x) => new() { Position = new Vector3(x, 0, 2), Normal = new Vector3(0, 0, -1) };

    private static readonly Vertex3D[] Three = [V(0), V(1), V(2)];
    private static readonly uint[] Triangle = [0u, 1u, 2u];

    private void Draw(Bolt.Mesh mesh, ReadOnlySpan<Matrix4x4> bones = default, float morph = 0, Material? material = null) =>
        _tf.Frame.DrawMesh(mesh, material ?? new Material(), Matrix4x4.Identity, new Camera(), new SceneSettings(),
            bones: bones, morph: morph);

    private int ShadersCreated => _fake.Calls.Count(c => c == "CreateShader");

    [Fact]
    public void A_morphed_program_that_fails_to_link_draws_the_first_frame_and_is_not_tried_again()
    {
        _fake.ShaderFails = vertex => vertex.Contains("#define MORPHED 1");
        using var mesh = Bolt.Mesh.CreateMorphed(Three, new MorphTarget[3], Triangle);

        Draw(mesh, morph: 0.5f); // no ShaderException out of the draw
        var tried = ShadersCreated;
        Draw(mesh, morph: 0.5f);

        Assert.Equal(tried, ShadersCreated);
        Assert.Equal(2, _fake.DrawCalls.Count); // drawn with the plain program: the first frame
        Assert.DoesNotContain(_fake.Uniforms.Keys, key => key.name == "uMorph");
        Assert.Single(_log, line => line.Contains("morphed"));
    }

    [Fact]
    public void A_skinned_program_that_fails_to_link_leaves_the_device_with_room_for_no_bones()
    {
        _fake.ShaderFails = vertex => vertex.Contains("#define SKINNED 1");
        using var mesh = Bolt.Mesh.CreateSkinned(Three, [new BoneWeights { W0 = 1 }, default, default], Triangle);
        Assert.Equal(Bolt.Mesh.MaxBones, Bolt.Mesh.MaxBonesOnThisDevice);

        Draw(mesh, new Matrix4x4[1]); // no ShaderException out of the draw: the mesh is drawn as it was made
        Assert.Single(_fake.DrawCalls);
        Assert.DoesNotContain(_fake.Uniforms.Keys, key => key.name == "uBones");
        Assert.Single(_log, line => line.Contains("skinned"));

        // From now on the device says so, and whoever asks (the scene's bones) draws without skinning on the GPU.
        Assert.Equal(0, Bolt.Mesh.MaxBonesOnThisDevice);
        var tried = ShadersCreated;
        Draw(mesh, new Matrix4x4[1]); // a draw set up before the failure showed (later in the same render) is not refused
        Assert.Equal(tried, ShadersCreated);
        Assert.Equal(2, _fake.DrawCalls.Count);
        Assert.Single(_log);
    }

    [Fact]
    public void A_cube_program_that_fails_to_link_draws_nothing_and_is_not_tried_again()
    {
        _fake.ShaderFails = vertex => vertex.Contains("#define CUBE 1");
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        using var cube = CubeTexture.Create(1);
        var material = new Material();
        material.Layers[0] = new TextureLayer { Cube = cube };

        Draw(mesh, material: material);
        var tried = ShadersCreated;
        Draw(mesh, material: material);

        Assert.Equal(tried, ShadersCreated);
        Assert.Empty(_fake.DrawCalls);
        Assert.Single(_log, line => line.Contains("cube"));

        Draw(mesh); // the programs that did link still draw
        Assert.Single(_fake.DrawCalls);
    }

    [Fact]
    public void The_shader_does_not_keep_the_textures_and_cubes_of_the_last_draws_reachable()
    {
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        var (texture, cube) = DrawWithATextureAndACube(mesh);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(texture.IsAlive, "the shader still holds the texture last drawn");
        Assert.False(cube.IsAlive, "the shader still holds the cube texture last drawn");

        Draw(mesh); // and draws on as before
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private (WeakReference Texture, WeakReference Cube) DrawWithATextureAndACube(Bolt.Mesh mesh)
    {
        var texture = Texture.Create(1, 1);
        var cube = CubeTexture.Create(1);
        var material = new Material();
        material.Layers[0] = new TextureLayer { Texture = texture };
        Draw(mesh, material: material);
        material.Layers[1] = new TextureLayer { Cube = cube };
        Draw(mesh, material: material);
        texture.Dispose();
        cube.Dispose();
        _fake.DrawCalls.Clear();
        return (new WeakReference(texture), new WeakReference(cube));
    }
}
