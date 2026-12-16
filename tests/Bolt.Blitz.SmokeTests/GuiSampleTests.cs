using System.Numerics;
using System.Runtime.CompilerServices;
using Bolt.Ui;
using Bolt.Testing;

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
        Path.GetFullPath(Path.Combine(RepositoryFolders.SourceFolder(thisFile), "..", "..", "samples", "blitz", "gui"));

    string Prefs => _temp[".prefs"];

    /// <summary>Copies the sample into the temporary folder and runs it there, muted. <paramref name="perFrame"/> gives
    /// the GUI's input at each GuiBegin (from 1), the pointer off the window and no keys unless it says otherwise; it
    /// may also press keys on the window's keyboard or inject them, which the GUI then sees when
    /// <paramref name="windowKeys"/> is set (else the window's keys and typing are dropped). Returns how many frames the
    /// GUI saw; the run must end by End. <paramref name="setup"/> runs on the host before the run (a pump-point script,
    /// say); <see cref="_frames"/> counts the GuiBegins so far while it runs.</summary>
    int Run(Func<int, WindowHost, GuiInput, GuiInput> perFrame, bool windowKeys = false, Action<WindowHost>? setup = null)
    {
        var source = SampleDir();
        Assert.True(File.Exists(Path.Combine(source, "main.bb")), "samples/blitz/gui/main.bb is missing");
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(_temp.Path, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
        _frames = 0;
        var (host, _) = GraphicsRun.RunFile(_temp["main.bb"], o =>
        {
            o.WorkingDirectory = _temp.Path;
            o.Mute = true;
        }, h =>
        {
            setup?.Invoke(h);
            h.GuiInputForTests = input => Script(h, input);
        });
        Assert.True(host.EndedByEnd, "the sample did not end by End");
        return _frames;

        GuiInput Script(WindowHost h, GuiInput input)
        {
            var frames = ++_frames;
            if (frames > 200)
                h.InjectForcedClose();   // a sample that never ends fails below instead of hanging the run
            var still = input with
            {
                Pointer = new Vector2(-100, -100),
                PointerDown = false,
                PointerPressed = false,
                PointerReleased = false,
                Typed = windowKeys ? input.Typed : "",
                KeysPressed = windowKeys ? input.KeysPressed : new HashSet<Key>(),
                KeysDown = windowKeys ? input.KeysDown : new HashSet<Key>(),
                PadPressed = new HashSet<GamepadButton>(),
            };
            return perFrame(frames, h, still);
        }
    }

    int _frames;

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

    /// <summary>Controller ruling R4: injected keys (InjectKey, which <c>bolt run --input</c> uses) reach the GUI as the
    /// window's keys do: presses, typed characters and held keys. Each key is injected during a frame's GuiBegin, so the
    /// program and the GUI see it on the next frame. Down and Enter give the name field the keys (the caret at the end),
    /// "x" is typed into it, then the key 1 with no character given (a <c>key</c> line of <c>--input</c>) types "1"; Escape
    /// leaves it (the sample goes on); Down twice and Enter open the options, Down and Left set the volume, Escape
    /// goes back; Shift held with Tab moves the focus backwards from none, to Quit, and Enter quits.</summary>
    [Fact] public void Injected_keys_drive_the_menus()
    {
        const int EscKey = 1, Enter = 28, Down = 208, Left = 203, X = 45, One = 2, Shift = 42, Tab = 15;
        static void Hit(WindowHost host, int scancode, int ascii = 0)
        {
            host.InjectKey(scancode, true, ascii);
            host.InjectKey(scancode, false);
        }
        var frames = Run((frame, host, input) =>
        {
            switch (frame)
            {
                case 1 or 7 or 8 or 11: Hit(host, Down); break;
                case 2 or 9: Hit(host, Enter); break;
                case 3: Hit(host, X, 'x'); break;
                case 4: Hit(host, One); break;
                case 5 or 13: Hit(host, EscKey); break;
                case 12: Hit(host, Left); break;
                case 15:
                    host.InjectKey(Shift, true);
                    Hit(host, Tab);
                    break;
                case 16:
                    host.InjectKey(Shift, false);
                    Hit(host, Enter);
                    break;
            }
            return input;
        }, windowKeys: true);
        Assert.Equal(17, frames);
        var lines = File.ReadAllLines(Prefs);
        Assert.Contains("name = Playerx1", lines);
        Assert.Contains("volume = 0.95", lines);
    }

    /// <summary>An Escape injected at the pump point inside GuiBegin of frame <paramref name="frame"/> (as GuiBegin reads
    /// its input), so after the program's KeyHit(1) of that frame: the GUI acts on it in that frame, and the program's
    /// KeyHit reads it in the next. A key pressed during the update or RenderWorld arrives like this.</summary>
    void EscapeInsideGuiBegin(WindowHost host, int frame) =>
        host.Script.When(() => _frames == frame - 1 && Environment.StackTrace.Contains("ReadGuiInput", StringComparison.Ordinal),
            h =>
            {
                h.InjectKey(1, true);
                h.InjectKey(1, false);
            });

    /// <summary>Final review: an Escape that the name field takes in frame 5 (it lets the keys go) is read by the
    /// program's KeyHit in frame 6, where GuiWantsKeys() (frame 5's) must still be 1, so the sample does not quit. A
    /// second Escape, injected during frame 7's GuiBegin callback (so before frame 8's KeyHit), quits it in frame 8.</summary>
    [Fact] public void An_Escape_the_text_field_took_inside_GuiBegin_does_not_also_quit()
    {
        var frames = Run((frame, host, input) =>
        {
            if (frame == 7)
            {
                host.InjectKey(1, true);
                host.InjectKey(1, false);
            }
            return frame switch
            {
                2 => Press(input, Key.Down),
                3 => Press(input, Key.Enter),
                _ => input,
            };
        }, windowKeys: true, setup: h => EscapeInsideGuiBegin(h, 5));
        Assert.Equal(8, frames);
    }

    /// <summary>Final review: an Escape taken as GuiBack() by the options screen in frame 8 (back to the title) is read by
    /// the program's KeyHit in frame 9, on the title screen, where it would quit: GuiWantsKeys() is 1 because the program
    /// took the GUI's Back. Up and Enter on Quit then end it in frame 12.</summary>
    [Fact] public void An_Escape_taken_as_GuiBack_inside_GuiBegin_does_not_also_quit()
    {
        var frames = Run(ToOptions((frame, _, input) => frame switch
        {
            11 => Press(input, Key.Up),
            12 => Press(input, Key.Enter),
            _ => input,
        }), windowKeys: true, setup: h => EscapeInsideGuiBegin(h, 8));
        Assert.Equal(12, frames);
    }
}
