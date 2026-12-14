using System.Buffers.Binary;

namespace Bolt.Export.Packaging.Mac;

/// <summary>The two things the packager reads from Mach-O files: whether a file is one (it is signed on its own before the
/// bundle), and the lowest macOS version it was built for (the bundle's <c>LSMinimumSystemVersion</c>).</summary>
internal static class MachO
{
    const uint Magic64 = 0xFEEDFACF, Magic32 = 0xFEEDFACE, FatMagic = 0xCAFEBABE, FatMagic64 = 0xCAFEBABF;
    const uint BuildVersion = 0x32, VersionMinMacOS = 0x24;

    public static bool IsMachO(string file)
    {
        Span<byte> head = stackalloc byte[4];
        using var stream = File.OpenRead(file);
        if (stream.ReadAtLeast(head, 4, throwOnEndOfStream: false) < 4) return false;
        var big = BinaryPrimitives.ReadUInt32BigEndian(head);
        var little = BinaryPrimitives.ReadUInt32LittleEndian(head);
        return big is FatMagic or FatMagic64 || little is Magic64 or Magic32;
    }

    /// <summary>The minimum macOS version of a Mach-O file (the first slice of a universal one), as "12.0"; null if it
    /// names none or is not one.</summary>
    public static string? MinimumMacOS(string file)
    {
        var bytes = File.ReadAllBytes(file);
        if (bytes.Length < 32) return null;
        var start = 0;
        var fat = BinaryPrimitives.ReadUInt32BigEndian(bytes);
        if (fat == FatMagic) start = (int)BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(8 + 8));
        else if (fat == FatMagic64) start = (int)BinaryPrimitives.ReadUInt64BigEndian(bytes.AsSpan(8 + 8));
        if (start < 0 || start + 32 > bytes.Length) return null;
        var magic = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(start));
        if (magic is not (Magic64 or Magic32)) return null;
        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(start + 16));
        var at = start + (magic == Magic64 ? 32 : 28);
        for (var i = 0; i < count && at + 16 <= bytes.Length; i++)
        {
            var command = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at));
            var size = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at + 4));
            // LC_BUILD_VERSION: platform, minos. LC_VERSION_MIN_MACOSX: version, sdk.
            if (command == BuildVersion) return Version(BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at + 12)));
            if (command == VersionMinMacOS) return Version(BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at + 8)));
            if (size <= 0) break;
            at += size;
        }
        return null;
    }

    /// <summary>xxxx.yy.zz in nibbles: 0x000C0000 is 12.0, 0x000E0100 is 14.1.</summary>
    static string Version(uint packed)
    {
        var text = $"{packed >> 16}.{(packed >> 8) & 0xFF}";
        return (packed & 0xFF) == 0 ? text : text + "." + (packed & 0xFF);
    }
}
