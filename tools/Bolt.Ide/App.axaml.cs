namespace Bolt.Ide;

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <summary>On the desktop: one main window, opening the files named on the command line. Headless tests have no
    /// lifetime and make their own windows.</summary>
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow(IdeServices.CreateDefault());
            desktop.MainWindow = window;
            foreach (var arg in desktop.Args ?? [])
                if (File.Exists(arg))
                    _ = window.Documents.Open(Path.GetFullPath(arg));
        }
        base.OnFrameworkInitializationCompleted();
    }
}
