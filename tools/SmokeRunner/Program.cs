using System.Collections.Concurrent;
using Xunit.Runners;

// Runs an on-screen test project with the graphics work on the process's main thread.
//
// macOS lets only the main thread make windows and read their events, and `dotnet test` keeps that thread for itself.
// This program gives it to the tests instead: xUnit runs the tests on other threads, and the tests' graphics helpers
// (GpuThread, GraphicsRun.OnGpu) post their work here when they find the "Bolt.Tests.MainThread" entry. It runs on
// Windows and Linux as well, where `dotnet test` stays the usual way.
//
//   dotnet build
//   dotnet run --project tools/SmokeRunner -- Bolt.SmokeTests [text a test's name must contain; several: a|b]

if (args.Length is < 1 or > 2)
{
    Console.Error.WriteLine("Usage: SmokeRunner <test project name or path of its .dll> [text the test's name must contain]");
    return 64;
}

string assembly = FindAssembly(args[0]);
string? wanted = args.Length == 2 ? args[1] : null;

// The tests' own libraries (the engine, GLFW, ...) are found only by a process started with the test project's list
// of them. Each on-screen test project has a copy of this program in its output folder: start that one.
string home = Path.GetDirectoryName(assembly)!;
if (!string.Equals(Path.GetFullPath(home).TrimEnd(Path.DirectorySeparatorChar),
        Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
{
    string stem = Path.Combine(home, Path.GetFileNameWithoutExtension(assembly));
    string copy = Path.Combine(home, "SmokeRunner.dll");
    if (!File.Exists(copy))
    {
        Console.Error.WriteLine($"'{copy}' does not exist: the test project must reference tools/SmokeRunner.");
        return 64;
    }
    string dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
    // On macOS the tests run with the resource policies of an application (taskpolicy -a), as a game started by its
    // player does. Started from a background launchd agent (a job runner) with the screen locked, they would otherwise
    // have every timer delayed by up to 200 ms, and pacing tests would measure the throttle, not the engine.
    bool asApp = OperatingSystem.IsMacOS() && File.Exists("/usr/sbin/taskpolicy");
    var start = new System.Diagnostics.ProcessStartInfo(asApp ? "/usr/sbin/taskpolicy" : dotnet)
        { UseShellExecute = false, WorkingDirectory = Directory.GetCurrentDirectory() };
    if (asApp)
        foreach (string word in (string[])["-a", dotnet])
            start.ArgumentList.Add(word);
    foreach (string word in (string[])["exec", "--depsfile", stem + ".deps.json", "--runtimeconfig", stem + ".runtimeconfig.json", copy, assembly])
        start.ArgumentList.Add(word);
    if (wanted != null) start.ArgumentList.Add(wanted);
    using var child = System.Diagnostics.Process.Start(start)!;
    child.WaitForExit();
    return child.ExitCode;
}

var work = new BlockingCollection<Action>();
AppContext.SetData("Bolt.Tests.MainThread", (Action<Action>)work.Add);

int passed = 0, failed = 0, skipped = 0;
var gate = new object();

using var runner = AssemblyRunner.WithoutAppDomain(assembly);
if (wanted != null)
{
    string[] any = wanted.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    runner.TestCaseFilter = test => any.Any(text => test.DisplayName.Contains(text, StringComparison.OrdinalIgnoreCase));
}
runner.OnTestPassed = _ => Interlocked.Increment(ref passed);
runner.OnTestSkipped = info =>
{
    Interlocked.Increment(ref skipped);
    lock (gate) Console.WriteLine($"[SKIP] {info.TestDisplayName}: {info.SkipReason}");
};
runner.OnTestFailed = info =>
{
    Interlocked.Increment(ref failed);
    lock (gate)
    {
        Console.WriteLine($"[FAIL] {info.TestDisplayName}");
        Console.WriteLine($"  {info.ExceptionType}: {info.ExceptionMessage}");
        if (info.ExceptionStackTrace is { } trace) Console.WriteLine(trace);
    }
};
runner.OnErrorMessage = info =>
{
    Interlocked.Increment(ref failed);
    lock (gate) Console.WriteLine($"[ERROR] {info.MesssageType}: {info.ExceptionType}: {info.ExceptionMessage}\n{info.ExceptionStackTrace}");
};
runner.OnExecutionComplete = _ => work.CompleteAdding();

runner.Start();
foreach (var action in work.GetConsumingEnumerable()) action();

// The runner reports completion from inside its own work; let it come to rest before it is disposed.
while (runner.Status != AssemblyRunnerStatus.Idle) Thread.Sleep(10);

Console.WriteLine();
Console.WriteLine($"Total tests: {passed + failed + skipped}");
Console.WriteLine($"     Passed: {passed}");
Console.WriteLine($"     Failed: {failed}");
Console.WriteLine($"    Skipped: {skipped}");
return failed == 0 ? 0 : 1;

static string FindAssembly(string name)
{
    if (name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) return Path.GetFullPath(name);
    for (var folder = new DirectoryInfo(Directory.GetCurrentDirectory()); folder != null; folder = folder.Parent)
    {
        if (!File.Exists(Path.Combine(folder.FullName, "Bolt.sln"))) continue;
        string bin = Path.Combine(folder.FullName, "tests", name, "bin");
        var found = Directory.Exists(bin)
            ? Directory.GetFiles(bin, name + ".dll", SearchOption.AllDirectories).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault()
            : null;
        return found ?? throw new FileNotFoundException($"'{name}' is not built: run 'dotnet build' first.");
    }
    throw new FileNotFoundException("Bolt.sln was not found above the current folder: give the path of the test .dll instead.");
}
