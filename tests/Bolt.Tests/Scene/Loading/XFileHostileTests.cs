using System.Text;
using Bolt.Scene.Loading;
using static Bolt.Tests.Scene.Loading.XFileTestKit;

namespace Bolt.Tests.Scene.Loading;

/// <summary><see cref="XFile"/>, Review Focus 1: truncated, huge, deeply nested and random files give null with an error,
/// quickly, without an exception and without allocating by what the file claims.</summary>
public sealed class XFileHostileTests
{
    [Fact]
    public void Every_truncation_of_a_text_file_is_refused_or_complete()
    {
        var full = Encoding.Latin1.GetBytes(MeshText);
        var lastObject = MeshText.LastIndexOf('}');
        var frame = MeshText.IndexOf("Frame Root", StringComparison.Ordinal);
        for (var n = 0; n < full.Length; n++)
        {
            var file = XFile.Parse(full.AsSpan(0, n), out var error);
            Assert.True(file is null == error is not null, $"prefix {n}: {error}");
            if (n > frame && n <= lastObject)
            {
                Assert.True(file is null, $"prefix {n} parsed");
                Assert.Matches("line|header", error);
            }
        }
    }

    [Fact]
    public void Every_truncation_of_a_binary_file_is_refused_or_complete()
    {
        var full = BinaryMesh(new BinaryX()).Bytes;
        var frame = new BinaryX().Name("Material").Name("Red").Open().Floats(1, 0, 0, 1, 5, 0, 0, 0, 0, 0, 0)
            .Name("TextureFilename").Open().String("red.bmp").Close().Close().Bytes.Length;
        for (var n = 0; n < full.Length; n++)
        {
            var file = XFile.Parse(full.AsSpan(0, n), out var error);
            Assert.True(file is null == error is not null, $"prefix {n}: {error}");
            if (n > frame && n < full.Length)
            {
                Assert.True(file is null, $"prefix {n} parsed");
                Assert.Contains("offset", error);
            }
        }
    }

    [Theory]
    [InlineData("2147483648")]
    [InlineData("4294967295")]
    [InlineData("99999999999999999999")]
    public void A_huge_count_in_a_text_file_is_refused_without_allocating_by_it(string count) =>
        RefusedWithoutAllocating(Encoding.ASCII.GetBytes($"xof 0302txt 0032\nMesh {{ {count}; 0;0;0;, 1;1;1;; }}\n"));

    [Theory]
    [InlineData(0x80000000u)]
    [InlineData(0xFFFFFFFFu)]
    public void A_huge_count_in_a_binary_file_is_refused_without_allocating_by_it(uint count)
    {
        RefusedWithoutAllocating(new BinaryX().Name("Mesh").Open().Ints(count).Floats(0, 0, 0).Close().Bytes);

        // A list token claiming more values than the file holds.
        var claim = new BinaryX().Name("Mesh").Open().Raw(6, 0).Raw(BitConverter.GetBytes(count)).Raw(1, 0, 0, 0).Bytes;
        RefusedWithoutAllocating(claim);
    }

    [Fact]
    public void A_huge_array_of_empty_elements_is_refused()
    {
        var text = """
            xof 0302txt 0032
            template Empty { <11111111-2222-3333-4444-555555555557> }
            template Many { <11111111-2222-3333-4444-555555555558> DWORD n; array Empty e[n]; }
            Many { 2147483647; }
            """;
        RefusedWithoutAllocating(Encoding.ASCII.GetBytes(text));
    }

    [Fact]
    public void A_huge_multi_dimensional_array_is_refused()
    {
        var text = """
            xof 0302txt 0032
            template Cube { <11111111-2222-3333-4444-555555555559> DWORD n; array DWORD c[n][n][n]; }
            Cube { 4294967295; 1; 2; }
            """;
        RefusedWithoutAllocating(Encoding.ASCII.GetBytes(text));
    }

    [Fact]
    public void Deep_nesting_is_refused_without_overflowing_the_stack()
    {
        const int depth = 100_000;
        var frames = new StringBuilder("xof 0302txt 0032\n");
        for (var i = 0; i < depth; i++) frames.Append("Frame {");
        Assert.Contains("deep", Fails(frames.ToString()));

        var braces = "xof 0302txt 0032\nFrame " + new string('{', depth) + new string('}', depth);
        Fails(braces);

        var binary = new BinaryX();
        for (var i = 0; i < depth; i++) binary.Name("Frame").Open();
        Assert.Contains("deep", Fails(binary.Bytes));
    }

    [Fact]
    public void Deep_braces_inside_an_unknown_object_are_skipped_without_recursion()
    {
        const int depth = 100_000;
        var text = "xof 0302txt 0032\nStrange {" + new string('{', depth) + new string('}', depth) + "}\nHeader { 1; 0; 1; }\n";
        var file = Parse(text);
        Assert.True(file.Objects[0].IsOpaque);
        Assert.Equal("Header", file.Objects[1].Template);
    }

    [Fact]
    public void An_object_of_a_template_that_contains_itself_is_opaque()
    {
        var file = Parse("""
            xof 0302txt 0032
            template Loop { <11111111-2222-3333-4444-55555555555a> DWORD a; Loop next; }
            template Ring { <11111111-2222-3333-4444-55555555555b> Link a; }
            template Link { <11111111-2222-3333-4444-55555555555c> Ring b; }
            Loop { 1; 2; 3; }
            Ring { 1; }
            Header { 1; 0; 1; }
            """);
        Assert.True(file.Objects[0].IsOpaque);
        Assert.True(file.Objects[1].IsOpaque);
        Assert.Equal("Header", file.Objects[2].Template);
    }

    [Fact]
    public void Garbage_never_throws()
    {
        var random = new Random(1234);
        var seeds = new[] { Encoding.Latin1.GetBytes(MeshText), BinaryMesh(new BinaryX()).Bytes };
        for (var i = 0; i < 2000; i++)
        {
            var data = (byte[])seeds[i % 2].Clone();
            for (var k = 0; k < 4; k++)
                data[16 + random.Next(data.Length - 16)] = (byte)random.Next(256);
            var file = XFile.Parse(data, out var error);
            Assert.True(file is null == error is not null);
        }
    }

    /// <summary>Parses within a second and a few megabytes, failing or not; returns the file or null.</summary>
    static XFile? ParsesQuickly(string text)
    {
        var data = Encoding.ASCII.GetBytes(text);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var before = GC.GetAllocatedBytesForCurrentThread();
        var file = XFile.Parse(data, out var error);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(watch.ElapsedMilliseconds < 1000, $"took {watch.ElapsedMilliseconds} ms");
        Assert.True(allocated < 8 << 20, $"allocated {allocated} bytes");
        Assert.True(file is null == error is not null);
        return file;
    }

    static string Diamond(string bottom)
    {
        // T1 holds two T2, T2 two T3 ... T30 the bottom: 2^29 copies of the bottom in one T1 value.
        var text = new StringBuilder("xof 0302txt 0032\n");
        for (var i = 1; i < 30; i++)
            text.Append($"template T{i} {{ <11111111-2222-3333-4444-{i:000000000000}> T{i + 1} a; T{i + 1} b; }}\n");
        text.Append($"template T30 {{ <11111111-2222-3333-4444-000000000030> {bottom} }}\n");
        return text.Append("T1 { 1; 2; 3; }\nHeader { 1; 0; 1; }\n").ToString();
    }

    [Theory]
    [InlineData("DWORD x;")]
    [InlineData("array DWORD a[0];")]
    public void A_diamond_of_templates_does_not_expand(string bottom)
    {
        var file = ParsesQuickly(Diamond(bottom));
        Assert.NotNull(file);
        Assert.True(file!.Objects[0].IsOpaque);   // its expansion is beyond the cap: unreadable, so opaque
        Assert.Equal("Header", file.Objects[1].Template);
    }

    [Fact]
    public void Many_objects_of_a_too_deep_template_walk_it_once()
    {
        // T0 holds T1 ... T40 holds a DWORD: deeper than MaxStructDepth, so T0's objects are opaque. Each walk that
        // finds it too deep costs about MaxStructDepth visits; 600,000 objects would exceed the file's shape work
        // allowance (2^24) unless the answer is remembered.
        var text = new StringBuilder("xof 0302txt 0032\n");
        for (var i = 0; i < 40; i++)
            text.Append($"template T{i} {{ <11111111-2222-3333-5555-{i:000000000000}> T{i + 1} a; }}\n");
        text.Append("template T40 { <11111111-2222-3333-5555-000000000040> DWORD x; }\n");
        for (var i = 0; i < 600_000; i++) text.Append("T0 {}\n");
        var file = XFile.Parse(Encoding.ASCII.GetBytes(text.ToString()), out var error);
        Assert.True(file is not null, error);
        Assert.Equal(600_000, file!.Objects.Count);
        Assert.True(file.Objects[0].IsOpaque);
    }

    [Fact]
    public void A_wide_template_of_empty_arrays_used_as_an_array_element_is_refused()
    {
        // Each element of e takes one value token but makes over a thousand values.
        var text = new StringBuilder("xof 0302txt 0032\ntemplate W { <11111111-2222-3333-4444-555555555560> DWORD v;");
        for (var i = 0; i < 1000; i++) text.Append($" array DWORD a{i}[0];");
        text.Append(" }\ntemplate Many { <11111111-2222-3333-4444-555555555561> DWORD n; array W e[n]; }\nMany { 100000;");
        for (var i = 0; i < 100000; i++) text.Append(" 1;");
        text.Append(" }\n");
        Assert.Null(ParsesQuickly(text.ToString()));
    }

    [Fact]
    public void Array_dimensions_whose_product_wraps_around_are_refused()
    {
        // 4 x (2^62 + 1) is 2^64 + 4: a 64-bit product would wrap to 4.
        var text = """
            xof 0302txt 0032
            template T { <11111111-2222-3333-4444-555555555562> DWORD m; ULONGLONG n; array DWORD a[m][n]; }
            T { 4; 4611686018427387905; 1; 2; 3; 4; }
            """;
        Assert.Contains("too large", Fails(text));
    }

    [Fact]
    public void A_negative_array_size_is_refused()
    {
        var text = """
            xof 0302txt 0032
            template S { <11111111-2222-3333-4444-555555555563> SDWORD n; array DWORD a[n]; }
            S { -1; 1; }
            """;
        Assert.Contains("too large", Fails(text));
    }

    [Fact]
    public void An_array_sized_by_a_later_member_is_refused()
    {
        var text = """
            xof 0302txt 0032
            template A { <11111111-2222-3333-4444-555555555564> array DWORD a[n]; DWORD n; }
            A { 1; 2; }
            """;
        Assert.Contains("earlier integer member", Fails(text));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_huge_binary_name_or_string_length_is_refused_without_allocating(int token)
    {
        RefusedWithoutAllocating(new BinaryX().Raw((byte)token, 0).Raw(BitConverter.GetBytes(0xFFFFFFF0u)).Raw(1, 2, 3, 4).Bytes);
        RefusedWithoutAllocating(new BinaryX().Name("Frame").Open().Raw((byte)token, 0).Raw(BitConverter.GetBytes(0x7FFFFFFFu)).Bytes);
    }

    [Fact]
    public void A_frame_referring_to_itself_parses_and_its_walk_ends()
    {
        var file = Parse("xof 0302txt 0032\nFrame A { { A } Frame B { { A } } }\n");
        var a = file.Objects.Single();
        Assert.Same(a, a.Children[0].Target);
        Assert.Same(a, a.Children[1].Children[0].Target);
        Assert.Equal(["A", "B"], file.AllObjects().Select(o => o.Name));
    }
}
