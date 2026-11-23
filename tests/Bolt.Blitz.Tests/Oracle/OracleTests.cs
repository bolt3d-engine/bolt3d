using System.Diagnostics;
using Bolt.Blitz.Oracle;

namespace Bolt.Blitz.Tests.Oracle;

/// <summary>A fact that is skipped when real Blitz3D is not installed (xUnit 2 has no Assert.Skip).</summary>
public sealed class OracleFactAttribute : FactAttribute
{
    public OracleFactAttribute()
    {
        if (!Blitz3DOracle.IsAvailable)
            Skip = "real Blitz3D is not available (set BOLT_BLITZ3D or install it in Original/Blitz3D)";
    }
}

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
    public void EndlessLoopTimesOutAndLeavesNoProcess()
    {
        var watch = Stopwatch.StartNew();
        var e = Assert.Throws<OracleException>(() => Blitz3DOracle.Run("While 1 : Wend", timeoutMs: 2000));
        Assert.Contains("timed out", e.Message);
        Assert.True(watch.ElapsedMilliseconds < 8000);
        // Only the process the oracle started is checked: the owner may run other Blitz3D programs at the same time.
        var started = Blitz3DOracle.LastProcessId;
        Assert.NotEqual(0, started);
        Assert.Throws<ArgumentException>(() => Process.GetProcessById(started));
    }
}
