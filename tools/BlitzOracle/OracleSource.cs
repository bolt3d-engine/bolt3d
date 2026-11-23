using System.Text;

namespace Bolt.Blitz.Oracle;

/// <summary>Rewrites a Blitz program so that Print, Write and Input go to files instead of a window.</summary>
static class OracleSource
{
    public const string OutputFile = "oracle-out.txt";
    public const string InputFile = "oracle-in.txt";
    public const string InputExhaustedFile = "oracle-eof.txt";

    // Every call opens, appends and closes the file, so output survives a crash or a kill.
    const string Definitions = $$"""

        Global OInputFile_
        Function OEmit(s$)
        	Local f
        	If FileType("{{OutputFile}}") = 0 Then f = WriteFile("{{OutputFile}}") Else f = OpenFile("{{OutputFile}}")
        	SeekFile f, FileSize("{{OutputFile}}")
        	For i = 1 To Len(s$)
        		WriteByte f, Asc(Mid$(s$, i, 1))
        	Next
        	CloseFile f
        End Function
        Function OWrite(s$)
        	OEmit s$
        End Function
        Function OPrint(s$ = "")
        	OEmit s$ + Chr$(10)
        End Function
        Function OInput$(prompt$ = "")
        	If OInputFile_ = 0 Then OInputFile_ = ReadFile("{{InputFile}}")
        	If Eof(OInputFile_) Then
        		CloseFile WriteFile("{{InputExhaustedFile}}")
        		End
        	EndIf
        	Local line$ = ReadLine$(OInputFile_)
        	OEmit prompt$ + line$ + Chr$(10)
        	Return line$
        End Function

        """;

    /// <summary>Renames the words Print, Write and Input (any case) outside strings and comments, and appends the replacements.
    /// Line numbers do not change, so compiler messages still point at the original lines.</summary>
    public static string Rewrite(string source)
    {
        var sb = new StringBuilder(source.Length + Definitions.Length);
        var i = 0;
        while (i < source.Length)
        {
            var c = source[i];
            if (c == '"')
            {
                var end = i + 1;
                while (end < source.Length && source[end] != '"' && source[end] != '\n' && source[end] != '\r')
                    end++;
                if (end < source.Length && source[end] == '"')
                    end++;
                sb.Append(source, i, end - i);
                i = end;
            }
            else if (c == ';')
            {
                var end = i;
                while (end < source.Length && source[end] != '\n' && source[end] != '\r')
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
                    sb.Append('O');
                sb.Append(word);
                i = end;
            }
            else
            {
                sb.Append(c);
                i++;
            }
        }
        if (sb.Length > 0 && sb[^1] != '\n')
            sb.Append('\n');
        sb.Append(Definitions);
        return sb.ToString();
    }
}
