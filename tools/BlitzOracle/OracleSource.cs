using System.Text;

namespace Bolt.Blitz.Oracle;

/// <summary>Rewrites a Blitz program so that Print, Write and Input go to files instead of a window.</summary>
static class OracleSource
{
    public const string OutputFile = "oracle-out.txt";
    public const string InputFile = "oracle-in.txt";
    public const string InputExhaustedFile = "oracle-eof.txt";

    // Names carry a prefix so they cannot collide with the program's own, and every helper variable is Local,
    // so nothing of the program is clobbered. Every call opens, appends and closes the file, so output survives a crash or a kill.
    public const string Prefix = "o_r4c1e_";

    const string Definitions = $$"""

        Global o_r4c1e_inputfile
        Function o_r4c1e_emit(o_r4c1e_s$)
        	Local o_r4c1e_f, o_r4c1e_i
        	If FileType("{{OutputFile}}") = 0 Then o_r4c1e_f = WriteFile("{{OutputFile}}") Else o_r4c1e_f = OpenFile("{{OutputFile}}")
        	SeekFile o_r4c1e_f, FileSize("{{OutputFile}}")
        	For o_r4c1e_i = 1 To Len(o_r4c1e_s$)
        		WriteByte o_r4c1e_f, Asc(Mid$(o_r4c1e_s$, o_r4c1e_i, 1))
        	Next
        	CloseFile o_r4c1e_f
        End Function
        Function o_r4c1e_write(o_r4c1e_s$)
        	o_r4c1e_emit o_r4c1e_s$
        End Function
        Function o_r4c1e_print(o_r4c1e_s$ = "")
        	o_r4c1e_emit o_r4c1e_s$ + Chr$(10)
        End Function
        Function o_r4c1e_input$(o_r4c1e_prompt$ = "")
        	Local o_r4c1e_line$
        	If o_r4c1e_inputfile = 0 Then o_r4c1e_inputfile = ReadFile("{{InputFile}}")
        	If Eof(o_r4c1e_inputfile) Then
        		CloseFile WriteFile("{{InputExhaustedFile}}")
        		End
        	EndIf
        	o_r4c1e_line$ = ReadLine$(o_r4c1e_inputfile)
        	o_r4c1e_emit o_r4c1e_prompt$ + o_r4c1e_line$ + Chr$(10)
        	Return o_r4c1e_line$
        End Function

        """;

    /// <summary>The program with Print, Write and Input renamed, followed by the replacement definitions.
    /// Line numbers do not change, so compiler messages still point at the original lines. With
    /// <paramref name="drawText"/> the replacements also call the real Print and Write (the definitions come after the
    /// renaming, so their own Print and Write are Blitz's), so the text shows in the window as it would.</summary>
    /// <param name="picturePath">When not null (picture mode), every plain <c>End</c> statement of the program, and the end of
    /// its main program, first saves the back buffer as a BMP at this absolute path and then ends. In windowed modes
    /// Blitz3D's front and back buffers are one surface, so this is the picture the window shows, for 2D and 3D alike.</param>
    public static string Rewrite(string source, bool drawText = false, string? picturePath = null)
    {
        var renamed = Rename(source, renameEnd: picturePath is not null);
        var definitions = drawText ? DrawingDefinitions : Definitions;
        if (picturePath is not null)
        {
            renamed = renamed.Length == 0 || renamed[^1] == '\n' ? renamed : renamed + "\n";
            renamed += $"{Prefix}end\n";
            definitions += $"""
                Function {Prefix}end()
                	SaveBuffer BackBuffer(), "{picturePath}"
                	End
                End Function

                """;
        }
        return renamed.Length == 0 || renamed[^1] == '\n' ? renamed + definitions : renamed + "\n" + definitions;
    }

    /// <summary><see cref="Definitions"/> whose print and write also draw (Input draws its prompt and answer as one Print).</summary>
    static readonly string DrawingDefinitions = System.Text.RegularExpressions.Regex.Replace(Definitions
            .Replace("o_r4c1e_emit o_r4c1e_s$ + Chr$(10)", "o_r4c1e_emit o_r4c1e_s$ + Chr$(10) : Print o_r4c1e_s$")
            .Replace("o_r4c1e_emit o_r4c1e_prompt$ + o_r4c1e_line$ + Chr$(10)",
                "o_r4c1e_emit o_r4c1e_prompt$ + o_r4c1e_line$ + Chr$(10) : Print o_r4c1e_prompt$ + o_r4c1e_line$"),
        @"o_r4c1e_emit o_r4c1e_s\$(?=\r?\n)", "o_r4c1e_emit o_r4c1e_s$$ : Write o_r4c1e_s$$");

    /// <summary>Renames the words Print, Write and Input (any case, whole identifiers) outside strings and comments; with
    /// <paramref name="renameEnd"/> also every End that is a statement of its own (not End If, End Function, End Type or
    /// End Select, which Blitz3D's toker reads as one token only when exactly one space separates the words).</summary>
    internal static string Rename(string source, bool renameEnd = false)
    {
        var sb = new StringBuilder(source.Length + 64);
        var i = 0;
        while (i < source.Length)
        {
            var c = source[i];
            if (c == '"')
            {
                var end = i + 1;
                // Blitz3D's strings and comments end at LF only; a lone CR belongs to them.
                while (end < source.Length && source[end] != '"' && source[end] != '\n')
                    end++;
                if (end < source.Length && source[end] == '"')
                    end++;
                sb.Append(source, i, end - i);
                i = end;
            }
            else if (c == ';')
            {
                var end = i;
                while (end < source.Length && source[end] != '\n')
                    end++;
                sb.Append(source, i, end - i);
                i = end;
            }
            else if (char.IsAsciiLetterOrDigit(c) || c == '_')
            {
                var end = i;
                while (end < source.Length && (char.IsAsciiLetterOrDigit(source[end]) || source[end] == '_'))
                    end++;
                var word = source.AsSpan(i, end - i);
                if (word.Equals("Print", StringComparison.OrdinalIgnoreCase)
                    || word.Equals("Write", StringComparison.OrdinalIgnoreCase)
                    || word.Equals("Input", StringComparison.OrdinalIgnoreCase))
                    sb.Append(Prefix).Append(word.ToString().ToLowerInvariant());
                else if (renameEnd && word.Equals("End", StringComparison.OrdinalIgnoreCase) && !EndsABlock(source, end))
                    sb.Append(Prefix).Append("end");
                else
                    sb.Append(word);
                i = end;
            }
            else
            {
                sb.Append(c);
                i++;
            }
        }
        return sb.ToString();
    }

    /// <summary>Whether the End word that stops at <paramref name="after"/> is followed by exactly one space and the word If,
    /// Function, Type or Select (Blitz3D's toker joins those into one token).</summary>
    static bool EndsABlock(string source, int after)
    {
        if (after + 1 >= source.Length || source[after] != ' ' || !char.IsAsciiLetter(source[after + 1]))
            return false;
        var end = after + 1;
        while (end < source.Length && (char.IsAsciiLetterOrDigit(source[end]) || source[end] == '_'))
            end++;
        var next = source.AsSpan(after + 1, end - after - 1);
        return next.Equals("If", StringComparison.OrdinalIgnoreCase) || next.Equals("Function", StringComparison.OrdinalIgnoreCase)
            || next.Equals("Type", StringComparison.OrdinalIgnoreCase) || next.Equals("Select", StringComparison.OrdinalIgnoreCase);
    }
}
