namespace Bolt.Ide;

// Usings inside the namespace: see Program.cs (the engine's Bolt.Window, Bolt.Key… would win otherwise).
using Avalonia.Input;
using Avalonia.Interactivity;
using Bolt.Ide.Core;

/// <summary>A file dragged from the project pane onto an editor: its path, relative to the program, is inserted where it
/// is dropped.</summary>
static class AssetDrop
{
    /// <param name="programFolder">The folder the tab's program runs in.</param>
    public static void Attach(DocumentTab tab, Func<DocumentTab, string?> programFolder, Action<string> status)
    {
        var editor = tab.Editor;
        DragDrop.SetAllowDrop(editor, true);
        DragDrop.SetAllowDrop(editor.TextArea, true);

        void Over(object? sender, DragEventArgs e)
        {
            if (!e.DataTransfer.Contains(ProjectPane.AssetFormat))
                return;
            e.Handled = true;
            e.DragEffects = tab.IsReadOnly ? DragDropEffects.None : DragDropEffects.Copy;
            if (!tab.IsReadOnly)
                editor.CaretOffset = OffsetAt(tab, e);    // the caret shows where it will go
        }

        void Drop(object? sender, DragEventArgs e)
        {
            if (e.DataTransfer.TryGetValue(ProjectPane.AssetFormat) is not { } asset)
                return;
            e.Handled = true;
            if (tab.IsReadOnly)
            {
                status(tab.IsBuiltInExample ? "A built-in example cannot be changed. Save a copy to edit." : tab.ReadOnlyNotice);
                return;
            }
            if (programFolder(tab) is { } folder)
                Insert(tab, AssetPath.Relative(folder, asset), OffsetAt(tab, e), status);
        }

        editor.AddHandler(DragDrop.DragEnterEvent, Over, RoutingStrategies.Bubble);
        editor.AddHandler(DragDrop.DragOverEvent, Over, RoutingStrategies.Bubble);
        editor.AddHandler(DragDrop.DropEvent, Drop, RoutingStrategies.Bubble);
    }

    static void Insert(DocumentTab tab, string path, int offset, Action<string> status)
    {
        if (AssetPath.Problem(path) is { } problem)
        {
            status(problem);
            return;
        }
        var document = tab.Editor.Document;
        var line = document.GetLineByOffset(offset);
        var text = AssetPath.TextFor(path, document.GetText(line.Offset, offset - line.Offset));
        tab.Editor.SelectionLength = 0;
        document.Insert(offset, text);
        tab.Editor.CaretOffset = offset + text.Length;
        tab.Editor.TextArea.Focus();
    }

    /// <summary>The place in the text under the pointer; past the last line, the end of the text.</summary>
    static int OffsetAt(DocumentTab tab, DragEventArgs e)
    {
        var document = tab.Editor.Document;
        return tab.Editor.GetPositionFromPoint(e.GetPosition(tab.Editor)) is { } position
            ? document.GetOffset(position.Location)
            : document.TextLength;
    }
}
