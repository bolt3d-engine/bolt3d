using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

public class CompletionEngineTests
{
    static readonly string File = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "bolt-ide-completion", "main.bb"));

    /// <summary>The caret is the '|' in <paramref name="textWithCaret"/>; the outline is built from the text itself.</summary>
    static (string Text, CompletionResult? Result) At(string textWithCaret, bool explicitRequest = false)
    {
        var caret = textWithCaret.IndexOf('|');
        var text = textWithCaret.Remove(caret, 1);
        var outline = OutlineBuilder.Build(File, f => string.Equals(f, File, StringComparison.OrdinalIgnoreCase) ? text : null);
        return (text, CompletionEngine.At(text, caret, File, outline, CommandCatalog.Default, explicitRequest));
    }

    static string[] Names(CompletionResult? r) => r!.Items.Select(i => i.Text).ToArray();

    [Fact]
    public void CommandPrefix()
    {
        var (_, r) = At("Gra|");
        Assert.NotNull(r);
        Assert.Equal(0, r.ReplaceStart);
        Assert.Equal(3, r.ReplaceLength);
        // By the brief's ordering rule (ties by name) GrabImage, an implemented command, precedes Graphics.
        var graphics = Assert.Single(r.Items, i => i.Text == "Graphics");
        Assert.Equal(CompletionKind.Command, graphics.Kind);
        Assert.Equal("Graphics width,height[,depth=0,mode=0]", graphics.Signature);
        Assert.True(r.Items.ToList().IndexOf(graphics) < r.Items.ToList().FindIndex(i => i.Text == "Graphics3D"));
        Assert.Contains("Graphics3D", Names(r));
    }

    [Fact]
    public void IgnoresCase_InsertsDeclaredCase()
    {
        var (_, r) = At("graph|");
        Assert.Contains("Graphics", Names(r));
        Assert.Equal(0, r!.ReplaceStart);
        Assert.Equal(5, r.ReplaceLength);
    }

    [Fact]
    public void SubstringAfterPrefix()
    {
        var (_, r) = At("Shad|");
        var item = Assert.Single(r!.Items, i => i.Text == "LightShadows");
        Assert.Equal(CompletionKind.BoltCommand, item.Kind);
        Assert.DoesNotContain(r.Items, i => i.Text.StartsWith("Shad", StringComparison.OrdinalIgnoreCase)
            && r.Items.ToList().IndexOf(i) > r.Items.ToList().IndexOf(item));
    }

    [Fact]
    public void PrefixMatchesComeBeforeSubstringMatches()
    {
        var (_, r) = At("Light|");
        var names = Names(r);
        var lastPrefix = names.ToList().FindLastIndex(n => n.StartsWith("Light", StringComparison.OrdinalIgnoreCase));
        var firstSubstring = names.ToList().FindIndex(n => !n.StartsWith("Light", StringComparison.OrdinalIgnoreCase));
        Assert.True(lastPrefix < firstSubstring || firstSubstring < 0);
    }

    [Fact]
    public void NothingInStringOrComment()
    {
        Assert.Null(At("Print \"Gra|").Result);
        Assert.Null(At("; Gra|").Result);
        Assert.Null(At("Print \"abc\" ; Gra|").Result);
    }

    [Fact]
    public void NothingAfterANumber()
    {
        Assert.Null(At("x = 12|", explicitRequest: true).Result);
        Assert.Null(At("x = $FF|", explicitRequest: true).Result);
    }

    [Fact]
    public void Completion_WorksBelowAnUnclosedString()
    {
        var (_, r) = At("Print \"abc\nGlobal score\nsco|");
        var item = Assert.Single(r!.Items, i => i.Text == "score");
        Assert.Equal(CompletionKind.Variable, item.Kind);
    }

    [Fact]
    public void LocalsOnlyInsideTheirFunction()
    {
        const string head = "Function Add(count)\nLocal total\n";
        const string tail = "End Function\nGlobal glob\n";
        Assert.Contains("total", Names(At(head + "tot|\n" + tail).Result));
        Assert.Contains("count", Names(At(head + "cou|\n" + tail).Result));
        Assert.DoesNotContain("total", Names(At(head + tail + "tot|").Result));
        Assert.DoesNotContain("count", Names(At(head + tail + "cou|").Result));
        Assert.Contains("glob", Names(At(head + tail + "glo|").Result));
        Assert.Contains("glob", Names(At(head + "glo|\n" + tail).Result));
    }

    [Fact]
    public void FieldsAfterBackslash()
    {
        var (_, r) = At("Type Ship\nField speed#\nEnd Type\ns.Ship = New Ship\ns\\sp|");
        var item = Assert.Single(r!.Items);
        Assert.Equal("speed", item.Text);
        Assert.Equal(CompletionKind.Field, item.Kind);
        Assert.Equal(2, r.ReplaceLength);
    }

    [Fact]
    public void TypesAfterNewAndDot()
    {
        var program = "Type Ship\nField speed#\nEnd Type\nGlobal shield\n";
        var afterNew = At(program + "s.Ship = New Sh|");
        var ship = Assert.Single(afterNew.Result!.Items);
        Assert.Equal("Ship", ship.Text);
        Assert.Equal(CompletionKind.Type, ship.Kind);
        var afterDot = At(program + "p.Sh|");
        Assert.Equal("Ship", Assert.Single(afterDot.Result!.Items).Text);
        var afterEach = At(program + "For s.Ship = Each Sh|");
        Assert.Equal("Ship", Assert.Single(afterEach.Result!.Items).Text);
        var afterDeleteEach = At(program + "Delete Each Sh|");
        Assert.Equal("Ship", Assert.Single(afterDeleteEach.Result!.Items).Text);
    }

    [Fact]
    public void LabelsAfterGoto()
    {
        var program = ".start\n.finish\nGlobal fish\n";
        foreach (var verb in new[] { "Goto", "Gosub", "Restore" })
        {
            var (_, r) = At(program + verb + " st|");
            var item = Assert.Single(r!.Items);
            Assert.Equal("start", item.Text);
            Assert.Equal(CompletionKind.Label, item.Kind);
        }
    }

    [Fact]
    public void ProgramFunctionShadowsCommand()
    {
        var (_, r) = At("Function Color(a)\nEnd Function\nCol|");
        var item = Assert.Single(r!.Items, i => i.Text == "Color");
        Assert.Equal(CompletionKind.Function, item.Kind);
        Assert.Equal("Color(a)", item.Signature);
    }

    [Fact]
    public void UnimplementedLast()
    {
        var (_, r) = At("Runtime|");
        var items = r!.Items;
        Assert.Equal("RuntimeStats", items[^1].Text);
        Assert.Equal(CompletionKind.UnimplementedCommand, items[^1].Kind);
        Assert.True(items.ToList().FindIndex(i => i.Text == "RuntimeError") < items.Count - 1);
    }

    [Fact]
    public void ExplicitRequestWithEmptyPrefix()
    {
        var explicitResult = At("|", explicitRequest: true).Result;
        Assert.NotNull(explicitResult);
        Assert.Contains("While", Names(explicitResult));
        Assert.Null(At("|").Result);
    }

    [Fact]
    public void KeywordsCapitalised()
    {
        Assert.Contains(At("whi|").Result!.Items, i => i.Text == "While" && i.Kind == CompletionKind.Keyword);
        Assert.Contains("EndIf", Names(At("endi|").Result));
        Assert.Contains("ElseIf", Names(At("elsei|").Result));
    }

    [Fact]
    public void ProgramNamesBeforeKeywordsBeforeCommands()
    {
        var (_, r) = At("Global whileX\nwhi|");
        var names = Names(r);
        Assert.True(names.ToList().IndexOf("whileX") < names.ToList().IndexOf("While"));
    }
}
