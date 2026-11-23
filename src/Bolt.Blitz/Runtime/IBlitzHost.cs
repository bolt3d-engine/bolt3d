namespace Bolt.Blitz;

/// <summary>Everything a running Blitz program needs from the outside world.</summary>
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
    void ProgramEnded(bool byEnd);           // called once by Run when the program finishes; byEnd = the End statement
}
