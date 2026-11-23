namespace Bolt;

/// <summary>Frame timing from a monotonic clock: delta time, total time and frames per second. Pure; no clock of its own.</summary>
internal sealed class FrameClock
{
    private const double MaxDelta = 0.25;

    private bool _started;
    private double _first, _previous, _secondStart;
    private int _framesThisSecond;

    /// <summary>Seconds between the last two ticks; 0 on the first tick; at most 0.25 so a stall does not jump the game.</summary>
    public float DeltaTime { get; private set; }

    /// <summary>Seconds since the first tick.</summary>
    public double Time { get; private set; }

    /// <summary>Frames counted in the last whole second; 0 during the first second.</summary>
    public int Fps { get; private set; }

    /// <summary>Call once per presented frame with the current time in seconds.</summary>
    public void Tick(double nowSeconds)
    {
        if (!_started)
        {
            _started = true;
            _first = _previous = _secondStart = nowSeconds;
            DeltaTime = 0;
            Time = 0;
            return;
        }
        DeltaTime = (float)Math.Clamp(nowSeconds - _previous, 0, MaxDelta);
        _previous = nowSeconds;
        Time = nowSeconds - _first;

        _framesThisSecond++;
        double elapsed = nowSeconds - _secondStart;
        if (elapsed >= 1)
        {
            Fps = _framesThisSecond;
            _framesThisSecond = 0;
            _secondStart += Math.Floor(elapsed);
        }
    }
}
