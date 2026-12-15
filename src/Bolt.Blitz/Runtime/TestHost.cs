namespace Bolt.Blitz;

/// <summary>A scripted host for tests: input lines and key/mouse presses are queued up front, output is captured,
/// and time moves only when the program asks it to (Delay) or the test sets it (Clock).</summary>
public sealed class TestHost : IBlitzHost
{
    const int MaxEmptyPolls = 100_000;

    readonly Queue<string> input;
    readonly Queue<(int Scancode, int Ascii)> keys = new();
    readonly Queue<int> clicks = new();
    int emptyPolls;
    int mouseX, mouseY;

    /// <param name="input">Lines answered to Input, in order (separated by "\n" or "\r\n").</param>
    public TestHost(string input = "")
    {
        var lines = input.Length == 0 ? [] : input.Split('\n').Select(line => line.TrimEnd('\r'));
        if (input.EndsWith('\n'))
            lines = lines.SkipLast(1);
        this.input = new Queue<string>(lines);
    }

    public StringWriter Output { get; } = new() { NewLine = "\n" };
    public List<string> DebugLines { get; } = new();

    /// <summary>What MilliSecs returns; Delay(n) adds n.</summary>
    public int Clock { get; set; }

    public bool Ended { get; private set; }
    public bool EndedByEnd { get; private set; }

    /// <summary>Queues a key press.</summary>
    public void Press(int scancode, int ascii = 0)
    {
        keys.Enqueue((scancode, ascii));
        emptyPolls = 0;
    }

    /// <summary>Queues a mouse click.</summary>
    public void Click(int button)
    {
        clicks.Enqueue(button);
        emptyPolls = 0;
    }

    static BlitzRuntimeException NothingLeft() => new("TestHost: nothing left in the script");

    /// <summary>Counts a poll of a queue; a long run of polls that find nothing means the program waits for input the test never queued.</summary>
    void Poll(bool empty)
    {
        if (!empty)
            emptyPolls = 0;
        else if (++emptyPolls >= MaxEmptyPolls)
            throw NothingLeft();
    }

    public void Write(string text) => Output.Write(text);
    public void WriteLine(string text) => Output.WriteLine(text);

    public string ReadLine(string prompt)
    {
        Output.Write(prompt); // as a console shows it, also when the script has no answer left
        if (!input.TryDequeue(out var line))
            throw NothingLeft();
        Output.WriteLine(line);
        return line;
    }

    public void DebugLog(string text) => DebugLines.Add(text);

    public int MilliSecs => Clock;
    public void Delay(int milliseconds)
    {
        Clock += milliseconds;
        Delayed?.Invoke(milliseconds);
    }

    /// <summary>Raised by each Delay with its milliseconds, after <see cref="Clock"/> moved: lets a test move other clocks
    /// (a manual sound clock, say) with the program's time.</summary>
    public event Action<int>? Delayed;

    public bool KeyDown(int scancode)
    {
        Poll(keys.Count == 0);
        return keys.TryPeek(out var head) && head.Scancode == scancode;
    }

    public int KeyHit(int scancode)
    {
        Poll(keys.Count == 0);
        if (!keys.TryPeek(out var head) || head.Scancode != scancode)
            return 0;
        keys.Dequeue();
        return 1;
    }

    public int GetKey()
    {
        Poll(keys.Count == 0);
        return keys.TryDequeue(out var head) ? head.Ascii : 0;
    }

    public int WaitKey() => keys.TryDequeue(out var head) ? head.Ascii : throw NothingLeft();
    public void FlushKeys() => keys.Clear();

    public bool MouseDown(int button)
    {
        Poll(clicks.Count == 0);
        return clicks.TryPeek(out var head) && head == button;
    }

    public int MouseHit(int button)
    {
        Poll(clicks.Count == 0);
        if (!clicks.TryPeek(out var head) || head != button)
            return 0;
        clicks.Dequeue();
        return 1;
    }

    public int GetMouse()
    {
        Poll(clicks.Count == 0);
        return clicks.TryDequeue(out var head) ? head : 0;
    }

    public int WaitMouse() => clicks.TryDequeue(out var head) ? head : throw NothingLeft();
    public void FlushMouse() => clicks.Clear();

    public int MouseX => mouseX;
    public int MouseY => mouseY;
    public int MouseZ => 0;
    public int MouseXSpeed() => 0;
    public int MouseYSpeed() => 0;
    public int MouseZSpeed() => 0;

    public void MoveMouse(int x, int y)
    {
        mouseX = x;
        mouseY = y;
    }

    /// <summary>What <see cref="ReadGuiInput"/> gives: the input the GUI sees at the next GuiBegin.</summary>
    public Bolt.Ui.GuiInput NextGuiInput { get; set; }

    public Bolt.Ui.GuiInput ReadGuiInput() => NextGuiInput;

    public void ProgramEnded(bool byEnd)
    {
        Ended = true;
        EndedByEnd = byEnd;
    }
}
