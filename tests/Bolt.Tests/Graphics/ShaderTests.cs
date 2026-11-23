using System.Numerics;

namespace Bolt.Tests.Graphics;

[Collection("GraphicsDevice")]
public class ShaderTests
{
    [Fact]
    public void Shader_set_color_sends_normalised_floats()
    {
        using var scope = new DeviceScope(out var fake);
        using var s = Shader.Create("v", "f");
        s.Set("uTint", new Color(255, 0, 0, 255));
        Assert.Equal(new float[] { 1, 0, 0, 1 }, fake.Uniforms[(s.Handle.Id, "uTint")]);
    }

    [Fact]
    public void Set_overloads_send_matching_kinds_and_values()
    {
        using var scope = new DeviceScope(out var fake);
        using var s = Shader.Create("v", "f");
        s.Set("i", 3);
        s.Set("f", 1.5f);
        s.Set("v2", new Vector2(1, 2));
        s.Set("v3", new Vector3(1, 2, 3));
        s.Set("v4", new Vector4(1, 2, 3, 4));
        Assert.Contains($"SetUniform {s.Handle.Id} i Int1 [3]", fake.Calls);
        Assert.Contains($"SetUniform {s.Handle.Id} f Float1 [1.5]", fake.Calls);
        Assert.Contains($"SetUniform {s.Handle.Id} v2 Float2 [1,2]", fake.Calls);
        Assert.Contains($"SetUniform {s.Handle.Id} v3 Float3 [1,2,3]", fake.Calls);
        Assert.Contains($"SetUniform {s.Handle.Id} v4 Float4 [1,2,3,4]", fake.Calls);
    }

    [Fact]
    public void Set_matrix_sends_sixteen_floats_in_field_order()
    {
        using var scope = new DeviceScope(out var fake);
        using var s = Shader.Create("v", "f");
        s.Set("m", new Matrix4x4(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16));
        Assert.Equal(Enumerable.Range(1, 16).Select(i => (float)i), fake.Uniforms[(s.Handle.Id, "m")]);
        Assert.Contains(" m Matrix4 ", fake.Calls.Last());
    }

    [Fact]
    public void Load_reads_both_files_and_names_a_missing_one()
    {
        using var scope = new DeviceScope(out var fake);
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var vs = Path.Combine(dir.FullName, "a.vert");
            var fs = Path.Combine(dir.FullName, "a.frag");
            File.WriteAllText(vs, "v");
            File.WriteAllText(fs, "f");
            using var s = Shader.Load(vs, fs);
            Assert.Contains("CreateShader", fake.Calls);
            var missing = Path.Combine(dir.FullName, "none.frag");
            var ex = Assert.Throws<FileNotFoundException>(() => Shader.Load(vs, missing));
            Assert.Contains(missing, ex.Message);
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public void Use_after_dispose_throws()
    {
        using var scope = new DeviceScope(out var fake);
        var s = Shader.Create("v", "f");
        s.Dispose();
        Assert.Contains("DestroyShader 1", fake.Calls);
        Assert.Throws<ObjectDisposedException>(() => s.Set("x", 1));
    }
}
