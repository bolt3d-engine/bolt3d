using System.Text;
using Bolt.Scene.Loading;

namespace Bolt.Tests.Scene.Loading;

/// <summary>Shared helpers of the <see cref="XFile"/> tests: parsing that must succeed or fail, a small text mesh,
/// a binary token writer and an allocation check.</summary>
internal static class XFileTestKit
{
    internal static XFile Parse(string text)
    {
        var file = XFile.Parse(Encoding.Latin1.GetBytes(text), out var error);
        Assert.True(file is not null, error);
        Assert.Null(error);
        return file!;
    }

    internal static string Fails(byte[] data)
    {
        var file = XFile.Parse(data, out var error);
        Assert.Null(file);
        Assert.False(string.IsNullOrEmpty(error));
        return error!;
    }

    internal static string Fails(string text) => Fails(Encoding.Latin1.GetBytes(text));

    internal static float[] Floats(XValue array) => [.. array.Items.Select(v => v.AsFloat())];

    internal static int[] Ints(XValue array) => [.. array.Items.Select(v => v.AsInt())];

    internal const string MeshText = """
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

    internal const int Dword = 41, Float = 42;

    internal static BinaryX BinaryMesh(BinaryX x) => x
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

    internal static void RefusedWithoutAllocating(byte[] data)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        var file = XFile.Parse(data, out var error);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Null(file);
        Assert.NotNull(error);
        Assert.True(allocated < 1 << 20, $"allocated {allocated} bytes");
    }
}

/// <summary>Writes binary <c>.x</c> tokens (DirectX File Format: WORD token codes, DWORD counts).</summary>
internal sealed class BinaryX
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
