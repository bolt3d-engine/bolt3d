using System.IO.Compression;
using System.Text;
using Bolt.Scene.Loading;
using static Bolt.Tests.Scene.Loading.XFileTestKit;

namespace Bolt.Tests.Scene.Loading;

/// <summary><see cref="XFile"/>: compressed files (<c>tzip</c>, <c>bzip</c>), which DirectX's loader read and Blitz3D
/// with it. After the header: a DWORD with the size of the whole file once unpacked (header included), then blocks of
/// a WORD unpacked size, a WORD packed size (counting the signature), "CK" and raw deflate data, which may refer back
/// into the blocks before (MSZIP).</summary>
public sealed class XFileCompressedTests
{
    /// <summary>The plain form of a file as MSZIP blocks of <paramref name="blockSize"/> bytes, each packed on its own.</summary>
    static byte[] Compress(byte[] plain, int blockSize)
    {
        var format = Encoding.ASCII.GetString(plain, 8, 4) == "txt " ? "tzip" : "bzip";
        var output = new List<byte>(plain[..8]);
        output.AddRange(Encoding.ASCII.GetBytes(format));
        output.AddRange(plain[12..16]);
        output.AddRange(BitConverter.GetBytes((uint)plain.Length));
        for (var at = 16; at < plain.Length; at += blockSize)
        {
            var block = plain.AsSpan(at, Math.Min(blockSize, plain.Length - at));
            using var packed = new MemoryStream();
            using (var deflate = new DeflateStream(packed, CompressionLevel.Optimal, leaveOpen: true))
                deflate.Write(block);
            output.AddRange(BitConverter.GetBytes((ushort)block.Length));
            output.AddRange(BitConverter.GetBytes((ushort)(packed.Length + 2)));
            output.AddRange("CK"u8.ToArray());
            output.AddRange(packed.ToArray());
        }
        return [.. output];
    }

    /// <summary>Everything the parser gave, as text: two files that read the same give the same dump.</summary>
    static string Dump(XFile file)
    {
        var text = new StringBuilder($"{file.Version} {file.IsBinary} {file.FloatSize}\n");
        foreach (var template in file.Templates)
            text.Append("template ").Append(template.Name).Append('\n');
        void Write(XObject o, int depth)
        {
            text.Append(' ', depth * 2).Append(o.Template).Append(' ').Append(o.Name)
                .Append(o.IsReference ? $" -> {o.Target?.Name}" : "").Append(": ")
                .AppendJoin("; ", o.Values.Select(v => v.ToString())).Append('\n');
            foreach (var child in o.Children)
                Write(child, depth + 1);
        }
        foreach (var o in file.Objects)
            Write(o, 0);
        return text.ToString();
    }

    static XFile Parsed(byte[] data)
    {
        var file = XFile.Parse(data, out var error);
        Assert.True(file is not null, error);
        return file!;
    }

    [Theory]
    [InlineData(16)]
    [InlineData(100)]
    [InlineData(65_535)]
    public void A_compressed_text_file_reads_as_its_plain_form(int blockSize)
    {
        var plain = Encoding.Latin1.GetBytes(MeshText);
        var compressed = Compress(plain, blockSize);
        Assert.Equal("tzip", Encoding.ASCII.GetString(compressed, 8, 4));
        var file = Parsed(compressed);
        Assert.False(file.IsBinary);
        Assert.Equal(Dump(Parse(MeshText)), Dump(file));
    }

    [Theory]
    [InlineData(32)]
    [InlineData(4096)]
    public void A_compressed_binary_file_reads_as_its_plain_form(int blockSize)
    {
        var plain = BinaryMesh(new BinaryX("0303")).Bytes;
        var file = Parsed(Compress(plain, blockSize));
        Assert.True(file.IsBinary);
        Assert.Equal(Dump(Parsed(plain)), Dump(file));
    }

    // Compressed/synth-tzip.x is Oracle/synth.x in blocks of 256 bytes, each packed with the earlier data as its preset
    // dictionary, as DirectX writes them: four of its five blocks cannot be unpacked on their own (see
    // Compressed/README.md for how it was made).
    [Fact]
    public void Blocks_that_refer_back_into_earlier_blocks_are_read()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Scene", "Loading");
        var plain = File.ReadAllBytes(Path.Combine(folder, "Oracle", "synth.x"));
        var compressed = File.ReadAllBytes(Path.Combine(folder, "Compressed", "synth-tzip.x"));
        Assert.Equal("xof 0302tzip0032", Encoding.ASCII.GetString(compressed, 0, 16));
        Assert.Equal(Dump(Parsed(plain)), Dump(Parsed(compressed)));
    }

    [Fact]
    public void A_compressed_file_with_no_blocks_and_no_data_is_empty()
    {
        var file = Parsed([.. "xof 0303bzip0032"u8, 16, 0, 0, 0]);
        Assert.True(file.IsBinary);
        Assert.Empty(file.Objects);
    }

    [Fact]
    public void Every_truncation_of_a_compressed_file_is_refused_or_complete()
    {
        var full = Compress(Encoding.Latin1.GetBytes(MeshText), 64);
        for (var n = 0; n < full.Length; n++)
        {
            var file = XFile.Parse(full.AsSpan(0, n), out var error);
            Assert.True(file is null, $"prefix {n} parsed");
            Assert.False(string.IsNullOrEmpty(error), $"prefix {n}");
        }
    }

    [Fact]
    public void Damaged_compressed_files_are_refused()
    {
        var good = Compress(Encoding.Latin1.GetBytes(MeshText), 64);

        var signature = (byte[])good.Clone();
        signature[24] = (byte)'X';
        Assert.Contains("signature", Fails(signature));

        var garbage = (byte[])good.Clone();
        for (var i = 26; i < 40; i++) garbage[i] = 0xFF;
        Assert.Contains("compressed", Fails(garbage));

        var tooSmall = (byte[])good.Clone();
        BitConverter.GetBytes((uint)(BitConverter.ToUInt32(good, 16) - 1)).CopyTo(tooSmall, 16);
        Assert.Contains("size", Fails(tooSmall));

        var tooLarge = (byte[])good.Clone();
        BitConverter.GetBytes((uint)(BitConverter.ToUInt32(good, 16) + 1)).CopyTo(tooLarge, 16);
        Assert.Contains("size", Fails(tooLarge));

        var emptyBlock = (byte[])good.Clone();
        emptyBlock[20] = emptyBlock[21] = 0;
        Assert.Contains("block", Fails(emptyBlock));
    }

    [Theory]
    [InlineData(0xFFFF_FFFFu)]
    [InlineData(0x4000_0000u)]
    [InlineData(15u)]
    public void A_size_the_data_cannot_reach_is_refused_without_allocating(uint size)
    {
        var data = new List<byte>("xof 0302tzip0032"u8.ToArray());
        data.AddRange(BitConverter.GetBytes(size));
        data.AddRange([0xFF, 0xFF, 0x10, 0x00, (byte)'C', (byte)'K']);
        data.AddRange(new byte[14]);
        RefusedWithoutAllocating([.. data]);
    }
}
