using Bolt.Export;
using Bolt.Export.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>An exported game's error screen in a real window: a printed program run through <see cref="ExportedGame"/>
/// that fails shows "The game stopped" until a key is pressed; with BOLT_WINDOWED=1 it does not wait.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class ExportedGameTests : IDisposable
{
    readonly string saves = Directory.CreateTempSubdirectory("bolt exported saves ").FullName;

    public void Dispose() => Directory.Delete(saves, recursive: true);

    const string Failing = "Graphics 320,240,0,2\nClsColor 0,0,200\nCls\nFlip\nx = 0\nPrint 10 / x";

    static readonly ExportedGameSettings Game = new() { Id = "smoke-game", Name = "Smoke", Version = "1.0" };

    static PrintedProgram Print(string source) =>
        RoslynBackend.Load(ProgramPrinter.Print(ProgramCompiler.Trees(BlitzProgram.Bind(ProgramLoader.LoadFromText("main.bb", source),
            new BlitzRunOptions { Debug = false })), name => name));

    (int Exit, WindowHost Host, string Errors) Run(string source, Dictionary<string, string> environment, Action<WindowHost> setup)
    {
        environment["BOLT_SAVES"] = saves;
        var program = Print(source);
        var errors = new StringWriter { NewLine = "\n" };
        WindowHost? host = null;
        var exit = -1;
        GraphicsRun.OnGpu(() =>
        {
            var launch = new ExportedGameLaunch
            {
                BaseDirectory = AppContext.BaseDirectory, Platform = GamePlatform.Linux, Environment = environment.GetValueOrDefault,
                Home = saves, Out = TextWriter.Null, Error = errors,
                HostFactory = options =>
                {
                    host = new WindowHost(options);
                    setup(host);
                    return host;
                },
            };
            try { exit = ExportedGame.Run(program, Game, [], launch); }
            finally { host?.Dispose(); }
        });
        return (exit, host!, errors.ToString());
    }

    [Fact] public void A_runtime_error_shows_the_game_stopped_until_a_key()
    {
        (int Width, int Height, Color[] Pixels)? screen = null;
        var fileBeforeTheKey = false;
        var (exit, host, errors) = Run(Failing, [], h =>
        {
            h.CapturePresents = true;
            h.Script.When(HostActivity.Stopped, w =>
            {
                screen = w.LastPresented;
                fileBeforeTheKey = File.Exists(Path.Combine(saves, ExportedGame.ErrorFile));
                w.InjectKey(57, down: true);   // space
            });
        });
        Assert.Equal(2, exit);
        Assert.Equal("main.bb(6): Integer divide by zero\n", errors);
        Assert.True(host.Script.Done, "the error screen did not wait for a key");
        Assert.Null(host.OpenWindowForTests);
        Assert.True(fileBeforeTheKey, "last-error.txt is written before the screen waits");
        Assert.StartsWith("The game stopped\n\nInteger divide by zero\nmain.bb, line 6\n", File.ReadAllText(Path.Combine(saves, ExportedGame.ErrorFile)));

        var (_, _, pixels) = Assert.NotNull(screen);
        Assert.DoesNotContain(pixels, p => p.B > 150 && p.R < 50 && p.G < 50);     // the game's blue is cleared away
        Assert.Contains(pixels, p => p.R > 200 && p.G < 120 && p.B < 120);         // the red title
        Assert.Contains(pixels, p => p.R > 200 && p.G > 200 && p.B > 200);         // the white message
        var lit = pixels.Count(p => p.R > 100 || p.G > 100 || p.B > 100);
        Assert.InRange(lit, 200, pixels.Length / 4);                               // text on black
    }

    [Fact] public void With_BOLT_WINDOWED_an_error_does_not_wait()
    {
        var (exit, host, errors) = Run(Failing, new() { ["BOLT_WINDOWED"] = "1" }, h => h.Script.When(HostActivity.Stopped, _ => { }));
        Assert.Equal(2, exit);
        Assert.Equal("main.bb(6): Integer divide by zero\n", errors);
        Assert.False(host.Script.Done, "the error screen was shown");
        Assert.StartsWith("The game stopped\n", File.ReadAllText(Path.Combine(saves, ExportedGame.ErrorFile)));
    }

    [Fact] public void A_game_that_ends_closes_its_window_without_waiting()
    {
        var (exit, host, errors) = Run("Graphics 320,240,0,2\nPrint \"done\"", [], h => h.Script.When(HostActivity.Ended, _ => { }));
        Assert.Equal(0, exit);
        Assert.Equal("", errors);
        Assert.False(host.Script.Done, "\"Program has ended\" waited");
        Assert.Null(host.OpenWindowForTests);
        Assert.False(File.Exists(Path.Combine(saves, ExportedGame.ErrorFile)));
    }
}
