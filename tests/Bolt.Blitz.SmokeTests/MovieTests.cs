using Bolt.Audio;
using Bolt.SmokeTests;
using Bolt.Video;
using Bolt.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>OpenMovie, DrawMovie, MovieWidth, MovieHeight, MoviePlaying and CloseMovie in a real window, on the committed
/// clips (ipb25: 64x48, 25 frames at 25 a second, no sound; sound30: with MPEG audio). The movies' clock is set by hand
/// (<see cref="MovieProbe.SetMovieClock"/>), so no real time passes for a movie; the expected pixels are the frames
/// <see cref="MoviePlayer"/> gives. Pixels are read into variables before anything is printed, because Print draws its
/// text on the display. Sound plays on the null backend with a manual clock, so it never ends by itself.</summary>
[Collection(WindowCollection.Name)]
public sealed class MovieTests : IDisposable
{
    const int Space = 57;

    public MovieTests() => AudioDevice.UseBackend(() => new NullAudioBackend(manualClock: true), streamThread: false);

    public void Dispose() => AudioDevice.UseNullBackend();

    static string Clip(string name) => Path.Combine(AppContext.BaseDirectory, "Movies", name);

    static readonly string Ipb = Clip("ipb25.mpg");

    static string Run(string body) => GraphicsRun.Run("Graphics 320,240,0,2\n" + body, null, typeof(MovieProbe)).Output;

    static string Fails(string body) =>
        GraphicsRun.Fails("Graphics 320,240,0,2\n" + body, typeof(MovieProbe)).BlitzMessage;

    /// <summary>The pixels of frame <paramref name="index"/> of ipb25 as $RRGGBB, row by row.</summary>
    static int[] Frame(int index)
    {
        using var player = MoviePlayer.Open(Ipb)!;
        Assert.True(player.Advance(index / player.FrameRate));
        Assert.Equal(index, player.Frame);
        var rgba = player.Pixels;
        var rgb = new int[player.Width * player.Height];
        for (var i = 0; i < rgb.Length; i++)
            rgb[i] = (rgba[4 * i] << 16) | (rgba[4 * i + 1] << 8) | rgba[4 * i + 2];
        return rgb;
    }

    static string SourceFolder([System.Runtime.CompilerServices.CallerFilePath] string thisFile = "") =>
        RepositoryFolders.SourceFolder(thisFile);

    static int At(int[] frame, int x, int y) => frame[y * 64 + x];

    /// <summary>Points that tell frame <paramref name="index"/> apart from the <paramref name="others"/>: for each of
    /// them, the first pixel where it differs from frame <paramref name="index"/>.</summary>
    static List<(int X, int Y)> Telling(int index, params int[] others)
    {
        var frame = Frame(index);
        var points = new List<(int X, int Y)>();
        foreach (var other in others.Select(Frame))
        {
            var i = Enumerable.Range(0, frame.Length).FirstOrDefault(i => other[i] != frame[i], -1);
            Assert.True(i >= 0, $"frame {index} is the same as one of frames {string.Join(", ", others)}");
            points.Add((i % 64, i / 64));
        }
        return points;
    }

    /// <summary>Blitz lines that read the points, moved right by <paramref name="dx"/>, into array <paramref name="name"/>
    /// (from 0) as $RRGGBB.</summary>
    static string ReadInto(string name, List<(int X, int Y)> points, int dx = 0) =>
        string.Join("\n", points.Select((p, k) => $"{name}({k})=ReadPixel({p.X + dx},{p.Y}) And $FFFFFF"));

    /// <summary>What printing the points of frame <paramref name="index"/> gives, one line each.</summary>
    static string Expected(int index, List<(int X, int Y)> points)
    {
        var frame = Frame(index);
        return string.Concat(points.Select(p => $"{At(frame, p.X, p.Y)}\n"));
    }

    [Fact]
    public void Open_gives_a_handle_and_the_size() =>
        Assert.Equal("1\n64\n48\n1\n", Run($"""
            m=OpenMovie("{Ipb}")
            Print m<>0
            Print MovieWidth(m)
            Print MovieHeight(m)
            Print MoviePlaying(m)
            """));

    [Fact]
    public void Unplayable_files_give_zero()
    {
        var program = Path.Combine(Path.GetTempPath(), "bolt-movie-" + Guid.NewGuid().ToString("N") + ".bb");
        File.WriteAllText(program, "Print 1\n");
        try
        {
            Assert.Equal("0\n0\n0\n0\n0\n", Run($"""
                Print OpenMovie("{Clip("missing.mpg")}")
                Print OpenMovie("")
                Print OpenMovie("{Path.Combine(AppContext.BaseDirectory, "Movies")}")
                Print OpenMovie("{Clip("mpeg2.mpg")}")
                Print OpenMovie("{program}")
                """));
        }
        finally
        {
            File.Delete(program);
        }
    }

    [Fact]
    public void DrawMovie_draws_the_frame_due_at_the_given_rectangle()
    {
        var output = Run($"""
            SetMovieClock 1000
            m=OpenMovie("{Ipb}")
            SetMovieClock 1480
            Cls
            r=DrawMovie(m,10,20,128,96)
            a=ReadPixel(10,20) And $FFFFFF
            b=ReadPixel(11,21) And $FFFFFF
            c=ReadPixel(137,115) And $FFFFFF
            d=ReadPixel(73,67) And $FFFFFF
            e=ReadPixel(9,20) And $FFFFFF
            f=ReadPixel(138,115) And $FFFFFF
            g=ReadPixel(10,116) And $FFFFFF
            Print r : Print a : Print b : Print c : Print d : Print e : Print f : Print g
            """);
        var frame = Frame(12);
        Assert.Equal($"1\n{At(frame, 0, 0)}\n{At(frame, 0, 0)}\n{At(frame, 63, 47)}\n{At(frame, 31, 23)}\n0\n0\n0\n", output);
    }

    [Fact]
    public void Default_rectangle_is_the_movie_size_at_0_0()
    {
        var output = Run($"""
            SetMovieClock 0
            m=OpenMovie("{Ipb}")
            Cls
            r=DrawMovie(m)
            a=ReadPixel(0,0) And $FFFFFF
            b=ReadPixel(63,47) And $FFFFFF
            c=ReadPixel(64,0) And $FFFFFF
            d=ReadPixel(0,48) And $FFFFFF
            Print r : Print a : Print b : Print c : Print d
            """);
        var frame = Frame(0);
        Assert.Equal($"1\n{At(frame, 0, 0)}\n{At(frame, 63, 47)}\n0\n0\n", output);
    }

    [Fact]
    public void Origin_and_Viewport_do_not_apply()
    {
        var output = Run($"""
            SetMovieClock 0
            m=OpenMovie("{Ipb}")
            Cls
            Origin 50,50
            Viewport 0,0,8,8
            r=DrawMovie(m)
            Origin 0,0
            Viewport 0,0,320,240
            a=ReadPixel(63,47) And $FFFFFF
            b=ReadPixel(113,97) And $FFFFFF
            Print r : Print a : Print b
            """);
        Assert.Equal($"1\n{At(Frame(0), 63, 47)}\n0\n", output);
    }

    [Fact]
    public void Drawing_into_an_image_buffer()
    {
        var output = Run($"""
            SetMovieClock 0
            m=OpenMovie("{Ipb}")
            img=CreateImage(64,48)
            SetBuffer ImageBuffer(img)
            r=DrawMovie(m)
            a=ReadPixel(5,5) And $FFFFFF
            SetBuffer FrontBuffer()
            Print r : Print a
            """);
        Assert.Equal($"1\n{At(Frame(0), 5, 5)}\n", output);
    }

    [Fact]
    public void Calling_faster_than_the_frame_rate_redraws_the_same_frame()
    {
        var output = Run($"""
            SetMovieClock 0
            m=OpenMovie("{Ipb}")
            SetMovieClock 10
            r1=DrawMovie(m)
            a=ReadPixel(5,5) And $FFFFFF
            Cls
            SetMovieClock 20
            r2=DrawMovie(m)
            b=ReadPixel(5,5) And $FFFFFF
            Print r1 : Print r2 : Print a : Print b
            """);
        var pixel = At(Frame(0), 5, 5);
        Assert.Equal($"1\n1\n{pixel}\n{pixel}\n", output);
    }

    [Fact]
    public void The_movie_ends_when_a_draw_passes_the_last_frame() =>
        Assert.Equal("1\n1\n0\n0\n0\n64\n0\n", Run($"""
            SetMovieClock 0
            m=OpenMovie("{Ipb}")
            SetMovieClock 960
            r1=DrawMovie(m)
            p1=MoviePlaying(m)
            SetMovieClock 1000
            Cls
            r2=DrawMovie(m)
            p2=MoviePlaying(m)
            a=ReadPixel(5,5) And $FFFFFF
            w=MovieWidth(m)
            SetMovieClock 100
            r3=DrawMovie(m)
            Print r1 : Print p1 : Print r2 : Print p2 : Print a : Print w : Print r3
            """));

    /// <summary>Two DrawMovie calls in one frame with the clock moved between them: the first rectangle keeps the earlier
    /// frame (the drawing still pending is sent before the texture takes the later frame). Drawn into an image, so no
    /// present at DrawMovie's pump point sends it either.</summary>
    [Fact]
    public void A_second_draw_of_a_later_frame_leaves_the_first_rectangle_alone()
    {
        var points = Telling(12, 0);
        var output = Run($"""
            Dim a(1) : Dim b(1)
            Flip
            SetMovieClock 0
            m=OpenMovie("{Ipb}")
            img=CreateImage(200,48)
            SetBuffer ImageBuffer(img)
            r1=DrawMovie(m,0,0)
            SetMovieClock 480
            r2=DrawMovie(m,100,0)
            {ReadInto("a", points)}
            {ReadInto("b", points, 100)}
            SetBuffer FrontBuffer()
            Print r1 : Print r2 : Print a(0) : Print b(0)
            """);
        Assert.Equal("1\n1\n" + Expected(0, points) + Expected(12, points), output);
    }

    /// <summary>DrawMovie is a pump point, as bbDrawMovie calls gx_runtime->idle(): a front-buffer loop with no Flip and no
    /// input read is presented to the window. The loop runs until 20 presents (or 5 s, without which it would never end
    /// when DrawMovie does not present); the picture is taken at the 15th, since the first presents of a new window read
    /// back black here although the display holds the movie.</summary>
    [Fact]
    public void A_DrawMovie_loop_without_Flip_is_presented()
    {
        var start = -1;
        (int Width, int Height, Color[] Pixels)? shot = null;
        var (_, output) = GraphicsRun.Run($"""
            Graphics 320,240,0,2
            SetMovieClock 0
            m=OpenMovie("{Ipb}")
            Cls
            p=PresentsSoFar()
            t=MilliSecs()
            While PresentsSoFar()-p<20 And MilliSecs()-t<5000
                DrawMovie m,0,0,320,240
            Wend
            Print PresentsSoFar()-p>=20
            """, h =>
        {
            h.CapturePresents = true;
            h.Script.AfterPumps(1, x => start = x.Presents)
                    .When(() => h.Presents >= start + 15, x => shot = x.LastPresented);
        }, typeof(MovieProbe));
        Assert.Equal("1\n", output);
        var (width, height, pixels) = Assert.NotNull(shot);
        // Display (162,122) is inside the 5x5 block of the movie's pixel (32,24).
        var presented = pixels[(int)(122.5 * height / 240) * width + (int)(162.5 * width / 320)];
        Assert.Equal(At(Frame(0), 32, 24), (presented.R << 16) | (presented.G << 8) | presented.B);
    }

    /// <summary>Closing the window during a DrawMovie loop ends the program, as during a Flip loop.</summary>
    [Fact]
    public void Closing_the_window_during_a_DrawMovie_loop_ends_the_program()
    {
        var (host, output) = GraphicsRun.Run($"""
            Graphics 320,240,0,2
            SetMovieClock 0
            m=OpenMovie("{Ipb}")
            Print "a"
            For i=1 To 3000 : DrawMovie m : Next
            Print "b"
            """, h => h.Script.AfterPumps(500, x => x.InjectClose()), typeof(MovieProbe));
        Assert.Equal("a\n", output);
        Assert.False(host.EndedByEnd);
        Assert.Null(host.OpenWindowForTests);
    }

    /// <summary>An existing file that is not a playable movie gives 0 with a debug warning once per extension; a missing
    /// file gives 0 silently.</summary>
    [Fact]
    public void OpenMovie_of_an_unplayable_file_warns_once_per_extension_in_debug_mode()
    {
        var folder = Path.Combine(Path.GetTempPath(), "bolt-movie-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string P(string name) => Path.Combine(folder, name);
        foreach (var name in new[] { "a.avi", "b.avi", "c.mp4", "d" })
            File.WriteAllBytes(P(name), [1, 2, 3, 4]);
        string Log(bool debug, out string output)
        {
            var log = new StringWriter { NewLine = "\n" };
            var previous = Console.Error;
            GraphicsRun.OnGpu(() => Console.SetError(log));
            try
            {
                output = GraphicsRun.RunWithOptions(o => o.Debug = debug, $"""
                    Graphics 320,240,0,2
                    Print OpenMovie("{P("a.avi")}")+" "+OpenMovie("{P("b.avi")}")+" "+OpenMovie("{P("c.mp4")}")+" "+OpenMovie("{P("d")}")
                    Print OpenMovie("{P("missing.mpg")}")
                    Print OpenMovie("{Clip("mpeg2.mpg")}")
                    """).Output;
            }
            finally
            {
                GraphicsRun.OnGpu(() => Console.SetError(previous));
            }
            return log.ToString();
        }
        try
        {
            var log = Log(debug: true, out var output);
            Assert.Equal("0 0 0 0\n0\n0\n", output);
            Assert.Equal([
                "OpenMovie cannot play this .avi file in Bolt (MPEG-1 .mpg only)",
                "OpenMovie cannot play this .mp4 file in Bolt (MPEG-1 .mpg only)",
                "OpenMovie cannot play this extension-less file in Bolt (MPEG-1 .mpg only)",
                "OpenMovie cannot play this .mpg file in Bolt (MPEG-1 .mpg only)",
            ], log.Split('\n').Where(line => line.StartsWith("OpenMovie")));
            Assert.DoesNotContain("OpenMovie", Log(debug: false, out _));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void MoviePlaying_does_not_look_at_the_clock() =>
        Assert.Equal("1\n", Run($"""
            SetMovieClock 0
            m=OpenMovie("{Ipb}")
            SetMovieClock 5000
            Print MoviePlaying(m)
            """));

    [Fact]
    public void Odd_rectangles_do_not_fail() =>
        Assert.Equal("1\n1\n1\n1\n", Run($"""
            SetMovieClock 0
            m=OpenMovie("{Ipb}")
            r1=DrawMovie(m,0,0,0,0)
            r2=DrawMovie(m,-500,-500)
            r3=DrawMovie(m,0,0,100000,100000)
            r4=DrawMovie(m,300,220,64,48)
            Print r1 : Print r2 : Print r3 : Print r4
            """));

    /// <summary>The clock passes Int32.MaxValue between OpenMovie and DrawMovie: 2147483600 to -2147483296 is 400 ms on
    /// a clock that wraps, so frame 10 is due.</summary>
    [Fact]
    public void The_clock_may_wrap()
    {
        var points = Telling(10, 0, 8, 11);   // frame 9 of the clip is the same picture as frame 10
        var output = Run($"""
            Dim a(3)
            SetMovieClock 2147483600
            m=OpenMovie("{Ipb}")
            SetMovieClock -2147483296
            r=DrawMovie(m)
            {ReadInto("a", points)}
            Print r
            For k=0 To 2 : Print a(k) : Next
            """);
        Assert.Equal("1\n" + Expected(10, points), output);
    }

    [Fact]
    public void Two_movies_of_one_file_play_independently()
    {
        var points = Telling(10, 5, 0);
        var output = Run($"""
            Dim a(2) : Dim b(2)
            SetMovieClock 0
            m1=OpenMovie("{Ipb}")
            SetMovieClock 200
            m2=OpenMovie("{Ipb}")
            SetMovieClock 400
            r1=DrawMovie(m1,0,0)
            r2=DrawMovie(m2,100,0)
            {ReadInto("a", points)}
            {ReadInto("b", points, 100)}
            Print r1 : Print r2
            For k=0 To 1 : Print a(k) : Next
            For k=0 To 1 : Print b(k) : Next
            """);
        Assert.Equal("1\n1\n" + Expected(10, points) + Expected(5, points), output);
    }

    [Fact]
    public void Close_frees_and_later_use_fails()
    {
        Assert.Equal("1\n0\n", Run($"""
            m=OpenMovie("{Ipb}")
            a=MoviesOpen()
            CloseMovie m
            b=MoviesOpen()
            CloseMovie m
            CloseMovie 12345
            Print a : Print b
            """));
        Assert.Equal("Movie does not exist", Fails($"""
            m=OpenMovie("{Ipb}")
            CloseMovie m
            r=DrawMovie(m)
            """));
        Assert.Equal("Movie does not exist", Fails("Print MovieWidth(0)"));
        Assert.Equal("Movie does not exist", Fails("Print MovieHeight(0)"));
        Assert.Equal("Movie does not exist", Fails("Print MoviePlaying(0)"));
    }

    [Fact]
    public void Graphics_closes_every_movie()
    {
        Assert.Equal("1\n0\n", Run($"""
            m=OpenMovie("{Ipb}")
            a=MoviesOpen()
            Graphics 320,240,0,2
            Print a : Print MoviesOpen()
            """));
        Assert.Equal("Movie does not exist", Fails($"""
            m=OpenMovie("{Ipb}")
            Graphics 320,240,0,2
            r=DrawMovie(m)
            """));
    }

    [Fact]
    public void At_most_64_movies_are_open() =>
        Assert.Equal("1\n0\n1\n64\n", Run($"""
            Dim h(64)
            ok=1
            For i=1 To 64
                h(i)=OpenMovie("{Ipb}")
                If h(i)=0 Then ok=0
            Next
            Print ok
            Print OpenMovie("{Ipb}")
            CloseMovie h(1)
            Print OpenMovie("{Ipb}")<>0
            Print MoviesOpen()
            """));

    [Fact]
    public void A_movie_with_sound_starts_and_stops_its_channel() =>
        Assert.Equal("1\n0\n", Run($"""
            m=OpenMovie("{Clip("sound30.mpg")}")
            Print MovieSoundPlaying(m)
            CloseMovie m
            Print KeptSoundPlaying()
            """));

    [Fact]
    public void A_silent_movie_has_no_channel() =>
        Assert.Equal("0\n", Run($"""
            m=OpenMovie("{Ipb}")
            Print MovieSoundPlaying(m)
            """));

    [Fact]
    public void Mute_applies_to_movie_sound()
    {
        Assert.False(AudioDevice.Default.Mute);
        var output = GraphicsRun.RunWithOptions(o => o.Mute = true, $"""
            Graphics 320,240,0,2
            m=OpenMovie("{Clip("sound30.mpg")}")
            Print AudioMuted()
            Print MovieSoundPlaying(m)
            """, typeof(MovieProbe)).Output;
        Assert.Equal("1\n1\n", output);
        Assert.False(AudioDevice.Default.Mute);   // put back at the end of the run
    }

    /// <summary>Frame 12 of ipb25 stretched 4 times to (32,24,256,192) on a cleared display, as presented
    /// (<c>Movie/movie-frame12.png</c>; <c>BOLT_RECORD_BASELINES=1</c> records it again).</summary>
    [Fact]
    public void A_known_frame_matches_its_picture()
    {
        (int Width, int Height, Color[] Pixels)? shot = null;
        var (host, output) = GraphicsRun.Run($"""
            Graphics 320,240,0,2
            SetMovieClock 0
            m=OpenMovie("{Ipb}")
            SetMovieClock 480
            Cls
            DrawMovie m,32,24,256,192
            Flip
            WaitKey
            """, h => h.Script.When(HostActivity.WaitKey, x =>
            {
                shot = x.ReadDisplayForTests();
                x.InjectKey(Space, true);
                x.InjectKey(Space, false);
            }), typeof(MovieProbe));
        Assert.Equal("", output);
        Assert.NotNull(shot);
        var (width, height, pixels) = shot.Value;
        Assert.Equal((320, 240), (width, height));
        PictureBaseline.Check("movie-frame12", pixels, width, height,
            Path.Combine(SourceFolder(), "Movie"), Path.Combine(AppContext.BaseDirectory, "BaselineFailures"),
            Environment.GetEnvironmentVariable(PictureBaseline.RecordVariable) == "1", sourceBaselines: null, PictureBaseline.PlatformVariant);
    }
}
