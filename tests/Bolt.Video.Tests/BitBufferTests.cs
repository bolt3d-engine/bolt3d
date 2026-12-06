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
    public void Reads_of_every_width_at_every_offset_agree_with_bit_by_bit_reading()
    {
        var bytes = new byte[256];
        new Random(3).NextBytes(bytes);
        var random = new Random(4);
        var buffer = With(bytes);
        var position = 0;
        while (true)
        {
            var bits = random.Next(0, 33);
            if (position + bits > bytes.Length * 8) break;
            long expected = 0;
            for (var i = 0; i < bits; i++)
            {
                var at = position + i;
                expected = (expected << 1) | (uint)((bytes[at >> 3] >> (7 - (at & 7))) & 1);
            }
            var peeked = buffer.Peek(bits);
            Assert.Equal(unchecked((int)expected), buffer.Read(bits));
            Assert.Equal(unchecked((int)expected), peeked);
            position += bits;
        }
    }

    [Fact]
    public void ReadBit_reads_one_bit_at_a_time_and_throws_at_the_end()
    {
        var buffer = With(0xA0);
        int[] expected = [1, 0, 1, 0, 0, 0, 0, 0];
        foreach (var bit in expected) Assert.Equal(bit, buffer.ReadBit());
        Assert.Throws<EndOfStreamException>(() => buffer.ReadBit());
    }

    [Fact]
    public void ReadBit_loads_more_when_the_buffer_is_dry()
    {
        var buffer = new BitBuffer(64);
        var loaded = false;
        buffer.Load = b =>
        {
            if (loaded) return false;
            loaded = true;
            b.Write([0x80]);
            return true;
        };
        Assert.Equal(1, buffer.ReadBit());
        Assert.True(loaded);
    }

    [Fact]
    public void Peek_does_not_move_and_throws_when_bits_are_missing()
    {
        var buffer = With(0xAB, 0xCD);
        buffer.Skip(4);
        Assert.Equal(0xBC, buffer.Peek(8));
        Assert.Equal(0xBC, buffer.Read(8));
        Assert.Throws<EndOfStreamException>(() => buffer.Peek(5));
        Assert.Equal(0xD, buffer.Read(4));
    }

    [Fact]
    public void LookAhead_keeps_loaded_bytes_and_moves_the_reader_back()
    {
        var chunks = new Queue<byte[]>([[0x12, 0, 0], [1, 0xB8, 0x34]]);
        var buffer = new BitBuffer(64) { Load = b => chunks.TryDequeue(out var chunk) && Write(b, chunk) };
        Assert.Equal(0x1, buffer.Read(4));
        Assert.True(buffer.LookAhead(b => b.FindStartCode(0xB8) && b.Read(8) == 0x34));
        Assert.Equal(0x2, buffer.Read(4));
        Assert.True(buffer.FindStartCode(0xB8));
        Assert.Throws<InvalidDataException>(() => new BitBuffer(4) { Load = b => Write(b, [0, 0, 0]) }
            .LookAhead(b => b.FindStartCode(0xB8)));

        static bool Write(BitBuffer buffer, byte[] bytes)
        {
            buffer.Write(bytes);
            return true;
        }
    }

    [Fact]
    public void EndSignalled_is_set_by_SignalEnd_and_cleared_by_Write()
    {
        var buffer = With(1);
        Assert.False(buffer.EndSignalled);
        buffer.SignalEnd();
        Assert.True(buffer.EndSignalled);
        Assert.False(buffer.Ended);
        buffer.Write([2]);
        Assert.False(buffer.EndSignalled);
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

    [Fact]
    public void Looking_ahead_for_every_picture_does_not_fill_the_buffer_with_read_bytes()
    {
        // As the video decoder does per picture: find a picture start, then look for the next one. The look-ahead is
        // then the only caller that loads, so bytes already read must not pile up (the gate clip hit the limit).
        var buffer = new BitBuffer(1024);
        var chunks = 0;
        buffer.Load = b =>
        {
            if (chunks == 500) { b.SignalEnd(); return false; }
            chunks++;
            var chunk = new byte[100];
            chunk[2] = 1; // 00 00 01 00: a picture start code
            b.Write(chunk);
            return true;
        };
        var pictures = 0;
        while (buffer.FindStartCode(0))
        {
            pictures++;
            buffer.HasStartCode(0);
        }
        Assert.Equal(500, pictures);
    }
}
