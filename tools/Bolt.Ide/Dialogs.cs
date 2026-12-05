namespace Bolt.Ide;

using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;

public enum SaveChoice { Save, Discard, Cancel }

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

    /// <summary>The first button is the default (Enter), the last the cancel button (Esc).</summary>
    /// <returns>The value of the button pressed; null when the window is closed another way.</returns>
    async Task<object?> Ask(string text, params (string Label, object Value)[] buttons)
    {
        var dialog = new Avalonia.Controls.Window
        {
            Title = "Bolt IDE",
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            MinWidth = 320,
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var (label, value) in buttons)
        {
            var button = new Button { Content = label, MinWidth = 80 };
            button.Click += (_, _) => dialog.Close(value);
            row.Children.Add(button);
        }
        ((Button)row.Children[0]).IsDefault = true;
        ((Button)row.Children[^1]).IsCancel = true;
        dialog.Content = new StackPanel
        {
            Margin = new Avalonia.Thickness(16),
            Spacing = 16,
            Children =
            {
                new TextBlock { Text = text, TextWrapping = Avalonia.Media.TextWrapping.Wrap, MaxWidth = 480 },
                row,
            },
        };
        return await dialog.ShowDialog<object?>(Owner!);
    }
}
