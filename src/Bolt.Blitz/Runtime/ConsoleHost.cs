using System.Diagnostics;

namespace Bolt.Blitz;

/// <summary>The host for programs run from a console: text goes to Console.Out/In; anything needing a window throws.</summary>
public sealed class ConsoleHost : IBlitzHost
{
    static readonly Stopwatch clock = Stopwatch.StartNew();

    static BlitzRuntimeException NeedsWindow() => new("This command needs a window");

    public void Write(string text) => Console.Out.Write(text);
    public void WriteLine(string text) => Console.Out.WriteLine(text);

    public string ReadLine(string prompt)
    {
        Console.Out.Write(prompt);
        return Console.In.ReadLine() ?? "";
    }

    public void DebugLog(string text) => Console.Error.WriteLine(text);
    public int MilliSecs => (int)clock.ElapsedMilliseconds;
    public void Delay(int milliseconds) => Thread.Sleep(Math.Max(0, milliseconds));

    public bool KeyDown(int scancode) => throw NeedsWindow();
    public int KeyHit(int scancode) => throw NeedsWindow();
    public int GetKey() => throw NeedsWindow();
    public int WaitKey() => throw NeedsWindow();
    public void FlushKeys() => throw NeedsWindow();
    public bool MouseDown(int button) => throw NeedsWindow();
    public int MouseHit(int button) => throw NeedsWindow();
    public int GetMouse() => throw NeedsWindow();
    public int WaitMouse() => throw NeedsWindow();
    public void FlushMouse() => throw NeedsWindow();
    public int MouseX => throw NeedsWindow();
    public int MouseY => throw NeedsWindow();
    public int MouseZ => throw NeedsWindow();
    public int MouseXSpeed() => throw NeedsWindow();
    public int MouseYSpeed() => throw NeedsWindow();
    public int MouseZSpeed() => throw NeedsWindow();
    public void MoveMouse(int x, int y) => throw NeedsWindow();

    public void ProgramEnded(bool byEnd) => Console.Out.Flush();
}
