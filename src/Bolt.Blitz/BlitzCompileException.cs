namespace Bolt.Blitz;

/// <summary>A compile error; the message is "{file}({line},{column}): {text}".</summary>
public sealed class BlitzCompileException : Exception
{
    public BlitzCompileException(string text, SourcePosition position)
        : base($"{position.File}({position.Line},{position.Column}): {text}")
    {
        Text = text;
        Position = position;
    }

    public SourcePosition Position { get; }

    public string Text { get; }
}
