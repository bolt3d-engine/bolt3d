namespace BlitzBench;

/// <summary>The Blitz source of every benchmark. Each prints one checksum line that the C# version must reproduce.</summary>
static class Sources
{
    public const string SpikeFunction = """
        Function Work$()
            Local a%, c%, f#, i%
            For i = 1 To 20000000
                a = a + i : c = c + (a And 255) : f = f * 0.999 + 1.0
            Next
            Return a + "," + c + "," + Int(f)
        End Function
        Print Work()
        """;

    public const string SpikeMain = """
        Local a%, c%, f#, i%
        For i = 1 To 20000000
            a = a + i : c = c + (a And 255) : f = f * 0.999 + 1.0
        Next
        Print a + "," + c + "," + Int(f)
        """;

    public const string Dense = """
        Function Work%()
            Local a%, b%, c%, d%, e%, i%
            For i = 1 To 20000000
                a = a + i : b = b Xor a : c = c + b : d = d - i : e = e Xor c
            Next
            Return a + b + c + d + e
        End Function
        Print Work()
        """;

    public const string PingPong = """
        Function Ping%(n%)
            If n = 0 Then Return 0
            Return Pong(n - 1) + 1
        End Function
        Function Pong%(n%)
            If n = 0 Then Return 0
            Return Ping(n - 1) + (n And 1)
        End Function
        Local s%, i%
        For i = 1 To 1000000
            s = s + Ping(19)
        Next
        Print s
        """;

    public const string GlobalsMain = """
        Global a%, c%, f#
        Local i%
        For i = 1 To 20000000
            a = a + i : c = c + (a And 255) : f = f * 0.999 + 1.0
        Next
        Print a + "," + c + "," + Int(f)
        """;

    public const string GlobalsFunction = """
        Global a%, c%, f#
        Function Work%()
            Local i%
            For i = 1 To 20000000
                a = a + i : c = c + (a And 255) : f = f * 0.999 + 1.0
            Next
            Return 0
        End Function
        Work()
        Print a + "," + c + "," + Int(f)
        """;

    public const string ForEach = """
        Type E
            Field x%, f#, name$
        End Type
        Local i%, p%, t%, e.E
        For i = 1 To 1000
            e = New E
            e\name = "ab" + i
        Next
        For p = 1 To 20000
            For e = Each E
                e\x = e\x + 1 : t = t + e\x + Len(e\name) : e\f = e\f + 1
            Next
        Next
        e = First E
        Print t + "," + e\x + "," + Int(e\f)
        """;

    // 1M New + Delete: 10,000 rounds that make 100 objects of a Type with five fields (one a string, one an object),
    // then walk the list deleting each.
    public const string NewDelete = """
        Type D
            Field x%, f#, name$, other.D, y%
        End Type
        Local i%, k%, t%, d.D, n.D, prev.D
        For i = 1 To 10000
            prev = Null
            For k = 1 To 100
                d = New D : d\x = k : d\f = k : d\name = "n" : d\other = prev : d\y = i : prev = d
            Next
            d = First D
            While d <> Null
                n = After d : t = t + d\x : Delete d : d = n
            Wend
        Next
        Print t
        """;

    public const string OneObject = """
        Type P
            Field a%, c%, f#
        End Type
        Local p.P = New P
        Local i%
        For i = 1 To 20000000
            p\a = p\a + i : p\c = p\c + (p\a And 255) : p\f = p\f * 0.999 + 1.0
        Next
        Print p\a + "," + p\c + "," + Int(p\f)
        """;

    public const string IntArray = """
        Dim a%(999999)
        Local p%, i%, s%
        For p = 1 To 20
            For i = 0 To 999999
                a(i) = a(i) + i : s = s + a(i)
            Next
        Next
        Print s
        """;

    public const string FloatArray2D = """
        Dim m#(999, 999)
        Local p%, i%, j%, t#
        For p = 1 To 20
            For i = 0 To 999
                For j = 0 To 999
                    m(i, j) = m(i, j) * 0.5 + 1.0 : t = t + m(i, j)
                Next
            Next
        Next
        Print Int(t)
        """;

    public const string Concat = """
        Local s$, i%, total%
        For i = 1 To 2000000
            s = s + Str(i)
            total = total + Len(s)
            If i Mod 100 = 0 Then s = ""
        Next
        Print total
        """;

    public const string FloatToString = """
        Local s$, f#, i%, t%
        For i = 1 To 2000000
            f = f + 0.37
            s = f
            t = t + Len(s)
        Next
        Print t
        """;

    public const string MidLen = """
        Local s$ = "The quick brown fox jumps over the lazy dog"
        Local i%, t%
        For i = 1 To 5000000
            t = t + Len(Mid(s, i Mod 30 + 1, 5))
        Next
        Print t
        """;

    public const string Floor = """
        Local f#, i%, t%
        For i = 1 To 20000000
            t = t + Int(Floor(f)) : f = f + 0.5
        Next
        Print t
        """;

    public const string Rnd = """
        Local i%, t%
        SeedRnd 7
        For i = 1 To 20000000
            t = t + Int(Rnd(0, 100))
        Next
        Print t
        """;

    public const string Bank = """
        Local b% = CreateBank(1024)
        Local i%, t%
        For i = 0 To 1999999
            PokeByte b, i And 1023, i
            t = t + PeekByte(b, i And 1023)
        Next
        Print t
        """;

    public const string Gosub = """
        Local i%, t%
        For i = 1 To 20000000
            Gosub Bump
        Next
        Print t
        End
        .Bump
        t = t + i
        Return
        """;

    public const string Select8 = """
        Local i%, t%
        For i = 1 To 20000000
            Select i And 7
                Case 0
                    t = t + 1
                Case 1
                    t = t + i
                Case 2
                    t = t - i
                Case 3
                    t = t Xor i
                Case 4
                    t = t + (i Shr 1)
                Case 5
                    t = t - 3
                Case 6
                    t = t Xor (i Shl 2)
                Case 7
                    t = t + 7
            End Select
        Next
        Print t
        """;

    /// <summary>A main program of about <paramref name="statements"/> statements: assignments, an If block, calls, a loop.</summary>
    public static string Synthetic(int statements)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Function Twice%(x%)\n    Return x * 2\nEnd Function");
        sb.AppendLine("Global g%, h#");
        sb.AppendLine("Local a%, b%, c%, f#, s$, k%");
        int n = 0;
        while (n < statements)
        {
            sb.AppendLine($"a = a + {n % 7 + 1}");
            sb.AppendLine($"b = (a Xor {n % 13}) And 255");
            sb.AppendLine("c = Twice(b) + g");
            sb.AppendLine("f = f * 0.5 + c");
            sb.AppendLine($"If a > {n} Then");
            sb.AppendLine("    g = g + 1");
            sb.AppendLine("Else");
            sb.AppendLine("    h = h + f");
            sb.AppendLine("EndIf");
            sb.AppendLine("s = \"v\" + a");
            sb.AppendLine("For k = 1 To 2 : c = c + k : Next");
            n += 10;
        }
        sb.AppendLine("Print a + b + c");
        return sb.ToString();
    }
}
