namespace Bolt.Ide;

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <summary>The look first (from help.css beside the application on the desktop, the built-in copy otherwise); then,
    /// on the desktop, one main window, opening the files named on the command line. Headless tests have no lifetime
    /// and make their own windows.</summary>
    public override void OnFrameworkInitializationCompleted()
    {
        var desktop = ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        var services = desktop is null ? null : IdeServices.CreateDefault();
        if (services is not null)
            AppLook.Current = services.Look;
        AppLook.Current.Apply(this);
        if (desktop is not null && services is not null)
        {
            var window = new MainWindow(services);
            desktop.MainWindow = window;
            _ = window.OpenCommandLine(desktop.Args ?? []);
            // macOS only: there is no such lifetime on Windows and Linux, which put the file on the command line.
            if (TryGetFeature(typeof(IActivatableLifetime)) is IActivatableLifetime activatable)
                activatable.Activated += (_, e) =>
                {
                    if (e is FileActivatedEventArgs opened)
                        _ = window.OpenFromSystem(opened.Files.Select(f => f.TryGetLocalPath()).OfType<string>());
                };
        }
        base.OnFrameworkInitializationCompleted();
    }
}
