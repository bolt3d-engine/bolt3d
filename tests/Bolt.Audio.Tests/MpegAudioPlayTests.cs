namespace Bolt.Audio.Tests;

/// <summary>A read-only stream over bytes that cannot seek (as a movie's audio stream), and says when it is disposed.</summary>
internal sealed class ForwardOnlyStream(byte[] bytes) : Stream
{
    private int _position;

    public bool Disposed { get; private set; }

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => _position;
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        var n = Math.Min(count, bytes.Length - _position);
        bytes.AsSpan(_position, n).CopyTo(buffer.AsSpan(offset, n));
        _position += n;
        return n;
    }

    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        Disposed = true;
        base.Dispose(disposing);
    }
}

public sealed class MpegAudioPlayTests : IDisposable
{
    public void Dispose() => TestAudio.UseNull(); // closes whatever device the test left

    [Fact]
    public void PlayMpegAudio_plays_mp2_from_a_stream_to_its_end()
    {
        var backend = TestAudio.UseNull();
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Data", "sound30.mp2"));
        var stream = new ForwardOnlyStream(bytes);
        var channel = Music.PlayMpegAudio(stream);
        Assert.NotNull(channel);
        Assert.True(channel.IsPlaying);
        var source = backend.GetSource(channel.Source);
        Assert.True(source.Streaming);
        Assert.False(source.Loop);

        for (var t = 0; t < 40; t++)
        {
            backend.Advance(0.05);
            AudioDevice.Default.PumpStreams();
        }
        Assert.False(channel.IsPlaying);
        Assert.Equal(28 * 1152, source.FramesQueued);   // 28 layer II frames of 1152 samples (mono, 32 kHz, 64 kbit/s)
        Assert.True(stream.Disposed);
    }

    private static ForwardOnlyStream Sound30() =>
        new(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Data", "sound30.mp2")));

    [Fact]
    public void PlayMpegAudio_with_every_voice_taken_gives_a_finished_channel_and_disposes_the_stream()
    {
        TestAudio.UseNull(maxSources: 1);
        using var loop = TestAudio.Sound(0.5);
        loop.Loop = true;
        loop.Play();

        var stream = Sound30();
        var channel = Music.PlayMpegAudio(stream);
        Assert.False(channel?.IsPlaying ?? false);
        Assert.Equal("no free sound channel", Music.LastError);
        Assert.True(stream.Disposed);
    }

    [Fact]
    public void PlayMpegAudio_on_a_closed_device_gives_null_and_disposes_the_stream()
    {
        TestAudio.UseNull();
        AudioDevice.Default.Dispose();
        var stream = Sound30();
        Assert.Null(Music.PlayMpegAudio(stream));
        Assert.Equal("the audio device is closed", Music.LastError);
        Assert.True(stream.Disposed);
    }

    [Fact]
    public void PlayMpegAudio_gives_null_for_noise_and_disposes_the_stream()
    {
        TestAudio.UseNull();
        var noise = new byte[8192];
        new Random(7).NextBytes(noise);
        var stream = new ForwardOnlyStream(noise);
        Assert.Null(Music.PlayMpegAudio(stream));
        Assert.True(stream.Disposed);
    }
}
