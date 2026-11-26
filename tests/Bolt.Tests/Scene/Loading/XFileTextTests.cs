using System.Text;
using Bolt.Scene.Loading;
using static Bolt.Tests.Scene.Loading.XFileTestKit;

namespace Bolt.Tests.Scene.Loading;

/// <summary><see cref="XFile"/>: the text form, one small hand-written file per construct.</summary>
public sealed class XFileTextTests
{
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

    // 747.X (and ship.x) give a Material, a Frame and a Mesh one name, and refer to the Material from a
    // MeshMaterialList and to the Frame from an Animation. Here the Frame comes first.
    const string SharedNames = """
        xof 0302txt 0032
        Frame x3dc_2 {
          Mesh x3dc_2 {
            3; 0;0;0;, 1;0;0;, 0;1;0;;
            1; 3; 0, 1, 2;;
            MeshMaterialList { 1; 1; 0;; { x3dc_2 } }
          }
        }
        Material x3dc_2 { 1;0;0;1;; 0; 0;0;0;; 0;0;0;; }
        AnimationSet { Animation { { x3dc_2 } AnimationKey { 2; 1; 0; 3; 1, 2, 3;;; } } }
        """;

    [Fact]
    public void A_reference_resolves_to_the_first_object_of_its_exact_name_whatever_the_restrictions()
    {
        // Confirmed on Blitz3D 1.98: a MeshMaterialList's { A } with Frame A before Material A gives the mesh no
        // material (DirectX handed the loader the frame), and { a } finds nothing.
        var file = Parse(SharedNames);
        var list = file.AllObjects().Single(o => o.Template == "MeshMaterialList");
        Assert.Equal("Frame", list.Children.Single().Target!.Template);
        Assert.Equal("Material", list.Children.Single().ResolveAs("Material")!.Template);

        var lower = Parse("xof 0302txt 0032\nMaterial A { 1;0;0;1;; 0; 0;0;0;; 0;0;0;; }\nFrame { { a } }\n");
        Assert.Null(lower.Objects[1].Children.Single().Target);
    }

    [Fact]
    public void A_reference_in_an_open_template_resolves_to_the_first_of_its_name_and_can_ask_for_a_template()
    {
        var file = Parse(SharedNames);
        var reference = file.AllObjects().Single(o => o.Template == "Animation").Children[0];
        Assert.Equal("Frame", reference.Target!.Template);
        Assert.Equal(["Frame", "Mesh", "Material"], reference.Candidates.Select(c => c.Template));
        Assert.Equal("Material", reference.ResolveAs("Material")!.Template);
        Assert.Equal("Mesh", reference.ResolveAs("mesh")!.Template);
        Assert.Null(reference.ResolveAs("Header"));
        Assert.Same(file.Objects[0], reference.ResolveAs("Frame"));
    }

    [Fact]
    public void A_reference_by_guid_alone_resolves_to_the_object_with_that_guid_and_keeps_it()
    {
        var file = Parse("""
            xof 0302txt 0032
            Material Red <11111111-2222-3333-4444-555555555565> { 1;0;0;1;; 0; 0;0;0;; 0;0;0;; }
            Frame { { <11111111-2222-3333-4444-555555555565> } { Red <11111111-2222-3333-4444-555555555565> } }
            """);
        var guid = new Guid("11111111-2222-3333-4444-555555555565");
        Assert.Equal(guid, file.Objects[0].ObjectGuid);
        var refs = file.Objects[1].Children;
        Assert.Equal(guid, refs[0].ObjectGuid);
        Assert.Same(file.Objects[0], refs[0].Target);
        Assert.Same(file.Objects[0], refs[1].Target);
    }
}
