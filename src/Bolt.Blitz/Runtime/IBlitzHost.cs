namespace Bolt.Blitz;

/// <summary>Everything a running Blitz program needs from the outside world. Every member is called on the program's
/// thread while <see cref="BlitzProgram.Run"/> runs.
///
/// Controlling a run from the host: any member may throw <see cref="BlitzEndException"/> to end the program (the window
/// was closed, say); Run then returns normally and calls <see cref="ProgramEnded"/> with false. To pause a program compiled
/// in debug mode (Ctrl+Break), call <see cref="BlitzProgram.RequestPause"/> or <see cref="BlitzRuntime.RequestPause"/>
/// from any thread; the options' <see cref="BlitzRunOptions.Debugger"/> is then called at the program's next statement.
/// Any other exception a member throws leaves Run as itself.</summary>
public interface IBlitzHost
{
    void Write(string text);                 // no line end
    void WriteLine(string text);
    string ReadLine(string prompt);          // Input
    void DebugLog(string text);
    int MilliSecs { get; }
    /// <summary>Waits about this long. Implementations must pump events and must advance <see cref="MilliSecs"/>: WaitTimer waits by
    /// calling Delay until the clock passes the next tick, so a Delay that leaves the clock alone never returns.</summary>
    void Delay(int milliseconds);
    bool KeyDown(int scancode);
    int KeyHit(int scancode);                // DirectInput scancodes; KeyHit = presses since last asked
    int GetKey();                            // ASCII codes; GetKey 0 when none
    int WaitKey();
    void FlushKeys();
    bool MouseDown(int button);
    int MouseHit(int button);                // Blitz buttons 1..3
    int GetMouse();
    int WaitMouse();
    void FlushMouse();
    int MouseX { get; }
    int MouseY { get; }
    int MouseZ { get; }
    int MouseXSpeed();                       // movement since last asked
    int MouseYSpeed();
    int MouseZSpeed();
    void MoveMouse(int x, int y);
    /// <summary>The input of this frame for the GUI (Bolt's own Gui commands; GuiBegin reads it once per frame), with the
    /// pointer in program pixels, as MouseX and MouseY give it. It only reads: the program's keys and mouse are not
    /// consumed. A host without a window gives an empty input (the Gui commands need a window anyway).</summary>
    Bolt.Ui.GuiInput ReadGuiInput() => default;
    /// <summary>Called once by Run when the program finishes, however it finished; <paramref name="byEnd"/> is true only when
    /// the End command (or the debugger's Quit) stopped it.</summary>
    void ProgramEnded(bool byEnd);
}
