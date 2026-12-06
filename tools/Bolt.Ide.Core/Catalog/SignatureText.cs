using System.Text;
using Bolt.Blitz;

namespace Bolt.Ide.Core;

/// <summary>Where a parameter's name (with its tag, without its default) lies in a signature's text.</summary>
public sealed record SignatureSpan(int Start, int Length);

/// <summary>A command's signature as the editor shows it: <c>Graphics width,height[,depth=0,mode=0]</c> for a statement,
/// <c>LoadImage(bmpfile$)</c> for a value.</summary>
public static class SignatureText
{
    public static string Of(CommandInfo c) => Of(c, out _);

    public static string Of(CommandInfo c, out IReadOnlyList<SignatureSpan> parameterSpans)
    {
        var spans = new List<SignatureSpan>();
        var text = new StringBuilder(c.Name);
        if (c.ReturnsValue)
            text.Append(Marker(c.ReturnTag));

        // The trailing run of parameters that have a default shares one pair of brackets.
        var firstOptional = c.Parameters.Count;
        while (firstOptional > 0 && c.Parameters[firstOptional - 1].DefaultText is not null)
            firstOptional--;

        text.Append(c.ReturnsValue ? "(" : c.Parameters.Count > 0 ? " " : "");
        for (var i = 0; i < c.Parameters.Count; i++)
        {
            var p = c.Parameters[i];
            if (i == firstOptional)
                text.Append(i == 0 ? "[" : "[,");
            else if (i > 0)
                text.Append(',');
            var start = text.Length;
            text.Append(p.Name).Append(Marker(p.Tag));
            spans.Add(new SignatureSpan(start, text.Length - start));
            if (p.DefaultText is not null)
                text.Append('=').Append(p.DefaultText);
        }
        if (firstOptional < c.Parameters.Count)
            text.Append(']');
        if (c.ReturnsValue)
            text.Append(')');

        parameterSpans = spans;
        return text.ToString();
    }

    static string Marker(TypeTag tag) => tag.Kind switch
    {
        BlitzKind.Float => "#",
        BlitzKind.String => "$",
        _ => "",
    };
}
