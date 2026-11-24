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
}
