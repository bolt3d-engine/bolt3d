namespace Bolt.Blitz;

/// <summary>A debugger front end (a console prompt, an IDE). Set it as <see cref="BlitzRunOptions.Debugger"/>; a program
/// compiled in debug mode calls it when it pauses: at <c>Stop</c>, after <see cref="BlitzRuntime.RequestPause"/>, and while
/// stepping.</summary>
public interface IBlitzDebugger
{
    /// <summary>Called on the program's thread when it pauses; the program waits until it returns. Return how to go on.
    /// An exception thrown here ends the run and leaves <see cref="BlitzProgram.Run"/> as itself.</summary>
    DebugAction Paused(DebugPause pause);
}

/// <summary>How a paused program goes on.</summary>
public enum DebugAction
{
    /// <summary>Run until the next Stop or pause request.</summary>
    Continue,

    /// <summary>Pause at the next statement executed, wherever it is (into a called function, back into the caller).</summary>
    Step,

    /// <summary>Pause at the next statement executed at the same call depth or a shallower one (a called function runs
    /// through; a Gosub is no call and is entered).</summary>
    StepOver,

    /// <summary>End the program as the End command does.</summary>
    Quit,
}

/// <summary>A variable seen at a pause: its lower-cased name, its Blitz type and its value (an int, float, string, the
/// object or null for an object variable, or the CLR array of a Blitz array or Dim array; a Dim array's type is its element
/// type, and its elements are flattened, the first subscript varying fastest).</summary>
public sealed record DebugVariable(string Name, TypeTag Type, object? Value);

/// <summary>A frame of the Blitz call stack: the function's lower-cased name ("" for the main program) and where it is:
/// the statement running now for the innermost frame, the statement that made the call for the others.</summary>
public sealed record DebugFrame(string Function, SourcePosition Position);

/// <summary>A paused program: where it is, its call stack (innermost first, the main program last), the innermost frame's
/// parameters and locals (in declaration order) and the program's globals and Dim arrays.</summary>
public sealed record DebugPause(SourcePosition Position, IReadOnlyList<DebugFrame> Stack,
    IReadOnlyList<DebugVariable> Locals, IReadOnlyList<DebugVariable> Globals);
