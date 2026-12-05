using System.Diagnostics;
using Bolt.Blitz.Oracle;

namespace Bolt.Blitz.Tests.Oracle;

/// <summary>A fact that starts real Blitz3D, so it runs only when BOLT_ORACLE=1 (a plain test run must not open its "Error!"
/// dialog or touch font smoothing on the owner's machine) and is skipped when Blitz3D is not installed (xUnit 2 has no Assert.Skip).</summary>
public sealed class OracleFactAttribute : FactAttribute
{
    public OracleFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("BOLT_ORACLE") != "1")
            Skip = "starts real Blitz3D: set BOLT_ORACLE=1 to run";
        else if (!Blitz3DOracle.IsAvailable)
            Skip = "real Blitz3D is not available (set BOLT_BLITZ3D or install it in Original/Blitz3D)";
    }
}

/// <summary>Runs programs on real Blitz3D (BOLT_ORACLE=1). In the serial collection with the conformance tests, which also
/// start blitzcc, so that no two runs queue on the oracle's mutex inside a test's own timing.</summary>
[Collection(Conformance.BlitzProgramsCollection.Name)]
public class OracleTests
{
    [OracleFact]
    public void PrintOfIntegerDivision() =>
        Assert.Equal("3\n", Blitz3DOracle.Run("Print 7/2"));

    [OracleFact]
    public void WriteHasNoLineEnd() =>
        Assert.Equal("abc\n", Blitz3DOracle.Run("Write \"a\" : Write \"b\" : Print \"c\""));

    [OracleFact]
    public void TrailingWriteIsKept() =>
        Assert.Equal("ab", Blitz3DOracle.Run("Write \"a\" : Write \"b\""));

    [OracleFact]
    public void InputEchoesPromptAndAnswer() =>
        Assert.Equal("? 21\n42\n", Blitz3DOracle.Run("n = Input(\"? \") : Print n * 2", "21\n"));

    [OracleFact]
    public void PrintInStringAndCommentIsUntouched() =>
        Assert.Equal("Print x\n", Blitz3DOracle.Run("Print \"Print x\" ; Print y"));

    [OracleFact]
    public void HelpersDoNotClobberProgramVariables() =>
        Assert.Equal("1\n2\n3\n", Blitz3DOracle.Run("Global i\nFor i = 1 To 3 : Print i : Next"));

    [OracleFact]
    public void FontSmoothingIsUnchangedAfterATimedOutRun()
    {
        var before = Blitz3DOracle.FontSmoothingState();
        Assert.Throws<OracleException>(() => Blitz3DOracle.Run("While 1 : Wend", timeoutMs: 1500));
        Assert.Equal(before, Blitz3DOracle.FontSmoothingState());
    }

    [OracleFact]
    public void MixedCaseKeyword() =>
        Assert.Equal("1\n", Blitz3DOracle.Run("pRiNt 1"));

    [OracleFact]
    public void CompileErrorThrowsWithBlitzMessage()
    {
        var e = Assert.Throws<OracleException>(() => Blitz3DOracle.Run("Print )"));
        Assert.Contains("Expecting", e.Message);
    }

    [OracleFact]
    public void OutputBeforeRuntimeErrorDialogIsReported()
    {
        var e = Assert.Throws<OracleException>(() => Blitz3DOracle.Run("Print \"before\"\nRuntimeError \"boom\"", timeoutMs: 10000));
        Assert.Contains("before", e.Message);
    }

    [OracleFact]
    public void CopiedFilesAreFoundFromTheProgramsFolder()
    {
        var files = Directory.CreateTempSubdirectory("bolt-oracle-files-");
        try
        {
            File.WriteAllText(Path.Combine(files.FullName, "lib.bb"), "Function Seven()\nReturn 7\nEnd Function\n");
            Directory.CreateDirectory(Path.Combine(files.FullName, "data"));
            File.WriteAllText(Path.Combine(files.FullName, "data", "word.txt"), "hello\n");
            Directory.CreateDirectory(Path.Combine(files.FullName, "app"));
            const string source = "Include \"../lib.bb\"\nf = ReadFile(\"../data/word.txt\")\nPrint Seven() + \" \" + ReadLine(f)\nCloseFile f";
            Assert.Equal("7 hello\n", Blitz3DOracle.Run(source, files: files.FullName, folder: "app"));
            Assert.True(File.Exists(Path.Combine(files.FullName, "lib.bb"))); // the source folder is only read
        }
        finally
        {
            files.Delete(true);
        }
    }

    [Fact]
    public void AProgramFolderOutsideTheRunDirectoryIsRefused()
    {
        Assert.Throws<OracleException>(() => Blitz3DOracle.Run("Print 1", folder: "../up"));
        Assert.Throws<OracleException>(() => Blitz3DOracle.Run("Print 1", folder: Path.GetTempPath()));
        Assert.Throws<OracleException>(() => Blitz3DOracle.Run("Print 1", files: Path.Combine(Path.GetTempPath(), "bolt-no-such-folder-" + Guid.NewGuid())));
    }

    // Picture mode. Pictures confirmed on Blitz3D 1.98.

    [OracleFact]
    public void PictureOfA2DRectangleIsRedInside()
    {
        var bmp = Bmp.Read(Blitz3DOracle.RunPicture("""
            Graphics 320,240,0,2
            Color 255,0,0
            Rect 100,80,60,40,1
            If 1 Then End
            Color 0,0,255 : Rect 0,0,320,240,1
            """));
        Assert.Equal((320, 240), (bmp.Width, bmp.Height));
        Assert.Equal((255, 0, 0), bmp.Pixel(130, 100));
        Assert.Equal((0, 0, 0), bmp.Pixel(10, 10)); // the End inside If saved the picture before the blue fill
    }

    [OracleFact]
    public void PictureOfA3DCubeHasTheWindowsSizeAndMoreThanOneColour()
    {
        // No End: the picture is taken at the end of the main program, after the function definition.
        var bmp = Bmp.Read(Blitz3DOracle.RunPicture("""
            Graphics3D 320,240,0,2
            camera = CreateCamera()
            light = CreateLight()
            cube = MakeCube()
            RenderWorld
            Function MakeCube()
            	Local c = CreateCube()
            	PositionEntity c,0,0,5 : TurnEntity c,30,40,0
            	Return c
            End Function
            """));
        Assert.Equal((320, 240), (bmp.Width, bmp.Height));
        Assert.True(bmp.DistinctColours() > 1);
    }

    [OracleFact]
    public void PictureWithoutAGraphicsCallIsOfTheDefaultWindow()
    {
        var bmp = Bmp.Read(Blitz3DOracle.RunPicture("Color 0,255,0 : Rect 0,0,10,10,1"));
        Assert.Equal((400, 300), (bmp.Width, bmp.Height));
        Assert.Equal((0, 255, 0), bmp.Pixel(5, 5));
    }

    // Refusals run nothing. Each program also has a compile error after the call: if the check ever let one through,
    // blitzcc would stop at the compile error (no window, no mode change) and the test would fail on the message.
    [Theory]
    [InlineData("Graphics3D 800,600")]
    [InlineData("Graphics3D 800,600,0,2")]
    [InlineData("Graphics3D 320,240")]
    [InlineData("Graphics3D 320,240,0")]
    [InlineData("Graphics3D 320,240,0,1")]
    [InlineData("Graphics3D 320,240,0,0")]
    [InlineData("Graphics 320,240,0,1")]
    [InlineData("Graphics 640,480")]
    [InlineData("Graphics 641,480,0,2")]
    [InlineData("Graphics 640,481,0,2")]
    [InlineData("Graphics 320,240,32,2")]
    [InlineData("w = 320 : h = 240 : Graphics3D w,h,0,2")]
    [InlineData("Graphics3D 320,240,0,m")]
    [InlineData("Graphics3D 320,240,0,2+1")]
    [InlineData("Graphics3D 320,240,0,2.0")]
    [InlineData("Graphics3D 320,240,0,$2")]
    [InlineData("Graphics3D(320,240,0,2,1)")]
    [InlineData("gRaPhIcS3d 800,600,0,2")]
    [InlineData("Print \"Graphics\"\nGraphics3D 320,240,0,2\nGraphics 1024,768,0,2")]
    [InlineData("Include \"lib.bb\"")]
    public void PictureModeRefusesUnsafeGraphicsCalls(string program)
    {
        var e = Assert.Throws<OracleException>(() => Blitz3DOracle.RunPicture(program + "\nPrint )"));
        Assert.StartsWith("refused", e.Message);
        Assert.Equal(0, e.ProcessId);
    }

    // Nested Include paths, confirmed on Blitz3D 1.98 (2026-11-26): every Include path, in the main program and in an included
    // file alike, is resolved against the working directory (the main program's folder), not against the including file's folder.
    // With b.bb in the root and in sub/, a main program including "sub/a.bb" (which includes "b.bb") printed the root one. With only
    // sub/b.bb: "Unable to open include file". Main run in folder "sub" including "a.bb", which includes "b.bb": sub/b.bb is used.
    // GraphicsCheck resolves every Include against the program's folder, so it reads the file blitzcc will read.

    /// <summary>The check's verdict on a program whose Include files are the given (path, text) pairs below a files folder;
    /// the program runs in <paramref name="folder"/> of it.</summary>
    static bool FileSystemIgnoresCase()
    {
        var folder = Directory.CreateTempSubdirectory("bolt-oracle-case-");
        try
        {
            File.WriteAllText(Path.Combine(folder.FullName, "a.txt"), "");
            return File.Exists(Path.Combine(folder.FullName, "A.TXT"));
        }
        finally
        {
            folder.Delete(true);
        }
    }

    static string? Refusal(string source, string folder, params (string Path, string Text)[] included)
    {
        var files = Directory.CreateTempSubdirectory("bolt-oracle-files-");
        try
        {
            foreach (var (path, text) in included)
            {
                var full = Path.Combine(files.FullName, path);
                Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                File.WriteAllText(full, text);
            }
            Directory.CreateDirectory(Path.Combine(files.FullName, folder));
            return GraphicsCheck.Refusal(source, files.FullName, folder, anyDepth: true);
        }
        finally
        {
            files.Delete(true);
        }
    }

    [Fact]
    public void PictureModeRefusesTheGraphicsCallOfANestedInclude()
    {
        var files = Directory.CreateTempSubdirectory("bolt-oracle-files-");
        try
        {
            Directory.CreateDirectory(Path.Combine(files.FullName, "app"));
            File.WriteAllText(Path.Combine(files.FullName, "app", "ok.bb"), "Include \"setup.bb\"\n");
            File.WriteAllText(Path.Combine(files.FullName, "app", "setup.bb"), "Graphics3D 800,600,0,2\n");
            var e = Assert.Throws<OracleException>(() =>
                Blitz3DOracle.RunPicture("Include \"ok.bb\"\nPrint )", files: files.FullName, folder: "app"));
            Assert.StartsWith("refused", e.Message);
            Assert.Contains("included file \"setup.bb\", line 1: Graphics3D", e.Message); // the call itself, not a missing file
            Assert.Contains("800x600", e.Message);
            Assert.DoesNotContain("not among", e.Message);
            // An Include outside the supplied files is refused even when the file exists there.
            File.WriteAllText(Path.Combine(files.FullName, "app", "setup.bb"), "Graphics3D 320,240,0,2\n");
            var outside = Path.Combine(Path.GetDirectoryName(files.FullName)!, "x.bb");
            Assert.StartsWith("refused", Assert.Throws<OracleException>(() =>
                Blitz3DOracle.RunPicture($"Include \"{outside}\"\nPrint )", files: files.FullName)).Message);
        }
        finally
        {
            files.Delete(true);
        }
    }

    [Fact]
    public void ABadCallAtTheBottomOfAnIncludeChainIsFound()
    {
        var verdict = Refusal("Include \"a.bb\"", "app",
            ("app/a.bb", "Include \"b.bb\"\n"), ("app/b.bb", "Include \"c.bb\"\n"), ("app/c.bb", "Print 1\nGraphics 800,600,0,2\n"));
        Assert.NotNull(verdict);
        Assert.Contains("included file \"c.bb\", line 2: Graphics", verdict);
        Assert.Null(Refusal("Include \"a.bb\"", "app",
            ("app/a.bb", "Include \"b.bb\"\n"), ("app/b.bb", "Include \"c.bb\"\n"), ("app/c.bb", "Graphics 640,480,0,2\n")));
    }

    [Fact]
    public void IncludesResolveFromTheProgramsFolderNotTheIncludingFile()
    {
        // Blitz3D (see above) reads the root b.bb here, so the unsafe sub/b.bb is never compiled; and with only sub/b.bb it cannot
        // open the file at all, so the check refuses that too.
        Assert.Null(Refusal("Include \"sub/a.bb\"", "", ("sub/a.bb", "Include \"b.bb\"\n"), ("b.bb", "Print 1\n"),
            ("sub/b.bb", "Graphics 800,600,0,2\n")));
        Assert.Contains("not among", Refusal("Include \"sub/a.bb\"", "", ("sub/a.bb", "Include \"b.bb\"\n"), ("sub/b.bb", "Print 1\n")));
        Assert.Contains("Graphics", Refusal("Include \"sub/a.bb\"", "", ("sub/a.bb", "Include \"b.bb\"\n"), ("b.bb", "Graphics 800,600,0,2\n"),
            ("sub/b.bb", "Print 1\n")));
    }

    [Fact]
    public void TheSameFileIncludedTwiceIsCheckedAndBlitzIncludesItOnce()
    {
        Assert.NotNull(Refusal("Include \"bad.bb\"\nInclude \"bad.bb\"", "", ("bad.bb", "Graphics 800,600,0,2\n")));
        Assert.Null(Refusal("Include \"ok.bb\"\nInclude \"./ok.bb\"", "", ("ok.bb", "Graphics 320,240,0,2\n")));
        // The name in another case is the same file where Blitz3D runs. The check reads the files as the file system gives
        // them (it runs before real Blitz3D, so on Windows only): where case counts there is no "OK.bb".
        var otherCase = Refusal("Include \"ok.bb\"\nInclude \"OK.bb\"", "", ("ok.bb", "Graphics 320,240,0,2\n"));
        if (FileSystemIgnoresCase())
            Assert.Null(otherCase);
        else
            Assert.Contains("not among", otherCase);
        // Two files including each other end the walk.
        Assert.Null(Refusal("Include \"a.bb\"", "", ("a.bb", "Include \"b.bb\"\n"), ("b.bb", "Include \"a.bb\"\n")));
    }

    [Theory]
    [InlineData("Graphics\t800,\t600,\t0,\t2", true)]
    [InlineData("Graphics\t320,\t240,\t0,\t2", false)]
    [InlineData("Graphics3D\t(\t320\t,\t240\t,\t0\t,\t1\t)", true)]
    [InlineData("If x Then Graphics 800,600,0,2", true)]
    [InlineData("If x Then Graphics 320,240,0,2", false)]
    [InlineData("If x Then Graphics 320,240", true)]
    [InlineData("Const W = 800 : Graphics W,600,0,2", true)]
    [InlineData("Const M = 2\nGraphics3D 320,240,0,M", true)]
    [InlineData("Const W = 320\nGraphics W,240,0,2", true)]
    public void CheckHandlesTabsOneLineIfsAndConstants(string program, bool refused) =>
        Assert.Equal(refused, GraphicsCheck.Refusal(program, null, "", anyDepth: true) is not null);

    [OracleFact]
    public void AnIncludeOfAFileTheRunOverwritesIsCheckedAsWritten()
    {
        // The supplied oracle-in.txt looks harmless; the run overwrites it with the input text, which blitzcc then compiles.
        var files = Directory.CreateTempSubdirectory("bolt-oracle-files-");
        try
        {
            File.WriteAllText(Path.Combine(files.FullName, OracleSource.InputFile), "Print 1\n");
            var e = Assert.Throws<OracleException>(() => Blitz3DOracle.Run($"Include \"{OracleSource.InputFile}\"", "Graphics 800,600,32,0\n",
                files: files.FullName));
            Assert.StartsWith("refused", e.Message);
            Assert.Contains($"included file \"{OracleSource.InputFile}\", line 1: Graphics", e.Message);
            Assert.Equal(0, e.ProcessId);
        }
        finally
        {
            files.Delete(true);
        }
    }

    [Theory]
    [InlineData("Print 1")]
    [InlineData("Graphics3D 320,240,0,2")]
    [InlineData("Graphics 640,480,0,2 : Print GraphicsWidth()")]
    [InlineData("Graphics3D(1,1,0,2) ; Graphics 1024,768")]
    [InlineData("Graphics  640 , 480 , 0 , 2\nEndGraphics\nPrint \"Graphics 1024,768\"")]
    public void PictureModeAllowsSafeGraphicsCalls(string program) =>
        Assert.Null(GraphicsCheck.Refusal(program, null, ""));

    // Plain runs (Run, RunWithProcessId, the CLI without --picture) are refused before anything starts when a Graphics or
    // Graphics3D call could go fullscreen: the mode must be the literal 2 and the size at most 640x480; any literal depth will do.
    [Theory]
    [InlineData("Graphics 640,480")]
    [InlineData("Graphics3D 320,240")]
    [InlineData("Graphics 320,240,32")]
    [InlineData("Graphics 320,240,0,0")]
    [InlineData("Graphics 320,240,32,1")]
    [InlineData("Graphics 800,600,32,2")]
    [InlineData("Graphics 641,480,0,2")]
    [InlineData("Graphics3D 320,481,0,2")]
    [InlineData("w = 320 : Graphics w,240,0,2")]
    [InlineData("Graphics 320,240,d,2")]
    [InlineData("Graphics 320,240,32,2+0")]
    [InlineData("Graphics 320,240,32,2,1")]
    [InlineData("Print \"x\"\nGraphics 1024,768,32,2")]
    [InlineData("Include \"lib.bb\"")]
    public void PlainRunsRefuseUnsafeGraphicsCalls(string program)
    {
        var e = Assert.Throws<OracleException>(() => Blitz3DOracle.Run(program + "\nPrint )"));
        Assert.StartsWith("refused", e.Message);
        Assert.Equal(0, e.ProcessId);
        e = Assert.Throws<OracleException>(() => Blitz3DOracle.RunWithProcessId(program + "\nPrint )"));
        Assert.StartsWith("refused", e.Message);
        Assert.Equal(0, e.ProcessId);
    }

    [Fact]
    public void PlainRunsRefuseAnIncludedFileWithAnUnsafeGraphicsCall()
    {
        var files = Directory.CreateTempSubdirectory("bolt-oracle-files-");
        try
        {
            File.WriteAllText(Path.Combine(files.FullName, "setup.bb"), "Graphics 640,480,32,0\n");
            var e = Assert.Throws<OracleException>(() => Blitz3DOracle.Run("Include \"setup.bb\"\nPrint )", files: files.FullName));
            Assert.StartsWith("refused", e.Message);
            Assert.Contains("setup.bb", e.Message);
        }
        finally
        {
            files.Delete(true);
        }
    }

    [Theory]
    [InlineData("Print 1")]
    [InlineData("Graphics 640,480,32,2")]
    [InlineData("Graphics 320,240,16,2 : Print 1")]
    [InlineData("Graphics3D(1,1,24,2)")]
    [InlineData("Graphics 640,480,0,2")]
    [InlineData("Print \"Graphics 1024,768\" ; Graphics 1024,768")]
    public void PlainRunsAllowWindowedGraphicsCallsOfAnyDepth(string program) =>
        Assert.Null(GraphicsCheck.Refusal(program, null, "", anyDepth: true));

    [Theory]
    [InlineData("Graphics 640,480,32,2")]
    [InlineData("Graphics 320,240,16,2")]
    public void PictureModeStillRequiresDepthZero(string program) =>
        Assert.NotNull(GraphicsCheck.Refusal(program, null, ""));

    [OracleFact]
    public void EndlessLoopTimesOutAndLeavesNoProcess()
    {
        // No time limit is asserted: the oracle's own timeout ends the run, and the time a run waits for another one (or for a
        // loaded machine) must not be able to fail this test.
        var e = Assert.Throws<OracleException>(() => Blitz3DOracle.Run("While 1 : Wend", timeoutMs: 2000));
        Assert.Contains("timed out", e.Message);
        // Only the process this run started is checked: the owner may run other Blitz3D programs at the same time.
        Assert.NotEqual(0, e.ProcessId);
        Assert.Throws<ArgumentException>(() => Process.GetProcessById(e.ProcessId));
    }

    /// <summary>The 24-bit BMP Blitz3D's SaveBuffer writes: 54-byte header, rows bottom-up, BGR, padded to 4 bytes.</summary>
    sealed record Bmp(byte[] Bytes, int Width, int Height)
    {
        public static Bmp Read(byte[] bytes)
        {
            Assert.Equal("BM", System.Text.Encoding.ASCII.GetString(bytes, 0, 2));
            Assert.Equal(24, BitConverter.ToInt16(bytes, 28));
            return new Bmp(bytes, BitConverter.ToInt32(bytes, 18), BitConverter.ToInt32(bytes, 22));
        }

        int Offset(int x, int y) => BitConverter.ToInt32(Bytes, 10) + (Height - 1 - y) * ((Width * 3 + 3) & ~3) + x * 3;

        public (int R, int G, int B) Pixel(int x, int y)
        {
            var o = Offset(x, y);
            return (Bytes[o + 2], Bytes[o + 1], Bytes[o]);
        }

        public int DistinctColours()
        {
            var colours = new HashSet<(int, int, int)>();
            for (var y = 0; y < Height; y++)
                for (var x = 0; x < Width; x++)
                    colours.Add(Pixel(x, y));
            return colours.Count;
        }
    }
}
