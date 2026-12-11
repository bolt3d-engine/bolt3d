namespace Bolt.Ide;

// Usings inside the namespace: see Program.cs (the engine's Bolt.Key… would win otherwise).
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.LogicalTree;

/// <summary>The IDE's shortcut key: Cmd on macOS, Ctrl elsewhere. On macOS Ctrl+letter moves the caret (Ctrl+A, Ctrl+E,
/// Ctrl+F…), so the shortcuts take Cmd only there. Ctrl+Tab (next tab) and Ctrl+Space (completion) stay on Ctrl
/// everywhere: Cmd+Tab switches applications and Cmd+Space opens Spotlight.</summary>
public static class Shortcuts
{
    static readonly bool Mac = OperatingSystem.IsMacOS();

    /// <summary>Meta (Cmd) on macOS, Control elsewhere.</summary>
    public static KeyModifiers Command => Mac ? KeyModifiers.Meta : KeyModifiers.Control;

    /// <summary>"Cmd" or "Ctrl", as the tooltips write it.</summary>
    public static string CommandName => Mac ? "Cmd" : "Ctrl";

    /// <summary>The command key is held, without Alt. AltGr arrives as Ctrl+Alt on Windows and Option+key types a
    /// character on macOS, so neither may be taken for a shortcut.</summary>
    public static bool IsCommand(KeyModifiers modifiers) =>
        modifiers.HasFlag(Command) && !modifiers.HasFlag(KeyModifiers.Alt);

    /// <summary>Replace: Cmd+Option+F on macOS (Cmd+H hides the application there), Ctrl+H elsewhere.</summary>
    public static bool IsReplace(Key key, KeyModifiers modifiers) => Mac
        ? key == Key.F && modifiers == (KeyModifiers.Meta | KeyModifiers.Alt)
        : key == Key.H && IsCommand(modifiers);

    /// <summary>Deleting a file in the project pane: the Delete key, or Cmd+Backspace on macOS, as in the Finder.</summary>
    public static bool IsDeleteFile(Key key, KeyModifiers modifiers) =>
        (key == Key.Delete && modifiers == KeyModifiers.None) || (Mac && key == Key.Back && modifiers == KeyModifiers.Meta);

    /// <summary><see cref="IsDeleteFile"/>, as the menu writes it.</summary>
    public static KeyGesture DeleteFileGesture => Mac ? new KeyGesture(Key.Back, KeyModifiers.Meta) : new KeyGesture(Key.Delete);

    /// <summary>On macOS, rewrites the menu's Ctrl gestures (written for Windows in the XAML) to Cmd, Redo to Cmd+Shift+Z
    /// and Replace to Cmd+Option+F. The gestures are only labels; the keys are handled in the window and the editor.</summary>
    public static void LabelMenu(Menu menu)
    {
        if (!Mac) return;
        foreach (var item in menu.GetLogicalDescendants().OfType<MenuItem>())
        {
            if (item.InputGesture is not { } g || !g.KeyModifiers.HasFlag(KeyModifiers.Control)) continue;
            var mods = (g.KeyModifiers & ~KeyModifiers.Control) | KeyModifiers.Meta;
            item.InputGesture = (g.Key, g.KeyModifiers) switch
            {
                (Key.Y, KeyModifiers.Control) => new KeyGesture(Key.Z, KeyModifiers.Meta | KeyModifiers.Shift),
                (Key.H, KeyModifiers.Control) => new KeyGesture(Key.F, KeyModifiers.Meta | KeyModifiers.Alt),
                _ => new KeyGesture(g.Key, mods),
            };
        }
    }
}
