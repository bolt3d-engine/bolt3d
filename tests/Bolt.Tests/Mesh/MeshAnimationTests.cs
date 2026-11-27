using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Bolt.Tests.Mesh;

/// <summary>Skinned and morphed meshes on the recording fake device: their streams, their checks and what a draw sends.</summary>
[Collection("GraphicsDevice")]
public class MeshAnimationTests : IDisposable
{
    private readonly DeviceScope _scope;
    private readonly FakeGpuDevice _fake;
    private readonly TestFrame _tf;

    public MeshAnimationTests()
    {
        _scope = new DeviceScope(out _fake);
        _fake.UniformArrayLengths["uBones"] = 3 * Bolt.Mesh.MaxBones;
        _tf = new TestFrame(_fake);
        _fake.Calls.Clear();   // the 2D batcher's own shader and buffers
        _fake.VertexSources.Clear();
    }

    public void Dispose()
    {
        _tf.Dispose();
        _scope.Dispose();
    }

    private static Vertex3D V(float x) => new() { Position = new Vector3(x, 0, 2), Normal = new Vector3(0, 0, -1) };

    private static readonly Vertex3D[] Three = [V(0), V(1), V(2)];
    private static readonly uint[] Triangle = [0u, 1u, 2u];

    private static BoneWeights On(byte bone) => new() { B0 = bone, W0 = 1 };

    private void Draw(Bolt.Mesh mesh, ReadOnlySpan<Matrix4x4> bones = default, float morph = 0, SceneSettings? scene = null,
        Material? material = null) =>
        _tf.Frame.DrawMesh(mesh, material ?? new Material(), Matrix4x4.Identity, new Camera(), scene ?? new SceneSettings(),
            bones: bones, morph: morph);

    private int ShadersCreated => _fake.Calls.Count(c => c == "CreateShader");

    [Fact]
    public void The_vertex_extras_are_packed_without_padding()
    {
        Assert.Equal(20, Unsafe.SizeOf<BoneWeights>());
        Assert.Equal(24, Unsafe.SizeOf<MorphTarget>());
        Assert.Equal(128, Bolt.Mesh.MaxBones);
    }

    [Fact]
    public void A_skinned_mesh_keeps_its_weights_in_a_stream_of_their_own()
    {
        var weights = new[] { On(0), new BoneWeights { B0 = 1, W0 = 0.5f, B1 = 4, W1 = 0.5f }, default };
        using var mesh = Bolt.Mesh.CreateSkinned(Three, weights, Triangle);
        Assert.True(mesh.IsSkinned);
        Assert.False(mesh.IsMorphed);
        Assert.Equal(5, mesh.BoneCount);   // highest weighted bone index + 1
        var g = mesh.Geometry;
        Assert.NotNull(g.ExtraLayout);
        Assert.Equal(weights, MemoryMarshal.Cast<byte, BoneWeights>(_fake.BufferData[g.ExtraVertexBuffer.Id]).ToArray());
        Assert.Equal(44 * 3, _fake.BufferData[g.VertexBuffer.Id].Length);   // the vertices themselves as for an ordinary mesh
    }

    [Fact]
    public void A_bone_index_with_zero_weight_does_not_count_towards_the_bones_used()
    {
        using var mesh = Bolt.Mesh.CreateSkinned(Three, [On(2), new BoneWeights { B0 = 0, W0 = 1, B1 = 90, W1 = 0 }, default], Triangle);
        Assert.Equal(3, mesh.BoneCount);
    }

    [Fact]
    public void CreateSkinned_checks_the_weights_against_the_vertices_and_the_bone_limit()
    {
        var e = Assert.Throws<ArgumentException>(() => Bolt.Mesh.CreateSkinned(Three, [On(0)], Triangle));
        Assert.Contains("1", e.Message);
        Assert.Contains("3", e.Message);
        e = Assert.Throws<ArgumentException>(() => Bolt.Mesh.CreateSkinned(Three, [On(0), On(128), On(0)], Triangle));
        Assert.Contains("128", e.Message);
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("CreateBuffer"));
    }

    [Fact]
    public void An_ordinary_mesh_draws_as_before_with_the_two_plain_programs_only()
    {
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        Assert.False(mesh.IsSkinned || mesh.IsMorphed);
        Assert.Null(mesh.Geometry.ExtraLayout);
        Draw(mesh);
        Assert.Equal(2, ShadersCreated);
        Assert.DoesNotContain(_fake.VertexSources, s => s.Contains("#define SKINNED 1") || s.Contains("#define MORPHED 1"));
        var call = Assert.Single(_fake.DrawCalls);
        Assert.False(call.ExtraVertexBuffer.IsValid);
        Assert.DoesNotContain(_fake.Calls, c => c.Contains("uBones") || c.Contains("uMorph"));
    }

    [Fact]
    public void A_skinned_mesh_draws_with_its_own_program_made_on_first_use_and_sends_three_columns_a_bone()
    {
        using var plain = Bolt.Mesh.Create(Three, Triangle);
        using var mesh = Bolt.Mesh.CreateSkinned(Three, [On(0), On(1), On(1)], Triangle);
        Draw(plain);
        int before = ShadersCreated;
        var bone1 = new Matrix4x4(1, 2, 3, 0, 4, 5, 6, 0, 7, 8, 9, 0, 10, 11, 12, 1);
        Draw(mesh, [Matrix4x4.Identity, bone1]);
        Assert.Equal(before + 1, ShadersCreated);
        Assert.Contains(_fake.VertexSources, s => s.Contains("#define SKINNED 1") && s.Contains($"uBones[{3 * Bolt.Mesh.MaxBones}]"));
        var call = _fake.DrawCalls[^1];
        Assert.Equal(mesh.Geometry.ExtraVertexBuffer, call.ExtraVertexBuffer);
        Assert.NotEqual(_fake.DrawCalls[0].Shader, call.Shader);

        // Bone 1 as columns 1, 2, 3 of the row-vector matrix: (M11, M21, M31, M41), (M12, ...), (M13, ...).
        var sent = _fake.Uniforms[(call.Shader.Id, "uBones")];
        Assert.Equal(24, sent.Length);
        Assert.Equal([1f, 4f, 7f, 10f, 2f, 5f, 8f, 11f, 3f, 6f, 9f, 12f], sent[12..]);
        Assert.Equal([1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f, 0f], sent[..12]);
    }

    [Fact]
    public void Bones_are_sent_again_only_when_they_changed_since_that_program_last_had_them()
    {
        using var plain = Bolt.Mesh.Create(Three, Triangle);
        using var mesh = Bolt.Mesh.CreateSkinned(Three, [On(0), On(0), On(0)], Triangle);
        var bones = new[] { Matrix4x4.CreateTranslation(1, 2, 3) };
        Draw(mesh, bones);
        Draw(plain);
        _fake.Calls.Clear();
        Draw(mesh, bones);
        Assert.DoesNotContain(_fake.Calls, c => c.Contains("uBones"));
        bones[0] = Matrix4x4.CreateTranslation(1, 2, 4);
        Draw(mesh, bones);
        Assert.Single(_fake.Calls, c => c.Contains("uBones"));
    }

    [Fact]
    public void Each_lighting_mode_has_its_own_skinned_program_and_cache()
    {
        using var mesh = Bolt.Mesh.CreateSkinned(Three, [On(0), On(0), On(0)], Triangle);
        var bones = new[] { Matrix4x4.CreateTranslation(1, 2, 3) };
        Draw(mesh, bones);
        int shaders = ShadersCreated;
        Draw(mesh, bones, scene: new SceneSettings { Lighting = LightingMode.PerPixel });
        Assert.Equal(shaders + 1, ShadersCreated);
        Assert.Equal(2, _fake.Calls.Count(c => c.Contains("uBones")));
        Assert.NotEqual(_fake.DrawCalls[0].Shader, _fake.DrawCalls[1].Shader);
    }

    [Fact]
    public void More_than_128_bones_is_an_error_naming_the_limit_before_anything_is_sent()
    {
        using var mesh = Bolt.Mesh.CreateSkinned(Three, [On(0), On(0), On(0)], Triangle);
        _fake.Calls.Clear();
        var e = Assert.Throws<ArgumentException>(() => Draw(mesh, new Matrix4x4[129]));
        Assert.Contains("128", e.Message);
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("SetUniform") || c.StartsWith("Draw"));
    }

    [Fact]
    public void Fewer_bones_than_the_mesh_uses_is_an_error()
    {
        using var mesh = Bolt.Mesh.CreateSkinned(Three, [On(0), On(3), On(0)], Triangle);
        var e = Assert.Throws<ArgumentException>(() => Draw(mesh, new Matrix4x4[3]));
        Assert.Contains("4", e.Message);
        Assert.Throws<ArgumentException>(() => Draw(mesh));
        Draw(mesh, new Matrix4x4[4]);
        Draw(mesh, new Matrix4x4[10]);   // more than it uses is fine
    }

    [Fact]
    public void A_skinned_mesh_without_weights_draws_without_bones()
    {
        using var mesh = Bolt.Mesh.CreateSkinned(Three, new BoneWeights[3], Triangle);
        Assert.Equal(0, mesh.BoneCount);
        Draw(mesh);
        Assert.Single(_fake.DrawCalls);
    }

    [Fact]
    public void Bones_or_a_morph_factor_for_a_mesh_that_cannot_use_them_are_errors()
    {
        using var plain = Bolt.Mesh.Create(Three, Triangle);
        Assert.Throws<ArgumentException>(() => Draw(plain, [Matrix4x4.Identity]));
        Assert.Throws<ArgumentException>(() => Draw(plain, morph: 0.5f));
        using var skinned = Bolt.Mesh.CreateSkinned(Three, [On(0), On(0), On(0)], Triangle);
        Assert.Throws<ArgumentException>(() => Draw(skinned, [Matrix4x4.Identity], morph: 0.5f));
        using var morphed = Bolt.Mesh.CreateMorphed(Three, new MorphTarget[3], Triangle);
        Assert.Throws<ArgumentException>(() => Draw(morphed, [Matrix4x4.Identity]));
        Assert.Empty(_fake.DrawCalls);
    }

    [Fact]
    public void A_device_with_room_for_fewer_bones_limits_them_and_says_so()
    {
        // 256 vertex uniform vectors (OpenGL ES 3.0's minimum) less the 160 the rest of the program may use: 32 bones.
        _fake.MaxVertexUniformVectors = 256;
        using var mesh = Bolt.Mesh.CreateSkinned(Three, [On(0), On(0), On(0)], Triangle);
        Draw(mesh, new Matrix4x4[32]);
        Assert.Contains(_fake.VertexSources, s => s.Contains("uBones[96]"));
        var e = Assert.Throws<ArgumentException>(() => Draw(mesh, new Matrix4x4[33]));
        Assert.Contains("32", e.Message);
        Assert.Contains("256", e.Message);
    }

    [Theory]
    [InlineData(1024, 128)]
    [InlineData(544, 128)]
    [InlineData(543, 127)]
    [InlineData(256, 32)]
    [InlineData(100, 0)]
    public void The_bones_this_device_has_room_for_are_public(int vectors, int bones)
    {
        _fake.MaxVertexUniformVectors = vectors;
        Assert.Equal(vectors, Shader.MaxVertexUniformVectors);
        Assert.Equal(bones, Bolt.Mesh.MaxBonesOnThisDevice);
    }

    [Fact]
    public void A_morphed_mesh_keeps_the_second_frame_in_a_stream_of_its_own_and_sends_the_factor()
    {
        var second = new[]
        {
            new MorphTarget { Position = new Vector3(1, 2, 3), Normal = Vector3.UnitY }, default, default,
        };
        using var mesh = Bolt.Mesh.CreateMorphed(Three, second, Triangle);
        Assert.True(mesh.IsMorphed);
        Assert.False(mesh.IsSkinned);
        Assert.Equal(second, MemoryMarshal.Cast<byte, MorphTarget>(_fake.BufferData[mesh.Geometry.ExtraVertexBuffer.Id]).ToArray());
        Draw(mesh, morph: 0.25f);
        var call = Assert.Single(_fake.DrawCalls);
        Assert.Equal(mesh.Geometry.ExtraVertexBuffer, call.ExtraVertexBuffer);
        Assert.Contains(_fake.VertexSources, s => s.Contains("#define MORPHED 1"));
        Assert.Equal([0.25f], _fake.Uniforms[(call.Shader.Id, "uMorph")]);
        _fake.Calls.Clear();
        Draw(mesh, morph: 0.25f);
        Assert.DoesNotContain(_fake.Calls, c => c.Contains("uMorph"));
    }

    [Fact]
    public void UpdateMorph_uploads_only_the_second_frame_and_Update_only_the_first()
    {
        using var mesh = Bolt.Mesh.CreateMorphed(Three, new MorphTarget[3], Triangle, dynamic: true);
        var g = mesh.Geometry;
        _fake.Calls.Clear();
        mesh.UpdateMorph([new MorphTarget { Position = new Vector3(9, 0, 0) }, default, default]);
        Assert.Equal([$"UpdateBuffer {g.ExtraVertexBuffer.Id} 72"], _fake.Calls);
        _fake.Calls.Clear();
        mesh.Update([V(5), V(6), V(7)], Triangle);
        Assert.DoesNotContain($"UpdateBuffer {g.ExtraVertexBuffer.Id} 72", _fake.Calls);
        Assert.Contains(_fake.Calls, c => c.StartsWith($"UpdateBuffer {g.VertexBuffer.Id} "));
        Assert.Equal(9f, MemoryMarshal.Cast<byte, MorphTarget>(_fake.BufferData[g.ExtraVertexBuffer.Id])[0].Position.X);
    }

    [Fact]
    public void UpdateMorph_checks_its_count_and_the_kind_of_mesh()
    {
        using var mesh = Bolt.Mesh.CreateMorphed(Three, new MorphTarget[3], Triangle);
        Assert.Throws<ArgumentException>(() => mesh.UpdateMorph(new MorphTarget[2]));
        using var plain = Bolt.Mesh.Create(Three, Triangle);
        Assert.Throws<InvalidOperationException>(() => plain.UpdateMorph(new MorphTarget[3]));
        // A skinned or morphed mesh's vertex count stays: its extra stream has one element per vertex.
        Assert.Throws<ArgumentException>(() => mesh.Update([V(0), V(1), V(2), V(3)], Triangle));
    }

    [Fact]
    public void The_wireframe_copy_of_a_skinned_mesh_carries_the_weights_expanded_and_rotated()
    {
        var weights = new[] { On(0), On(1), On(2) };
        using var mesh = Bolt.Mesh.CreateSkinned(Three, weights, Triangle);
        var copy = mesh.WireframeGeometry;
        Assert.Same(mesh.Geometry.ExtraLayout, copy.ExtraLayout);
        var expanded = MemoryMarshal.Cast<byte, BoneWeights>(_fake.BufferData[copy.ExtraVertexBuffer.Id]).ToArray();
        Assert.Equal([(byte)1, (byte)2, (byte)0], expanded.Select(w => w.B0));   // b, c, a as the vertices are
        var vertices = MemoryMarshal.Cast<byte, WireframeVertex>(_fake.BufferData[copy.VertexBuffer.Id]).ToArray();
        Assert.Equal([1f, 2f, 0f], vertices.Select(v => v.Vertex.Position.X));
    }

    [Fact]
    public void The_wireframe_copy_of_a_morphed_mesh_follows_UpdateMorph()
    {
        using var mesh = Bolt.Mesh.CreateMorphed(Three, new MorphTarget[3], Triangle, dynamic: true);
        _ = mesh.WireframeGeometry;
        mesh.UpdateMorph([new MorphTarget { Position = new Vector3(4, 0, 0) }, new MorphTarget { Position = new Vector3(5, 0, 0) },
            new MorphTarget { Position = new Vector3(6, 0, 0) }]);
        var copy = mesh.WireframeGeometry;
        var expanded = MemoryMarshal.Cast<byte, MorphTarget>(_fake.BufferData[copy.ExtraVertexBuffer.Id]).ToArray();
        Assert.Equal([5f, 6f, 4f], expanded.Select(t => t.Position.X));
    }

    [Fact]
    public void Wireframe_draws_a_skinned_mesh_with_its_wireframe_copy_and_the_skinned_program()
    {
        using var mesh = Bolt.Mesh.CreateSkinned(Three, [On(0), On(0), On(0)], Triangle);
        Draw(mesh, [Matrix4x4.Identity], scene: new SceneSettings { Wireframe = true });
        var call = Assert.Single(_fake.DrawCalls);
        Assert.Equal(mesh.WireframeGeometry.ExtraVertexBuffer, call.ExtraVertexBuffer);
        Assert.Equal(mesh.WireframeGeometry.VertexBuffer, call.VertexBuffer);
    }
}
