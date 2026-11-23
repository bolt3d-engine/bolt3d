// Lets a sample run without anyone watching: with BOLT_SAMPLE_FRAMES=30 set, the window closes after 30 frames.
internal static class Unattended
{
    private static readonly int Limit =
        int.TryParse(Environment.GetEnvironmentVariable("BOLT_SAMPLE_FRAMES"), out var n) ? n : 0;

    private static int s_frames;

    /// <summary>Call once per frame; closes the window when the frame limit is reached.</summary>
    public static void CountFrame(Bolt.Window window)
    {
        if (Limit > 0 && ++s_frames >= Limit) window.Close();
    }
}
