using System.Text;
using Bolt.Scene.Loading;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// <see cref="XFile"/>: the DirectX <c>.x</c> parser (file to generic object tree) that the <c>.x</c> loader reads as
/// Blitz3D's loader_x.cpp read DirectX's <c>IDirectXFileData</c> objects. Small hand-written files for each construct
/// of the text and binary forms, the safety cases of Review Focus 1 (truncated files, huge counts, deep nesting), and
/// every <c>.x</c> of the corpus and of Blitz3D's 3D examples (<see cref="XFileCorpusTests"/>).
/// </summary>
public sealed class XFileTests
{
    static XFile Parse(string text)
    {
        var file = XFile.Parse(Encoding.Latin1.GetBytes(text), out var error);
        Assert.True(file is not null, error);
        Assert.Null(error);
        return file!;
    }

    static string Fails(byte[] data)
    {
        var file = XFile.Parse(data, out var error);
        Assert.Null(file);
        Assert.False(string.IsNullOrEmpty(error));
        return error!;
    }

    static string Fails(string text) => Fails(Encoding.Latin1.GetBytes(text));

    static float[] Floats(XValue array) => [.. array.Items.Select(v => v.AsFloat())];

    static int[] Ints(XValue array) => [.. array.Items.Select(v => v.AsInt())];

    const string MeshText = """
        xof 0302txt 0032
        Header { 1; 0; 1; }
        Material Red {
          1.0; 0.0; 0.0; 1.0;;
          5.0;
          0.0; 0.0; 0.0;;
          0.0; 0.0; 0.0;;
          TextureFilename { "red.bmp"; }
        }
        Frame Root {
          FrameTransformMatrix {
            1.0, 0.0, 0.0, 0.0,
            0.0, 1.0, 0.0, 0.0,
            0.0, 0.0, 1.0, 0.0,
            2.0, 3.0, 4.0, 1.0;;
          }
          Mesh Quad {
            4;
            0.0; 0.0; 0.0;,
            1.0; 0.0; 0.0;,
            1.0; 1.0; 0.0;,
            0.0; 1.0; 0.0;;
            2;
            3; 0, 1, 2;,
            4; 0, 1, 2, 3;;
            MeshMaterialList {
              1;
              2;
              0,
              0;;
              { Red }
            }
          }
        }
        """;

    // ---------------------------------------------------------------- header

    [Theory]
    [InlineData("xof 0302txt 0032", false, "0302", 32)]
    [InlineData("xof 0303txt 0032", false, "0303", 32)]
    [InlineData("xof 0302txt 0064", false, "0302", 64)]
    [InlineData("xof 0302bin 0032", true, "0302", 32)]
    [InlineData("xof 0303bin 0064", true, "0303", 64)]
    public void The_header_gives_form_version_and_float_size(string header, bool binary, string version, int floatSize)
    {
        var file = XFile.Parse(Encoding.ASCII.GetBytes(binary ? header : header + "\n"), out var error);
        Assert.True(file is not null, error);
        Assert.Equal(binary, file!.IsBinary);
        Assert.Equal(version, file.Version);
        Assert.Equal(floatSize, file.FloatSize);
        Assert.Empty(file.Objects);
    }

    [Theory]
    [InlineData("xof 0302tzip0032")]
    [InlineData("xof 0303bzip0032")]
    public void Compressed_files_are_refused(string header) =>
        Assert.Equal("compressed .x files are not supported", Fails(header + "\0\0\0\0\0\0"));

    [Theory]
    [InlineData("")]
    [InlineData("xof 0302txt")]
    [InlineData("xyz 0302txt 0032\n")]
    [InlineData("xof 0302abc 0032\n")]
    [InlineData("xof 0302txt 0016\n")]
    public void A_bad_header_is_refused(string header) => Assert.Contains("header", Fails(header));

    // ---------------------------------------------------------------- text form

    [Fact]
    public void A_text_mesh_gives_its_members_in_declaration_order_with_their_types()
    {
        var file = Parse(MeshText);
        Assert.Equal(["Header", "Material", "Frame"], file.Objects.Select(o => o.Template));

        var mesh = file.Objects[2].Children[1];
        Assert.Equal("Mesh", mesh.Template);
        Assert.Equal("Quad", mesh.Name);
        Assert.Equal(["nVertices", "vertices", "nFaces", "faces"], mesh.Values.Select(v => v.Name));
        Assert.Equal(["DWORD", "Vector", "DWORD", "MeshFace"], mesh.Values.Select(v => v.Type));
        Assert.Equal(XValueKind.Integer, mesh.Values[0].Kind);
        Assert.Equal(XValueKind.Array, mesh.Values[1].Kind);
        Assert.Equal(4, mesh["nVertices"].AsInt());

        var vertices = mesh["vertices"].Items;
        Assert.Equal(4, vertices.Count);
        Assert.Equal(XValueKind.Struct, vertices[2].Kind);
        Assert.Equal(["x", "y", "z"], vertices[2].Items.Select(v => v.Name));
        Assert.Equal("FLOAT", vertices[2]["x"].Type);
        Assert.Equal(XValueKind.Float, vertices[2]["x"].Kind);
        Assert.Equal((1f, 1f, 0f), (vertices[2]["x"].AsFloat(), vertices[2]["y"].AsFloat(), vertices[2]["z"].AsFloat()));

        var faces = mesh["faces"].Items;
        Assert.Equal([0, 1, 2], Ints(faces[0]["faceVertexIndices"]));
        Assert.Equal([0, 1, 2, 3], Ints(faces[1]["faceVertexIndices"]));

        var matrix = file.Objects[2].Children[0]["frameMatrix"]["matrix"];
        Assert.Equal(16, matrix.Items.Count);
        Assert.Equal([2f, 3f, 4f, 1f], Floats(matrix)[12..]);
    }

    [Fact]
    public void Header_values_and_a_string_member()
    {
        var file = Parse(MeshText);
        var header = file.Objects[0];
        Assert.Equal([1, 0, 1], header.Values.Select(v => v.AsInt()));
        Assert.Equal(["WORD", "WORD", "DWORD"], header.Values.Select(v => v.Type));

        var texture = file.Objects[1].Children.Single();
        Assert.Equal("TextureFilename", texture.Template);
        Assert.Equal(XValueKind.String, texture["filename"].Kind);
        Assert.Equal("red.bmp", texture["filename"].String);
    }

    [Fact]
    public void A_reference_by_name_resolves_to_the_named_object()
    {
        var file = Parse(MeshText);
        var list = file.Objects[2].Children[1].Children.Single();
        Assert.Equal("MeshMaterialList", list.Template);
        Assert.Equal([0, 0], Ints(list["faceIndexes"]));

        var reference = list.Children.Single();
        Assert.True(reference.IsReference);
        Assert.Equal("", reference.Template);
        Assert.Equal("Red", reference.Name);
        Assert.Same(file.Objects[1], reference.Target);
        Assert.Same(file.Objects[1], reference.Resolved);
        Assert.Same(list, list.Resolved);
        Assert.Equal("Material", reference.Resolved!.Template);
    }

    [Fact]
    public void A_reference_may_point_forward_and_an_unknown_name_stays_unresolved()
    {
        var file = Parse("""
            xof 0302txt 0032
            AnimationSet Walk {
              Animation { { Hip } { Nobody } }
            }
            Frame Hip { }
            """);
        var refs = file.Objects[0].Children[0].Children;
        Assert.Same(file.Objects[1], refs[0].Target);
        Assert.True(refs[1].IsReference);
        Assert.Null(refs[1].Target);
        Assert.Null(refs[1].Resolved);
    }

    [Fact]
    public void Objects_named_lists_every_object_of_a_name_in_document_order()
    {
        // 747.X names a Material, a Frame and a Mesh all x3dc_2; references resolve to the first (see XFile).
        var file = Parse("""
            xof 0302txt 0032
            Material Same { 1;1;1;1;; 0; 0;0;0;; 0;0;0;; }
            Frame Same { Mesh Same { 0;; 0;; } }
            Frame Other { { Same } }
            """);
        Assert.Equal(["Material", "Frame", "Mesh"], file.ObjectsNamed("Same").Select(o => o.Template));
        Assert.Equal("Material", file.Objects[2].Children[0].Target!.Template);
        Assert.Equal(4, file.AllObjects().Count());
    }

    [Fact]
    public void Comments_tabs_and_every_kind_of_line_end_are_accepted()
    {
        var text = "xof 0302txt 0032\r// a comment { not an object\r\nHeader\t{ # another\n\t1;\r 0;\n 1; // trailing\r\n}\r";
        var header = Parse(text).Objects.Single();
        Assert.Equal([1, 0, 1], header.Values.Select(v => v.AsInt()));
    }

    [Fact]
    public void Separators_may_be_missing_or_doubled()
    {
        // Exporters leave out final separators or write too many; DirectX's parser read the values in order.
        var file = Parse("""
            xof 0302txt 0032
            Mesh {
              3
              0 0 0, 1 0 0;; 0 1 0
              1
              3 0 1 2
            }
            """);
        var mesh = file.Objects.Single();
        Assert.Equal(3, mesh["vertices"].Items.Count);
        Assert.Equal([0f, 1f, 0f], Floats(mesh["vertices"].Items[2]));
        Assert.Equal([0, 1, 2], Ints(mesh["faces"].Items[0]["faceVertexIndices"]));
    }

    [Fact]
    public void Values_beyond_the_template_are_ignored()
    {
        // room.X writes MeshFaceWraps with one Boolean2d per face though the template holds a single one.
        var file = Parse("""
            xof 0302txt 0032
            MeshFaceWraps { 3; 0;; 1;;, 0;; 0;;, 1;; 1;;; }
            """);
        var wraps = file.Objects.Single();
        Assert.Equal(3, wraps["nFaceWrapValues"].AsInt());
        Assert.Equal(0, wraps["faceWrapValues"]["u"]["truefalse"].AsInt());
        Assert.Equal(1, wraps["faceWrapValues"]["v"]["truefalse"].AsInt());
        Assert.Empty(wraps.Children);
    }

    [Fact]
    public void Numbers_written_by_the_C_runtime_for_NaN_and_infinity_are_read()
    {
        var file = Parse("""
            xof 0302txt 0032
            Vector { 1.#QNAN0; -1.#IND00; 1.#INF00; }
            Vector { -1.#INF00; 2.5E+00; -3; }
            """);
        Assert.True(float.IsNaN(file.Objects[0]["x"].AsFloat()));
        Assert.True(float.IsNaN(file.Objects[0]["y"].AsFloat()));
        Assert.Equal(float.PositiveInfinity, file.Objects[0]["z"].AsFloat());
        Assert.Equal([float.NegativeInfinity, 2.5f, -3f], file.Objects[1].Values.Select(v => v.AsFloat()));
    }

    [Fact]
    public void Template_names_are_matched_ignoring_case_and_reported_as_declared()
    {
        // si/fps/interior.X writes TextureFileName.
        var file = Parse("""
            xof 0302txt 0032
            material M { 1;1;1;1;; 0; 0;0;0;; 0;0;0;; TextureFileName { "a.bmp"; } }
            """);
        var material = file.Objects.Single();
        Assert.Equal("Material", material.Template);
        Assert.Equal("TextureFilename", material.Children.Single().Template);
        Assert.Equal(new Guid("A42790E1-7810-11cf-8F52-0040333594A3"), material.Children[0].TemplateGuid);
    }

    [Fact]
    public void A_file_declares_new_templates_and_overrides_built_in_ones()
    {
        var file = Parse("""
            xof 0303txt 0032
            template VertexDuplicationIndices {
             <b8d65549-d7c9-4995-89cf-53a9a8b031e3>
             DWORD nIndices;
             DWORD nOriginalVertices;
             array DWORD indices[nIndices];
            }
            template Vector {
             <3D82AB5E-62DA-11cf-AB39-0020AF71E433>
             DOUBLE a; SDWORD b; SWORD c; UCHAR d;
            }
            template Grid { <11111111-2222-3333-4444-555555555555> DWORD w; DWORD h; array WORD cells[h][w]; array CHAR tag[2]; }
            VertexDuplicationIndices { 3; 2; 0, 1, 0;; }
            Vector { 0.25; -7; -2; 200; }
            Grid G { 3; 2; 1,2,3,4,5,6; 65,66; }
            """);
        Assert.Equal(["VertexDuplicationIndices", "Vector", "Grid"], file.Templates.Select(t => t.Name));
        Assert.Equal([0, 1, 0], Ints(file.Objects[0]["indices"]));
        Assert.Equal(["a", "b", "c", "d"], file.Objects[1].Values.Select(v => v.Name));
        Assert.Equal(-7, file.Objects[1]["b"].AsInt());
        Assert.Equal(0.25, file.Objects[1]["a"].Float);
        Assert.Equal([1, 2, 3, 4, 5, 6], Ints(file.Objects[2]["cells"]));
        Assert.Equal([65, 66], Ints(file.Objects[2]["tag"]));
    }

    [Fact]
    public void An_unknown_text_object_is_kept_opaque_with_its_raw_text()
    {
        var file = Parse("""
            xof 0302txt 0032
            Frame F {
              Strange S { 1; 2; { nested "}" } }
              Mesh { 0;; 0;; }
            }
            """);
        var frame = file.Objects.Single();
        var strange = frame.Children[0];
        Assert.True(strange.IsOpaque);
        Assert.Equal("Strange", strange.Template);
        Assert.Equal("S", strange.Name);
        Assert.Equal(" 1; 2; { nested \"}\" } ", strange.RawText);
        Assert.Empty(strange.Values);
        Assert.Equal("Mesh", frame.Children[1].Template);
    }

    [Fact]
    public void An_object_of_a_template_with_an_unknown_member_type_is_opaque()
    {
        var file = Parse("""
            xof 0302txt 0032
            template Broken { <11111111-2222-3333-4444-555555555556> Missing m; }
            Broken { 1; }
            Header { 1; 0; 1; }
            """);
        Assert.True(file.Objects[0].IsOpaque);
        Assert.Equal("Broken", file.Objects[0].Template);
        Assert.Equal("Header", file.Objects[1].Template);
    }

    [Fact]
    public void Object_guids_and_reference_guids_are_accepted()
    {
        var file = Parse("""
            xof 0302txt 0032
            Frame A { <12345678-1234-1234-1234-123456789abc> }
            Frame B { { A <12345678-1234-1234-1234-123456789abc> } }
            """);
        Assert.Same(file.Objects[0], file.Objects[1].Children.Single().Target);
    }

    [Fact]
    public void An_object_name_may_look_like_a_number()
    {
        var file = Parse("xof 0302txt 0032\nFrame 01 { Frame 2.5 { } }\n");
        Assert.Equal("01", file.Objects[0].Name);
        Assert.Equal("2.5", file.Objects[0].Children[0].Name);
    }

    [Fact]
    public void Text_errors_name_the_line()
    {
        Assert.Contains("line 3", Fails("xof 0302txt 0032\nHeader { 1; 0; 1; }\nMesh { 3; 0;0;0;, 1;0;0;, }\n"));
        Assert.Contains("line 2", Fails("xof 0302txt 0032\nMaterial { \"unterminated\n"));
    }

    // ---------------------------------------------------------------- binary form

    /// <summary>Writes binary <c>.x</c> tokens (DirectX File Format: WORD token codes, DWORD counts).</summary>
    sealed class BinaryX
    {
        readonly List<byte> _bytes = [];
        readonly int _floatSize;

        public BinaryX(string version = "0302", int floatSize = 32)
        {
            _floatSize = floatSize;
            _bytes.AddRange(Encoding.ASCII.GetBytes($"xof {version}bin {floatSize:0000}"));
        }

        public byte[] Bytes => [.. _bytes];

        BinaryX Word(int v) { _bytes.AddRange(BitConverter.GetBytes((ushort)v)); return this; }
        BinaryX Dword(uint v) { _bytes.AddRange(BitConverter.GetBytes(v)); return this; }

        public BinaryX Name(string s) { Word(1).Dword((uint)s.Length); _bytes.AddRange(Encoding.Latin1.GetBytes(s)); return this; }
        public BinaryX String(string s) { Word(2).Dword((uint)s.Length); _bytes.AddRange(Encoding.Latin1.GetBytes(s)); return Word(20); }
        public BinaryX Integer(uint v) => Word(3).Dword(v);
        public BinaryX Guid(Guid g) { Word(5); _bytes.AddRange(g.ToByteArray()); return this; }
        public BinaryX Ints(params uint[] values)
        {
            Word(6).Dword((uint)values.Length);
            foreach (var v in values) Dword(v);
            return this;
        }
        public BinaryX Floats(params double[] values)
        {
            Word(7).Dword((uint)values.Length);
            foreach (var v in values)
                _bytes.AddRange(_floatSize == 64 ? BitConverter.GetBytes(v) : BitConverter.GetBytes((float)v));
            return this;
        }
        public BinaryX Open() => Word(10);
        public BinaryX Close() => Word(11);
        public BinaryX OBracket() => Word(14);
        public BinaryX CBracket() => Word(15);
        public BinaryX Dot() => Word(18);
        public BinaryX Semicolon() => Word(20);
        public BinaryX Template() => Word(31);
        public BinaryX Type(int code) => Word(code);
        public BinaryX Array() => Word(52);
        public BinaryX Raw(params byte[] bytes) { _bytes.AddRange(bytes); return this; }
    }

    const int Dword = 41, Float = 42;

    static BinaryX BinaryMesh(BinaryX x) => x
        .Name("Material").Name("Red").Open()
        .Floats(1, 0, 0, 1, 5, 0, 0, 0, 0, 0, 0)
        .Name("TextureFilename").Open().String("red.bmp").Close()
        .Close()
        .Name("Frame").Name("Root").Open()
        .Name("Mesh").Name("Quad").Open()
        .Ints(4).Floats(0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0)
        .Ints(2, 3, 0, 1, 2, 4, 0, 1, 2, 3)
        .Name("MeshMaterialList").Open().Ints(1, 2, 0, 0).Open().Name("Red").Close().Close()
        .Close()
        .Close();

    [Theory]
    [InlineData(32)]
    [InlineData(64)]
    public void A_binary_mesh_maps_its_lists_onto_the_template(int floatSize)
    {
        var file = XFile.Parse(BinaryMesh(new BinaryX(floatSize: floatSize)).Bytes, out var error);
        Assert.True(file is not null, error);
        var material = file!.Objects[0];
        Assert.Equal("Material", material.Template);
        Assert.Equal(1f, material["faceColor"]["red"].AsFloat());
        Assert.Equal(5f, material["power"].AsFloat());
        Assert.Equal("red.bmp", material.Children.Single()["filename"].String);

        var mesh = file.Objects[1].Children.Single();
        Assert.Equal("Quad", mesh.Name);
        Assert.Equal(4, mesh["nVertices"].AsInt());
        Assert.Equal([1f, 1f, 0f], Floats(mesh["vertices"].Items[2]));
        Assert.Equal(XValueKind.Float, mesh["vertices"].Items[2]["x"].Kind);
        Assert.Equal([0, 1, 2, 3], Ints(mesh["faces"].Items[1]["faceVertexIndices"]));

        var list = mesh.Children.Single();
        Assert.Equal([0, 0], Ints(list["faceIndexes"]));
        Assert.Same(material, list.Children.Single().Target);
    }

    [Fact]
    public void A_binary_file_declares_templates()
    {
        var bytes = new BinaryX("0303")
            .Template().Name("Pair").Open().Guid(new Guid("11111111-2222-3333-4444-555555555555"))
            .Type(Dword).Name("n").Semicolon()
            .Array().Type(Float).Name("values").OBracket().Name("n").CBracket().Semicolon()
            .Array().Type(Dword).Name("fixedTwo").OBracket().Integer(2).CBracket().Semicolon()
            .Name("Vector").Name("where").Semicolon()
            .OBracket().Dot().Dot().Dot().CBracket()
            .Close()
            .Name("Pair").Open().Ints(2).Floats(0.5, 1.5).Ints(7, 8).Floats(1, 2, 3)
            .Name("Frame").Open().Close()
            .Close()
            .Bytes;
        var file = XFile.Parse(bytes, out var error);
        Assert.True(file is not null, error);
        Assert.Equal("Pair", file!.Templates.Single().Name);
        var pair = file.Objects.Single();
        Assert.Equal([0.5f, 1.5f], Floats(pair["values"]));
        Assert.Equal([7, 8], Ints(pair["fixedTwo"]));
        Assert.Equal([1f, 2f, 3f], Floats(pair["where"]));
        Assert.Equal("Frame", pair.Children.Single().Template);
    }

    [Fact]
    public void An_unknown_binary_object_keeps_its_values_untyped()
    {
        var bytes = new BinaryX()
            .Name("Frame").Open()
            .Name("Strange").Name("S").Open().Ints(1, 2).Floats(0.5).String("s")
            .Name("Header").Open().Ints(1, 0, 1).Close()
            .Close()
            .Close()
            .Bytes;
        var file = XFile.Parse(bytes, out var error);
        Assert.True(file is not null, error);
        var strange = file!.Objects[0].Children.Single();
        Assert.True(strange.IsOpaque);
        Assert.Equal("Strange", strange.Template);
        Assert.Equal("S", strange.Name);
        Assert.Equal([XValueKind.Integer, XValueKind.Integer, XValueKind.Float, XValueKind.String],
            strange.Values.Select(v => v.Kind));
        Assert.Equal("s", strange.Values[3].String);
        Assert.Equal("Header", strange.Children.Single().Template);
    }

    [Fact]
    public void Binary_errors_name_the_offset()
    {
        var bytes = new BinaryX().Name("Header").Open().Raw(0x63, 0x00).Bytes;
        Assert.Contains("offset", Fails(bytes));
    }

    // ---------------------------------------------------------------- Review Focus 1: broken and hostile files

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

    static void RefusedWithoutAllocating(byte[] data)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        var file = XFile.Parse(data, out var error);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Null(file);
        Assert.NotNull(error);
        Assert.True(allocated < 1 << 20, $"allocated {allocated} bytes");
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

    // ---------------------------------------------------------------- built-in templates

    [Fact]
    public void Built_in_templates_include_the_standard_set()
    {
        string[] names = ["Header", "Vector", "Coords2d", "Matrix4x4", "ColorRGBA", "ColorRGB", "IndexedColor", "Boolean",
            "Boolean2d", "MaterialWrap", "TextureFilename", "Material", "MeshFace", "MeshFaceWraps", "MeshTextureCoords",
            "MeshMaterialList", "MeshNormals", "MeshVertexColors", "Mesh", "FrameTransformMatrix", "Frame", "FloatKeys",
            "TimedFloatKeys", "AnimationKey", "AnimationOptions", "Animation", "AnimationSet"];
        foreach (var name in names)
            Assert.True(XTemplate.BuiltIn.ContainsKey(name), name);
        Assert.Equal(new Guid("3D82AB44-62DA-11cf-AB39-0020AF71E433"), XTemplate.BuiltIn["Mesh"].Guid);
        Assert.True(XTemplate.BuiltIn["Frame"].IsOpen);
        Assert.False(XTemplate.BuiltIn["Vector"].IsOpen);
    }
}
