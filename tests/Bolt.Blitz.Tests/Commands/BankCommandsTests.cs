namespace Bolt.Blitz.Tests.Commands;

// Values for the working cases were confirmed by running the same programs on Blitz3D 1.98 (through tools/BlitzOracle).
// Differences from the real thing, all deliberate:
//  - bad handles and offsets outside a bank raise the error Blitz3D's debug mode raises (release mode corrupts memory);
//    a peek or poke must have its whole width inside the bank (debug mode only checks the first byte);
//  - CreateBank or ResizeBank with a negative size raise an error (1.98 crashes, or keeps a bank of negative size);
//  - ResizeBank always zero-fills growth (1.98 leaves it uninitialised when the allocation has to move);
//  - FreeBank ignores anything that is not a live bank, as 1.98 does.
public sealed class BankCommandsTests : IDisposable
{
    readonly string root = Path.Combine(Path.GetTempPath(), "bolt-banks-" + Guid.NewGuid().ToString("N"));
    readonly BlitzRuntime rt;

    public BankCommandsTests()
    {
        Directory.CreateDirectory(root);
        rt = new BlitzRuntime(new TestHost(), new BlitzRunOptions { WorkingDirectory = root });
    }

    public void Dispose()
    {
        rt.State<FileState>().CloseAll();
        Directory.Delete(root, true);
    }

    int Create(int size) => BankCommands.CreateBank(rt, size);
    int Byte(int b, int o) => BankCommands.PeekByte(rt, b, o);
    string Bytes(int b) => string.Join(" ", Enumerable.Range(0, BankCommands.BankSize(rt, b)).Select(i => Byte(b, i)));
    string P(string name) => Path.Combine(root, name);
    int Fill(int size)
    {
        var b = Create(size);
        for (var i = 0; i < size; i++) BankCommands.PokeByte(rt, b, i, i + 1);
        return b;
    }
    static void Fails(Action action, string message) => Assert.Equal(message, Assert.Throws<BlitzRuntimeException>(action).BlitzMessage);

    [Fact] public void A_new_bank_has_its_size_and_zero_bytes()
    {
        var b = Create(5);
        Assert.NotEqual(0, b);
        Assert.Equal(5, BankCommands.BankSize(rt, b));
        Assert.Equal("0 0 0 0 0", Bytes(b));
        Assert.Equal(0, BankCommands.BankSize(rt, BankCommands.CreateBank(rt)));           // size defaults to 0
        Assert.Equal(0, BankCommands.BankSize(rt, Create(0)));
        Assert.NotEqual(Create(0), Create(0));
    }

    [Fact] public void PeekByte_and_PeekShort_are_unsigned_and_pokes_keep_the_low_bits()
    {
        var b = Create(16);
        BankCommands.PokeByte(rt, b, 0, 200);
        BankCommands.PokeByte(rt, b, 1, 300);
        BankCommands.PokeByte(rt, b, 2, -1);
        Assert.Equal([200, 44, 255], new[] { Byte(b, 0), Byte(b, 1), Byte(b, 2) });
        BankCommands.PokeShort(rt, b, 4, -1);
        Assert.Equal(65535, BankCommands.PeekShort(rt, b, 4));
        BankCommands.PokeShort(rt, b, 6, 70000);
        Assert.Equal(4464, BankCommands.PeekShort(rt, b, 6));
    }

    [Fact] public void Numbers_are_stored_little_endian()
    {
        var b = Create(8);
        BankCommands.PokeInt(rt, b, 0, 0x01020304);
        Assert.Equal([4, 3, 2, 1], new[] { Byte(b, 0), Byte(b, 1), Byte(b, 2), Byte(b, 3) });
        BankCommands.PokeShort(rt, b, 4, 0x0506);
        Assert.Equal([6, 5], new[] { Byte(b, 4), Byte(b, 5) });
        BankCommands.PokeInt(rt, b, 0, -2);
        Assert.Equal(-2, BankCommands.PeekInt(rt, b, 0));
        Assert.Equal(255, Byte(b, 3));
    }

    [Fact] public void Floats_round_trip_and_are_four_byte_singles()
    {
        var b = Create(8);
        BankCommands.PokeFloat(rt, b, 0, 1.5f);
        Assert.Equal(1.5f, BankCommands.PeekFloat(rt, b, 0));
        Assert.Equal(1069547520, BankCommands.PeekInt(rt, b, 0));
        BankCommands.PokeFloat(rt, b, 4, 0.1f);
        Assert.Equal(0.1f, BankCommands.PeekFloat(rt, b, 4));
        BankCommands.PokeInt(rt, b, 0, 0x7FC00000);
        Assert.True(float.IsNaN(BankCommands.PeekFloat(rt, b, 0)));
    }

    [Fact] public void Unaligned_peeks_overlap_the_neighbouring_bytes()
    {
        var b = Create(8);
        BankCommands.PokeInt(rt, b, 0, 0x11223344);
        BankCommands.PokeInt(rt, b, 4, 0x55667788);
        Assert.Equal(0x11, Byte(b, 3));
        Assert.Equal(0x1122, BankCommands.PeekShort(rt, b, 2));
        Assert.Equal(unchecked((int)0x88112233), BankCommands.PeekInt(rt, b, 1));
    }

    [Fact] public void ResizeBank_keeps_the_start_and_zero_fills_growth()
    {
        var b = Fill(8);
        BankCommands.ResizeBank(rt, b, 4);
        Assert.Equal(4, BankCommands.BankSize(rt, b));
        Assert.Equal("1 2 3 4", Bytes(b));
        BankCommands.ResizeBank(rt, b, 40);
        Assert.Equal(40, BankCommands.BankSize(rt, b));
        Assert.Equal("1 2 3 4" + string.Concat(Enumerable.Repeat(" 0", 36)), Bytes(b));
        BankCommands.ResizeBank(rt, b, 0);
        Assert.Equal(0, BankCommands.BankSize(rt, b));
        BankCommands.ResizeBank(rt, b, 3);
        Assert.Equal("0 0 0", Bytes(b));
    }

    [Fact] public void CopyBank_copies_between_banks_and_within_one_in_either_direction()
    {
        var a = Fill(8);
        var c = Create(8);
        BankCommands.CopyBank(rt, a, 2, c, 1, 4);
        Assert.Equal("0 3 4 5 6 0 0 0", Bytes(c));
        BankCommands.CopyBank(rt, a, 0, a, 2, 6);                      // forward overlap
        Assert.Equal("1 2 1 2 3 4 5 6", Bytes(a));
        a = Fill(8);
        BankCommands.CopyBank(rt, a, 2, a, 0, 6);                      // backward overlap
        Assert.Equal("3 4 5 6 7 8 7 8", Bytes(a));
        BankCommands.CopyBank(rt, a, 0, a, 0, 0);
        BankCommands.CopyBank(rt, a, 8, c, 8, 0);
        Assert.Equal("3 4 5 6 7 8 7 8", Bytes(a));
    }

    [Fact] public void Peeks_and_pokes_outside_the_bank_raise_the_debug_error()
    {
        var b = Create(4);
        Fails(() => BankCommands.PeekByte(rt, b, 4), "Offset out of range");
        Fails(() => BankCommands.PeekByte(rt, b, -1), "Offset out of range");
        Fails(() => BankCommands.PeekShort(rt, b, 3), "Offset out of range");
        Fails(() => BankCommands.PeekInt(rt, b, 1), "Offset out of range");
        Fails(() => BankCommands.PeekFloat(rt, b, 1), "Offset out of range");
        Fails(() => BankCommands.PokeByte(rt, b, 4, 1), "Offset out of range");
        Fails(() => BankCommands.PokeByte(rt, b, int.MinValue, 1), "Offset out of range");
        Fails(() => BankCommands.PokeShort(rt, b, 3, 1), "Offset out of range");
        Fails(() => BankCommands.PokeInt(rt, b, 1, 1), "Offset out of range");
        Fails(() => BankCommands.PokeInt(rt, b, int.MaxValue, 1), "Offset out of range");       // offset + width overflows
        Fails(() => BankCommands.PokeFloat(rt, b, -4, 1f), "Offset out of range");
        Fails(() => BankCommands.PeekByte(rt, Create(0), 0), "Offset out of range");
        Assert.Equal(0, BankCommands.PeekInt(rt, b, 0));
    }

    [Fact] public void CopyBank_outside_either_bank_raises_the_debug_error_and_copies_nothing()
    {
        var a = Fill(4);
        var c = Create(4);
        Fails(() => BankCommands.CopyBank(rt, a, 0, c, 1, 4), "Offset out of range");
        Fails(() => BankCommands.CopyBank(rt, a, 1, c, 0, 4), "Offset out of range");
        Fails(() => BankCommands.CopyBank(rt, a, -1, c, 0, 1), "Offset out of range");
        Fails(() => BankCommands.CopyBank(rt, a, 0, c, 0, -1), "Offset out of range");
        Fails(() => BankCommands.CopyBank(rt, a, 0, c, int.MaxValue, 2), "Offset out of range");
        Fails(() => BankCommands.CopyBank(rt, a, 0, c, 0, int.MaxValue), "Offset out of range");
        Assert.Equal("0 0 0 0", Bytes(c));
    }

    [Fact] public void Negative_and_absurd_sizes_raise_blitz_errors()
    {
        Fails(() => BankCommands.CreateBank(rt, -1), "Illegal bank size");
        Fails(() => BankCommands.CreateBank(rt, int.MinValue), "Illegal bank size");
        var b = Create(2);
        Fails(() => BankCommands.ResizeBank(rt, b, -1), "Illegal bank size");
        Assert.Equal(2, BankCommands.BankSize(rt, b));
        Assert.Throws<BlitzRuntimeException>(() => BankCommands.CreateBank(rt, int.MaxValue));
        Assert.Throws<BlitzRuntimeException>(() => BankCommands.ResizeBank(rt, b, int.MaxValue));
        Assert.Equal(2, BankCommands.BankSize(rt, b));
    }

    [Fact] public void Bad_handles_raise_the_bank_error()
    {
        var b = Create(4);
        BankCommands.FreeBank(rt, b);
        foreach (var h in new[] { 0, -1, 9999, b })                      // none, negative, never issued, freed
        {
            Fails(() => BankCommands.BankSize(rt, h), "bbBank does not exist");
            Fails(() => BankCommands.ResizeBank(rt, h, 1), "bbBank does not exist");
            Fails(() => BankCommands.PeekByte(rt, h, 0), "bbBank does not exist");
            Fails(() => BankCommands.PokeInt(rt, h, 0, 0), "bbBank does not exist");
            Fails(() => BankCommands.CopyBank(rt, h, 0, Create(1), 0, 1), "bbBank does not exist");
            Fails(() => BankCommands.CopyBank(rt, Create(1), 0, h, 0, 1), "bbBank does not exist");
        }
    }

    [Fact] public void A_handle_of_another_kind_is_not_a_bank_and_FreeBank_leaves_it_alone()
    {
        var f = FileCommands.WriteFile(rt, "k.bin");
        Fails(() => BankCommands.BankSize(rt, f), "bbBank does not exist");
        Fails(() => BankCommands.PeekByte(rt, f, 0), "bbBank does not exist");
        BankCommands.FreeBank(rt, f);
        StreamCommands.WriteByte(rt, f, 7);                              // still an open stream
        var b = Create(1);
        Fails(() => StreamCommands.Eof(rt, b), "Stream does not exist");
        FileCommands.CloseFile(rt, f);
        Assert.Equal([7], File.ReadAllBytes(P("k.bin")));
    }

    [Fact] public void FreeBank_ignores_what_is_not_a_live_bank()
    {
        var b = Create(1);
        BankCommands.FreeBank(rt, b);
        BankCommands.FreeBank(rt, b);
        BankCommands.FreeBank(rt, 0);
        BankCommands.FreeBank(rt, -5);
        BankCommands.FreeBank(rt, 12345);
    }

    [Fact] public void WriteBytes_then_ReadBytes_round_trip_through_a_file()
    {
        var src = Fill(8);
        var w = FileCommands.WriteFile(rt, "x.bin");
        Assert.Equal(8, StreamCommands.WriteBytes(rt, src, w, 0, 8));
        Assert.Equal(0, StreamCommands.WriteBytes(rt, src, w, 4, 0));
        Assert.Equal(2, StreamCommands.WriteBytes(rt, src, w, 6, 2));
        FileCommands.CloseFile(rt, w);
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 7, 8], File.ReadAllBytes(P("x.bin")));

        var dst = Create(12);
        var r = FileCommands.ReadFile(rt, "x.bin");
        Assert.Equal(5, StreamCommands.ReadBytes(rt, dst, r, 2, 5));
        Assert.Equal("0 0 1 2 3 4 5 0 0 0 0 0", Bytes(dst));
        Assert.Equal(0, StreamCommands.ReadBytes(rt, dst, r, 0, 0));
        Assert.Equal(5, StreamCommands.ReadBytes(rt, dst, r, 0, 12));           // only 5 left: a short count
        Assert.Equal(1, StreamCommands.Eof(rt, r));
        Assert.Equal(0, StreamCommands.ReadBytes(rt, dst, r, 0, 12));
        Assert.Equal("6 7 8 7 8 4 5 0 0 0 0 0", Bytes(dst));
        FileCommands.CloseFile(rt, r);
    }

    [Fact] public void Reading_a_write_only_file_or_writing_a_read_only_file_transfers_nothing()
    {
        File.WriteAllBytes(P("z.bin"), [1, 2, 3]);
        var b = Fill(4);
        var r = FileCommands.ReadFile(rt, "z.bin");
        Assert.Equal(0, StreamCommands.WriteBytes(rt, b, r, 0, 4));
        FileCommands.CloseFile(rt, r);
        var w = FileCommands.WriteFile(rt, "y.bin");
        Assert.Equal(0, StreamCommands.ReadBytes(rt, b, w, 0, 4));
        FileCommands.CloseFile(rt, w);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(P("z.bin")));
    }

    [Fact] public void ReadBytes_and_WriteBytes_check_the_bank_range_the_stream_and_the_bank()
    {
        var b = Fill(4);
        var f = FileCommands.WriteFile(rt, "q.bin");
        Fails(() => StreamCommands.ReadBytes(rt, b, f, 2, 3), "Offset out of range");
        Fails(() => StreamCommands.WriteBytes(rt, b, f, -1, 1), "Offset out of range");
        Fails(() => StreamCommands.WriteBytes(rt, b, f, 0, int.MaxValue), "Offset out of range");
        Fails(() => StreamCommands.ReadBytes(rt, b, f, int.MaxValue, 2), "Offset out of range");
        Fails(() => StreamCommands.ReadBytes(rt, b, f, 0, -1), "Offset out of range");
        Fails(() => StreamCommands.ReadBytes(rt, 0, f, 0, 1), "bbBank does not exist");
        Fails(() => StreamCommands.WriteBytes(rt, f, f, 0, 1), "bbBank does not exist");
        Fails(() => StreamCommands.ReadBytes(rt, b, 0, 0, 1), "Stream does not exist");
        Fails(() => StreamCommands.WriteBytes(rt, b, b, 0, 1), "Stream does not exist");
        FileCommands.CloseFile(rt, f);
        Assert.Empty(File.ReadAllBytes(P("q.bin")));
    }
}
