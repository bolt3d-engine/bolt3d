namespace Bolt.Video.Tests;

public class BitBufferTests
{
    private static BitBuffer With(params byte[] bytes)
    {
        var buffer = new BitBuffer(1024);
        buffer.Write(bytes);
        return buffer;
    }

    [Fact]
    public void Reads_bits_across_byte_borders()
    {
        var buffer = With(0xA5, 0x3C);
        Assert.Equal(0xA, buffer.Read(4));
        Assert.Equal(0x53, buffer.Read(8));
        Assert.Equal(0xC, buffer.Read(4));
    }

    [Fact]
    public void Read_past_the_end_throws_EndOfStream()
    {
        var buffer = With(0xFF);
        Assert.Throws<EndOfStreamException>(() => buffer.Read(9));
        Assert.Equal(0xFF, buffer.Read(8));
        Assert.Throws<EndOfStreamException>(() => buffer.Read(1));
    }

    [Fact]
    public void Write_past_the_limit_throws_InvalidData()
    {
        var buffer = new BitBuffer(8);
        var ex = Assert.Throws<InvalidDataException>(() => buffer.Write(new byte[16]));
        Assert.Equal("coded data exceeds the limit", ex.Message);
    }

    [Fact]
    public void Write_discards_the_bytes_already_read_before_checking_the_limit()
    {
        var buffer = new BitBuffer(8);
        buffer.Write(new byte[8]);
        buffer.Skip(64);
        buffer.Write(new byte[8]);
        Assert.True(buffer.Has(64));
    }

    [Fact]
    public void Load_is_asked_for_more_and_false_ends()
    {
        var buffer = new BitBuffer(64);
        var calls = 0;
        buffer.Load = b =>
        {
            if (calls == 3) return false;
            calls++;
            b.Write([0x11]);
            return true;
        };
        Assert.True(buffer.Has(24));
        Assert.False(buffer.Has(25));
    }

    [Fact]
    public void A_load_that_claims_success_but_writes_nothing_does_not_hang()
    {
        var buffer = new BitBuffer(64) { Load = _ => true };
        Assert.False(buffer.Has(8));
    }

    [Fact]
    public void NextStartCode_finds_codes_and_returns_minus_one_at_the_end()
    {
        var buffer = With(0, 0, 1, 0xB3, 0x77, 0, 0, 1, 0);
        Assert.Equal(0xB3, buffer.NextStartCode());
        Assert.Equal(0x00, buffer.NextStartCode());
        Assert.Equal(-1, buffer.NextStartCode());
    }

    [Fact]
    public void FindStartCode_skips_other_codes_and_HasStartCode_does_not_move()
    {
        var buffer = With(0, 0, 1, 0xB3, 0, 0, 1, 0xB8, 0, 0, 1, 0x01, 0xAA);
        Assert.True(buffer.HasStartCode(0xB8));
        Assert.False(buffer.HasStartCode(0x42));
        Assert.True(buffer.FindStartCode(0xB8));
        Assert.Equal(0x01, buffer.NextStartCode());
        Assert.False(buffer.FindStartCode(0xB8));
    }

    [Fact]
    public void Ended_needs_SignalEnd_and_every_bit_read()
    {
        var buffer = With(1, 2);
        Assert.False(buffer.Ended);
        buffer.SignalEnd();
        Assert.False(buffer.Ended);
        buffer.Read(16);
        Assert.True(buffer.Ended);
    }

    [Fact]
    public void PeekNonZero_does_not_move_and_Clear_forgets()
    {
        var buffer = With(0x00, 0x10);
        Assert.False(buffer.PeekNonZero(8));
        Assert.True(buffer.PeekNonZero(16));
        Assert.Equal(0x0010, buffer.Read(16));
        buffer.Clear();
        Assert.False(buffer.Has(1));
    }

    [Fact]
    public void Read_32_bits_and_zero_bits()
    {
        var buffer = With(0xDE, 0xAD, 0xBE, 0xEF, 0x01);
        Assert.Equal(0, buffer.Read(0));
        Assert.Equal(unchecked((int)0xDEADBEEF), buffer.Read(32));
        Assert.Equal(0, buffer.Read(7));
        Assert.Equal(1, buffer.Read(1));
    }

    [Fact]
    public void Skip_and_Align_move_the_reader()
    {
        var buffer = With(0xFF, 0x0F, 0xAB);
        buffer.Skip(3);
        buffer.Align();
        Assert.Equal(0x0F, buffer.Read(8));
        Assert.Throws<EndOfStreamException>(() => buffer.Skip(9));
    }
}
