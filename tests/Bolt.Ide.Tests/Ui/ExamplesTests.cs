namespace Bolt.Ide.Tests.Ui;

using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Bolt.Ide.Core;

public class ExamplesTests
{
    [AvaloniaFact]
    public void TreeHasFourGroupsInOrder()
    {
        using var ide = new TestIde();
        var window = ide.Show(HelpFixture.Services(ide));
        var pane = window.ExamplesPane;

        // The fixture lists Games after Demos: the pane orders them anyway.
        Assert.Equal(["Tutorials", "Examples", "Games", "Demos"], pane.Groups);
        Assert.Equal(["First window"], pane.EntriesOf("Tutorials").Select(e => e.Title));
        Assert.Equal(["Bounce"], pane.EntriesOf("Examples").Select(e => e.Title));
        Assert.Equal(["Game"], pane.EntriesOf("Games").Select(e => e.Title));
        Assert.Equal(["Island"], pane.EntriesOf("Demos").Select(e => e.Title));
        Assert.Empty(pane.EntriesOf("Nonsense"));
        Assert.All(pane.Tree.Items.OfType<Avalonia.Controls.TreeViewItem>(), item => Assert.True(item.IsExpanded));
        Assert.False(pane.EmptyText.IsVisible);
    }

    [AvaloniaFact]
    public async Task OpenGivesReadOnlyBuiltInTab()
    {
        using var ide = new TestIde();
        var window = ide.Show(HelpFixture.Services(ide));
        var entry = window.ExamplesPane.EntriesOf("Examples")[0];

        await window.ExamplesPane.Open(entry);
        TestIde.Pump();

        var tab = window.Documents.Active!;
        Assert.Equal(entry.Path, tab.Path);
        Assert.True(tab.IsReadOnly);
        Assert.True(tab.IsBuiltInExample);
        Assert.True(tab.ExampleBar.IsVisible);
        Assert.Equal(window.FocusManager?.GetFocusedElement(), tab.Editor.TextArea);
    }

    [AvaloniaFact]
    public async Task DoubleClickAndEnterOpenTheSelectedEntry()
    {
        using var ide = new TestIde();
        var window = ide.Show(HelpFixture.Services(ide));
        var pane = window.ExamplesPane;
        pane.Select(pane.EntriesOf("Demos")[0]);

        pane.Tree.RaiseEvent(new Avalonia.Input.TappedEventArgs(InputElement.DoubleTappedEvent, null!) { Source = pane.Tree });
        for (var i = 0; i < 50 && window.Documents.Active?.Path is null; i++)
        {
            await Task.Delay(10);
            TestIde.Pump();
        }

        Assert.Equal("island.bb", window.Documents.Active!.Title);
    }

    [AvaloniaFact]
    public void SelectingTutorial_ShowsItsPage()
    {
        using var ide = new TestIde();
        var window = ide.Show(HelpFixture.Services(ide));
        var pane = window.ExamplesPane;

        pane.Select(pane.EntriesOf("Tutorials")[0]);

        Assert.Equal("tutorials/01-first", window.HelpPane.CurrentPageId);
        Assert.Equal("Opens a window.", pane.DescriptionText.Text);
    }

    [AvaloniaFact]
    public void SelectingDemoWithHelpId_ShowsItsPage()
    {
        using var ide = new TestIde();
        var window = ide.Show(HelpFixture.Services(ide));
        var pane = window.ExamplesPane;

        pane.Select(pane.EntriesOf("Demos")[0]);

        Assert.Equal("examples/island", window.HelpPane.CurrentPageId);
        Assert.Equal("An island.", pane.DescriptionText.Text);
    }

    [AvaloniaFact]
    public void SelectingEntryWithoutHelpId_LeavesTheHelpPaneAlone()
    {
        using var ide = new TestIde();
        var window = ide.Show(HelpFixture.Services(ide));
        var pane = window.ExamplesPane;
        var before = window.HelpPane.CurrentPageId;

        pane.Select(pane.EntriesOf("Games")[0]);

        Assert.Equal(before, window.HelpPane.CurrentPageId);
    }

    [AvaloniaFact]
    public void SelectingExample_ShowsDescriptionOnly()
    {
        using var ide = new TestIde();
        var window = ide.Show(HelpFixture.Services(ide));
        var pane = window.ExamplesPane;
        var before = window.HelpPane.CurrentPageId;

        pane.Select(pane.EntriesOf("Examples")[0]);

        Assert.Equal("A bouncing ball.", pane.DescriptionText.Text);
        Assert.Equal(before, window.HelpPane.CurrentPageId);
    }

    [AvaloniaFact]
    public void NoExamples_ShowsMessage()
    {
        using var ide = new TestIde();
        var window = ide.Show();
        var pane = window.ExamplesPane;

        Assert.Empty(pane.Groups);
        Assert.True(pane.EmptyText.IsVisible);
        Assert.Equal("No examples found beside the application.", pane.EmptyText.Text);
        Assert.False(pane.Tree.IsVisible);
    }
}
