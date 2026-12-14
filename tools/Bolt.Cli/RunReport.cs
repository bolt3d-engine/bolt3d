using System.Text;
using System.Text.Json;
using Bolt.Blitz;

namespace Bolt.Cli;

/// <summary>What <c>bolt check --json</c> and <c>bolt run --json</c> print: one JSON object on standard output, filled
/// in as the command goes.
/// <code>
/// {"command":"run","file":"/abs/game.bb","exit":2,"result":"runtime-error",
///  "errors":[{"file":"game.bb","line":12,"column":0,"code":"runtime","message":"Array index out of bounds",
///             "stack":[{"function":"update","file":"game.bb","line":12},{"function":"","file":"game.bb","line":40}]}],
///  "warnings":[{"file":"game.bb","line":3,"column":1,"code":"BOLT101","message":"..."}],
///  "missing":["CallDLL"],"frames":120,"shots":["/abs/out/frame-000060.png"],"scenes":[{"scene":"dump","frame":60,...}],
///  "output":"what the program printed",
///  "log":["what went to standard error: DebugLog, Bolt's warnings, bolt's notes"]}
/// </code>
/// result is one of ok (check), ended, frame-limit, timeout, interrupted, compile-error, runtime-error, usage-error,
/// no-display, internal-error. Files are as the messages name them (relative to the program's folder when inside it).</summary>
public sealed class RunReport
{
    public string Command { get; set; } = "";
    public string? File { get; set; }
    public string Result { get; set; } = "";
    public List<Diagnostic> Errors { get; } = [];
    public List<BlitzDiagnostic> Warnings { get; } = [];
    public List<string> Missing { get; } = [];
    public int? Frames { get; set; }
    public List<string> Shots { get; } = [];

    /// <summary>run: the run's tweak store; its entries and watches go into "tweaks" and "watches".</summary>
    public TweakTable? Tweaks { get; set; }

    /// <summary>check --tweaks: the tweaks found in the source, for "tweaks".</summary>
    public List<TweakSite>? TweakSites { get; set; }

    /// <summary>The scene dumps of --dump-scene, one JSON object per line.</summary>
    public StringWriter Scenes { get; } = new() { NewLine = "\n" };

    public sealed record Diagnostic(string File, int Line, int Column, string Code, string Message, string? Hint = null,
        IReadOnlyList<DebugFrame>? Stack = null);

    /// <summary>The result word for an exit code, unless one was set.</summary>
    static string ResultOf(int exit) => exit switch
    {
        BoltCli.ExitOk => "ended",
        BoltCli.ExitCompileError => "compile-error",
        BoltCli.ExitRuntimeError => "runtime-error",
        BoltCli.ExitUsage => "usage-error",
        HeadlessLauncher.ExitNoDisplay => "no-display",
        BoltCli.ExitInternalError => "internal-error",
        BoltCli.ExitTimeout => "timeout",
        BoltCli.ExitInterrupted => "interrupted",
        _ => "ended",
    };

    static string KindWord(TweakKind kind) => kind switch { TweakKind.Int => "int", TweakKind.Switch => "switch", _ => "float" };

    public string ToJson(int exit, string output, string log, Func<string, string> name)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("command", Command);
            if (File is not null) w.WriteString("file", File);
            w.WriteNumber("exit", exit);
            w.WriteString("result", Result.Length > 0 ? Result : ResultOf(exit));
            w.WriteStartArray("errors");
            foreach (var e in Errors)
            {
                w.WriteStartObject();
                w.WriteString("file", name(e.File));
                w.WriteNumber("line", e.Line);
                w.WriteNumber("column", e.Column);
                w.WriteString("code", e.Code);
                w.WriteString("message", e.Message);
                if (e.Hint is not null) w.WriteString("hint", e.Hint);
                if (e.Stack is { } stack)
                {
                    w.WriteStartArray("stack");
                    foreach (var f in stack)
                    {
                        w.WriteStartObject();
                        w.WriteString("function", f.Function);
                        w.WriteString("file", name(f.Position.File));
                        w.WriteNumber("line", f.Position.Line);
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                }
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("warnings");
            foreach (var d in Warnings)
            {
                w.WriteStartObject();
                w.WriteString("file", name(d.File));
                w.WriteNumber("line", d.Line);
                w.WriteNumber("column", d.Column);
                w.WriteString("code", d.Code);
                w.WriteString("message", d.Message);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("missing");
            foreach (var m in Missing) w.WriteStringValue(m);
            w.WriteEndArray();
            if (Command == "run")
            {
                if (Frames is { } frames) w.WriteNumber("frames", frames);
                w.WriteStartArray("shots");
                foreach (var s in Shots) w.WriteStringValue(s);
                w.WriteEndArray();
                w.WriteStartArray("scenes");
                foreach (var scene in Scenes.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries))
                    w.WriteRawValue(scene);
                w.WriteEndArray();
                w.WriteString("output", output);
                w.WriteStartArray("tweaks");
                foreach (var t in Tweaks?.Entries ?? [])
                {
                    w.WriteStartObject();
                    w.WriteString("name", t.Name);
                    w.WriteString("kind", KindWord(t.Kind));
                    w.WriteNumber("value", t.Value);
                    w.WriteNumber("default", t.Default);
                    w.WriteNumber("low", t.Low);
                    w.WriteNumber("high", t.High);
                    w.WriteString("source", t.Source switch
                    {
                        TweakSource.File => "file", TweakSource.CommandLine => "command-line", TweakSource.Overlay => "overlay", _ => "code",
                    });
                    if (t.File is not null) w.WriteString("file", name(t.File));
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                w.WriteStartArray("watches");
                foreach (var watch in Tweaks?.Watches ?? [])
                {
                    w.WriteStartObject();
                    w.WriteString("name", watch.Name);
                    w.WriteString("value", watch.Value);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
            }
            else if (TweakSites is { } sites)
            {
                w.WriteStartArray("tweaks");
                foreach (var s in sites)
                {
                    w.WriteStartObject();
                    if (s.Name is null) w.WriteNull("name"); else w.WriteString("name", s.Name);
                    w.WriteString("kind", KindWord(s.Kind));
                    w.WriteString("default", s.Default);
                    if (s.Low is not null) w.WriteString("low", s.Low);
                    if (s.High is not null) w.WriteString("high", s.High);
                    w.WriteString("file", name(s.File));
                    w.WriteNumber("line", s.Line);
                    w.WriteNumber("column", s.Column);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
            }
            w.WriteStartArray("log");
            foreach (var line in log.Replace("\r\n", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries)) w.WriteStringValue(line);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
