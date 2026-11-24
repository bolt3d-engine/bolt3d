using System.Buffers.Binary;

namespace Bolt.Blitz;

/// <summary>A block of bytes a Blitz program owns (bbBank in bbbank.cpp).</summary>
public sealed class BlitzBank
{
    internal const string OutOfRange = "Offset out of range";

    /// <summary>The bytes. ResizeBank replaces this array with a new one, so do not keep a reference across a resize.</summary>
    public byte[] Data { get; private set; }

    internal BlitzBank(byte[] data) => Data = data;

    public int Size => Data.Length;

    /// <summary>Raises Blitz3D's debug-mode "Offset out of range" unless count bytes from offset lie inside the bank.
    /// A count of 0 touches nothing but still needs an offset from 0 to the size.</summary>
    internal void CheckRange(int offset, int count)
    {
        if (offset < 0 || count < 0 || (long)offset + count > Data.Length)
            throw new BlitzRuntimeException(OutOfRange);
    }

    internal void Resize(int size) => Data = BankCommands.Allocate(size, Data);
}

/// <summary>The bank commands of bbbank.cpp. Numbers are little-endian. Where Blitz3D release builds read or write wild memory
/// (bad handles, offsets outside the bank), these raise the error its debug builds raise.</summary>
[BlitzCommands]
public static class BankCommands
{
    const string NoBank = "bbBank does not exist";

    internal static BlitzBank Bank(BlitzRuntime runtime, int bank) => runtime.Handles.Get<BlitzBank>(bank, NoBank);

    /// <summary>A zero-filled array of the size, starting with what fits of <paramref name="old"/>.</summary>
    internal static byte[] Allocate(int size, byte[]? old = null)
    {
        // Blitz3D crashes on a negative size (CreateBank) or keeps a bank of negative size (ResizeBank).
        if (size < 0)
            throw new BlitzRuntimeException("Illegal bank size");
        byte[] data;
        try
        {
            data = new byte[size];
        }
        catch (Exception e) when (e is OutOfMemoryException or OverflowException)
        {
            throw new BlitzRuntimeException("Out of memory");
        }
        if (old is not null)
            old.AsSpan(0, Math.Min(old.Length, size)).CopyTo(data);
        return data;
    }

    [BlitzCommand] public static int CreateBank(BlitzRuntime runtime, int size = 0) =>
        runtime.Handles.Add(new BlitzBank(Allocate(size)));

    /// <summary>Frees the bank; as in Blitz3D, anything that is not a live bank is ignored.</summary>
    [BlitzCommand] public static void FreeBank(BlitzRuntime runtime, int bank)
    {
        var handles = runtime.Handles;
        if (handles.TryGet<BlitzBank>(bank, out _))
            handles.Remove(bank);
    }

    [BlitzCommand] public static int BankSize(BlitzRuntime runtime, int bank) => Bank(runtime, bank).Size;

    // Blitz3D keeps the old bytes and zeroes new ones only when the bank still fits its allocation; otherwise the new bytes are
    // uninitialised memory. They are always zero here.
    [BlitzCommand] public static void ResizeBank(BlitzRuntime runtime, int bank, int size) => Bank(runtime, bank).Resize(size);

    [BlitzCommand] public static void CopyBank(BlitzRuntime runtime, int src_bank, int src_offset, int dest_bank, int dest_offset, int count)
    {
        var source = Bank(runtime, src_bank);
        var destination = Bank(runtime, dest_bank);
        source.CheckRange(src_offset, count);
        destination.CheckRange(dest_offset, count);
        Array.Copy(source.Data, src_offset, destination.Data, dest_offset, count);   // handles overlap like memmove
    }

    static Span<byte> At(BlitzRuntime runtime, int bank, int offset, int width)
    {
        var b = Bank(runtime, bank);
        b.CheckRange(offset, width);
        return b.Data.AsSpan(offset, width);
    }

    [BlitzCommand] public static int PeekByte(BlitzRuntime runtime, int bank, int offset) => At(runtime, bank, offset, 1)[0];
    [BlitzCommand] public static int PeekShort(BlitzRuntime runtime, int bank, int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(At(runtime, bank, offset, 2));
    [BlitzCommand] public static int PeekInt(BlitzRuntime runtime, int bank, int offset) =>
        BinaryPrimitives.ReadInt32LittleEndian(At(runtime, bank, offset, 4));
    [BlitzCommand] public static float PeekFloat(BlitzRuntime runtime, int bank, int offset) =>
        BinaryPrimitives.ReadSingleLittleEndian(At(runtime, bank, offset, 4));

    [BlitzCommand] public static void PokeByte(BlitzRuntime runtime, int bank, int offset, int value) =>
        At(runtime, bank, offset, 1)[0] = (byte)value;
    [BlitzCommand] public static void PokeShort(BlitzRuntime runtime, int bank, int offset, int value) =>
        BinaryPrimitives.WriteUInt16LittleEndian(At(runtime, bank, offset, 2), (ushort)value);
    [BlitzCommand] public static void PokeInt(BlitzRuntime runtime, int bank, int offset, int value) =>
        BinaryPrimitives.WriteInt32LittleEndian(At(runtime, bank, offset, 4), value);
    [BlitzCommand] public static void PokeFloat(BlitzRuntime runtime, int bank, int offset, float value) =>
        BinaryPrimitives.WriteSingleLittleEndian(At(runtime, bank, offset, 4), value);
}
