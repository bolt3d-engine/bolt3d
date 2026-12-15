using System.Numerics;
using System.Runtime.CompilerServices;
using Bolt.Ui;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The gui sample (samples/blitz/gui/main.bb) run from a temporary copy of its folder, so its <c>.prefs</c> is
/// the test's own, driven by scripted GUI input (<see cref="WindowHost.GuiInputForTests"/>, one entry per GuiBegin, the
/// sample's one per frame) and, for what both the program (KeyHit) and the GUI read, by keys pressed on the window's
/// keyboard. Ruling R3: the first frame takes no input edges, so every script starts on frame 2. The title screen's
/// focus order is the name field, Play, Options, Quit; the options screen's starts with the volume slider.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class GuiSampleTests : IDisposable
{
    readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    static string SampleDir([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "samples", "blitz", "gui"));

    string Prefs => _temp[".prefs"];

    /// <summary>Copies the sample into the temporary folder and runs it there, muted. <paramref name="perFrame"/> gives
    /// the GUI's input at each GuiBegin (from 1), the pointer off the window and no keys unless it says otherwise; it
    /// may also press keys on the window's keyboard, which the GUI then sees when <paramref name="windowKeys"/> is set
    /// (else the window's keys are dropped). Returns how many frames the GUI saw; the run must end by End.</summary>
    int Run(Func<int, WindowHost, GuiInput, GuiInput> perFrame, bool windowKeys = false)
    {
        var source = SampleDir();
        Assert.True(File.Exists(Path.Combine(source, "main.bb")), "samples/blitz/gui/main.bb is missing");
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(_temp.Path, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
        int frames = 0;
        var (host, _) = GraphicsRun.RunFile(_temp["main.bb"], o =>
        {
            o.WorkingDirectory = _temp.Path;
            o.Mute = true;
        }, h => h.GuiInputForTests = input =>
        {
            frames++;
            if (frames > 200)
                h.InjectForcedClose();   // a sample that never ends fails below instead of hanging the run
            var still = input with
            {
                Pointer = new Vector2(-100, -100),
                PointerDown = false,
                PointerPressed = false,
                PointerReleased = false,
                Typed = "",
                KeysPressed = windowKeys ? input.KeysPressed : new HashSet<Key>(),
                KeysDown = windowKeys ? input.KeysDown : new HashSet<Key>(),
                PadPressed = new HashSet<GamepadButton>(),
            };
            return perFrame(frames, h, still);
        });
        Assert.True(host.EndedByEnd, "the sample did not end by End");
        return frames;
    }

    static GuiInput Press(GuiInput input, Key key) => input with { KeysPressed = new HashSet<Key> { key } };

    /// <summary>Title: Down three times to Options, Enter (frames 2 to 5); the options screen shows from frame 6. Then
    /// <paramref name="onOptions"/> plays from frame 7.</summary>
    static Func<int, WindowHost, GuiInput, GuiInput> ToOptions(Func<int, WindowHost, GuiInput, GuiInput> onOptions) =>
        (frame, host, input) => frame switch
        {
            2 or 3 or 4 => Press(input, Key.Down),
            5 => Press(input, Key.Enter),
            >= 7 => onOptions(frame, host, input),
            _ => input,
        };

    [Fact] public void The_sample_opens_its_options_and_saves_a_setting()
    {
        var frames = Run(ToOptions((frame, _, input) => frame switch
        {
            7 => Press(input, Key.Down),     // the volume slider
            8 => Press(input, Key.Left),     // a twentieth down: 0.95
            9 => Press(input, Key.Escape),   // back to the title screen
            11 => Press(input, Key.Up),      // from no focus, Up goes to the last control: Quit
            12 => Press(input, Key.Enter),
            _ => input,
        }));
        Assert.Equal(12, frames);
        var lines = File.ReadAllLines(Prefs);
        Assert.Contains("volume = 0.95", lines);
        Assert.Contains("name = Player", lines);
    }

    /// <summary>Review Focus 4: the slider bound to a preference every frame. The options screen's first frame saves the
    /// new key (volume = 1); ten frames with no input after it write nothing.</summary>
    [Fact] public void A_slider_bound_to_a_preference_writes_only_when_it_changes()
    {
        var writes = new List<DateTime>();
        var frames = Run(ToOptions((frame, _, input) =>
        {
            if (frame is >= 8 and <= 17)
            {
                Assert.True(File.Exists(Prefs), $"no .prefs at frame {frame}");
                writes.Add(File.GetLastWriteTimeUtc(Prefs));
            }
            return frame switch
            {
                18 => Press(input, Key.Escape),
                20 => Press(input, Key.Up),
                21 => Press(input, Key.Enter),
                _ => input,
            };
        }));
        Assert.Equal(21, frames);
        Assert.Equal(10, writes.Count);
        Assert.Single(writes.Distinct());
        Assert.Contains(File.ReadAllLines(Prefs), line => line.StartsWith("volume = 1", StringComparison.Ordinal));
    }

    /// <summary>Review Focus 1: the title screen quits on Escape (KeyHit), unless a text field has the keys. Frame 2 moves
    /// the focus to the name field, frame 3's Enter gives it the keys. An Escape pressed on the window's keyboard during
    /// frame 4 reaches the program's KeyHit and the GUI on frame 5: the field lets the keys go and the sample goes on. A
    /// second one, pressed during frame 7, quits it on frame 8.</summary>
    [Fact] public void Escape_in_a_focused_text_field_does_not_quit()
    {
        var frames = Run((frame, host, input) =>
        {
            if (frame is 4 or 7)
            {
                var keyboard = host.OpenWindowForTests!.Keyboard;   // the window's keyboard: KeyHit and the GUI both see it
                keyboard.Press(Key.Escape);
                keyboard.Release(Key.Escape);
            }
            return frame switch
            {
                2 => Press(input, Key.Down),
                3 => Press(input, Key.Enter),
                _ => input,
            };
        }, windowKeys: true);
        Assert.Equal(8, frames);
        Assert.Contains("name = Player", File.ReadAllLines(Prefs));
    }
}
