using System.Text;
using Bolt.Scene.Loading;
using static Bolt.Tests.Scene.Loading.XFileTestKit;

namespace Bolt.Tests.Scene.Loading;

/// <summary><see cref="XFile"/>: the binary form, files written with <see cref="BinaryX"/>.</summary>
public sealed class XFileBinaryTests
{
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
}
