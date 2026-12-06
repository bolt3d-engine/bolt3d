using Bolt.Audio;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Commands that let the movie tests set the movies' clock and look at their sound and count.</summary>
[BlitzCommands]
public static class MovieProbe
{
    /// <summary>The sound channel last looked at by <see cref="MovieSoundPlaying"/>, kept after the movie is closed.</summary>
    static Channel? kept;

    /// <summary>From now on the movies' clock reads <paramref name="ms"/>.</summary>
    [BlitzCommand] public static void SetMovieClock(BlitzRuntime runtime, int ms) => BlitzMovies.Of(runtime).Clock = () => ms;

    /// <summary>1 when the movie has a sound channel that is playing; the channel is kept for <see cref="KeptSoundPlaying"/>.</summary>
    [BlitzCommand] public static int MovieSoundPlaying(BlitzRuntime runtime, int movie)
    {
        kept = BlitzMovies.Of(runtime).Get(movie).Sound;
        return kept is { IsPlaying: true } ? 1 : 0;
    }

    /// <summary>1 when the channel kept by <see cref="MovieSoundPlaying"/> is still playing.</summary>
    [BlitzCommand] public static int KeptSoundPlaying(BlitzRuntime runtime) => kept is { IsPlaying: true } ? 1 : 0;

    [BlitzCommand] public static int MoviesOpen(BlitzRuntime runtime) => BlitzMovies.Of(runtime).OpenCount;

    /// <summary>How many times the host has presented the display so far.</summary>
    [BlitzCommand] public static int PresentsSoFar(BlitzRuntime runtime) => ((WindowHost)runtime.Host).Presents;

    [BlitzCommand] public static int AudioMuted(BlitzRuntime runtime) => AudioDevice.Default.Mute ? 1 : 0;
}
