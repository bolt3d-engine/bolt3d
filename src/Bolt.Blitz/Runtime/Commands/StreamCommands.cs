using System.Buffers.Binary;
using System.Text;

namespace Bolt.Blitz;

/// <summary>Something Blitz can read and write bytes on (bbstream.cpp's bbStream). Files are streams; so can later be others.</summary>
public abstract class BlitzStream
{
    /// <summary>The handle the run knows this stream by.</summary>
    public int Handle { get; internal set; }

    /// <summary>Reads up to <paramref name="buffer"/>.Length bytes and returns how many were read; fewer only at the end.</summary>
    public abstract int Read(Span<byte> buffer);

    /// <summary>The next byte, or -1 at the end.</summary>
    public virtual int ReadByte()
    {
        Span<byte> one = stackalloc byte[1];
        return Read(one) == 1 ? one[0] : -1;
    }

    /// <summary>Writes the bytes and returns how many were written; a stream that cannot be written, or a write that fails, is silently ignored (0) as in Blitz3D.</summary>
    public abstract int Write(ReadOnlySpan<byte> bytes);

    public const int EofError = -1, EofNot = 0, EofOk = 1;

    /// <summary>bbStream::eof: 1 (EofOk) at the end, 0 (EofNot) when more can be read, -1 (EofError) when the stream is in error.</summary>
    public abstract int Eof { get; }

    /// <summary>What ReadAvail answers.</summary>
    public virtual int Available => 0;

    /// <summary>How many more bytes can be read, as far as the stream knows.</summary>
    public virtual long Remaining => 0;
}

/// <summary>The Eof, Read and Write commands of bbstream.cpp. Values are little-endian; strings are one byte per character.</summary>
[BlitzCommands]
public static class StreamCommands
{
    const string NoStream = "Stream does not exist";
    // Blitz3D allocates the length it reads, and fails when the memory is not there; this is where that is called here.
    const int LargestPaddedString = 64 * 1024 * 1024;
    const string OutOfMemory = "Out of memory";

    internal static BlitzStream Stream(BlitzRuntime runtime, int stream) => runtime.Handles.Get<BlitzStream>(stream, NoStream);

    [BlitzCommand] public static int Eof(BlitzRuntime runtime, int stream) => Stream(runtime, stream).Eof;
    [BlitzCommand] public static int ReadAvail(BlitzRuntime runtime, int stream) => Stream(runtime, stream).Available;

    /// <summary>Reads count bytes as one little-endian number; bytes that were not there read as 0.</summary>
    static int ReadNumber(BlitzStream stream, int count)
    {
        Span<byte> bytes = stackalloc byte[4];
        bytes.Clear();
        stream.Read(bytes[..count]);
        return BinaryPrimitives.ReadInt32LittleEndian(bytes);
    }

    [BlitzCommand] public static int ReadByte(BlitzRuntime runtime, int stream) => ReadNumber(Stream(runtime, stream), 1);
    [BlitzCommand] public static int ReadShort(BlitzRuntime runtime, int stream) => ReadNumber(Stream(runtime, stream), 2);
    [BlitzCommand] public static int ReadInt(BlitzRuntime runtime, int stream) => ReadNumber(Stream(runtime, stream), 4);
    [BlitzCommand] public static float ReadFloat(BlitzRuntime runtime, int stream) =>
        BitConverter.Int32BitsToSingle(ReadNumber(Stream(runtime, stream), 4));

    [BlitzCommand] public static string ReadString(BlitzRuntime runtime, int stream)
    {
        var s = Stream(runtime, stream);
        Span<byte> header = stackalloc byte[4];
        header.Clear();
        if (s.Read(header) == 0)
            return "";
        var length = BinaryPrimitives.ReadInt32LittleEndian(header);
        if (length <= 0)
            return "";
        if (length > LargestPaddedString && length > s.Remaining)
            throw new BlitzRuntimeException(OutOfMemory);
        try
        {
            var buffer = new byte[length];                                   // what is not there reads as zero bytes
            return s.Read(buffer) == 0 ? "" : Encoding.Latin1.GetString(buffer);
        }
        catch (OutOfMemoryException)
        {
            throw new BlitzRuntimeException(OutOfMemory);
        }
    }

    [BlitzCommand] public static string ReadLine(BlitzRuntime runtime, int stream) =>
        ReadLineUpTo(Stream(runtime, stream), StringCommands.MaxLength);

    /// <summary>One line, at most <paramref name="longest"/> characters: a longer one is "Out of memory", as with the string commands.</summary>
    internal static string ReadLineUpTo(BlitzStream s, long longest)
    {
        var line = new StringBuilder();
        try
        {
            for (var c = s.ReadByte(); c >= 0 && c != '\n'; c = s.ReadByte())
            {
                if (c == '\r')
                    continue;
                if (line.Length >= longest)
                    throw new BlitzRuntimeException(OutOfMemory);
                line.Append((char)c);
            }
            return line.ToString();
        }
        catch (OutOfMemoryException)
        {
            throw new BlitzRuntimeException(OutOfMemory);
        }
    }

    [BlitzCommand] public static void WriteByte(BlitzRuntime runtime, int stream, int @byte) =>
        Stream(runtime, stream).Write([(byte)@byte]);

    [BlitzCommand] public static void WriteShort(BlitzRuntime runtime, int stream, int @short)
    {
        Span<byte> bytes = stackalloc byte[2];
        BinaryPrimitives.WriteInt16LittleEndian(bytes, (short)@short);
        Stream(runtime, stream).Write(bytes);
    }

    [BlitzCommand] public static void WriteInt(BlitzRuntime runtime, int stream, int @int)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, @int);
        Stream(runtime, stream).Write(bytes);
    }

    [BlitzCommand] public static void WriteFloat(BlitzRuntime runtime, int stream, float @float)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteSingleLittleEndian(bytes, @float);
        Stream(runtime, stream).Write(bytes);
    }

    [BlitzCommand] public static void WriteString(BlitzRuntime runtime, int stream, string @string)
    {
        var s = Stream(runtime, stream);
        var text = Encoding.Latin1.GetBytes(@string ?? "");
        var bytes = new byte[4 + text.Length];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, text.Length);
        text.CopyTo(bytes, 4);
        s.Write(bytes);
    }

    [BlitzCommand] public static void WriteLine(BlitzRuntime runtime, int stream, string @string)
    {
        var s = Stream(runtime, stream);
        var text = Encoding.Latin1.GetBytes(@string ?? "");
        var bytes = new byte[text.Length + 2];
        text.CopyTo(bytes, 0);
        bytes[^2] = 13;
        bytes[^1] = 10;
        s.Write(bytes);
    }

    /// <summary>Reads up to count bytes into the bank at offset; returns how many were read.</summary>
    [BlitzCommand] public static int ReadBytes(BlitzRuntime runtime, int bank, int file, int offset, int count)
    {
        var b = BankCommands.Bank(runtime, bank);
        b.CheckRange(offset, count);
        return Stream(runtime, file).Read(b.Data.AsSpan(offset, count));
    }

    /// <summary>Writes count bytes of the bank from offset; returns how many were written.</summary>
    [BlitzCommand] public static int WriteBytes(BlitzRuntime runtime, int bank, int file, int offset, int count)
    {
        var b = BankCommands.Bank(runtime, bank);
        b.CheckRange(offset, count);
        return Stream(runtime, file).Write(b.Data.AsSpan(offset, count));
    }

    [BlitzCommand] public static void CopyStream(BlitzRuntime runtime, int src_stream, int dest_stream, int buffer_size = 16384)
    {
        var source = Stream(runtime, src_stream);
        var destination = Stream(runtime, dest_stream);
        if (buffer_size < 1 || buffer_size > 1024 * 1024)
            throw new BlitzRuntimeException("Illegal buffer size");
        var buffer = new byte[buffer_size];
        // As in bbstream.cpp, nothing is copied into a stream that is at its end (a WriteFile stream always is).
        while (source.Eof == 0 && destination.Eof == 0)
        {
            var n = source.Read(buffer);
            destination.Write(buffer.AsSpan(0, n));
            if (n < buffer_size)
                break;
        }
    }
}
