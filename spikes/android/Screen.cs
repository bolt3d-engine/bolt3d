// SPIKE: throwaway. What the activity (UI thread) hands to the game thread: the surface and the touches.
using System.Collections.Concurrent;

namespace BoltAndroid;

internal enum TouchKind { Down, Move, Up }

internal readonly record struct Touch(TouchKind Kind, int Id, float X, float Y);

internal static class Screen
{
    static readonly object s_lock = new();
    static nint s_window;   // ANativeWindow*, 0 while there is no surface
    static int s_generation;

    public static readonly ConcurrentQueue<Touch> Touches = new();
    public static readonly ConcurrentQueue<int> Keys = new();   // Android key codes pressed (Back)

    /// <summary>The UI thread: a surface appeared or changed.</summary>
    public static void SetSurface(nint window)
    {
        lock (s_lock)
        {
            if (s_window != 0 && s_window != window) Egl.ANativeWindow_release(s_window);
            s_window = window;
            s_generation++;
            Monitor.PulseAll(s_lock);
        }
    }

    /// <summary>The UI thread: the surface is going. Waits until the game thread has let go of it.</summary>
    public static void ClearSurface()
    {
        lock (s_lock)
        {
            s_window = 0;
            s_generation++;
            Monitor.PulseAll(s_lock);
            // the game thread acknowledges by setting s_released to the generation
            var deadline = DateTime.UtcNow.AddSeconds(2);
            while (s_released != s_generation && DateTime.UtcNow < deadline)
                Monitor.Wait(s_lock, 100);
        }
    }

    static int s_released = -1;

    /// <summary>The game thread: the current surface and its generation; waits while there is none.</summary>
    public static (nint Window, int Generation) Wait()
    {
        lock (s_lock)
        {
            while (s_window == 0)
            {
                s_released = s_generation;
                Monitor.PulseAll(s_lock);
                Monitor.Wait(s_lock);
            }
            return (s_window, s_generation);
        }
    }

    public static int Generation { get { lock (s_lock) return s_generation; } }

    /// <summary>The game thread: it no longer draws into the old surface.</summary>
    public static void Released(int generation)
    {
        lock (s_lock)
        {
            s_released = generation;
            Monitor.PulseAll(s_lock);
        }
    }
}
