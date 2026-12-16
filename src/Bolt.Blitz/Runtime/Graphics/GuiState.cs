using Bolt.Ui;

namespace Bolt.Blitz;

/// <summary>The run's GUI (<see cref="GuiCommands"/>): one <see cref="Gui"/>, made on the first Gui command that needs a
/// window, whether a GUI frame is open (GuiBegin without GuiEnd yet), and the blocks open in it, innermost last. The
/// stack is checked here, so a wrong or missing end command stops the program with a Blitz error naming the block,
/// before the engine sees it. Also the GUI's theme and its keys setting, which need no window (the GUI takes them when
/// it is made), the theme files read (cached by full path and last write time) and the theme's sounds (loaded once per
/// path through the run's <see cref="BlitzAudio"/>).</summary>
internal sealed class GuiState : IDisposable
{
    static readonly IReadOnlySet<Key> noKeys = new HashSet<Key>();
    static readonly IReadOnlySet<GamepadButton> noPadButtons = new HashSet<GamepadButton>();

    readonly List<(string Kind, string Id, IDisposable Scope)> blocks = [];
    readonly Dictionary<string, (DateTime Time, Theme Theme)> themeFiles = new(StringComparer.Ordinal);
    readonly Dictionary<string, Bolt.Audio.Sound> sounds = new(StringComparer.Ordinal);   // path -> the sound, with no handle
    Gui? gui;
    BlitzRuntime? runtime;
    Theme? theme;
    string? themeSource;   // what GuiTheme last set: "dark" or "light" and the program's folder, or a file's full path and write time
    Func<Theme>? makeTheme;   // makes a fresh copy of that theme
    // The GuiStyle calls made on the theme since GuiTheme last gave a fresh copy, in order. A program that sets its theme
    // and styles every frame (GuiTheme, then the same GuiStyle calls) keeps the theme it has: GuiTheme of the same theme
    // starts a replay (replayed >= 0), each GuiStyle that repeats the next recorded call only moves it on, and the theme
    // is made afresh only when the calls differ, or when the theme is used before they are all repeated
    // (CompleteReplay). So the GUI's lookups stay cached.
    readonly List<(string Key, string Value)> styles = [];
    int replayed = -1;
    bool keysEnabled = true;
    bool begunThisFrame, begunLastFrame;   // a GuiBegin since the last Flip, and between the two Flips before it
    bool endedThisFrame, endedLastFrame;   // the same for GuiEnd

    // Whether GuiBack() gave 1 for the latest GuiBegin's Back, and for the one before it (kept while a frame is open, so
    // GuiWantsKeys keeps answering for the last GuiEnd).
    bool backTaken, backTakenBefore;

    /// <summary>GuiBack() gave 1: the program took the GUI's Back (Escape or the pad's B) as its own.</summary>
    public void BackTaken() => backTaken = true;

    /// <summary>GuiWantsKeys: the GUI's <see cref="Gui.WantsKeys"/> at the last GuiEnd, or the program took that frame's
    /// Back with GuiBack(). The engine leaves Back out (a game that reads Escape itself must still get it); a program
    /// that took it must not act on the same key again when its own KeyHit reads it a frame late. False once a frame
    /// without GuiBegin has passed (<see cref="Shown"/>).</summary>
    public bool WantsKeys(Gui gui) => Shown && (gui.WantsKeys || (InFrame ? backTakenBefore : backTaken));

    /// <summary>GuiFocused$: the id of the GUI's focused control, or "" when none, or when the GUI was not drawn in the
    /// last frame (<see cref="Shown"/>) and no frame of it is open.</summary>
    public string Focused(Gui gui) => Shown || InFrame ? gui.FocusedId ?? "" : "";

    /// <summary>GuiWantsMouse: the GUI's <see cref="Gui.WantsMouse"/> at the last GuiEnd, while <see cref="Shown"/>.</summary>
    public bool WantsMouse(Gui gui) => Shown && gui.WantsMouse;

    /// <summary>True when the last GuiEnd was in this frame or the last (between the two Flips before this one): what
    /// the GUI wanted then still counts, and a GUI no longer drawn wants nothing. The frame after the GUI's last one
    /// still counts, so a key the GUI used in its last frame, read by the program's KeyHit before the next Flip, is
    /// still the GUI's. A GUI that reappears answers 0 between its first GuiBegin and GuiEnd: the last GuiEnd's answer
    /// was for the GUI as it was frames ago.</summary>
    bool Shown => endedThisFrame || endedLastFrame;

    /// <summary>True between GuiBegin and GuiEnd.</summary>
    public bool InFrame { get; private set; }

    /// <summary>The run's GUI, made on the first call. Without a window it throws Bolt's usual "This command needs a
    /// window".</summary>
    public Gui Of(BlitzRuntime runtime)
    {
        _ = runtime.Graphics;
        if (gui != null)
            return gui;
        this.runtime = runtime;
        gui = new Gui { Theme = ThemeOf(runtime), KeysEnabled = keysEnabled };
        gui.SoundRequested += PlaySound;
        return gui;
    }

    /// <summary>The GUI's theme: the dark built-in until GuiTheme sets one. Always the run's own copy, which GuiStyle may
    /// change.</summary>
    public Theme ThemeOf(BlitzRuntime runtime)
    {
        CompleteReplay();
        return theme ??= Builtin(runtime, Theme.Dark);
    }

    /// <summary>A run's copy of a built-in theme: its font, image and sound paths are found in the program's current
    /// folder (as LoadImage finds a file), not the process's.</summary>
    static Theme Builtin(BlitzRuntime runtime, Theme builtin) => builtin.Clone(FileState.Of(runtime).CurrentDirectory);

    /// <summary>How many theme files were read (parsed) in the run.</summary>
    internal int ThemeFileReads { get; private set; }

    /// <summary>How many theme sounds were played in the run.</summary>
    internal int ThemeSoundsPlayed { get; private set; }

    /// <summary>GuiTheme: <c>dark</c> or <c>light</c> (any case) is a built-in theme, any other name a theme file (found
    /// as LoadImage finds one). A file is read once per full path and last write time, and a theme set again unchanged
    /// is kept as it is, so a program may set its theme every frame; so may it make the same GuiStyle calls after it
    /// (<see cref="styles"/>). Otherwise the GUI gets a fresh copy: a theme set again loses the GuiStyle changes made to
    /// it.</summary>
    public void SetTheme(BlitzRuntime runtime, string name)
    {
        string source;
        Func<Theme> make;
        switch (name.ToLowerInvariant())
        {
            case "dark":
                (source, make) = ("dark|" + FileState.Of(runtime).CurrentDirectory, () => Builtin(runtime, Theme.Dark));
                break;
            case "light":
                (source, make) = ("light|" + FileState.Of(runtime).CurrentDirectory, () => Builtin(runtime, Theme.Light));
                break;
            default:
                var path = BlitzPath.ResolveForReading(runtime, name);
                if (path.Length == 0 || !File.Exists(path))
                    throw new BlitzRuntimeException($"Theme file \"{name}\" not found");
                var time = File.GetLastWriteTimeUtc(path);
                source = path + "|" + time.Ticks;
                make = () => LoadThemeFile(name, path, time).Clone();
                break;
        }
        if (source == themeSource && theme != null)
        {
            replayed = styles.Count > 0 ? 0 : -1;
            return;
        }
        theme = make();
        themeSource = source;
        makeTheme = make;
        styles.Clear();
        replayed = -1;
        if (gui != null)
            gui.Theme = theme;
    }

    /// <summary>Ends a replay of the GuiStyle calls (see <see cref="styles"/>) before the theme is used or changed: when
    /// not all of them were repeated, the theme is made afresh with those that were.</summary>
    void CompleteReplay()
    {
        if (replayed < 0)
            return;
        if (replayed < styles.Count)
        {
            styles.RemoveRange(replayed, styles.Count - replayed);
            theme = makeTheme!();
            foreach (var (key, value) in styles)
                theme[key] = value;
            if (gui != null)
                gui.Theme = theme;
        }
        replayed = -1;
    }

    /// <summary>A theme file as read, from the cache while its write time is the same.</summary>
    Theme LoadThemeFile(string name, string path, DateTime time)
    {
        if (themeFiles.TryGetValue(path, out var cached) && cached.Time == time)
            return cached.Theme;
        Theme loaded;
        try
        {
            loaded = Theme.Load(path);
        }
        catch (FormatException e)   // "<path>(<line>): <reason>", named as the program names the file
        {
            var message = e.Message.StartsWith(path + "(", StringComparison.Ordinal) ? name + e.Message[path.Length..] : e.Message;
            throw new BlitzRuntimeException(message, e);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new BlitzRuntimeException($"Theme file \"{name}\" could not be read", e);
        }
        ThemeFileReads++;
        themeFiles[path] = (time, loaded);
        return loaded;
    }

    /// <summary>GuiStyle: one key of the current theme (the run's own copy), checked by the engine.</summary>
    public void Style(BlitzRuntime runtime, string key, string value)
    {
        if (replayed >= 0 && replayed < styles.Count && styles[replayed] == (key, value))
        {
            replayed++;   // the theme has it already
            return;
        }
        try
        {
            ThemeOf(runtime)[key] = value;
        }
        catch (ArgumentException e)
        {
            throw new BlitzRuntimeException(e.Message, e);
        }
        styles.Add((key, value));
    }

    /// <summary>GuiKeys: whether keys and the gamepad move between the GUI's controls.</summary>
    public bool KeysEnabled
    {
        get => keysEnabled;
        set
        {
            keysEnabled = value;
            if (gui != null)
                gui.KeysEnabled = value;
        }
    }

    /// <summary>A theme sound asked for by a click: loaded once per path through the run's sounds, but with no handle (a
    /// program's handles are its own), and played at the default volume. One that cannot be loaded stops the
    /// program.</summary>
    void PlaySound(string path)
    {
        var audio = BlitzAudio.Of(runtime!);
        if (!sounds.TryGetValue(path, out var sound))
        {
            sound = audio.LoadOwn(path) ?? throw new BlitzRuntimeException($"Theme sound \"{path}\" could not be loaded");
            sounds[path] = sound;
        }
        audio.PlayOwn(sound);
        ThemeSoundsPlayed++;
    }

    /// <summary>The run's GUI for a control or a block: only inside a GUI frame.</summary>
    public Gui InFrameOf(BlitzRuntime runtime)
    {
        CompleteReplay();
        var current = Of(runtime);
        if (!InFrame)
            throw new BlitzRuntimeException("Gui commands need GuiBegin first");
        return current;
    }

    /// <summary>GuiBegin: reads the host's input for this frame (program pixels), then starts the GUI's frame on the
    /// back buffer, over what is drawn there (a 3D program's RenderWorld included). Input is read first: it is a pump
    /// point, which may present. A GUI that has just appeared (no GuiBegin in this frame or the one before it; the first
    /// of the run too) takes no edges, only what is held: the Escape that opened a pause menu is not its Back, and the
    /// click that opened it presses nothing under the pointer. Its panels are all newly shown (<see cref="Gui.Hidden"/>):
    /// the focus it had frames ago is dropped, and with GuiKeys on its first panel's first control takes the focus.</summary>
    public void Begin(BlitzRuntime runtime)
    {
        CompleteReplay();
        var current = Of(runtime);
        CheckNoFrame();
        var input = runtime.Host.ReadGuiInput();
        if (!begunThisFrame && !begunLastFrame)
        {
            current.Hidden();   // its panels are all new: the first one's first control takes the focus
            input = input with
            {
                PointerPressed = false,
                PointerReleased = false,
                Wheel = 0,
                Typed = "",
                KeysPressed = noKeys,
                PadPressed = noPadButtons,
            };
        }
        begunThisFrame = true;
        backTakenBefore = backTaken;
        backTaken = false;
        var graphics = runtime.Graphics;
        current.Begin(graphics.DrawInto(graphics.Back), input);
        InFrame = true;
    }

    /// <summary>GuiEnd: every block must be closed; then the GUI's frame ends and the GUI is drawn into the back buffer.
    /// The host's frame is aimed at the back buffer again first: the program may have drawn elsewhere (into an image)
    /// since GuiBegin, or a pump point may have presented, which ends the window's frame (the window's one frame object
    /// is begun again).</summary>
    public void End(BlitzRuntime runtime)
    {
        CompleteReplay();
        var current = Of(runtime);
        if (!InFrame)
            throw new BlitzRuntimeException("GuiEnd without GuiBegin");
        if (blocks.Count > 0)
            throw new BlitzRuntimeException($"{Describe(blocks[^1])} is not closed");
        // Not in a frame from here on, as the engine is not once its End has started (even when it throws).
        InFrame = false;
        endedThisFrame = true;
        var graphics = runtime.Graphics;
        graphics.DrawInto(graphics.Back);
        try
        {
            current.End();
        }
        catch (InvalidOperationException e)   // a theme image that cannot be loaded names its key and path
        {
            throw new BlitzRuntimeException(e.Message, e);
        }
        finally
        {
            graphics.ReleaseGuiTextures();   // images freed or rebuilt since GuiImage are disposed now that they are drawn
        }
    }

    /// <summary>At Flip (after <see cref="CheckNoFrame"/>): a new frame starts.</summary>
    public void Flipped()
    {
        begunLastFrame = begunThisFrame;
        begunThisFrame = false;
        endedLastFrame = endedThisFrame;
        endedThisFrame = false;
    }

    /// <summary>Stops the program when a GUI frame is open (Flip, a second GuiBegin).</summary>
    public void CheckNoFrame()
    {
        if (InFrame)
            throw new BlitzRuntimeException("GuiBegin without GuiEnd");
    }

    /// <summary>Notes a block just opened: its command (<c>GuiPanel</c>), its id (empty for a block without one) and the
    /// engine's scope, which <see cref="Pop"/> disposes.</summary>
    public void Push(string kind, string id, IDisposable scope) => blocks.Add((kind, id, scope));

    /// <summary>Closes the innermost block, which must be a <paramref name="kind"/>; else the program stops naming the
    /// block that is open, or saying none is.</summary>
    public void Pop(string endCommand, string kind)
    {
        if (blocks.Count == 0)
            throw new BlitzRuntimeException($"{endCommand} without {kind}");
        var top = blocks[^1];
        if (top.Kind != kind)
            throw new BlitzRuntimeException($"{endCommand}, but {Describe(top)} is open");
        blocks.RemoveAt(blocks.Count - 1);
        top.Scope.Dispose();
    }

    static string Describe((string Kind, string Id, IDisposable Scope) block) =>
        block.Id.Length == 0 ? block.Kind : $"{block.Kind} \"{block.Id}\"";

    /// <summary>At the end of the run: forgets the GUI.</summary>
    public void Dispose()
    {
        blocks.Clear();
        InFrame = false;
        gui = null;
        runtime = null;
        theme = null;
        themeSource = null;
        makeTheme = null;
        styles.Clear();
        replayed = -1;
        keysEnabled = true;
        themeFiles.Clear();
        sounds.Clear();   // the sounds themselves are the run's, freed with its other sounds
    }
}
