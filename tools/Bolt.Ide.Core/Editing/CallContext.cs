namespace Bolt.Ide.Core;

/// <param name="ParameterIndex">Zero-based; may be at or beyond <c>ParameterSpans.Count</c> when there are too many
/// arguments, in which case no parameter is shown bold.</param>
public sealed record CallInfo(string Name, string Signature, IReadOnlyList<SignatureSpan> ParameterSpans, int ParameterIndex, bool IsCommand);

/// <summary>Finds the command or function call the caret is inside, and which parameter it is at.</summary>
public static class CallContext
{
    /// <summary>Looks at the caret's statement only: the line up to the caret, cut at ':' outside strings. Null when the
    /// caret is in a comment or in no call.</summary>
    public static CallInfo? At(string text, int caret, Outline outline, CommandCatalog catalog)
    {
        caret = Math.Clamp(caret, 0, text.Length);
        var lineStart = caret == 0 ? 0 : text.LastIndexOf('\n', caret - 1) + 1;
        var line = text[lineStart..caret];

        // Each open parenthesis: where it is, and the commas met at its own depth.
        var open = new List<(int Position, int Commas)>();
        var statementStart = 0;
        var statementCommas = 0;
        var inString = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inString) { inString = c != '"'; continue; }
            switch (c)
            {
                case '"': inString = true; break;
                case ';': return null;
                case ':': open.Clear(); statementStart = i + 1; statementCommas = 0; break;
                case '(': open.Add((i, 0)); break;
                case ')': if (open.Count > 0) open.RemoveAt(open.Count - 1); break;
                case ',':
                    if (open.Count > 0) open[^1] = (open[^1].Position, open[^1].Commas + 1);
                    else statementCommas++;
                    break;
            }
        }

        for (var i = open.Count - 1; i >= 0; i--)
            if (Lookup(NameBefore(line, open[i].Position), outline, catalog, open[i].Commas) is { } call)
                return call;

        var first = statementStart;
        while (first < line.Length && line[first] is ' ' or '\t') first++;
        var end = first;
        while (end < line.Length && IsWordChar(line[end])) end++;
        if (end == first || end >= line.Length || line[end] is not (' ' or '\t')) return null;
        return Lookup(line[first..end], outline, catalog, statementCommas);
    }

    static bool IsWordChar(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_';

    /// <summary>The word just before the '(' at <paramref name="paren"/>, ignoring spaces and a type tag; "" when none.</summary>
    static string NameBefore(string line, int paren)
    {
        var end = paren;
        while (end > 0 && line[end - 1] is ' ' or '\t') end--;
        if (end > 0 && line[end - 1] is '%' or '#' or '$') end--;
        var start = end;
        while (start > 0 && IsWordChar(line[start - 1])) start--;
        if (start > 0 && line[start - 1] is '\\' or '.') return "";   // a field or a type, not a call
        return line[start..end];
    }

    static CallInfo? Lookup(string name, Outline outline, CommandCatalog catalog, int index)
    {
        if (name.Length == 0 || char.IsAsciiDigit(name[0])) return null;
        var function = outline.Symbols.FirstOrDefault(s => s.Kind == SymbolKind.Function && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
        if (function is not null)
        {
            var signature = function.Detail.Length > 0 ? function.Detail : function.Name;
            return new CallInfo(function.Name, signature, ParameterSpans(signature), index, false);
        }
        if (!catalog.TryGet(name, out var command)) return null;
        var text = SignatureText.Of(command, out var spans);
        return new CallInfo(command.Name, text, spans, index, true);
    }

    /// <summary>Where each parameter's name and tag lie in a function's "name#(a, b$=&quot;x&quot;)": the list split at
    /// top-level commas, each part cut at its '=' and trimmed.</summary>
    static IReadOnlyList<SignatureSpan> ParameterSpans(string signature)
    {
        var spans = new List<SignatureSpan>();
        var open = signature.IndexOf('(');
        if (open < 0) return spans;

        var depth = 0;
        var inString = false;
        var partStart = open + 1;
        void EndPart(int partEnd)
        {
            var end = partEnd;
            var equals = -1;
            var quoted = false;
            for (var i = partStart; i < partEnd; i++)
            {
                if (signature[i] == '"') quoted = !quoted;
                else if (signature[i] == '=' && !quoted) { equals = i; break; }
            }
            if (equals >= 0) end = equals;
            var start = partStart;
            while (start < end && char.IsWhiteSpace(signature[start])) start++;
            while (end > start && char.IsWhiteSpace(signature[end - 1])) end--;
            if (end > start) spans.Add(new SignatureSpan(start, end - start));
        }

        for (var i = open + 1; i < signature.Length; i++)
        {
            var c = signature[i];
            if (inString) { inString = c != '"'; continue; }
            if (c == '"') inString = true;
            else if (c is '(' or '[') depth++;
            else if (c is ')' or ']')
            {
                if (depth == 0) { EndPart(i); return spans; }
                depth--;
            }
            else if (c == ',' && depth == 0) { EndPart(i); partStart = i + 1; }
        }
        EndPart(signature.Length);   // a half-written list with no closing ')'
        return spans;
    }
}
