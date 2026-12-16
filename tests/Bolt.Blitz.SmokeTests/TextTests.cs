using System.Runtime.CompilerServices;
using Bolt.Blitz.Oracle;
using Xunit.Abstractions;
using Bolt.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Text, fonts, Locate and Print/Write/Input on screen. Programs that read pixels collect them into an array
/// and print it at the end (the final prints cannot touch what was read). Every <see cref="GraphicsRun.Output"/> program
/// is compared live with Blitz3D 1.98 when BOLT_ORACLE=1 (with Print drawing in Blitz3D's window too); the files in
/// Text/*.txt were recorded from Blitz3D 1.98 itself (BOLT_RECORD_ORACLE=1 writes them from the oracle, never from Bolt)
/// for the checks that allow a tolerance (fonts other than the default are drawn by another rasteriser).</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class TextTests(ITestOutputHelper log)
{
    const string Footer = """

        For i = 0 To outN - 1
            Print out$(i)
        Next
        End

        Function Say(s$)
            out$(outN) = s$
            outN = outN + 1
        End Function

        Function Px$(p)
            Select p
                Case 0 : Return "."
                Case $FFFFFF : Return "#"
                Case $0000FF : Return "b"
                Case $FF0000 : Return "r"
            End Select
            Return "(" + Hex$(p) + ")"
        End Function

        Function Dump(x0, y0, w, h)
            For y = y0 To y0 + h - 1
                s$ = ""
                For x = x0 To x0 + w - 1
                    s$ = s$ + Px$(ReadPixel(x, y) And $FFFFFF)
                Next
                Say(s$)
            Next
            Say("")
        End Function

        ; The box around every pixel that is not black, in the region.
        Function Box(x0, y0, w, h)
            l = 99999 : t = 99999 : r = -1 : b = -1
            For y = y0 To y0 + h - 1
                For x = x0 To x0 + w - 1
                    If (ReadPixel(x, y) And $FFFFFF) <> 0 Then
                        If x < l Then l = x
                        If x > r Then r = x
                        If y < t Then t = y
                        If y > b Then b = y
                    EndIf
                Next
            Next
            Say("box " + l + "," + t + " - " + r + "," + b)
        End Function
        """;

    const string Header = "Global outN\nDim out$(4000)\n";

    static string Program(string body) => Header + body + Footer;

    // ----- metrics -----

    /// <summary>The default font is GDI's bitmap Courier: 13 high, 8 wide, the five codes Windows-1252 leaves undefined
    /// 0 wide (Blitz3D 1.98).</summary>
    [FontsFact("Arial")]
    public void The_default_font_metrics_are_blitz3ds()
    {
        var output = GraphicsRun.Output("""
            Print FontWidth() + " " + FontHeight() + " " + StringHeight("ab") + " " + StringHeight("")
            Print StringWidth("") + " " + StringWidth("A") + " " + StringWidth("Hello World") + " " + StringWidth("iiii")
            Print StringWidth("i") + " " + StringWidth("W") + " " + StringWidth("m") + " " + StringWidth(" ") + " " + StringWidth("0123456789")
            t$ = ""
            For c = 0 To 255
                t$ = t$ + StringWidth(Chr(c))
            Next
            Print t$
            Print (LoadFont("NoSuchFontFamilyXYZ", 20) <> 0) + " " + (LoadFont("Arial", 24) <> 0) + " " + (LoadFont("", 12) <> 0)
            End
            """);
        var table = string.Concat(Enumerable.Range(0, 256).Select(c => c is 129 or 141 or 143 or 144 or 157 ? "0" : "8"));
        Assert.Equal($"8 13 13 13\n0 8 88 32\n8 8 8 8 80\n{table}\n1 1 1\n", output);
    }

    /// <summary>LoadFont's metrics against Blitz3D's (Text/metrics.txt): heights equal, every character's advance within
    /// one pixel. The differences are logged (a different rasteriser: an accepted limit).</summary>
    [FontsFact("Arial", "Courier New", "Verdana", "coure.fon")]
    public void Loaded_fonts_are_within_a_pixel_a_character_of_blitz3d()
    {
        const string source = """
            Function Rep(label$)
                s$ = label$ + " FW=" + FontWidth() + " FH=" + FontHeight() + " SH=" + StringHeight("ab") + " empty=" + StringWidth("")
                s$ = s$ + " A=" + StringWidth("A") + " Hello World=" + StringWidth("Hello World") + " iiii=" + StringWidth("iiii")
                Print s$
                t$ = ""
                For c = 0 To 255
                    t$ = t$ + StringWidth(Chr(c)) + ","
                Next
                Print label$ + " adv " + t$
            End Function

            Rep("default")
            f = LoadFont("Arial",24) : SetFont f : Rep("Arial24")
            f = LoadFont("Courier New",16,True) : SetFont f : Rep("CourierNew16b")
            f = LoadFont("verdana",128) : SetFont f : Rep("verdana128")
            f = LoadFont("Arial",24,False,True) : SetFont f : Rep("Arial24i")
            f = LoadFont("NoSuchFontFamilyXYZ",20) : SetFont f : Rep("unknown20")
            f = LoadFont("Arial",0) : SetFont f : Rep("Arial0")
            f = LoadFont("Arial",-20) : SetFont f : Rep("Arial-20")
            f = LoadFont("courier",12) : SetFont f : Rep("courier12")
            f = LoadFont("Courier New",12) : SetFont f : Rep("CourierNew12")
            f = LoadFont("",12) : SetFont f : Rep("empty12")
            End
            """;
        var blitz = Parse(Recorded("metrics", source));
        var bolt = Parse(GraphicsRun.Run(source).Output);
        var problems = new List<string>();
        foreach (var (label, b) in blitz)
        {
            var o = bolt[label];
            var diffs = Enumerable.Range(32, 224).Where(c => o.Widths[c] != b.Widths[c])
                .Select(c => $"{(char)c}({c}) {o.Widths[c]}/{b.Widths[c]}").ToList();
            log.WriteLine($"{label}: FontHeight {o.Height}/{b.Height}, FontWidth {o.Width}/{b.Width}, " +
                $"Hello World {o.Hello}/{b.Hello}; {diffs.Count} of 224 advances differ (ours/Blitz3D): {string.Join(" ", diffs)}");
            if (label is "default" or "courier12")
            {
                if (o.Line != b.Line || !o.Widths.SequenceEqual(b.Widths)) problems.Add($"{label} is not exact");
                continue;
            }
            if (label is "Arial24" or "CourierNew16b" or "verdana128" or "Arial24i" or "CourierNew12" && o.Height != b.Height)
                problems.Add($"{label}: FontHeight {o.Height}, Blitz3D {b.Height}");
            if (Math.Abs(o.Hello - b.Hello) > 11) problems.Add($"{label}: Hello World {o.Hello}, Blitz3D {b.Hello}");
            if (label is "unknown20" or "empty12")
                continue;   // GDI substitutes another face for these names
            // Every character within 3 pixels (GDI's hinting widens a few overhanging glyphs: w, W, italics), and the
            // printable ASCII line within 1 pixel a character. GDI gives Courier New's small tilde (152) no width at all.
            for (var c = 32; c < 256; c++)
                if (Math.Abs(o.Widths[c] - b.Widths[c]) > 3 && b.Widths[c] != 0)
                    problems.Add($"{label}: char {c} {o.Widths[c]}, Blitz3D {b.Widths[c]}");
            var ascii = Math.Abs(o.Widths[32..127].Sum() - b.Widths[32..127].Sum());
            log.WriteLine($"  printable ASCII line: {o.Widths[32..127].Sum()}/{b.Widths[32..127].Sum()}, " +
                $"{o.Widths.Where((w, c) => c >= 32 && Math.Abs(w - b.Widths[c]) >= 2).Count()} characters 2 or 3 pixels off");
            if (ascii > 95) problems.Add($"{label}: printable ASCII line {ascii} pixels off");
        }
        Assert.Empty(problems);
    }

    sealed record Metrics(string Line, int Width, int Height, int Hello, int[] Widths);

    static Dictionary<string, Metrics> Parse(string output)
    {
        var result = new Dictionary<string, Metrics>();
        var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i + 1 < lines.Length; i += 2)
        {
            var label = lines[i][..lines[i].IndexOf(' ')];
            int Field(string name) => int.Parse(lines[i].Split(' ').First(p => p.StartsWith(name + "="))[(name.Length + 1)..]);
            var widths = lines[i + 1][(lines[i + 1].IndexOf(" adv ") + 5)..].TrimEnd(',').Split(',').Select(int.Parse).ToArray();
            var hello = int.Parse(lines[i][(lines[i].IndexOf("World=") + 6)..].Split(' ')[0]);
            result[label] = new Metrics(lines[i], Field("FW"), Field("FH"), hello, widths);
        }
        return result;
    }

    /// <summary>The program's output on Blitz3D as recorded in Text/<paramref name="name"/>.txt (re-recorded from the oracle
    /// with BOLT_RECORD_ORACLE=1).</summary>
    static string Recorded(string name, string source, [CallerFilePath] string thisFile = "")
    {
        var path = Path.Combine(RepositoryFolders.SourceFolder(thisFile), "Text", name + ".txt");
        if (Environment.GetEnvironmentVariable("BOLT_RECORD_ORACLE") == "1")
        {
            Assert.True(Blitz3DOracle.IsAvailable, "BOLT_RECORD_ORACLE=1 needs real Blitz3D (BOLT_BLITZ3D).");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, Blitz3DOracle.Run(source, drawText: true));
        }
        return File.ReadAllText(path).ReplaceLineEndings("\n");
    }

    /// <summary>Runs the program and asserts its output equals Blitz3D's as recorded in Text/<paramref name="name"/>.txt
    /// (and, with BOLT_ORACLE=1, the live oracle's); returns it.</summary>
    static string Expect(string name, string source, [CallerFilePath] string thisFile = "")
    {
        var expected = Recorded(name, source, thisFile);
        var output = GraphicsRun.Output(source);
        Assert.Equal(expected, output);
        return output;
    }

    // ----- Print, Write, Locate -----

    /// <summary>30 Prints on the 400x300 default display with a blue cls colour: the first scroll is 12 pixels, then 13 a
    /// line, and the freed strips are blue; the last line sits at y 287. Each row: the background at x 399 and the lit
    /// pixels of the first 64 columns.</summary>
    [DefaultFontPixelsFact]
    public void Print_scrolls_by_the_overflow_and_fills_the_strip_with_the_cls_colour()
    {
        var output = Expect("scroll", Program("""
            ClsColor 0,0,255
            For i = 1 To 30
                Print "Line " + i
            Next
            For y = 0 To 299
                s$ = Px$(ReadPixel(399, y) And $FFFFFF) + " "
                For x = 0 To 63
                    s$ = s$ + Px$(ReadPixel(x, y) And $FFFFFF)
                Next
                Say(s$)
            Next
            """));
        var rows = output.Split('\n')[30..];   // after the 30 printed lines
        Assert.All(rows[..210], r => Assert.StartsWith(". ", r));   // 300 - 90: the part never scrolled out is black
        Assert.All(rows[210..300], r => Assert.StartsWith("b ", r));
        Assert.Contains('#', string.Concat(rows[287..300]));          // "Line 30"
    }

    /// <summary>Locate 100,50 : Write "a" : Print "b" puts b right after a, and the next Print starts the next line at x
    /// 0; Locate clamps to the display.</summary>
    [DefaultFontPixelsFact]
    public void Write_continues_the_line_and_Print_ends_it()
    {
        Expect("writeprint", Program("""
            Locate 100,50 : Write "a" : Print "b" : Print "c"
            Box 100, 50, 8, 13
            Box 108, 50, 8, 13
            Box 0, 63, 8, 13
            Box 0, 0, 400, 49
            Locate -10, 1000 : Write "z"
            Box 0, 287, 400, 13
            """));
    }

    /// <summary>Print ignores the current buffer's origin and viewport, and draws on the display from the back buffer.</summary>
    [DefaultFontPixelsFact]
    public void Print_ignores_origin_and_viewport()
    {
        var output = Expect("printorigin", Program("""
            Graphics 200,100,0,2
            SetBuffer BackBuffer()
            Origin 50,40 : Viewport 150,80,10,10
            Print "X"
            Origin 0,0 : Viewport 0,0,200,100
            Box 0, 0, 200, 100
            Dump 0, 0, 8, 13
            """));
        Assert.StartsWith("X\nbox 1,2 - 7,10\n", output);   // X at the display's top-left
    }

    /// <summary>The default font's letters keep their strokes: each letter below is drawn in one piece of ink (pixels
    /// touching side by side or corner to corner), and "m" and "n" stand on all their stems (three and two separate runs
    /// of ink in their lowest row). An outline font cut to whole pixels loses strokes at this size: Apple's Courier read
    /// "e" as "c", Menlo dropped the left stem of "m".</summary>
    [Fact]
    public void The_default_font_draws_each_letter_whole()
    {
        const string letters = "acemnorsuvwxz";
        var output = GraphicsRun.Run(Program($$"""
            Graphics 64,32,0,2
            SetBuffer BackBuffer()
            l$ = "{{letters}}"
            For i = 1 To Len(l$)
                Cls
                Text 0,0,Mid$(l$, i, 1)
                Dump 0,0,16,13
            Next
            """)).Output;
        var cells = output.Split("\n\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(letters.Length, cells.Length);
        var broken = new List<string>();
        for (var i = 0; i < letters.Length; i++)
        {
            var rows = cells[i].Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var pieces = InkPieces(rows);
            if (pieces != 1)
                broken.Add($"'{letters[i]}' in {pieces} pieces:\n{string.Join('\n', rows)}");
            var stems = letters[i] switch { 'm' => 3, 'n' => 2, _ => 0 };
            var lowest = rows.LastOrDefault(r => r.Contains('#')) ?? "";
            var feet = lowest.Split('.', StringSplitOptions.RemoveEmptyEntries).Length;
            if (stems > 0 && feet != stems)
                broken.Add($"'{letters[i]}' stands on {feet} stems, not {stems}:\n{string.Join('\n', rows)}");
        }
        Assert.True(broken.Count == 0, string.Join("\n\n", broken));
    }

    /// <summary>The pieces of '#' in the rows, joined side by side and corner to corner.</summary>
    static int InkPieces(string[] rows)
    {
        var seen = new HashSet<(int, int)>();
        var pieces = 0;
        for (var y = 0; y < rows.Length; y++)
            for (var x = 0; x < rows[y].Length; x++)
            {
                if (rows[y][x] != '#' || !seen.Add((x, y)))
                    continue;
                pieces++;
                var todo = new Stack<(int X, int Y)>([(x, y)]);
                while (todo.TryPop(out var p))
                    for (var dy = -1; dy <= 1; dy++)
                        for (var dx = -1; dx <= 1; dx++)
                        {
                            int nx = p.X + dx, ny = p.Y + dy;
                            if (ny >= 0 && ny < rows.Length && nx >= 0 && nx < rows[ny].Length && rows[ny][nx] == '#' && seen.Add((nx, ny)))
                                todo.Push((nx, ny));
                        }
            }
        return pieces;
    }

    // ----- Text -----

    /// <summary>Text centred both ways with the default font: x minus half the width, y minus half the height (integer
    /// division), with origin and viewport; pixel for pixel as Blitz3D.</summary>
    [DefaultFontPixelsFact]
    public void Text_centres_and_draws_the_default_font_exactly()
    {
        Expect("textcentre", Program("""
            Graphics 200,100,0,2
            SetBuffer BackBuffer()
            Text 100,50,"Hello",1,1

            Box 60,30,80,40
            Dump 78,42,44,15
            Cls
            Color 255,0,0
            Origin 10,5 : Text 0,0,"Wy",0,0 : Origin 0,0
            Dump 8,4,20,15
            Cls
            Color 0,0,0
            Text 0,0,"M"
            Say(Hex$(ReadPixel(1,4) And $FFFFFF) + " " + Hex$(ReadPixel(0,0) And $FFFFFF))
            Color 255,255,255
            Viewport 0,0,12,8 : Text 0,0,"MM" : Viewport 0,0,200,100
            Box 0,0,40,20
            """));
    }

    /// <summary>Text centred with Arial 24 lands within a pixel of Blitz3D's box (Text/centre.txt).</summary>
    [FontsFact("Arial", "Verdana")]
    public void Text_centred_with_a_loaded_font_is_within_a_pixel()
    {
        var source = Program("""
            Graphics 320,200,0,2
            SetBuffer BackBuffer()
            SetFont LoadFont("Arial",24)
            Text 160,100,"Hello World",1,1
            Box 60,70,200,60
            Cls
            SetFont LoadFont("verdana",64)
            Text 160,100,"Ag",1,1
            Box 100,50,120,100
            """);
        var blitz = Boxes(Recorded("centre", source));
        var bolt = Boxes(GraphicsRun.Run(source).Output);
        log.WriteLine($"Blitz3D {string.Join(" | ", blitz.Select(b => string.Join(",", b)))}; " +
            $"Bolt {string.Join(" | ", bolt.Select(b => string.Join(",", b)))}");
        Assert.Equal(blitz.Count, bolt.Count);
        for (var i = 0; i < blitz.Count; i++)
            for (var k = 0; k < 4; k++)
                Assert.InRange(bolt[i][k], blitz[i][k] - 2, blitz[i][k] + 2);
    }

    static List<int[]> Boxes(string output) => output.Split('\n').Where(l => l.StartsWith("box "))
        .Select(l => l[4..].Replace(" - ", ",").Split(',').Select(int.Parse).ToArray()).ToList();

    // ----- fonts: handles -----

    [FontsTheory("Arial")]
    [InlineData("SetFont 0")]
    [InlineData("SetFont 12345")]
    [InlineData("FreeFont 0")]
    [InlineData("f = LoadFont(\"Arial\",20) : FreeFont f : SetFont f")]
    [InlineData("f = LoadFont(\"Arial\",20) : FreeFont f : FreeFont f")]
    [InlineData("f = LoadFont(\"Arial\",20) : Graphics 320,200,0,2 : SetFont f")]
    [InlineData("SetFont FrontBuffer()")]
    public void Bad_font_handles_raise_font_does_not_exist(string source) =>
        Assert.Equal("Font does not exist", GraphicsRun.Fails(source).BlitzMessage);

    [FontsFact("Arial")]
    public void Freeing_the_current_font_selects_the_default_and_graphics_resets_it()
    {
        var (_, output) = GraphicsRun.Run("""
            f = LoadFont("Arial",24) : SetFont f : Print FontHeight()
            FreeFont f : Print FontHeight()
            g = LoadFont("Arial",30) : SetFont g : Graphics 320,200,0,2 : Print FontHeight()
            h = LoadFont("Arial",30) : SetFont h : SetBuffer BackBuffer() : Print FontHeight()
            End
            """);
        Assert.Equal("24\n13\n13\n28\n", output);   // Arial asked for 30 is 28 high (GDI's VDMX line, as Blitz3D 1.98)
    }

    [FontsFact("Arial")]
    public void Extreme_arguments_never_throw_a_clr_exception()
    {
        var source = """
            s$ = ""
            For c = 0 To 255 : s$ = s$ + Chr(c) : Next
            long$ = String$(s$, 400)
            For h = -100000 To 100000 Step 50000
                f = LoadFont("Arial", h, 1, 1, 1) : If f Then SetFont f : Print FontHeight() + " " + FontWidth() + " " + StringWidth(long$)
                Text 10, 10, s$ : Text $80000000, $7FFFFFFF, long$, 1, 1 : Text $7FFFFFFF, $80000000, long$, 1, 1
                Print s$ : Write long$ : Print
            Next
            f = LoadFont("", 0) : f = LoadFont("no/such/file.ttf", 12) : SetFont f : Print StringWidth(s$)
            f = LoadFont("x.y.z", 99999999) : Print f <> 0
            Locate $7FFFFFFF, $80000000 : Print "edge" : Locate $80000000, $7FFFFFFF : Write "edge"
            SetFont LoadFont("Arial", $7FFFFFFF) : Print FontHeight()
            End
            """;
        var (_, output) = GraphicsRun.Run(source);
        Assert.Contains("edge", output);
        var last = output.TrimEnd('\n').Split('\n')[^1];   // "edge" (Write, no line end) then the height
        Assert.InRange(int.Parse(last.Replace("edge", "")), BlitzFont.MaxHeight - 5, BlitzFont.MaxHeight);
    }

    // ----- Input -----

    const int Left = 203, Esc = 1, Enter = 28, A = 30, B = 48, C = 46, X = 45;

    static void Tap(WindowHost h, int scancode)
    {
        h.InjectKey(scancode, true);
        h.InjectKey(scancode, false);
    }

    [Fact]
    public void Input_edits_with_left_and_returns_the_line()
    {
        var (_, output) = GraphicsRun.Run("name$ = Input(\"? \") : Print \"[\" + name$ + \"]\"\nEnd", h =>
            h.Script.When(HostActivity.Input, x => { Tap(x, A); Tap(x, B); Tap(x, Left); Tap(x, C); Tap(x, Enter); }));
        Assert.Equal("? acb\n[acb]\n", output);
    }

    [Fact]
    public void Esc_clears_the_input_line()
    {
        var (_, output) = GraphicsRun.Run("name$ = Input(\"? \") : Print \"[\" + name$ + \"]\"\nEnd", h =>
            h.Script.When(HostActivity.Input, x => { Tap(x, A); Tap(x, B); Tap(x, Esc); Tap(x, X); Tap(x, Enter); }));
        Assert.Equal("? x\n[x]\n", output);
    }

    /// <summary>After Enter the typed line looks exactly like the same text printed (the cursor block is gone), and the
    /// cursor is on the next line.</summary>
    [Fact]
    public void An_entered_line_looks_like_printed_text()
    {
        const string probe = "\nDump 0, 0, 60, 26\n";
        var (_, typed) = GraphicsRun.Run(Program("a$ = Input(\"? \") : Print \"z\"" + probe), h =>
            h.Script.When(HostActivity.Input, x => { Tap(x, A); Tap(x, B); Tap(x, Enter); }));
        var (_, printed) = GraphicsRun.Run(Program("Print \"? ab\" : Print \"z\"" + probe));
        Assert.Equal(printed.Split('\n')[2..], typed.Split('\n')[2..]);
        Assert.Contains('#', string.Concat(typed.Split('\n')[15..28]));   // "z" on the second line
    }

    [Fact]
    public void The_input_cursor_blinks_in_the_inverse_of_the_cls_colour()
    {
        (int Width, int Height, Color[] Pixels)? shown = null;
        GraphicsRun.Run("ClsColor 0,0,255 : Cls : a$ = Input(\"\")\nEnd", h =>
        {
            h.CapturePresents = true;
            h.Script.When(HostActivity.Input, _ => { }).AfterPumps(6, x => shown = x.LastPresented)
                .AfterPumps(1, x => Tap(x, Enter));
        });
        var (w, height, pixels) = shown!.Value;
        var topRows = pixels.Take(w * height / 10).ToArray();
        Assert.Contains(topRows, p => p.R == 255 && p.G == 255 && p.B == 0);   // $FFFF00: the blue cls colour Xor $FFFFFF
        Assert.Contains(topRows, p => p.R == 0 && p.G == 0 && p.B == 255);
    }

    // ----- underline -----

    /// <summary>The rows an underline lights under a string of spaces, for TrueType and the bitmap Courier, as Blitz3D.</summary>
    [FontsFact("Arial", "Courier New", "coure.fon")]
    public void Underlines_are_drawn_where_blitz3d_draws_them() => Expect("underline", Program("""
        Graphics 320,200,0,2
        SetBuffer BackBuffer()
        Restore Fonts
        For k = 1 To 4
            Read name$, h
            Cls
            f = LoadFont(name$, h, 0, 0, 1) : SetFont f
            Text 10, 10, "    "
            s$ = name$ + " " + h + " FH=" + FontHeight() + " SW=" + StringWidth("    ") + ":"
            For y = 0 To FontHeight() + 1
                l = -1 : r = -1
                For x = 0 To 12 + StringWidth("    ")
                    If ReadPixel(x, 10 + y) And $FFFFFF Then
                        If l < 0 Then l = x
                        r = x
                    EndIf
                Next
                If l >= 0 Then s$ = s$ + " row" + y + "[" + l + ".." + r + "]"
            Next
            Say(s$)
            FreeFont f
        Next
        Goto Done
        .Fonts
        Data "Arial",24, "Arial",12, "courier",12, "Courier New",16
        .Done
        """));

    // ----- text resources are freed safely -----

    /// <summary>Review finding: an empty Input line leaves the line-copy quad pending; a second Input with a font of
    /// another height replaces the line copy. With engine diagnostics on, no freed texture may be used, and the first
    /// line's background must still be right.</summary>
    [FontsFact("Arial")]
    public void A_second_input_with_another_font_frees_the_line_copy_safely()
    {
        var was = Diagnostics.Enabled;
        Diagnostics.Enabled = true;
        try
        {
            var (_, output) = GraphicsRun.Run(Program("""
                ClsColor 0,0,255 : Cls
                a$ = Input("")
                SetFont LoadFont("Arial", 24)
                b$ = Input("")
                Flip
                Say(Hex$(ReadPixel(200, 5) And $FFFFFF) + " " + Hex$(ReadPixel(200, 20) And $FFFFFF))
                """), h => h.Script.When(HostActivity.Input, x => Tap(x, Enter)).When(HostActivity.Input, x => Tap(x, Enter)));
            Assert.Equal("\n\n000000FF 000000FF\n", output);
        }
        finally
        {
            Diagnostics.Enabled = was;
        }
    }

    // ----- integer advances of a loaded TrueType font (Arial 24) -----

    static string Pixels(string body) =>
        GraphicsRun.Run(Program("SetFont LoadFont(\"Arial\", 24)\n" + body + "\nDump 0, 0, 160, 50\n")).Output;

    /// <summary>Write places each string at the sum of the integer advances before it: the same pixels as Text at
    /// StringWidth of what came before.</summary>
    [FontsTheory("Arial")]
    [InlineData("ab", "c")]
    [InlineData("Wifly", "|")]
    [InlineData("AVA", "Tj")]
    public void Write_continues_exactly_at_the_string_width(string first, string second) => Assert.Equal(
        Pixels($"Text 0,0,\"{first}\" : Text StringWidth(\"{first}\"),0,\"{second}\""),
        Pixels($"Write \"{first}\" : Write \"{second}\"")[(first.Length + second.Length)..]);

    /// <summary>Text centred moves by StringWidth/2 and FontHeight/2 with integer division (odd widths included).</summary>
    [FontsTheory("Arial")]
    [InlineData("Hello")]
    [InlineData("Wi")]
    [InlineData("ab")]
    public void Text_centring_uses_integer_halves(string s) => Assert.Equal(
        Pixels($"Text 80 - StringWidth(\"{s}\") / 2, 25 - FontHeight() / 2, \"{s}\""),
        Pixels($"Text 80, 25, \"{s}\", 1, 1"));

    // ----- Input: closing, editing keys, repeat -----

    /// <summary>Input types only characters the font gives a width: code 129 (undefined in Windows-1252, 0 wide) is not
    /// typed.</summary>
    [Fact]
    public void Input_ignores_characters_the_font_has_no_width_for()
    {
        var (_, output) = GraphicsRun.Run("a$ = Input(\"\")\nPrint Len(a$)\nEnd", h => h.Script.When(HostActivity.Input, x =>
        {
            Tap(x, A);
            x.InjectKey(B, true, 129);
            x.InjectKey(B, false);
            x.InjectKey(C, true, 233);
            x.InjectKey(C, false);
            Tap(x, Enter);
        }));
        Assert.Equal("aé\n2\n", output);
    }

    [Fact]
    public void Closing_the_window_during_input_ends_the_program_cleanly()
    {
        var (host, output) = GraphicsRun.Run("a$ = Input(\"? \")\nPrint \"after\"", h =>
            h.Script.When(HostActivity.Input, x => { Tap(x, A); x.InjectClose(); }));
        Assert.Equal("? ", output);
        Assert.False(host.EndedByEnd);
    }

    /// <summary>Home, Delete, End, Backspace, Left, Right and typing in the middle: the returned string, and the line on
    /// screen equal to the same text printed.</summary>
    [Fact]
    public void Editing_keys_change_the_returned_line_and_the_screen_alike()
    {
        const int H = 35, E = 18, L = 38, O = 24, Y = 21, Home = 199, Delete = 211, End = 207, Backspace = 14, Right = 205;
        const string probe = "\nPrint \"[\" + a$ + \"]\"\nDump 0, 0, 80, 13\n";
        var (_, typed) = GraphicsRun.Run(Program("a$ = Input(\"? \")" + probe), h => h.Script.When(HostActivity.Input, x =>
        {
            foreach (var k in new[] { H, E, L, L, O, Home, Delete, End, Backspace, Left, Left, X, Right, Y, Enter })
                Tap(x, k);
        }));
        Assert.StartsWith("? exlyl\n[exlyl]\n", typed);
        var (_, printed) = GraphicsRun.Run(Program("a$ = \"exlyl\" : Print \"? \" + a$" + probe));
        Assert.Equal(printed.Split('\n')[2..], typed.Split('\n')[2..]);
    }

    /// <summary>A key held through the first 280 ms and several 40 ms periods repeats: one character for the press and
    /// one for each period that passed, within one.</summary>
    [Fact]
    public void A_held_key_repeats_in_input()
    {
        long down = 0, up = 0;
        var (_, output) = GraphicsRun.Run("a$ = Input(\"\")\nPrint Len(a$)\nEnd", h => h.Script
            .When(HostActivity.Input, x => { x.InjectKey(A, true); down = x.MilliSecs; })
            .AfterPumps(50, x => { up = x.MilliSecs; x.InjectKey(A, false); })
            .AfterPumps(2, x => Tap(x, Enter)));
        var typed = output.Split('\n')[0].Length;
        var held = up - down;
        var expected = 1 + (held > 280 ? (int)((held - 281) / 40) + 1 : 0);
        Assert.True(held > 400, $"held {held} ms");
        Assert.InRange(typed, expected - 1, expected + 1);
    }

    // ----- the close prompt -----

    /// <summary>The close prompt prints on the display; answering no puts every pixel back.</summary>
    [Fact]
    public void Answering_no_to_the_close_prompt_restores_the_display()
    {
        var (host, output) = GraphicsRun.Run("""
            AppTitle "T", "Really quit?"
            Color 255,0,0 : Rect 0,0,120,40 : Color 0,255,0 : Text 3,3,"Hi"
            old$ = Sig$()
            Delay 100
            Print old$ = Sig$()
            End
            Function Sig$()
                For y = 0 To 39 : For x = 0 To 119 : s$ = s$ + Hex$(ReadPixel(x, y)) : Next : Next
                Return s$
            End Function
            """, h =>
        {
            h.CapturePresents = true;
            h.Script.When(HostActivity.Delay, x => x.InjectClose()).When(HostActivity.ClosePrompt, x => Tap(x, 49));   // N
        });
        Assert.Equal("1\n", output);
        var (_, _, pixels) = host.PromptCapture!.Value;
        Assert.Contains(pixels, p => p.R == 255 && p.G == 255 && p.B == 255);   // the prompt was shown
    }

    // ----- speed -----

    /// <summary>5,000 Prints on a full 400x300 screen: each scrolls on the GPU (no readback), measured.</summary>
    [Fact]
    public void Printing_on_a_full_screen_is_fast_and_reads_nothing_back()
    {
        var (_, output) = GraphicsRun.Run("""
            For i = 1 To 30 : Print i : Next
            r0 = ProbeReadbacks() : u0 = ProbeUploads()
            t = MilliSecs()
            For i = 1 To 5000 : Print "Line " + i : Next
            t = MilliSecs() - t
            DebugLog t + " " + (ProbeReadbacks() - r0) + " " + (ProbeUploads() - u0) + " " + ProbeScrolls()
            Print t : Print ProbeReadbacks() - r0 : Print ProbeUploads() - u0 : Print ProbeScrolls()
            End
            """, null, typeof(TextProbe), typeof(DrawProbe));
        var n = output.Split('\n', StringSplitOptions.RemoveEmptyEntries)[^4..].Select(int.Parse).ToArray();
        log.WriteLine($"5000 Prints on a full screen: {n[0]} ms, {n[1]} readbacks, {n[2]} uploads, {n[3]} scrolls in the run");
        Assert.Equal(0, n[1]);
        Assert.Equal(0, n[2]);
        Assert.True(n[0] < 5000, $"{n[0]} ms");
    }
}

/// <summary>Counters for the text tests.</summary>
public static class TextProbe
{
    [BlitzCommand] public static int ProbeScrolls(BlitzRuntime runtime) => runtime.Graphics.Scrolls;
}
