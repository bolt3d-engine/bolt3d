using Bolt.SideBySide;

namespace Bolt.Blitz.Tests.SideBySide;

/// <summary>The capture's safety parts that need no window and no real Blitz3D: the guard that refuses a samples/mak row
/// before the oracle is called, the page title it writes, and the time limit on a Bolt run.</summary>
public class CaptureTests
{
    static string TempFolder() => Directory.CreateTempSubdirectory("bolt-capture-test-").FullName;

    /// <summary>A copy that still plays a sound never reaches the oracle (nor Bolt): the row has its source and a note
    /// saying why, and no picture. (The program here also includes a missing file and opens no display, so the oracle
    /// itself would refuse it and nothing would run even without the guard.)</summary>
    [Theory]
    [InlineData("Include \"missing.bb\"\nsnd=LoadSound(\"a.wav\")\nPlaySound snd\nFlip\n", "PlaySound")]
    [InlineData("Include \"missing.bb\"\nFlip\n", "Include")]
    public void A_row_whose_copy_is_not_silent_or_includes_a_file_is_refused_before_the_oracle(string unsafeSource, string named)
    {
        var mak = TempFolder();
        var work = TempFolder();
        try
        {
            Directory.CreateDirectory(Path.Combine(mak, "t"));
            File.WriteAllText(Path.Combine(mak, "t", "t.bb"), "Flip\n");
            var order = new List<string>();
            Capture.MakRow(work, mak, "t", order, _ => (unsafeSource, "the patch's note"));
            Assert.Equal(["mak t"], order);
            var row = Path.Combine(work, "mak t");
            Assert.Equal(unsafeSource, File.ReadAllText(Path.Combine(row, SceneFolders.Source)));
            Assert.False(File.Exists(Path.Combine(row, SceneFolders.Blitz3D)));
            Assert.False(File.Exists(Path.Combine(row, SceneFolders.BoltVertex)));
            Assert.False(File.Exists(Path.Combine(row, SceneFolders.BoltPixel)));
            var note = File.ReadAllText(Path.Combine(row, SceneFolders.Note));
            Assert.Contains("Not run on either side: the copy still", note);
            Assert.Contains(named, note);
        }
        finally
        {
            Directory.Delete(mak, recursive: true);
            Directory.Delete(work, recursive: true);
        }
    }

    /// <summary>The same guard where every program is sent, a scene's included (same kind of program as above: nothing
    /// would run without the guard either).</summary>
    [Fact]
    public void Any_row_that_is_not_silent_is_refused_before_the_oracle()
    {
        var work = TempFolder();
        try
        {
            var source = "Include \"missing.bb\"\nPlayMusic \"a.mid\"\nFlip";
            Capture.Row(work, "scene", source, null, []);
            var row = Path.Combine(work, "scene");
            Assert.Equal(source, File.ReadAllText(Path.Combine(row, SceneFolders.Source)));
            Assert.False(File.Exists(Path.Combine(row, SceneFolders.Blitz3D)));
            Assert.False(File.Exists(Path.Combine(row, SceneFolders.BoltVertex)));
            Assert.Contains("Not run on either side: the copy still calls PlayMusic", File.ReadAllText(Path.Combine(row, SceneFolders.Note)));
        }
        finally
        {
            Directory.Delete(work, recursive: true);
        }
    }

    [Fact]
    public void Milestone_3s_capture_names_its_page_and_Milestone_2s_keeps_the_default()
    {
        var work = TempFolder();
        try
        {
            Capture.Finish(work, ["b", "a"], milestone: 2);
            Assert.Equal(["b", "a"], File.ReadAllLines(Path.Combine(work, SceneFolders.Order)));
            Assert.Null(SceneFolders.Title(work));
            Capture.Finish(work, ["b", "a"], milestone: 3);
            Assert.Equal("Blitz3D and Bolt, side by side: Milestone 3", SceneFolders.Title(work));
            Capture.Finish(work, ["b", "a"], milestone: 2);   // the same work folder used again for Milestone 2
            Assert.Null(SceneFolders.Title(work));
        }
        finally
        {
            Directory.Delete(work, recursive: true);
        }
    }

    [Fact]
    public void A_run_within_its_time_limit_is_left_alone()
    {
        var expired = 0;
        var limit = new RunLimit(TimeSpan.FromMilliseconds(200), () => Interlocked.Increment(ref expired));
        limit.Dispose();
        Thread.Sleep(600);
        Assert.Equal(0, expired);
    }

    [Fact]
    public void A_run_over_its_time_limit_is_ended_once()
    {
        using var called = new ManualResetEventSlim();
        var expired = 0;
        using var limit = new RunLimit(TimeSpan.FromMilliseconds(50), () => { Interlocked.Increment(ref expired); called.Set(); });
        Assert.True(called.Wait(TimeSpan.FromSeconds(10)));
        Thread.Sleep(300);
        Assert.Equal(1, expired);
    }
}
