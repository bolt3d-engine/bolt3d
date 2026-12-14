namespace Bolt.Blitz;

/// <summary>Bolt's own commands for a game's saved settings, which Blitz3D does not have: named text values kept in the
/// file <c>.prefs</c> (<see cref="Preferences"/>). The file is in the program's start folder, or in the save folder of an
/// exported game; ChangeDir does not move it. It is read when the program first uses a preference, and written on Flip
/// when something changed and at the end of the run.</summary>
[BlitzCommands(Extension = true)]
public static class PreferencesCommands
{
    /// <summary>SetPref key$, value$: sets the value named key$. A number is saved as its text. The name must not be empty
    /// or contain "=" or a line break; the value must not contain a line break.</summary>
    [BlitzCommand] public static void SetPref(BlitzRuntime runtime, string key, string value)
    {
        try
        {
            Store(runtime).Set(key, value);
        }
        catch (ArgumentException e)
        {
            throw new BlitzRuntimeException(e.Message);
        }
    }

    /// <summary>Pref$(key$ [, fallback$]): the value named key$, or fallback$ when there is none.</summary>
    [BlitzCommand] public static string Pref(BlitzRuntime runtime, string key, string fallback = "") =>
        Store(runtime).Get(key, fallback);

    /// <summary>PrefInt(key$ [, fallback]): the value named key$ as Int converts it, or fallback when there is none.</summary>
    [BlitzCommand] public static int PrefInt(BlitzRuntime runtime, string key, int fallback = 0)
    {
        var store = Store(runtime);
        return store.Contains(key) ? BlitzConvert.ToInt(store.Get(key)) : fallback;
    }

    /// <summary>PrefFloat#(key$ [, fallback#]): the value named key$ as Float converts it, or fallback# when there is none.</summary>
    [BlitzCommand] public static float PrefFloat(BlitzRuntime runtime, string key, float fallback = 0)
    {
        var store = Store(runtime);
        return store.Contains(key) ? BlitzConvert.ToFloat(store.Get(key)) : fallback;
    }

    /// <summary>PrefExists(key$): 1 when key$ has a value, otherwise 0.</summary>
    [BlitzCommand] public static int PrefExists(BlitzRuntime runtime, string key) => Store(runtime).Contains(key) ? 1 : 0;

    /// <summary>DeletePref key$: removes the value named key$, if it has one.</summary>
    [BlitzCommand] public static void DeletePref(BlitzRuntime runtime, string key) => Store(runtime).Remove(key);

    /// <summary>ClearPrefs: removes every value; the next save deletes the file.</summary>
    [BlitzCommand] public static void ClearPrefs(BlitzRuntime runtime) => Store(runtime).Clear();

    /// <summary>The full path of the run's <c>.prefs</c>: in the save folder when the run has one, else in the start
    /// folder (the working directory the run was given, else the process's current directory).</summary>
    internal static string FileFor(BlitzRunOptions options) =>
        Path.GetFullPath(Path.Combine(options.SaveFolder ?? options.WorkingDirectory ?? Directory.GetCurrentDirectory(), ".prefs"));

    static Preferences Store(BlitzRuntime runtime) => runtime.State<PreferencesState>().Of(runtime);
}

/// <summary>The run's preferences: opened when the program first uses one, saved on Flip when something changed and
/// when the run ends. A save that fails writes one line to the debug log per run; the values stay and the next save
/// tries again.</summary>
internal sealed class PreferencesState : IDisposable
{
    Preferences? store;
    BlitzRuntime? owner;
    bool failureLogged;

    /// <summary>The run's store, opened on the first call.</summary>
    public Preferences Of(BlitzRuntime runtime)
    {
        if (store is null)
        {
            owner = runtime;
            store = Preferences.Open(PreferencesCommands.FileFor(runtime.Options));
        }
        return store;
    }

    /// <summary>Writes the file when a value changed since the last save; does nothing when the store was never opened.</summary>
    public void SaveIfChanged(BlitzRuntime runtime)
    {
        if (store is null || store.SaveIfChanged() || failureLogged)
            return;
        failureLogged = true;
        runtime.Host.DebugLog($"Preferences could not be saved to {store.Path}: {store.LastError}");
    }

    public void Dispose()
    {
        if (owner is not null)
            SaveIfChanged(owner);
    }
}
