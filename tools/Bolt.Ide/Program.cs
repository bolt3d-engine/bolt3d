namespace Bolt.Ide;

// Usings sit inside the namespace on purpose: Bolt.Ide is nested in the engine's namespace Bolt, whose types (Window,
// Color, Key, Font, Rect…) would otherwise be found before Avalonia's.
using System.Runtime.CompilerServices;
using Avalonia;
using Bolt.Cli;

public static class Program
{
    /// <summary><c>Bolt.Ide run &lt;file.bb&gt; [options]</c> is <c>bolt run</c> (the IDE starts programs that way);
    /// anything else starts the IDE and opens the files named.</summary>
    [STAThread]
    public static int Main(string[] args) =>
        args.Length > 0 && args[0] == "run" ? RunProgram(args) : StartIde(args);

    /// <summary>References no Avalonia type, so running a program loads no Avalonia assembly.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    static int RunProgram(string[] args) => BoltCli.Run(args, Console.In, Console.Out, Console.Error);

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int StartIde(string[] args) => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont();
}
