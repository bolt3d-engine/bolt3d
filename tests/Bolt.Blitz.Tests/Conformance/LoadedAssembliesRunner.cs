using System.Diagnostics;

namespace Bolt.Blitz.Tests.Conformance;

/// <summary>Runs Blitz programs in a child process and reports which assemblies it had loaded when the program ended, for
/// the checks that a program without physics commands never loads the physics assemblies (an in-process check would see
/// whatever earlier tests loaded). The child is a small file-based C# app (`#:project` on src/Bolt.Blitz, so the physics
/// assemblies are in its folder and could be loaded) built on first use, with build servers off so no MSBuild or compiler
/// server outlives the tests, and under a machine-wide named mutex so that two test projects never build it at once;
/// every child is waited for, and killed (by its own handle) when it hangs. Disposing deletes its folder. Shared with
/// Bolt.Blitz.SmokeTests, which runs the programs that need a window.</summary>
public sealed class LoadedAssembliesRunner : IDisposable
{
    /// <summary>The assemblies of the physics add-on and its library.</summary>
    public static readonly string[] PhysicsAssemblies = ["Bolt.Physics", "BepuPhysics", "BepuUtilities"];

    const string Source = """
        #:property PublishAot=false
        using Bolt.Blitz;
        var source = File.ReadAllText(args[0]);
        var options = new BlitzRunOptions { Debug = false };
        IBlitzHost host = args[1] == "window" ? new WindowHost(options) { WaitAtEnd = false } : new TestHost();
        options.Host = host;
        try
        {
            BlitzProgram.LoadFromText("m.bb", source, options).Run();
            Console.WriteLine("ENDED");
        }
        catch (BlitzRuntimeException e) { Console.WriteLine("ERROR " + e.BlitzMessage); }
        finally { (host as IDisposable)?.Dispose(); }
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            Console.WriteLine("LOADED " + assembly.GetName().Name);
        """;

    /// <summary>The machine-wide lock taken around the runner's build (Bolt.Blitz.Tests and Bolt.Blitz.SmokeTests both
    /// build it, and <c>dotnet test</c> may run them at once).</summary>
    const string BuildMutexName = "Bolt.LoadedAssembliesRunner.Build";

    readonly string folder = Path.Combine(Path.GetTempPath(), "bolt-loaded-runner-" + Environment.ProcessId + "-" + Guid.NewGuid().ToString("N")[..8]);
    readonly Lazy<string> runner;

    public LoadedAssembliesRunner() => runner = new(Build);

    string Build()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "src", "Bolt.Blitz", "Bolt.Blitz.csproj"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var project = Path.Combine(dir!.FullName, "src", "Bolt.Blitz", "Bolt.Blitz.csproj").Replace('\\', '/');
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "runner.cs"), $"#:project {project}\n" + Source);
        var output = Path.Combine(folder, "bin");
        // the build writes the repository's own obj folders; two test projects run at once must not build together
        int code;
        string text;
        using (var mutex = new Mutex(false, BuildMutexName))
        {
            try
            {
                Assert.True(mutex.WaitOne(TimeSpan.FromMinutes(5)), "another runner build held the lock for 5 minutes");
            }
            catch (AbandonedMutexException)
            {
                // the other holder ended without releasing it: the lock is ours now
            }
            try
            {
                (code, text) = Start("dotnet", ["build", "runner.cs", "--disable-build-servers", "-p:UseSharedCompilation=false", "-o", output]);
            }
            finally { mutex.ReleaseMutex(); }
        }
        Assert.True(code == 0, "the runner did not build:\n" + text);
        foreach (var name in PhysicsAssemblies)
            Assert.True(File.Exists(Path.Combine(output, name + ".dll")), $"{name}.dll is not beside the runner, so the check would prove nothing");
        return Path.Combine(output, "runner.dll");
    }

    (int ExitCode, string Output) Start(string file, IEnumerable<string> arguments)
    {
        var start = new ProcessStartInfo(file, arguments)
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0";
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(TimeSpan.FromMinutes(3)))
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            process.WaitForExit();
            Assert.Fail($"{file} did not finish in 3 minutes");
        }
        process.WaitForExit();
        return (process.ExitCode, stdout.Result + stderr.Result);
    }

    /// <summary>Runs <paramref name="source"/> on a <see cref="TestHost"/>, or on a window host (no wait at the end)
    /// when <paramref name="window"/>: its last ENDED or "ERROR message" line (or what it printed instead), and the
    /// simple names of the assemblies loaded at the end.</summary>
    public (string Result, IReadOnlyList<string> Loaded) Run(string source, bool window = false)
    {
        var dll = runner.Value;
        var program = Path.Combine(folder, $"p{Guid.NewGuid():N}.bb");
        File.WriteAllText(program, source);
        try
        {
            var (_, text) = Start("dotnet", [dll, program, window ? "window" : "test"]);
            var lines = text.Split('\n').Select(l => l.Trim()).ToList();
            var result = lines.LastOrDefault(l => l.StartsWith("ERROR ", StringComparison.Ordinal) || l == "ENDED")
                ?? "(nothing printed) " + text;
            var loaded = lines.Where(l => l.StartsWith("LOADED ", StringComparison.Ordinal)).Select(l => l["LOADED ".Length..]).ToList();
            return (result, loaded);
        }
        finally { TryDelete(() => File.Delete(program)); }
    }

    public void Dispose() => TryDelete(() => { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); });

    /// <summary>Cleanup never throws: a few tries (a just-exited child may still hold a file), then it gives up.</summary>
    static void TryDelete(Action delete)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                delete();
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(200);
            }
        }
    }
}
