using System.Buffers.Binary;
using System.Text;

namespace Bolt.Blitz.NetGame;

/// <summary>
/// Pure, IO-free encoding of protocol frames: a 4-byte little-endian length (kind byte plus body), the kind, the body.
/// Strings are 1-byte length plus Latin-1 bytes; message data is a 4-byte length plus bytes; counts are 2 bytes.
/// Everything parsed is validated, and a violation throws <see cref="NetProtocolException"/>.
/// </summary>
internal static class FrameCodec
{
    private const int MaxPlayersInFrame = NetLimits.MaxMachines * NetLimits.MaxLivePlayersPerMachine;

    /// <summary>Encodes a whole frame including its length prefix.</summary>
    public static byte[] Write(Frame frame)
    {
        var body = new MemoryStream();
        var kind = WriteBody(body, frame);
        var length = checked((int)body.Length + 1);
        if (length > NetLimits.MaxFrame)
        {
            throw new ArgumentException("Frame is larger than NetLimits.MaxFrame.", nameof(frame));
        }
        var result = new byte[4 + length];
        BinaryPrimitives.WriteInt32LittleEndian(result, length);
        result[4] = (byte)kind;
        body.GetBuffer().AsSpan(0, (int)body.Length).CopyTo(result.AsSpan(5));
        return result;
    }

    /// <summary>Decodes the kind byte and body of one frame (the length prefix already removed).</summary>
    public static Frame Parse(ReadOnlySpan<byte> kindAndBody)
    {
        if (kindAndBody.Length < 1)
        {
            throw new NetProtocolException("Empty frame");
        }
        var kind = (FrameKind)kindAndBody[0];
        var r = new Reader(kindAndBody[1..]);
        Frame frame;
        switch (kind)
        {
            case FrameKind.Hello:
                r.Mark();
                frame = new Hello(r.U16(), r.Name(), r.Port());
                break;
            case FrameKind.Welcome:
                frame = new Welcome(r.MachineNumber(), r.Bytes(NetLimits.SecretBytes), r.Bytes(NetLimits.GameIdBytes), r.Machines(), r.Players());
                break;
            case FrameKind.Refuse:
                var reason = r.U8();
                if (reason < (byte)RefuseReason.VersionDiffers || reason > (byte)RefuseReason.BadSecret)
                {
                    throw new NetProtocolException("Unknown refuse reason");
                }
                frame = new Refuse((RefuseReason)reason);
                break;
            case FrameKind.PlayerCreated:
                frame = new PlayerCreated(r.PlayerId(), r.Name());
                break;
            case FrameKind.PlayerDeleted:
                frame = new PlayerDeleted(r.PlayerId());
                break;
            case FrameKind.MachineJoined:
                frame = new MachineJoined(r.Machine());
                break;
            case FrameKind.MachineLeft:
                frame = new MachineLeft(r.MachineNumber());
                break;
            case FrameKind.Message:
                var from = r.I32();
                var to = r.I32();
                var type = (sbyte)r.U8();
                var reliable = r.U8();
                if (reliable > 1)
                {
                    throw new NetProtocolException("Bad reliable flag");
                }
                var dataLength = r.I32();
                if (dataLength < 0 || dataLength > NetLimits.MaxDataBytes)
                {
                    throw new NetProtocolException("Message data too long");
                }
                frame = new Message(from, to, type, reliable == 1, r.Bytes(dataLength));
                break;
            case FrameKind.Ping:
                frame = new Ping();
                break;
            case FrameKind.Goodbye:
                frame = new Goodbye();
                break;
            case FrameKind.Removed:
                frame = new Removed();
                break;
            case FrameKind.Rejoin:
                r.Mark();
                frame = new Rejoin(r.U16(), r.MachineNumber(), r.Bytes(NetLimits.SecretBytes), r.Players());
                break;
            case FrameKind.RejoinAccepted:
                frame = new RejoinAccepted(r.Machines(), r.Players());
                break;
            default:
                throw new NetProtocolException("Unknown frame kind");
        }
        r.End();
        return frame;
    }

    /// <summary>
    /// Reads one frame. Returns null at a clean end of stream (no byte of a next frame);
    /// an end inside a frame or a bad length throws <see cref="NetProtocolException"/>; I/O errors pass through.
    /// </summary>
    public static Frame? Read(Stream stream)
    {
        Span<byte> prefix = stackalloc byte[4];
        var got = ReadFully(stream, prefix);
        if (got == 0)
        {
            return null;
        }
        if (got < 4)
        {
            throw new NetProtocolException("Stream ended inside a frame length");
        }
        var length = BinaryPrimitives.ReadUInt32LittleEndian(prefix);
        if (length < 1 || length > NetLimits.MaxFrame)
        {
            throw new NetProtocolException("Bad frame length");
        }
        var buffer = new byte[length];
        if (ReadFully(stream, buffer) < buffer.Length)
        {
            throw new NetProtocolException("Stream ended inside a frame");
        }
        return Parse(buffer);
    }

    private static int ReadFully(Stream stream, Span<byte> buffer)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var n = stream.Read(buffer[total..]);
            if (n == 0)
            {
                break;
            }
            total += n;
        }
        return total;
    }

    private static FrameKind WriteBody(MemoryStream s, Frame frame)
    {
        switch (frame)
        {
            case Hello f:
                PutMark(s);
                PutU16(s, f.Version);
                PutName(s, f.GameName);
                PutPort(s, f.MigrationPort);
                return FrameKind.Hello;
            case Welcome f:
                PutI32(s, f.Machine);
                PutExact(s, f.Secret, NetLimits.SecretBytes);
                PutExact(s, f.GameId, NetLimits.GameIdBytes);
                PutMachines(s, f.Machines);
                PutPlayers(s, f.Players);
                return FrameKind.Welcome;
            case Refuse f:
                s.WriteByte((byte)f.Reason);
                return FrameKind.Refuse;
            case PlayerCreated f:
                PutI32(s, f.Id);
                PutName(s, f.Name);
                return FrameKind.PlayerCreated;
            case PlayerDeleted f:
                PutI32(s, f.Id);
                return FrameKind.PlayerDeleted;
            case MachineJoined f:
                PutMachine(s, f.Machine);
                return FrameKind.MachineJoined;
            case MachineLeft f:
                PutI32(s, f.Number);
                return FrameKind.MachineLeft;
            case Message f:
                if (f.Data.Length > NetLimits.MaxDataBytes)
                {
                    throw new ArgumentException("Message data is larger than NetLimits.MaxDataBytes.", nameof(frame));
                }
                PutI32(s, f.From);
                PutI32(s, f.To);
                s.WriteByte((byte)f.Type);
                s.WriteByte(f.Reliable ? (byte)1 : (byte)0);
                PutI32(s, f.Data.Length);
                s.Write(f.Data);
                return FrameKind.Message;
            case Ping:
                return FrameKind.Ping;
            case Goodbye:
                return FrameKind.Goodbye;
            case Removed:
                return FrameKind.Removed;
            case Rejoin f:
                PutMark(s);
                PutU16(s, f.Version);
                PutI32(s, f.Machine);
                PutExact(s, f.Secret, NetLimits.SecretBytes);
                PutPlayers(s, f.Players);
                return FrameKind.Rejoin;
            case RejoinAccepted f:
                PutMachines(s, f.Machines);
                PutPlayers(s, f.Players);
                return FrameKind.RejoinAccepted;
            default:
                throw new ArgumentException("Unknown frame type.", nameof(frame));
        }
    }

    private static void PutMark(MemoryStream s)
    {
        Span<byte> b = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(b, NetLimits.Mark);
        s.Write(b);
    }

    private static void PutU16(MemoryStream s, int v)
    {
        Span<byte> b = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(b, checked((ushort)v));
        s.Write(b);
    }

    private static void PutI32(MemoryStream s, int v)
    {
        Span<byte> b = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(b, v);
        s.Write(b);
    }

    private static void PutPort(MemoryStream s, int port)
    {
        if (port is < 0 or > 65535)
        {
            throw new ArgumentException("Port out of range.");
        }
        PutU16(s, port);
    }

    /// <summary>
    /// Whether two names are the same on the wire: their Latin-1 bytes are equal (case included). A character above U+00FF
    /// is sent as '?', so a name compares with what a peer decodes from it.
    /// </summary>
    public static bool SameName(string a, string b) =>
        Encoding.Latin1.GetBytes(a).AsSpan().SequenceEqual(Encoding.Latin1.GetBytes(b));

    private static void PutName(MemoryStream s, string name)
    {
        var bytes = Encoding.Latin1.GetBytes(name);
        if (bytes.Length > NetLimits.MaxNameBytes)
        {
            throw new ArgumentException("Name is longer than NetLimits.MaxNameBytes.");
        }
        s.WriteByte((byte)bytes.Length);
        s.Write(bytes);
    }

    private static void PutExact(MemoryStream s, byte[] bytes, int length)
    {
        if (bytes.Length != length)
        {
            throw new ArgumentException($"Expected {length} bytes.");
        }
        s.Write(bytes);
    }

    private static void PutMachine(MemoryStream s, MachineInfo m)
    {
        if (m.Address.Length is not (4 or 16))
        {
            throw new ArgumentException("Address must be 4 or 16 bytes.");
        }
        PutI32(s, m.Number);
        s.WriteByte((byte)m.Address.Length);
        s.Write(m.Address);
        PutPort(s, m.Port);
        PutExact(s, m.SecretHash, NetLimits.HashBytes);
    }

    private static void PutMachines(MemoryStream s, MachineInfo[] machines)
    {
        if (machines.Length > NetLimits.MaxMachines)
        {
            throw new ArgumentException("Too many machines.");
        }
        PutU16(s, machines.Length);
        foreach (var m in machines)
        {
            PutMachine(s, m);
        }
    }

    private static void PutPlayers(MemoryStream s, PlayerInfo[] players)
    {
        if (players.Length > MaxPlayersInFrame)
        {
            throw new ArgumentException("Too many players.");
        }
        PutU16(s, players.Length);
        foreach (var p in players)
        {
            PutI32(s, p.Id);
            PutName(s, p.Name);
        }
    }

    /// <summary>Bounds-checked cursor over a frame body; every shortfall is a protocol violation.</summary>
    private ref struct Reader(ReadOnlySpan<byte> data)
    {
        private readonly ReadOnlySpan<byte> _data = data;
        private int _pos;

        private ReadOnlySpan<byte> Take(int count)
        {
            if (count < 0 || count > _data.Length - _pos)
            {
                throw new NetProtocolException("Frame body too short");
            }
            var slice = _data.Slice(_pos, count);
            _pos += count;
            return slice;
        }

        public void End()
        {
            if (_pos != _data.Length)
            {
                throw new NetProtocolException("Frame body has trailing bytes");
            }
        }

        public void Mark()
        {
            if (BinaryPrimitives.ReadUInt32LittleEndian(Take(4)) != NetLimits.Mark)
            {
                throw new NetProtocolException("Wrong mark");
            }
        }

        public byte U8() => Take(1)[0];

        public ushort U16() => BinaryPrimitives.ReadUInt16LittleEndian(Take(2));

        public int I32() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));

        public int Port() => U16();

        public byte[] Bytes(int count) => Take(count).ToArray();

        public string Name()
        {
            var length = U8();
            if (length > NetLimits.MaxNameBytes)
            {
                throw new NetProtocolException("Name too long");
            }
            return Encoding.Latin1.GetString(Take(length));
        }

        public int MachineNumber()
        {
            var n = I32();
            if (n < 1 || n > NetLimits.MaxMachineNumber)
            {
                throw new NetProtocolException("Machine number out of range");
            }
            return n;
        }

        public int PlayerId()
        {
            var id = I32();
            if (id <= 0)
            {
                throw new NetProtocolException("Player id not positive");
            }
            return id;
        }

        public MachineInfo Machine()
        {
            var number = MachineNumber();
            var addressLength = U8();
            if (addressLength is not (4 or 16))
            {
                throw new NetProtocolException("Bad address length");
            }
            var address = Bytes(addressLength);
            return new MachineInfo(number, address, Port(), Bytes(NetLimits.HashBytes));
        }

        public MachineInfo[] Machines()
        {
            var count = U16();
            if (count > NetLimits.MaxMachines)
            {
                throw new NetProtocolException("Too many machines");
            }
            var machines = new MachineInfo[count];
            for (var i = 0; i < count; i++)
            {
                machines[i] = Machine();
            }
            return machines;
        }

        public PlayerInfo[] Players()
        {
            var count = U16();
            if (count > MaxPlayersInFrame)
            {
                throw new NetProtocolException("Too many players");
            }
            var players = new PlayerInfo[count];
            for (var i = 0; i < count; i++)
            {
                players[i] = new PlayerInfo(PlayerId(), Name());
            }
            return players;
        }
    }
}
