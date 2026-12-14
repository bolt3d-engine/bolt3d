namespace Bolt.Ide;

// Usings inside the namespace: see Program.cs (the engine's Bolt.Window, Bolt.Key… would win otherwise).
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Bolt.Export;
using Bolt.Export.Packaging;
using Bolt.Export.Packing;

/// <summary>What the export window was closed with: the entries to write into <c>export.json</c>, the kind of app, and
/// whether to download the tools first (<c>bolt export --get-tools</c>) instead of exporting.</summary>
public sealed record ExportChoice(string Name, string Version, string? Icon, bool DotnetInside, bool GetTools);

/// <summary>File > Export…: the window of the design "the IDE's export window". It shows an <see cref="ExportPreview"/>
/// and closes with an <see cref="ExportChoice"/>, or null for Cancel. It exports nothing itself.</summary>
public static class ExportWindow
{
    public const string NativeText = "Native app", DotnetText = "App with .NET inside";

    /// <summary>The window's controls, named for tests.</summary>
    public sealed class Parts
    {
        public required TextBox Name, Version, Icon;
        public required RadioButton Native, Dotnet;
        public required TextBlock Linker, Files, Problem, Download;
        public required Button Show, Choose, Go, Cancel;
    }

    public static Avalonia.Controls.Window Build(ExportPreview preview, out Parts parts)
    {
        var folder = Path.GetDirectoryName(preview.Program)!;
        var settings = preview.Settings;
        var dialog = new Avalonia.Controls.Window
        {
            Title = "Export " + settings.Settings.Name,
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Classes = { "dialog" },
        };

        var name = new TextBox { Text = settings.Settings.Name, Classes = { "exportName" } };
        var version = new TextBox { Text = settings.Settings.Version, Classes = { "exportVersion" } };
        var icon = new TextBox { Text = settings.Icon ?? "", Watermark = "Bolt's icon", Classes = { "exportName" } };
        var choose = new Button { Content = "Choose…" };
        var native = new RadioButton { Content = NativeText, GroupName = "kind" };
        var dotnet = new RadioButton { Content = DotnetText, GroupName = "kind" };
        var linker = new TextBlock { TextWrapping = TextWrapping.Wrap, Classes = { "exportLinker" } };
        var files = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Classes = { "exportFiles" } };
        var show = new Button { Content = "Show…", IsEnabled = preview.Pack is not null };
        var warnings = new TextBlock { TextWrapping = TextWrapping.Wrap, Classes = { "dialogProblem" } };
        var problem = new TextBlock { TextWrapping = TextWrapping.Wrap, Classes = { "dialogProblem" } };
        var download = new TextBlock { TextWrapping = TextWrapping.Wrap, Classes = { "dialogText" } };
        var go = new Button { Content = "Export", IsDefault = true };
        var cancel = new Button { Content = "Cancel", IsCancel = true };
        parts = new Parts
        {
            Name = name, Version = version, Icon = icon, Native = native, Dotnet = dotnet, Linker = linker, Files = files,
            Problem = problem, Download = download, Show = show, Choose = choose, Go = go, Cancel = cancel,
        };

        // Native is the default, as for bolt export; without its linker the app with .NET inside is chosen.
        (preview.Linker.Found ? native : dotnet).IsChecked = true;
        linker.Text = preview.Linker.Found
            ? $"Needs {preview.Linker.Needed}: found"
            : $"Needs {preview.Linker.Needed}: not found. {preview.Linker.HowToGet}.";

        if (preview.Pack is { } pack)
        {
            files.Text = $"Files to pack: {pack.Files.Count}, {Sizes.Format(pack.Size)}";
            warnings.Text = string.Join("\n", pack.Warnings);
        }
        else
            files.Text = "Files to pack: none, see below.";
        warnings.IsVisible = !string.IsNullOrEmpty(warnings.Text);

        string? IconProblem()
        {
            var text = (icon.Text ?? "").Trim();
            if (text.Length == 0)
                return null;
            if (!text.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                return "The icon must be a PNG image.";
            if (Path.IsPathRooted(text) || text.Replace('\\', '/').Split('/').Contains(".."))
                return "The icon must be in the program's folder or below.";
            return File.Exists(Path.Combine(folder, text)) ? null : $"There is no {text} in the program's folder.";
        }

        bool DotnetChosen() => dotnet.IsChecked == true;

        void Update()
        {
            var kind = DotnetChosen() ? AppKind.DotnetInside : AppKind.Native;
            var found = !preview.Supported ? $"Exporting works on macOS and Windows for now; {Bolt.Export.Tools.ExportTools.SystemName} comes later."
                : preview.PackProblem
                ?? ExportJson.NameProblem(name.Text ?? "")
                ?? ExportJson.VersionProblem((version.Text ?? "").Trim())
                ?? IconProblem()
                ?? (kind == AppKind.Native && !preview.Linker.Found ? $"Native apps need {preview.Linker.Needed}. Or choose {DotnetText}." : null);
            problem.Text = found ?? "";
            problem.IsVisible = found is not null;
            var toDownload = preview.Downloads[kind];
            go.Content = toDownload is null ? "Export" : "Download";
            download.Text = toDownload is null ? "" : $"First exporting needs {toDownload}. Download puts them in Bolt's own folder; the computer's .NET is not changed.";
            download.IsVisible = toDownload is not null;
            go.IsEnabled = found is null;
        }

        // On the property, not TextChanged, which Avalonia raises later: the state is right at once.
        foreach (var box in (TextBox[])[name, version, icon])
            box.PropertyChanged += (_, e) =>
            {
                if (e.Property == TextBox.TextProperty)
                    Update();
            };
        native.IsCheckedChanged += (_, _) => Update();
        dotnet.IsCheckedChanged += (_, _) => Update();
        Update();

        choose.Click += async (_, _) =>
        {
            var start = await dialog.StorageProvider.TryGetFolderFromPathAsync(folder);
            var chosen = await dialog.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Choose the game's icon",
                AllowMultiple = false,
                SuggestedStartLocation = start,
                FileTypeFilter = [new("PNG images") { Patterns = ["*.png"] }],
            });
            if (chosen.Count > 0 && chosen[0].TryGetLocalPath() is { } path)
            {
                var relative = Path.GetRelativePath(folder, path);
                icon.Text = relative.Replace('\\', '/');    // outside the folder: refused with the reason
            }
        };
        show.Click += async (_, _) =>
        {
            if (preview.Pack is { } pack)
                await FileList(pack).ShowDialog(dialog);
        };
        go.Click += (_, _) =>
        {
            var iconText = (icon.Text ?? "").Trim();
            dialog.Close(new ExportChoice((name.Text ?? "").Trim(), (version.Text ?? "").Trim(), iconText.Length == 0 ? null : iconText,
                DotnetChosen(), GetTools: go.Content as string == "Download"));
        };
        cancel.Click += (_, _) => dialog.Close(null);

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto"),
            Classes = { "exportGrid" },
        };
        void Row(int row, string label, Control content)
        {
            var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(text, row);
            Grid.SetRow(content, row);
            Grid.SetColumn(content, 1);
            grid.Children.Add(text);
            grid.Children.Add(content);
        }
        Row(0, "Program", new TextBlock { Text = Shown(preview.Program), VerticalAlignment = VerticalAlignment.Center });
        Row(1, "Name", new StackPanel
        {
            Orientation = Orientation.Horizontal, Classes = { "exportRow" },
            Children = { name, new TextBlock { Text = "Version", VerticalAlignment = VerticalAlignment.Center }, version },
        });
        Row(2, "Icon", new StackPanel { Orientation = Orientation.Horizontal, Classes = { "exportPair" }, Children = { icon, choose } });

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Classes = { "dialogButtons" } };
        buttons.Children.AddRange([cancel, go]);
        dialog.Content = new StackPanel
        {
            Classes = { "dialogBody" },
            Children =
            {
                grid,
                new StackPanel
                {
                    Classes = { "exportKinds" },
                    Children =
                    {
                        Kind(native, "starts fastest, smaller"), linker,
                        Kind(dotnet, "needs nothing else"),
                    },
                },
                new DockPanel { Children = { Docked(show, Dock.Right), files } },
                warnings,
                download,
                problem,
                buttons,
            },
        };
        return dialog;
    }

    static Control Docked(Control control, Dock dock)
    {
        DockPanel.SetDock(control, dock);
        return control;
    }

    static Control Kind(RadioButton button, string note) => new StackPanel
    {
        Orientation = Orientation.Horizontal, Classes = { "exportRow" },
        Children = { button, new TextBlock { Text = note, VerticalAlignment = VerticalAlignment.Center, Classes = { "exportNote" } } },
    };

    /// <summary>The program as the window names it: its folder and file, <c>cargo-hill/main.bb</c>.</summary>
    static string Shown(string program) =>
        Path.GetFileName(Path.GetDirectoryName(program)) is { Length: > 0 } parent ? parent + "/" + Path.GetFileName(program) : program;

    /// <summary>Show…: every file that would be packed, with its size.</summary>
    static Avalonia.Controls.Window FileList(PackResult pack)
    {
        var list = new Avalonia.Controls.Window
        {
            Title = "Files to pack",
            Width = 520,
            Height = 420,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Classes = { "dialog" },
        };
        var text = pack.Files.Count == 0 ? "No files: the game is only its program."
            : string.Join("\n", pack.Files.Select(f => $"{f.Name}  ({Sizes.Format(f.Size)})"));
        var close = new Button { Content = "Close", IsDefault = true, IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right };
        close.Click += (_, _) => list.Close();
        list.Content = new DockPanel
        {
            Classes = { "exportList" },
            Children =
            {
                Docked(close, Dock.Bottom),
                new ScrollViewer { Content = new SelectableTextBlock { Text = text, Classes = { "exportListText" } } },
            },
        };
        return list;
    }
}
