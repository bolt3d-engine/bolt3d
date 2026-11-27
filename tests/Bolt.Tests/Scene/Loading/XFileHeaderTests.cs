using System.Text;
using Bolt.Scene.Loading;
using static Bolt.Tests.Scene.Loading.XFileTestKit;

namespace Bolt.Tests.Scene.Loading;

/// <summary><see cref="XFile"/>: headers (form, version, float size, compressed and bad ones) and the built-in templates.</summary>
public sealed class XFileHeaderTests
{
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
