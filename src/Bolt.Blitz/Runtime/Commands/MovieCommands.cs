namespace Bolt.Blitz;

/// <summary>The movie commands of bbgraphics.cpp (gxmovie.cpp): MPEG-1 movies played by <c>Bolt.Video</c>, kept by
/// <see cref="BlitzMovies"/>. A number that is not an open movie is "Movie does not exist" (Blitz3D does not check),
/// except for CloseMovie, which ignores it as Blitz3D does.</summary>
[BlitzCommands]
public static class MovieCommands
{
    static BlitzMovies M(BlitzRuntime runtime) => BlitzMovies.Of(runtime);

    /// <summary>OpenMovie: see <see cref="BlitzMovies.Open"/>.</summary>
    [BlitzCommand] public static int OpenMovie(BlitzRuntime runtime, string file) => M(runtime).Open(file);

    /// <summary>DrawMovie: 1 when a frame was drawn (or was due and the rectangle is empty), 0 once the movie has ended;
    /// see <see cref="BlitzMovies.Draw"/>. Then a pump point, as Flip's (bbDrawMovie ends with gx_runtime->idle()): the
    /// window shows front-buffer drawing and handles its events, and a closed window ends the program.</summary>
    [BlitzCommand] public static int DrawMovie(BlitzRuntime runtime, int movie, int x = 0, int y = 0, int w = -1, int h = -1)
    {
        var drawn = M(runtime).Draw(movie, x, y, w, h);
        ((IDisplayHost)runtime.Host).Pump();
        return drawn ? 1 : 0;
    }

    /// <summary>MovieWidth: the picture's width from the sequence header, also after the end.</summary>
    [BlitzCommand] public static int MovieWidth(BlitzRuntime runtime, int movie) => M(runtime).Get(movie).Player.Width;

    /// <summary>MovieHeight: the picture's height from the sequence header, also after the end.</summary>
    [BlitzCommand] public static int MovieHeight(BlitzRuntime runtime, int movie) => M(runtime).Get(movie).Player.Height;

    /// <summary>MoviePlaying: 1 from OpenMovie until a DrawMovie passes the last frame; it does not look at the clock.</summary>
    [BlitzCommand] public static int MoviePlaying(BlitzRuntime runtime, int movie) => M(runtime).Get(movie).Playing ? 1 : 0;

    /// <summary>CloseMovie: see <see cref="BlitzMovies.Close"/>.</summary>
    [BlitzCommand] public static void CloseMovie(BlitzRuntime runtime, int movie) => M(runtime).Close(movie);
}
