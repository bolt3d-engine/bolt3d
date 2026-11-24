using Xunit.Abstractions;

namespace Bolt.Blitz.SmokeTests;

/// <summary>pxGUI (https://github.com/mscansian/b3d-pxGUI, LGPLv3), a GUI library for Blitz3D written by someone else, used
/// as a real-world test. It is not part of this repository: it is found as <c>External/b3d-pxGUI</c> walking up from the
/// current directory, and the tests are skipped without it. Its sources and images are copied to a temporary directory
/// (without its .exe files, which never run) and the copy is deleted afterwards.</summary>
public sealed class PxGui : IDisposable
{
    /// <summary>The checkout's folder, or null when there is none.</summary>
    public static string? Source { get; } = Find();

    public const string SkipReason =
        "pxGUI was not found: clone https://github.com/mscansian/b3d-pxGUI into External/b3d-pxGUI to run these tests";

    /// <summary>The temporary copy (null when <see cref="Source"/> is).</summary>
    public string? Copy { get; }

    public PxGui()
    {
        if (Source is null)
            return;
        Copy = Path.Combine(Path.GetTempPath(), "bolt-pxgui-" + Guid.NewGuid().ToString("N"));
        foreach (var file in Directory.EnumerateFiles(Source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(Source, file);
            if (relative.StartsWith(".git", StringComparison.Ordinal) || file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                continue;
            var to = Path.Combine(Copy, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(file, to);
        }
    }

    public string PathOf(string relative) => Path.Combine(Copy!, relative);

    static string? Find()
    {
        for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        {
            var folder = Path.Combine(dir.FullName, "External", "b3d-pxGUI");
            if (File.Exists(Path.Combine(folder, "pxGUI.bb")))
                return folder;
        }
        return null;
    }

    public void Dispose()
    {
        if (Copy is null)
            return;
        try { Directory.Delete(Copy, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

/// <summary>A fact over pxGUI: skipped, with the reason, when its checkout is not there.</summary>
public sealed class PxGuiFactAttribute : FactAttribute
{
    public PxGuiFactAttribute()
    {
        if (PxGui.Source is null)
            Skip = PxGui.SkipReason;
    }
}

/// <summary>pxGUI's five programs, each run unchanged in a real window (from its own folder, as Blitz3D's IDE runs it) with
/// the mouse moves, clicks and keys a user would make injected by a <see cref="HostScript"/> at fixed frame counts. Each
/// must run without a runtime error through hover, clicks on buttons and check boxes, typing (with Backspace and Enter)
/// in text and password fields, and end cleanly, by End after its loop or a button that calls End. pxGUI has no drop-down
/// gadget (only the outdated example.bb names one, and real Blitz3D rejects that file too). How the screens compare with
/// real Blitz3D's is in docs/reports/real-world-pxgui.md.</summary>
[Collection(WindowCollection.Name)]
public sealed class PxGuiTests(PxGui pxgui, ITestOutputHelper log) : IClassFixture<PxGui>
{
    const int Esc = 1, Backspace = 14, Enter = 28, Space = 57;

    /// <summary>Example 1: type into the password field, copy it to the text field with a button, clear both with the other,
    /// untick "Enable form?", then the Close button ends the program.</summary>
    [PxGuiFact]
    public void Example_1_copies_and_clears_fields_and_closes_with_its_button()
    {
        Shot start = default, copied = default, cleared = default, disabled = default;
        var host = Run("Examples/Example 1.bb", (h, at) => at
            .Frame(3, x => { start = x.ReadDisplayForTests(); x.InjectMouseMove(100, 50); x.InjectMouseButton(1, true); })
            .Frame(5, x => x.InjectMouseButton(1, false))
            .Frame(6, x => Type(x, "ab"))
            .Frame(15, x => Click(x, 150, 135, down: true))       // Copy Field 1 to Field 2
            .Frame(17, x => x.InjectMouseButton(1, false))
            .Frame(22, x => { copied = x.ReadDisplayForTests(); Click(x, 150, 170, down: true); })   // Clear Fields
            .Frame(24, x => x.InjectMouseButton(1, false))
            .Frame(28, x => { cleared = x.ReadDisplayForTests(); Click(x, 32, 197, down: true); })   // Enable form?
            .Frame(30, x => x.InjectMouseButton(1, false))
            .Frame(34, x => { disabled = x.ReadDisplayForTests(); Click(x, 150, 375, down: true); }) // Close
            .Frame(36, x => x.InjectMouseButton(1, false)));
        Assert.Equal((300, 430), (start.Width, start.Height));
        Assert.True(Differs(start, copied, 25, 90, 250, 20), "Field 2 did not change when Field 1 was copied into it");
        Assert.True(Differs(copied, cleared, 25, 40, 250, 70), "the fields did not change when cleared");
        Assert.True(Differs(cleared, disabled, 25, 40, 250, 160), "the form did not change when disabled");
        Assert.True(host.EndedByEnd);
    }

    /// <summary>Example 2: open the high scores and go back, type a nickname (which enables Play), Play, wait for the
    /// progress bar's "Loading Error!", then its Exit button ends the program.</summary>
    [PxGuiFact]
    public void Example_2_walks_through_its_menus_and_exits_with_its_button()
    {
        Shot menu = default, scores = default, back = default, playing = default;
        var host = Run("Examples/Example 2.bb", (h, at) => at
            .Frame(3, x => { menu = x.ReadDisplayForTests(); Click(x, 150, 155, down: true); })    // Highscores
            .Frame(5, x => x.InjectMouseButton(1, false))
            .Frame(10, x => { scores = x.ReadDisplayForTests(); Click(x, 150, 222, down: true); })  // Back
            .Frame(12, x => x.InjectMouseButton(1, false))
            .Frame(16, x => { back = x.ReadDisplayForTests(); Click(x, 100, 65, down: true); })     // Nickname
            .Frame(18, x => x.InjectMouseButton(1, false))
            .Frame(19, x => Type(x, "Bob"))
            .Frame(30, x => Click(x, 150, 115, down: true))                                         // Play
            .Frame(32, x => x.InjectMouseButton(1, false))
            .Frame(60, x => playing = x.ReadDisplayForTests())
            .Frame(260, x => Click(x, 150, 205, down: true))                                        // Exit (after the bar)
            .Frame(262, x => x.InjectMouseButton(1, false)));
        Assert.Equal((300, 280), (menu.Width, menu.Height));
        Assert.True(Differs(menu, scores, 0, 30, 300, 180), "the high scores did not show");
        Assert.False(Differs(menu, back, 0, 0, 300, 280), "Back did not bring the menu back as it was");
        Assert.True(Differs(back, playing, 0, 30, 300, 200), "Play did not show the image and the bar");
        Assert.True(host.EndedByEnd);
    }

    /// <summary>The performance test: Space pauses it at a WaitKey and a key goes on; click a field and Backspace a
    /// character away; Esc ends the loop.</summary>
    [PxGuiFact]
    public void Performance_test_pauses_takes_a_backspace_and_ends_on_escape()
    {
        Shot before = default, after = default;
        var host = Run("Examples/Performance Test.bb", (h, at) => at
            .Frame(3, x => Press(x, Space))
            .Then(HostActivity.WaitKey, x => Press(x, Space))
            .Frame(6, x => { before = x.ReadDisplayForTests(); Click(x, 50, 43, down: true); })
            .Frame(8, x => x.InjectMouseButton(1, false))
            .Frame(9, x => Press(x, Backspace, 8))
            .Frame(12, x => Press(x, Enter, 13))
            .Frame(15, x => { after = x.ReadDisplayForTests(); Press(x, Esc); }));
        Assert.True(Differs(before, after, 20, 33, 100, 20), "the first field did not lose a character");
        Assert.True(host.EndedByEnd);
    }

    /// <summary>The temporary fonts: two fonts drawn with Text into an image, saved to GuiImages, loaded back as anim images
    /// and deleted; the window shows yellow and blue text, and Esc ends it.</summary>
    [PxGuiFact]
    public void Virtual_font_example_draws_its_two_fonts_and_ends_on_escape()
    {
        Shot shot = default;
        var host = Run("Examples/Virtual Font Example.bb", (h, at) => at
            .Frame(5, x => { shot = x.ReadDisplayForTests(); Press(x, Esc); }));
        Assert.True(shot.Pixels.Count(p => p is { R: 255, G: 255, B: 0 }) > 100, "no yellow text");
        Assert.True(shot.Pixels.Count(p => p is { R: 0, G: 0, B: 255 }) > 100, "no blue text");
        Assert.Empty(Directory.EnumerateFiles(pxgui.PathOf("GuiImages"), "~*"));   // its temporary files are deleted
        Assert.True(host.EndedByEnd);
    }

    /// <summary>The font tool: replace the name with "Abc" (Backspace six times), press the button; it draws the font into
    /// an image and saves Abc.bmp (1128 x 16) next to itself, then waits for a key.</summary>
    [PxGuiFact]
    public void Font_image_creator_saves_the_font_it_is_given()
    {
        var host = Run("Tools/FontCreator/Font Image Creator.bb", (h, at) =>
        {
            at.Frame(3, x => Click(x, 100, 30, down: true))
              .Frame(5, x => x.InjectMouseButton(1, false));
            for (var k = 0; k < 6; k++)
                at.Frame(6 + k * 2, x => Press(x, Backspace, 8));
            at.Frame(20, x => Type(x, "Abc"))
              .Frame(30, x => Click(x, 160, 215, down: true))
              .Frame(32, x => x.InjectMouseButton(1, false))
              .Then(HostActivity.WaitKey, x => Press(x, Space));
        });
        var saved = pxgui.PathOf("Tools/FontCreator/Abc.bmp");
        Assert.True(File.Exists(saved), "Abc.bmp was not saved");
        var header = File.ReadAllBytes(saved);
        Assert.Equal((1128, 16), (BitConverter.ToInt32(header, 18), Math.Abs(BitConverter.ToInt32(header, 22))));
        Assert.True(host.EndedByEnd);
    }

    // ----- helpers -----

    readonly record struct Shot(int Width, int Height, Color[] Pixels)
    {
        public static implicit operator Shot((int Width, int Height, Color[] Pixels) s) => new(s.Width, s.Height, s.Pixels);
    }

    /// <summary>The script's entries, at frame counts or waits. Frames count the window's presents from the first one that
    /// shows the GUI (the window also presents while a program loads, so earlier counts say nothing). An action at a
    /// frame runs at the first pump point after that present, before the program draws the next frame: a display read
    /// there shows the whole frame.</summary>
    sealed class Steps
    {
        readonly WindowHost host;
        int start = int.MaxValue / 2;

        public Steps(WindowHost host)
        {
            this.host = host;
            host.Script.When(() => ShowsGui(host.ReadDisplayForTests()), x => start = x.Presents);
        }

        public Steps Frame(int frame, Action<WindowHost> action)
        {
            host.Script.When(() => host.Presents >= start + frame, action);
            return this;
        }

        public Steps Then(HostActivity activity, Action<WindowHost> action)
        {
            host.Script.When(activity, action);
            return this;
        }
    }

    /// <summary>Runs the program from its own folder in the copy, with the script, and checks it ended without an error
    /// and closed its window.</summary>
    WindowHost Run(string relative, Action<WindowHost, Steps> script)
    {
        var path = pxgui.PathOf(relative);
        var started = Environment.TickCount64;
        var (host, _) = GraphicsRun.RunFile(path, o => o.WorkingDirectory = Path.GetDirectoryName(path), h => script(h, new Steps(h)));
        log.WriteLine($"{relative}: {host.Presents} frames in {Environment.TickCount64 - started} ms");
        Assert.True(host.Script.Done, "the program ended before the script was played");
        Assert.Null(host.OpenWindowForTests);
        return host;
    }

    /// <summary>pxGUI's grey background (PX_SetDefaultBackground: 175,175,175) covers most of the display and something is
    /// drawn on it: not the loading message (on black) nor a frame just cleared.</summary>
    static bool ShowsGui(Shot s)
    {
        var grey = s.Pixels.Count(p => p is { R: 175, G: 175, B: 175 });
        return grey > s.Pixels.Length / 2 && s.Pixels.Length - grey > 50;
    }

    static bool Differs(Shot a, Shot b, int x, int y, int width, int height)
    {
        for (var py = y; py < y + height; py++)
            for (var px = x; px < x + width; px++)
                if (a.Pixels[py * a.Width + px] != b.Pixels[py * b.Width + px])
                    return true;
        return false;
    }

    static void Click(WindowHost host, int x, int y, bool down)
    {
        host.InjectMouseMove(x, y);
        host.InjectMouseButton(1, down);
    }

    static void Press(WindowHost host, int scancode, int ascii = 0)
    {
        host.InjectKey(scancode, true, ascii);
        host.InjectKey(scancode, false);
    }

    /// <summary>Types the letters (Shift held for capitals), then Enter.</summary>
    static void Type(WindowHost host, string text)
    {
        const string Row2 = "qwertyuiop", Row3 = "asdfghjkl", Row4 = "zxcvbnm";
        const int LShift = 42;
        foreach (var typed in text)
        {
            var c = char.ToLowerInvariant(typed);
            var scancode = Row2.IndexOf(c) is >= 0 and var i2 ? 16 + i2
                : Row3.IndexOf(c) is >= 0 and var i3 ? 30 + i3
                : Row4.IndexOf(c) is >= 0 and var i4 ? 44 + i4
                : throw new ArgumentException($"No key for '{c}'", nameof(text));
            if (typed != c) host.InjectKey(LShift, true);
            Press(host, scancode, typed);
            if (typed != c) host.InjectKey(LShift, false);
        }
        Press(host, Enter, 13);
    }
}
