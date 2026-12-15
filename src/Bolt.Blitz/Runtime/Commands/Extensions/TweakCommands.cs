namespace Bolt.Blitz;

/// <summary>Bolt's own commands for values tuned while a game is made, which Blitz3D does not have: Tweak, TweakInt and
/// TweakOn give a value where it is used, every frame if need be, and the value can be changed without editing the
/// code (tweaks.cfg beside the program, <c>bolt run --tweak</c> and <c>--tweaks</c>). Watch shows a value under a name.
/// The store is <see cref="BlitzRunOptions.Tweaks"/>; warnings go to the debug log in debug mode.</summary>
[BlitzCommands(Extension = true)]
public static class TweakCommands
{
    /// <summary>Tweak#(name$, value#, low#, high#): the tweak's value, value# unless a file, an option or a change while
    /// running gives another. low# and high# are the range for changes.</summary>
    [BlitzCommand] public static float Tweak(BlitzRuntime runtime, string name, float value, float low, float high) =>
        Get(runtime, name, TweakKind.Float, value, low, high);

    /// <summary>TweakInt(name$, value, low, high): as Tweak, for a whole number.</summary>
    [BlitzCommand] public static int TweakInt(BlitzRuntime runtime, string name, int value, int low, int high) =>
        (int)Get(runtime, name, TweakKind.Int, value, low, high);

    /// <summary>TweakOn(name$, value): as Tweak, for something on (1) or off (0); value is the default.</summary>
    [BlitzCommand] public static int TweakOn(BlitzRuntime runtime, string name, int value) =>
        (int)Get(runtime, name, TweakKind.Switch, value != 0 ? 1 : 0, 0, 1);

    /// <summary>Watch name$, value$: shows a value under a name (a number is shown as Str shows it); the latest is kept.</summary>
    [BlitzCommand] public static void Watch(BlitzRuntime runtime, string name, string value)
    {
        var table = Table(runtime);
        try { table.Watch(name, value); }
        catch (ArgumentException e) { throw new BlitzRuntimeException(e.Message.Replace("tweak", "watch")); }
    }

    static float Get(BlitzRuntime runtime, string name, TweakKind kind, float value, float low, float high)
    {
        var table = Table(runtime);
        try
        {
            return table.Get(name, kind, value, low, high, runtime.Debug ? runtime.Host.DebugLog : null);
        }
        catch (ArgumentException e)
        {
            throw new BlitzRuntimeException(e.Message);
        }
    }

    /// <summary>The store, started for this run on the run's first tweak or watch.</summary>
    static TweakTable Table(BlitzRuntime runtime)
    {
        var state = runtime.State<TweakRun>();
        if (!state.Begun)
        {
            runtime.Options.Tweaks.BeginRun(runtime.Options.WorkingDirectory ?? Directory.GetCurrentDirectory());
            state.Begun = true;
        }
        return runtime.Options.Tweaks;
    }

    /// <summary>Whether this run has used a tweak or Watch (and so started the table for this run).</summary>
    internal static bool InUse(BlitzRuntime runtime) => runtime.State<TweakRun>().Begun;

    sealed class TweakRun
    {
        public bool Begun;
    }
}
