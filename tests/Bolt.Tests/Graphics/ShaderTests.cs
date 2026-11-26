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
    public void Array_overloads_send_every_element_with_the_element_kind()
    {
        using var scope = new DeviceScope(out var fake);
        using var s = Shader.Create("v", "f");
        foreach (var n in new[] { "i", "f", "v2", "v3", "v4", "m" }) fake.UniformArrayLengths[n] = 4;
        s.Set("i", [3, 4]);
        s.Set("f", [1.5f, 2.5f]);
        s.Set("v2", [new Vector2(1, 2), new Vector2(3, 4)]);
        s.Set("v3", [new Vector3(1, 2, 3)]);
        s.Set("v4", [new Vector4(1, 2, 3, 4), new Vector4(5, 6, 7, 8)]);
        s.Set("m", [Matrix4x4.Identity, new Matrix4x4(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16)]);
        Assert.Contains($"SetUniformArray {s.Handle.Id} i Int1 [3,4]", fake.Calls);
        Assert.Contains($"SetUniformArray {s.Handle.Id} f Float1 [1.5,2.5]", fake.Calls);
        Assert.Contains($"SetUniformArray {s.Handle.Id} v2 Float2 [1,2,3,4]", fake.Calls);
        Assert.Contains($"SetUniformArray {s.Handle.Id} v3 Float3 [1,2,3]", fake.Calls);
        Assert.Contains($"SetUniformArray {s.Handle.Id} v4 Float4 [1,2,3,4,5,6,7,8]", fake.Calls);
        Assert.Equal([1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, .. Enumerable.Range(1, 16).Select(i => (float)i)],
            fake.Uniforms[(s.Handle.Id, "m")]);
        Assert.Contains(" m Matrix4 ", fake.Calls.Last());
    }

    [Fact]
    public void An_empty_array_is_refused()
    {
        using var scope = new DeviceScope(out var fake);
        using var s = Shader.Create("v", "f");
        fake.UniformArrayLengths["a"] = 4;
        Assert.Throws<ArgumentException>(() => s.Set("a", ReadOnlySpan<float>.Empty));
        Assert.Throws<ArgumentException>(() => s.Set("a", ReadOnlySpan<int>.Empty));
        Assert.Throws<ArgumentException>(() => s.Set("a", ReadOnlySpan<Vector2>.Empty));
        Assert.Throws<ArgumentException>(() => s.Set("a", ReadOnlySpan<Vector3>.Empty));
        Assert.Throws<ArgumentException>(() => s.Set("a", ReadOnlySpan<Vector4>.Empty));
        Assert.Throws<ArgumentException>(() => s.Set("a", ReadOnlySpan<Matrix4x4>.Empty));
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("SetUniformArray"));
    }

    [Fact]
    public void An_array_longer_than_the_uniform_is_refused_and_names_both_lengths()
    {
        using var scope = new DeviceScope(out var fake);
        using var s = Shader.Create("v", "uniform vec4 uLights[2];");
        fake.UniformArrayLengths["uLights"] = 2;
        var ex = Assert.Throws<ArgumentException>(() => s.Set("uLights", [Vector4.One, Vector4.One, Vector4.One]));
        Assert.Contains("uLights", ex.Message);
        Assert.Contains("2", ex.Message);
        Assert.Contains("3", ex.Message);
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("SetUniformArray"));
        s.Set("uLights", [Vector4.One, Vector4.One]);   // exactly the length is fine, and so is less
        s.Set("uLights", [Vector4.One]);
        Assert.Equal(2, fake.Calls.Count(c => c.StartsWith("SetUniformArray")));
    }

    [Fact]
    public void The_limit_is_the_declared_size_and_only_active_elements_are_sent()
    {
        using var scope = new DeviceScope(out var fake);
        using var s = Shader.Create("v", "uniform vec4 uValues[8]; // [3]\nvoid main(){}");
        fake.UniformArrayLengths["uValues"] = 3;   // the driver trimmed the array to the elements the shader reads
        s.Set("uValues", new Vector4[8]);
        Assert.Contains($"SetUniformArray {s.Handle.Id} uValues Float4 [{string.Join(",", Enumerable.Repeat("0", 12))}]", fake.Calls);
        Assert.Throws<ArgumentException>(() => s.Set("uValues", new Vector4[9]));
    }

    [Fact]
    public void Declared_sizes_may_come_from_a_define_or_const_and_unknown_sizes_are_not_checked()
    {
        using var scope = new DeviceScope(out var fake);
        using var s = Shader.Create("#define N 2\nuniform float a[N];","const int M = 3; uniform float b[M]; uniform float c[SOMETHING_ELSE];");
        foreach (var n in new[] { "a", "b", "c" }) fake.UniformArrayLengths[n] = 5;
        Assert.Throws<ArgumentException>(() => s.Set("a", new float[3]));
        s.Set("b", new float[3]);
        Assert.Throws<ArgumentException>(() => s.Set("b", new float[4]));
        s.Set("c", new float[5]);
        s.Set("c", new float[9]);
    }

    [Fact]
    public void An_array_for_a_uniform_the_shader_lacks_is_ignored_like_a_single_value()
    {
        using var scope = new DeviceScope(out var fake);
        using var s = Shader.Create("v", "f");
        s.Set("missing", [1f, 2f]);
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("SetUniformArray"));
    }

    [Fact]
    public void Array_set_after_dispose_throws()
    {
        using var scope = new DeviceScope(out _);
        var s = Shader.Create("v", "f");
        s.Dispose();
        Assert.Throws<ObjectDisposedException>(() => s.Set("x", [1f]));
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
