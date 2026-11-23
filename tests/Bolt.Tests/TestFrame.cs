namespace Bolt.Tests;

/// <summary>A <see cref="Frame"/> over the fake device; records "End" in the fake's calls when the frame ends.</summary>
internal sealed class TestFrame : IDisposable
{
    private readonly Batcher _batcher;

    public TestFrame(FakeGpuDevice fake, int width = 100, int height = 100, Color? clear = null, bool begin = true)
    {
        _batcher = new Batcher(fake);
        Frame = new Frame(fake, _batcher, () => { EndCount++; fake.Calls.Add("End"); });
        if (begin) Frame.Begin(width, height, clear);
    }

    public Frame Frame { get; }

    public int EndCount { get; private set; }

    public void Dispose()
    {
        Frame.Dispose();
        _batcher.Dispose();
    }
}
