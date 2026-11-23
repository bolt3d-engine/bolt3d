namespace Bolt.Blitz;

/// <summary>Print, Write, Input and DebugLog: the commands that need only text in and out.</summary>
[BlitzCommands]
public static class ConsoleCommands
{
    [BlitzCommand] public static void Print(BlitzRuntime runtime, string text = "") => runtime.Host.WriteLine(text);

    [BlitzCommand] public static void Write(BlitzRuntime runtime, string text = "") => runtime.Host.Write(text);

    [BlitzCommand] public static string Input(BlitzRuntime runtime, string prompt = "") => runtime.Host.ReadLine(prompt);

    [BlitzCommand] public static void DebugLog(BlitzRuntime runtime, string text) => runtime.Host.DebugLog(text);
}
