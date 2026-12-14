using System.Text;

namespace Bolt.Export;

/// <summary>Ends printed lines with <c>\n</c> only, never <see cref="Environment.NewLine"/>, so a program prints the same
/// file on every system.</summary>
internal static class Lines
{
    /// <summary>Appends <paramref name="text"/> and <c>\n</c>.</summary>
    public static StringBuilder AppendLf(this StringBuilder output, string? text = null) => output.Append(text).Append('\n');
}
