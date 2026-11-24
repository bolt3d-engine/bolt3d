namespace Bolt.Blitz;

/// <summary>An error raised by the running Blitz program (as opposed to a compile error).</summary>
public class BlitzRuntimeException : Exception
{
    public BlitzRuntimeException(string blitzMessage) : base(blitzMessage) => BlitzMessage = blitzMessage;

    /// <summary>A Blitz error standing for a CLR exception ("Array index out of bounds" for the IndexOutOfRangeException of a release-mode Dim array).</summary>
    internal BlitzRuntimeException(string blitzMessage, Exception inner) : base(blitzMessage, inner) => BlitzMessage = blitzMessage;

    /// <summary>The text Blitz3D would show, e.g. "Array index out of bounds".</summary>
    public string BlitzMessage { get; }

    public SourcePosition? Position { get; internal set; }

    /// <summary>The Blitz call stack when the error was raised, innermost first (see <see cref="DebugFrame"/>); empty in
    /// release mode, which keeps no call stack.</summary>
    public IReadOnlyList<DebugFrame> BlitzStack { get; internal set; } = [];

    /// <summary>"file.bb(12): text", or just the text when the position is not known.</summary>
    public override string Message => Position is { } p ? $"{p.File}({p.Line}): {BlitzMessage}" : BlitzMessage;
}
