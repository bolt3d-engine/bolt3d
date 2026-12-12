namespace Bolt.Ide;

using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;

public enum SaveChoice { Save, Discard, Cancel }

public enum ReplaceChoice { Replace, Skip, Cancel }

/// <summary>The questions the IDE asks the user. Tests answer them from queues; the real ones are
/// <see cref="WindowDialogs"/>.</summary>
public interface IDialogs
{
    /// <returns>The full path of the file chosen; null when cancelled.</returns>
    Task<string?> OpenFile();

    /// <returns>The full path to save to; null when cancelled.</returns>
    Task<string?> SaveFile(string suggestedName);

    /// <summary>"Save changes to <paramref name="fileName"/>?"</summary>
    Task<SaveChoice> AskSaveChanges(string fileName);

    Task Message(string text);

    /// <returns>The full path of the folder chosen; null when cancelled.</returns>
    Task<string?> OpenFolder(string title);

    /// <summary>Asks for the name of a file or folder.</summary>
    /// <param name="problem">Why what is typed cannot be used; null when it can. Only such a name is returned.</param>
    /// <returns>What was typed; null when cancelled.</returns>
    Task<string?> AskName(string title, string initial, Func<string, string?> problem);

    /// <summary>A yes-or-no question; <paramref name="action"/> is the button that says yes.</summary>
    Task<bool> Confirm(string text, string action);

    /// <summary>"<paramref name="fileName"/> is already in <paramref name="folderName"/>. Replace it?"</summary>
    Task<ReplaceChoice> AskReplace(string fileName, string folderName);
}

/// <summary>The real dialogs: the owner window's storage provider for files, and a small modal window for questions.
/// Each call before <see cref="Owner"/> is set answers "cancelled".</summary>
public sealed class WindowDialogs : IDialogs
{
    static readonly FilePickerFileType[] fileTypes =
    [
        new("Blitz programs (*.bb)") { Patterns = ["*.bb"] },
        new("All files") { Patterns = ["*"] },
    ];

    public Avalonia.Controls.Window? Owner { get; set; }

    public async Task<string?> OpenFile()
    {
        if (Owner is null)
            return null;
        var files = await Owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open",
            AllowMultiple = false,
            FileTypeFilter = fileTypes,
        });
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public async Task<string?> SaveFile(string suggestedName)
    {
        if (Owner is null)
            return null;
        var file = await Owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save As",
            SuggestedFileName = suggestedName,
            DefaultExtension = "bb",
            FileTypeChoices = fileTypes,
            ShowOverwritePrompt = true,
        });
        return file?.TryGetLocalPath();
    }

    public async Task<SaveChoice> AskSaveChanges(string fileName)
    {
        if (Owner is null)
            return SaveChoice.Cancel;
        var answer = await Ask($"Save changes to {fileName}?", ("Save", SaveChoice.Save), ("Don't save", SaveChoice.Discard),
            ("Cancel", SaveChoice.Cancel));
        return answer is SaveChoice choice ? choice : SaveChoice.Cancel;
    }

    public async Task Message(string text)
    {
        if (Owner is not null)
            await Ask(text, ("OK", true));
    }

    public async Task<string?> OpenFolder(string title)
    {
        if (Owner is null)
            return null;
        var folders = await Owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title, AllowMultiple = false });
        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }

    public async Task<bool> Confirm(string text, string action) =>
        Owner is not null && await Ask(text, (action, true), ("Cancel", false)) is true;

    /// <summary>Skip comes first, so that Enter replaces nothing.</summary>
    public async Task<ReplaceChoice> AskReplace(string fileName, string folderName)
    {
        if (Owner is null)
            return ReplaceChoice.Cancel;
        var answer = await Ask($"{fileName} is already in {folderName}. Replace it?", ("Skip", ReplaceChoice.Skip),
            ("Replace", ReplaceChoice.Replace), ("Cancel", ReplaceChoice.Cancel));
        return answer is ReplaceChoice choice ? choice : ReplaceChoice.Cancel;
    }

    public async Task<string?> AskName(string title, string initial, Func<string, string?> problem) =>
        Owner is null ? null : await BuildName(title, initial, problem).ShowDialog<string?>(Owner);

    /// <summary>The window of <see cref="AskName"/>. It closes with the text typed, or with null.</summary>
    internal static Avalonia.Controls.Window BuildName(string title, string initial, Func<string, string?> problem)
    {
        var dialog = Build(title, ["OK", "Cancel"], out var buttons);
        var box = new TextBox { Text = initial, Classes = { "dialogName" } };
        var why = new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap, Classes = { "dialogProblem" } };
        ((StackPanel)dialog.Content!).Children.InsertRange(1, [box, why]);

        void Check()
        {
            var found = problem(box.Text ?? "");
            buttons[0].IsEnabled = found is null;
            why.Text = string.IsNullOrWhiteSpace(box.Text) ? "" : found;    // an empty box needs no explaining
        }
        Check();
        box.TextChanged += (_, _) => Check();
        buttons[0].Click += (_, _) => dialog.Close(box.Text);
        buttons[1].Click += (_, _) => dialog.Close(null);
        dialog.Opened += (_, _) =>
        {
            box.Focus();
            box.SelectionStart = 0;
            box.SelectionEnd = System.IO.Path.GetFileNameWithoutExtension(initial).Length;    // the extension stays
        };
        return dialog;
    }

    /// <summary>The first button is the default (Enter), the last the cancel button (Esc).</summary>
    /// <returns>The value of the button pressed; null when the window is closed another way.</returns>
    async Task<object?> Ask(string text, params (string Label, object Value)[] buttons)
    {
        var dialog = Build(text, buttons.Select(b => b.Label).ToArray(), out var buttonControls);
        for (var i = 0; i < buttons.Length; i++)
        {
            var value = buttons[i].Value;
            buttonControls[i].Click += (_, _) => dialog.Close(value);
        }
        return await dialog.ShowDialog<object?>(Owner!);
    }

    /// <summary>The question's window: the text, then the buttons at the right. Its measures are the styles of the
    /// classes dialog, dialogBody, dialogText and dialogButtons (Look/Controls.axaml).</summary>
    internal static Avalonia.Controls.Window Build(string text, IReadOnlyList<string> labels, out Button[] buttons)
    {
        var dialog = new Avalonia.Controls.Window
        {
            Title = "Bolt3D",
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Classes = { "dialog" },
        };
        buttons = labels.Select(label => new Button { Content = label }).ToArray();
        buttons[0].IsDefault = true;
        buttons[^1].IsCancel = true;
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Classes = { "dialogButtons" } };
        row.Children.AddRange(buttons);
        dialog.Content = new StackPanel
        {
            Classes = { "dialogBody" },
            Children =
            {
                new TextBlock { Text = text, TextWrapping = Avalonia.Media.TextWrapping.Wrap, Classes = { "dialogText" } },
                row,
            },
        };
        return dialog;
    }
}
