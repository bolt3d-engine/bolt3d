using System.Buffers.Binary;
using System.Text;
using Bolt.Blitz.NetGame;

namespace Bolt.Blitz.Tests.NetGame;

// Bolt.Frame (graphics) is found first from this namespace; the alias, inside the namespace, wins.
using Frame = Bolt.Blitz.NetGame.Frame;

public class FrameCodecTests
{
    private static byte[] Fill(int length, byte value)
    {
        var bytes = new byte[length];
        Array.Fill(bytes, value);
        return bytes;
    }

    private static MachineInfo Machine(int number, int addressLength = 4) =>
        new(number, Fill(addressLength, (byte)number), 47700 + number, Fill(NetLimits.HashBytes, 7));

    private static Frame[] Samples() =>
    [
        new Hello(NetLimits.ProtocolVersion, "my game", 47701),
        new Hello(2, new string('é', 255), 0),
        new Welcome(2, Fill(NetLimits.SecretBytes, 1), Fill(NetLimits.GameIdBytes, 2),
            [Machine(1), Machine(2, 16)], [new PlayerInfo(NetLimits.PlayerId(1, 1), "ann"), new PlayerInfo(NetLimits.PlayerId(2, 5), "bob")]),
        new Welcome(1, Fill(NetLimits.SecretBytes, 1), Fill(NetLimits.GameIdBytes, 2), [], []),
        new Refuse(RefuseReason.GameFull),
        new PlayerCreated(NetLimits.PlayerId(3, 9), new string('é', 255)),
        new PlayerDeleted(NetLimits.PlayerId(3, 9)),
        new MachineJoined(Machine(4)),
        new MachineLeft(4),
        new Message(65537, 131073, -56, true, []),
        new Message(65537, 0, 127, false, [1, 2, 3]),
        new Message(65537, 131073, -56, true, Fill(NetLimits.MaxDataBytes, 9)),
        new Ping(),
        new Goodbye(),
        new Removed(),
        new Rejoin(1, 3, Fill(NetLimits.SecretBytes, 4), [new PlayerInfo(NetLimits.PlayerId(3, 1), "cy")]),
        new RejoinAccepted([Machine(1), Machine(3)], [new PlayerInfo(NetLimits.PlayerId(1, 1), "ann")]),
    ];

    public static TheoryData<int> SampleIndexes()
    {
        var data = new TheoryData<int>();
        for (var i = 0; i < Samples().Length; i++)
        {
            data.Add(i);
        }
        return data;
    }

    private static void AssertSame(Frame expected, Frame actual)
    {
        Assert.Equal(expected.GetType(), actual.GetType());
        switch (expected)
        {
            case Welcome w:
                var aw = (Welcome)actual;
                Assert.Equal(w.Machine, aw.Machine);
                Assert.Equal(w.Secret, aw.Secret);
                Assert.Equal(w.GameId, aw.GameId);
                AssertMachines(w.Machines, aw.Machines);
                Assert.Equal(w.Players, aw.Players);
                break;
            case MachineJoined j:
                AssertMachines([j.Machine], [((MachineJoined)actual).Machine]);
                break;
            case Message m:
                var am = (Message)actual;
                Assert.Equal((m.From, m.To, m.Type, m.Reliable), (am.From, am.To, am.Type, am.Reliable));
                Assert.True(m.Data.AsSpan().SequenceEqual(am.Data));
                break;
            case Rejoin r:
                var ar = (Rejoin)actual;
                Assert.Equal((r.Version, r.Machine), (ar.Version, ar.Machine));
                Assert.Equal(r.Secret, ar.Secret);
                Assert.Equal(r.Players, ar.Players);
                break;
            case RejoinAccepted a:
                var aa = (RejoinAccepted)actual;
                AssertMachines(a.Machines, aa.Machines);
                Assert.Equal(a.Players, aa.Players);
                break;
            default:
                Assert.Equal(expected, actual);
                break;
        }
    }

    private static void AssertMachines(MachineInfo[] expected, MachineInfo[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i].Number, actual[i].Number);
            Assert.Equal(expected[i].Address, actual[i].Address);
            Assert.Equal(expected[i].Port, actual[i].Port);
            Assert.Equal(expected[i].SecretHash, actual[i].SecretHash);
        }
    }

    [Theory]
    [MemberData(nameof(SampleIndexes))]
    public void Every_frame_round_trips(int index)
    {
        var frame = Samples()[index];
        var bytes = FrameCodec.Write(frame);
        Assert.Equal(bytes.Length - 4, BinaryPrimitives.ReadInt32LittleEndian(bytes));
        AssertSame(frame, FrameCodec.Parse(bytes.AsSpan(4)));
    }

    [Fact]
    public void Read_returns_frames_in_order_then_null()
    {
        var stream = new MemoryStream();
        Frame[] frames = [new Ping(), new PlayerDeleted(65537), new Message(1, 2, 3, true, [4, 5])];
        foreach (var f in frames)
        {
            stream.Write(FrameCodec.Write(f));
        }
        stream.Position = 0;
        foreach (var f in frames)
        {
            AssertSame(f, FrameCodec.Read(stream)!);
        }
        Assert.Null(FrameCodec.Read(stream));
    }

    [Theory]
    [InlineData(0u)]
    [InlineData((uint)NetLimits.MaxFrame + 1)]
    [InlineData(0xFFFFFFFFu)]
    public void Oversized_length_is_refused_before_allocation(uint length)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, length);
        Assert.Throws<NetProtocolException>(() => FrameCodec.Read(new MemoryStream(bytes)));
    }

    [Fact]
    public void Largest_frame_length_is_accepted()
    {
        var frame = new Message(65537, 131073, 0, true, Fill(NetLimits.MaxDataBytes, 1));
        var bytes = FrameCodec.Write(frame);
        Assert.True(bytes.Length - 4 <= NetLimits.MaxFrame);
        Assert.IsType<Message>(FrameCodec.Read(new MemoryStream(bytes)));
    }

    private static byte[] Body(int sampleIndex) => FrameCodec.Write(Samples()[sampleIndex])[4..];

    private static byte[] Concat(byte[] a, params byte[] b) => [.. a, .. b];

    private static byte[] Le32(int v)
    {
        var b = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(b, v);
        return b;
    }

    private static byte[] WithMachines(int count)
    {
        // Welcome body: kind, machine(4), secret(16), gameId(8), machine count(2), machines..., player count(2).
        var body = new List<byte> { (byte)FrameKind.Welcome };
        body.AddRange(Le32(2));
        body.AddRange(Fill(NetLimits.SecretBytes, 1));
        body.AddRange(Fill(NetLimits.GameIdBytes, 2));
        body.AddRange([(byte)count, 0]);
        for (var i = 0; i < count; i++)
        {
            body.AddRange(FrameCodec.Write(new MachineJoined(Machine(1)))[5..]);
        }
        body.AddRange([0, 0]);
        return [.. body];
    }

    public static TheoryData<string, byte[]> Malformed()
    {
        var data = new TheoryData<string, byte[]>
        {
            { "empty", [] },
            { "kind 0", [0] },
            { "kind 200", [200] },
            { "kind 14", [14] },
            { "ping with trailing byte", [(byte)FrameKind.Ping, 0] },
            { "refuse reason 0", [(byte)FrameKind.Refuse, 0] },
            { "refuse reason 7", [(byte)FrameKind.Refuse, 7] },
            { "33 machines", WithMachines(NetLimits.MaxMachines + 1) },
        };
        for (var i = 0; i < Samples().Length; i++)
        {
            var body = Body(i);
            var name = Samples()[i].GetType().Name + i;
            data.Add("trailing byte " + name, Concat(body, 0));
            // Any strictly shorter cut of a non-empty body must fail too (Ping/Goodbye/Removed have only the kind byte).
            if (body.Length > 1)
            {
                data.Add("truncated " + name, body[..^1]);
                data.Add("kind only " + name, body[..1]);
            }
        }
        // Hello with a wrong mark.
        var hello = Body(0);
        hello[1] ^= 0xFF;
        data.Add("wrong mark in hello", hello);
        // Rejoin with a wrong mark.
        var rejoin = Body(15);
        rejoin[4] ^= 0xFF;
        data.Add("wrong mark in rejoin", rejoin);
        // Name length 256 cannot be written in a length byte; a name of 255 followed by missing bytes is the nearest case.
        data.Add("name length beyond body", [(byte)FrameKind.PlayerCreated, 1, 0, 0, 0, 255, 65]);
        data.Add("player id zero", Concat([(byte)FrameKind.PlayerDeleted], Le32(0)));
        data.Add("player id negative", Concat([(byte)FrameKind.PlayerDeleted], Le32(-5)));
        data.Add("machine left 0", Concat([(byte)FrameKind.MachineLeft], Le32(0)));
        data.Add("machine left 32768", Concat([(byte)FrameKind.MachineLeft], Le32(32768)));
        // Message whose data length field exceeds the body.
        var message = Body(10);
        BinaryPrimitives.WriteInt32LittleEndian(message.AsSpan(1 + 4 + 4 + 1 + 1), 100);
        data.Add("data length beyond body", message);
        BinaryPrimitives.WriteInt32LittleEndian(message.AsSpan(1 + 4 + 4 + 1 + 1), NetLimits.MaxDataBytes + 1);
        data.Add("data length over limit", message);
        BinaryPrimitives.WriteInt32LittleEndian(message.AsSpan(1 + 4 + 4 + 1 + 1), -1);
        data.Add("data length negative", message);
        var flag = Body(10);
        flag[1 + 4 + 4 + 1] = 2;
        data.Add("reliable flag 2", flag);
        // Machine with address length 5.
        var joined = Body(7);
        joined[1 + 4] = 5;
        data.Add("address length 5", joined);
        var joined0 = Body(7);
        joined0[1 + 4] = 0;
        data.Add("address length 0", joined0);
        return data;
    }

    [Theory]
    [MemberData(nameof(Malformed))]
    public void Malformed_bodies_throw(string what, byte[] kindAndBody)
    {
        Assert.NotNull(what);
        Assert.Throws<NetProtocolException>(() => FrameCodec.Parse(kindAndBody));
    }

    [Fact]
    public void Hello_with_another_version_still_parses()
    {
        var hello = (Hello)FrameCodec.Parse(FrameCodec.Write(new Hello(99, "g", 1)).AsSpan(4));
        Assert.Equal(99, hello.Version);
    }

    [Fact]
    public void Name_of_256_bytes_cannot_be_written()
    {
        Assert.Throws<ArgumentException>(() => FrameCodec.Write(new PlayerCreated(65537, new string('a', 256))));
    }

    [Fact]
    public void Names_are_latin1_bytes()
    {
        var bytes = FrameCodec.Write(new PlayerCreated(65537, "é"));
        Assert.Equal(0xE9, bytes[^1]);
        Assert.Equal(Encoding.Latin1.GetBytes("é").Length, bytes[^2]);
    }

    [Fact]
    public void Stream_ending_mid_frame_throws_NetProtocolException()
    {
        var bytes = FrameCodec.Write(new Message(1, 2, 3, true, [1, 2, 3, 4]));
        foreach (var cut in new[] { 1, 3, 4, 5, bytes.Length - 1 })
        {
            Assert.Throws<NetProtocolException>(() => FrameCodec.Read(new MemoryStream(bytes[..cut])));
        }
    }

    [Fact]
    public void PlayerId_and_MachineOf_agree()
    {
        Assert.Equal(3, NetLimits.MachineOf(NetLimits.PlayerId(3, 7)));
        Assert.Equal(65537, NetLimits.PlayerId(1, 1));
        Assert.Equal(0, NetLimits.MachineOf(5));
    }
}
