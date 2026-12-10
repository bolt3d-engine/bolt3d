namespace Bolt.Blitz.Tests.Commands;

// bbstream.h: enum { EOF_ERROR=-1, EOF_NOT=0, EOF_OK=1 }; bbstream.cpp's CopyStream loops while( s->eof()==0 && d->eof()==0 ).
public sealed class StreamEofTests : IDisposable
{
    readonly BlitzRuntime rt = new(new TestHost(), new BlitzRunOptions());

    public void Dispose() => rt.Dispose();

    sealed class FakeStream(byte[] bytes) : BlitzStream
    {
        int at;
        public int EofValue;
        public List<byte> Written = [];
        public override int Eof => EofValue;
        public override int Read(Span<byte> buffer)
        {
            var n = Math.Min(buffer.Length, bytes.Length - at);
            bytes.AsSpan(at, n).CopyTo(buffer);
            at += n;
            return n;
        }
        public override int Write(ReadOnlySpan<byte> data)
        {
            Written.AddRange(data.ToArray());
            return data.Length;
        }
    }

    int Add(FakeStream s) => s.Handle = rt.Handles.Add(s);

    [Fact] public void Eof_returns_minus_one_from_a_stream_in_error()
    {
        var h = Add(new FakeStream([]) { EofValue = -1 });
        Assert.Equal(-1, StreamCommands.Eof(rt, h));
    }

    [Fact] public void CopyStream_stops_when_the_source_is_in_error()
    {
        var source = new FakeStream([1, 2, 3, 4]) { EofValue = -1 };
        var destination = new FakeStream([]);
        StreamCommands.CopyStream(rt, Add(source), Add(destination), 1024);
        Assert.Empty(destination.Written);
    }
}
