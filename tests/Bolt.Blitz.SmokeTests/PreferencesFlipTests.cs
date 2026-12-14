namespace Bolt.Blitz.SmokeTests;

/// <summary>Flip saves the preferences that changed, so a game that stops without ending its run (a crash, the power)
/// keeps what was set up to the last frame. The program reads its own <c>.prefs</c> back while it still runs.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class PreferencesFlipTests : IDisposable
{
    readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact] public void Flip_saves_what_changed_before_the_program_ends()
    {
        var output = GraphicsRun.RunWith("""
            Graphics 200,100,0,2
            SetPref "v", "1"
            Flip
            f = ReadFile(".prefs")
            Print ReadLine(f)
            CloseFile f
            """, o => o.WorkingDirectory = _temp.Path, null).Output;
        Assert.Equal("v = 1\n", output);
    }
}
