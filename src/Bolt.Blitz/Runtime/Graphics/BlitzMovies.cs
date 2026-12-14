using System.Runtime.InteropServices;
using Bolt.Audio;
using Bolt.Video;

namespace Bolt.Blitz;

/// <summary>One open movie (OpenMovie): the player, the texture its current frame is uploaded into, its sound channel
/// (not a handle) and the clock value it started at.</summary>
internal sealed class BlitzMovie(MoviePlayer player, Texture texture, int startedAt) : IDisposable
{
    public MoviePlayer Player { get; } = player;
    public Texture Texture { get; } = texture;
    public Channel? Sound { get; set; }
    public int StartedAt { get; } = startedAt;

    /// <summary>True from OpenMovie until a DrawMovie passes the last frame.</summary>
    public bool Playing { get; set; } = true;

    /// <summary>The player's frame whose pixels the texture holds.</summary>
    public long UploadedFrame { get; set; }

    /// <summary>Stops the sound and frees the texture and the player (the caller first makes sure no pending drawing
    /// samples the texture).</summary>
    public void Dispose()
    {
        Sound?.Stop();
        Texture.Dispose();
        Player.Dispose();
    }
}

/// <summary>The movies of one run (bbgraphics.cpp's movie commands, gxmovie.cpp): handles in the run's
/// <see cref="HandleTable"/>, at most <see cref="MaxOpen"/> at a time. A movie's time is the clock (the host's MilliSecs,
/// or <see cref="Clock"/> in tests) now minus the clock at OpenMovie, an int subtraction that wraps, so a clock passing
/// Int32.MaxValue keeps counting. DrawMovie draws the frame due as one solid quad stretched to its rectangle on the
/// current buffer, without Origin, Viewport or scissor (gxMovie::draw blits straight to the surface). Every movie is
/// closed when the display is set up again (Graphics, Graphics3D, EndGraphics) and at the end of the run. Get it with
/// <see cref="Of"/>.</summary>
internal sealed class BlitzMovies : IDisposable
{
    /// <summary>The most movies open at once in a run; OpenMovie gives 0 beyond it.</summary>
    public const int MaxOpen = 64;

    BlitzRuntime? runtime;
    bool listening;
    readonly Dictionary<int, BlitzMovie> open = new();

    /// <summary>The run's movies.</summary>
    internal static BlitzMovies Of(BlitzRuntime runtime)
    {
        var movies = runtime.State<BlitzMovies>();
        movies.runtime ??= runtime;
        return movies;
    }

    BlitzRuntime Runtime => runtime ?? throw new InvalidOperationException("BlitzMovies is used through BlitzMovies.Of.");

    /// <summary>The movies' clock in milliseconds, for tests; null: the host's MilliSecs.</summary>
    internal Func<int>? Clock { get; set; }

    int Now() => Clock?.Invoke() ?? Runtime.Host.MilliSecs;

    /// <summary>How many movies are open.</summary>
    internal int OpenCount => open.Count;

    /// <summary>OpenMovie: the file (BlitzPath rules) as a playing movie, its first frame in a new texture and its sound,
    /// if it has one Bolt plays, started; 0 when it is not a playable movie or <see cref="MaxOpen"/> are open. A file that
    /// exists but does not play also gives a debug warning, once per extension; a missing file gives 0 silently. Needs
    /// the display ("This command needs a window").</summary>
    internal int Open(string file)
    {
        var graphics = Runtime.Graphics;
        if (open.Count >= MaxOpen)
            return 0;
        var path = BlitzPath.ResolveForReading(Runtime, file);
        if (MoviePlayer.Open(path, Math.Min(MoviePlayer.MaxSide, Texture.MaxSize)) is not { } player)
        {
            if (File.Exists(path))
            {
                var extension = Path.GetExtension(path).ToLowerInvariant();
                if (extension.Length == 0)
                    extension = "extension-less";
                Blitz3DState.Of(Runtime).WarnOnce("OpenMovie " + extension,
                    $"OpenMovie cannot play this {extension} file in Bolt (MPEG-1 .mpg only)");
            }
            return 0;
        }
        Texture texture;
        try
        {
            texture = Texture.Create(player.Width, player.Height, MemoryMarshal.Cast<byte, Color>(player.Pixels));
        }
        catch
        {
            player.Dispose();
            throw;
        }
        var movie = new BlitzMovie(player, texture, Now()) { UploadedFrame = player.Frame };
        if (!listening)
        {
            graphics.DisplayClosing += CloseAll;
            listening = true;
        }
        var handle = Runtime.Handles.Add(movie);
        open.Add(handle, movie);
        movie.Sound = MpegAudioStream.Open(path) is { } sound ? BlitzAudio.Of(Runtime).PlayMovieSound(sound) : null;
        return handle;
    }

    /// <summary>The open movie of a handle; "Movie does not exist" for anything else, a closed movie too (Blitz3D does not
    /// check).</summary>
    internal BlitzMovie Get(int handle) => Runtime.Handles.Get<BlitzMovie>(handle, "Movie does not exist");

    /// <summary>DrawMovie: brings the movie to its time and draws the frame due stretched to (x, y, w, h) on the current
    /// buffer (w or h below 0: the movie's width or height; 0: nothing drawn); false, and nothing drawn, once that time
    /// passes the last frame (the movie has ended; MoviePlaying gives 0 from then on).</summary>
    internal bool Draw(int handle, int x, int y, int w, int h)
    {
        var movie = Get(handle);
        var player = movie.Player;
        if (w < 0)
            w = player.Width;
        if (h < 0)
            h = player.Height;
        if (!movie.Playing)
            return false;
        var seconds = unchecked(Now() - movie.StartedAt) / 1000.0;
        if (!player.Advance(seconds))
        {
            movie.Playing = false;
            return false;
        }
        var graphics = Runtime.Graphics;
        if (player.Frame != movie.UploadedFrame)
        {
            graphics.FlushDrawing();   // drawing still pending may sample the texture's previous frame
            movie.Texture.SetPixels(0, 0, player.Width, player.Height, MemoryMarshal.Cast<byte, Color>(player.Pixels));
            movie.UploadedFrame = player.Frame;
        }
        if (w > 0 && h > 0)
        {
            var f = graphics.DrawInto(graphics.Current);
            var blend = f.Blend;
            f.Blend = BlendMode.None;
            f.DrawTexture(movie.Texture, new Rect(0, 0, player.Width, player.Height), new Rect(x, y, w, h));
            f.Blend = blend;
        }
        return true;
    }

    /// <summary>CloseMovie: stops the sound, frees the texture and closes the file; a number that is not an open movie is
    /// ignored, as in Blitz3D.</summary>
    internal void Close(int handle)
    {
        if (!open.Remove(handle, out var movie))
            return;
        Runtime.Handles.Remove(handle);
        Free(movie);
    }

    void Free(BlitzMovie movie)
    {
        Runtime.Graphics.PrepareToFree();   // a pending quad may still sample the texture
        movie.Dispose();
    }

    /// <summary>Graphics, Graphics3D, EndGraphics and the end of the run: every movie is closed.</summary>
    void CloseAll()
    {
        foreach (var handle in open.Keys.ToList())
            Close(handle);
    }

    public void Dispose() => CloseAll();
}
