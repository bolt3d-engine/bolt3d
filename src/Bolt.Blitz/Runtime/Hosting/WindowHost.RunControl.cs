namespace Bolt.Blitz;

/// <summary>The window host's run control (<see cref="RunControl"/>): frame counting, the virtual clock, shots, scripted
/// input, the frame limit and headless windows. None of it does anything unless the options ask for it.</summary>
public sealed partial class WindowHost
{
    /// <summary>MilliSecs reads allowed between two frames before the virtual clock moves on by itself (1 ms a read), so a
    /// busy wait such as <c>Repeat : Until MilliSecs() &gt; t</c> ends under <see cref="RunControl.FixedTime"/>.</summary>
    internal const int ReadsBeforeClockCreeps = 1000;

    readonly RunControl control;
    int frames;                 // Flips so far this run
    int nextEvent;              // the next InputScript event to deliver
    double virtualMs;           // the fixed-time clock
    bool tickedSinceFlip;       // a WaitForTick moved the virtual clock since the last Flip
    int readsSinceAdvance;
    bool warnedWaiting;

    bool FixedTime => control.FixedTime;
    bool Headless => control.Headless;

    double TickMs => 1000.0 / (refreshRate > 0 ? refreshRate : 60);

    void StartRunControl()
    {
        frames = 0;
        nextEvent = 0;
        virtualMs = 0;
        tickedSinceFlip = false;
        readsSinceAdvance = 0;
        warnedWaiting = false;
        control.Frames = 0;
        control.FrameLimitReached = false;
        control.ShotsSaved.Clear();
        if (Headless || control.Input?.Events.Any(e => e.Kind is InputEventKind.MouseMove or InputEventKind.MouseDown
                or InputEventKind.MouseUp or InputEventKind.Wheel) == true)
            IgnoreRealMouse = true;   // the run's results must not depend on where the real pointer is
        DeliverInput(0);
    }

    /// <summary>Called by Flip after the picture was presented: counts the frame, moves the virtual clock, saves the
    /// shots, delivers the scripted input due, and ends the program at the frame limit.</summary>
    internal void Flipped()
    {
        frames++;
        control.Frames = frames;
        if (FixedTime)
        {
            if (!tickedSinceFlip) virtualMs = NextTick(virtualMs);   // Flip False: the frame still takes a tick
            tickedSinceFlip = false;
            readsSinceAdvance = 0;
        }
        if (control.ShotFrames.Contains(frames)) SaveShot();
        if (control.DumpSceneFrames.Contains(frames) && runtime is not null)
            SceneDump.Write(runtime, frames, control.Report ?? Console.Out, control.DumpJson);
        DeliverInput(frames);
        if (control.FrameLimit is { } limit && frames >= limit)
        {
            control.FrameLimitReached = true;
            control.Notes?.WriteLine($"bolt: ended after frame {frames} (--frames {limit})");
            closed = true;
            throw new BlitzEndException("The frame limit was reached.");
        }
    }

    double NextTick(double now) => (Math.Floor(now / TickMs + 1e-9) + 1) * TickMs;

    int VirtualMilliSecs()
    {
        if (++readsSinceAdvance > ReadsBeforeClockCreeps) virtualMs += 1;
        return (int)Math.Floor(virtualMs + 1e-9);
    }

    void VirtualTick()
    {
        virtualMs = NextTick(virtualMs);
        tickedSinceFlip = true;
        readsSinceAdvance = 0;
    }

    void VirtualDelay(int milliseconds)
    {
        virtualMs += Math.Max(0, milliseconds);
        readsSinceAdvance = 0;
        Pump();
    }

    void SaveShot()
    {
        try
        {
            var (width, height, pixels) = ReadDisplayForTests();
            var folder = control.ShotDirectory ?? runtime?.Options.WorkingDirectory ?? Directory.GetCurrentDirectory();
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, $"frame-{frames:D6}.png");
            File.WriteAllBytes(path, PngFile.Encode(pixels, width, height));
            control.ShotsSaved.Add(path);
            control.Notes?.WriteLine($"bolt: frame {frames}: shot saved to {path}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            control.Notes?.WriteLine($"bolt: frame {frames}: shot not saved: {e.Message}");
        }
    }

    /// <summary>Delivers every scripted event due at <paramref name="frame"/> or before.</summary>
    void DeliverInput(int frame)
    {
        if (control.Input is not { } script) return;
        var events = script.Events;
        while (nextEvent < events.Count && events[nextEvent].Frame <= frame)
            Deliver(events[nextEvent++]);
    }

    /// <summary>While the program waits for input: the next frame's scripted events at once. True when there were any.</summary>
    bool DeliverWhileWaiting(HostActivity doing)
    {
        if (doing is not (HostActivity.WaitKey or HostActivity.WaitMouse or HostActivity.Input)) return false;
        if (control.Input is { } script && nextEvent < script.Events.Count)
        {
            DeliverInput(script.Events[nextEvent].Frame);
            return true;
        }
        if (!warnedWaiting && control.Any)
        {
            warnedWaiting = true;
            var what = doing switch { HostActivity.WaitKey => "WaitKey", HostActivity.WaitMouse => "WaitMouse", _ => "Input" };
            control.Notes?.WriteLine(control.Input is null
                ? $"bolt: after frame {frames} the program waits for input ({what}); give it some with --input"
                : $"bolt: after frame {frames} the program waits for input ({what}) and the --input script has no events left");
        }
        return false;
    }

    void Deliver(InputEvent e)
    {
        switch (e.Kind)
        {
            case InputEventKind.KeyDown: InjectKey(e.Code, true); break;
            case InputEventKind.KeyUp: InjectKey(e.Code, false); break;
            case InputEventKind.MouseMove:
                IgnoreRealMouse = true;
                InjectMouseMove(e.X, e.Y);
                break;
            case InputEventKind.MouseDown: IgnoreRealMouse = true; InjectMouseButton(e.Code, true); break;
            case InputEventKind.MouseUp: IgnoreRealMouse = true; InjectMouseButton(e.Code, false); break;
            case InputEventKind.Wheel: IgnoreRealMouse = true; InjectWheel(e.Code); break;
            case InputEventKind.Close: InjectForcedClose(); break;
            case InputEventKind.Type:
                foreach (var c in e.Text)
                {
                    var (scancode, shift) = BlitzInput.ScancodeTyping(c);
                    if (scancode == 0) continue;
                    if (shift) InjectKey(42, true);
                    InjectKey(scancode, true, c);
                    InjectKey(scancode, false);
                    if (shift) InjectKey(42, false);
                }
                break;
        }
    }
}
