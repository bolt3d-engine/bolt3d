// SPIKE: throwaway. One activity, one SurfaceView covering the screen; the Blitz program runs on its own thread.
using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Bolt.Blitz;
using Silk.NET.Input;

namespace BoltAndroid;

[Activity(Label = "Cargo Hill", MainLauncher = true, Theme = "@android:style/Theme.NoTitleBar.Fullscreen",
    ScreenOrientation = ScreenOrientation.SensorLandscape, LaunchMode = LaunchMode.SingleTask,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden | ConfigChanges.ScreenLayout)]
public sealed class MainActivity : Activity, ISurfaceHolderCallback
{
    static Thread s_game;

    protected override void OnCreate(Bundle savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Window!.AddFlags(WindowManagerFlags.KeepScreenOn | WindowManagerFlags.Fullscreen);
        if (Build.VERSION.SdkInt >= BuildVersionCodes.P)
            Window.Attributes!.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.ShortEdges;
        HideSystemBars();
        var view = new SurfaceView(this);
        view.Holder!.AddCallback(this);
        view.Touch += OnTouch;
        SetContentView(view);

        if (s_game is null)
        {
            var files = FilesDir!.AbsolutePath;
            var assets = Assets!;
            s_game = new Thread(() => GameRunner.Run(assets, files), 16 * 1024 * 1024) { Name = "Blitz", IsBackground = true };
            s_game.Start();
        }
    }

    void HideSystemBars()
    {
#pragma warning disable CA1422
        Window!.DecorView.SystemUiFlags = SystemUiFlags.Fullscreen | SystemUiFlags.HideNavigation | SystemUiFlags.ImmersiveSticky | SystemUiFlags.LayoutStable
            | SystemUiFlags.LayoutFullscreen | SystemUiFlags.LayoutHideNavigation;
#pragma warning restore CA1422
    }

    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);
        if (hasFocus) HideSystemBars();
    }

    void OnTouch(object sender, View.TouchEventArgs e)
    {
        var m = e.Event!;
        int action = (int)m.ActionMasked;
        switch (m.ActionMasked)
        {
            case MotionEventActions.Down:
            case MotionEventActions.PointerDown:
            case MotionEventActions.Up:
            case MotionEventActions.PointerUp:
            case MotionEventActions.Cancel:
            {
                int i = m.ActionIndex;
                var kind = m.ActionMasked is MotionEventActions.Down or MotionEventActions.PointerDown ? TouchKind.Down : TouchKind.Up;
                Screen.Touches.Enqueue(new Touch(kind, m.GetPointerId(i), m.GetX(i), m.GetY(i)));
                break;
            }
            case MotionEventActions.Move:
                for (int i = 0; i < m.PointerCount; i++)
                    Screen.Touches.Enqueue(new Touch(TouchKind.Move, m.GetPointerId(i), m.GetX(i), m.GetY(i)));
                break;
        }
        e.Handled = true;
    }

    public override bool OnKeyDown([GeneratedEnum] Keycode keyCode, KeyEvent e)
    {
        if (keyCode == Keycode.Back)
        {
            Screen.Keys.Enqueue((int)keyCode);
            return true;
        }
        return base.OnKeyDown(keyCode, e);
    }

#pragma warning disable CS0672, CA1422
    public override void OnBackPressed() => Screen.Keys.Enqueue((int)Keycode.Back);
#pragma warning restore CS0672, CA1422

    public void SurfaceCreated(ISurfaceHolder holder) { }

    public void SurfaceChanged(ISurfaceHolder holder, [GeneratedEnum] Android.Graphics.Format format, int width, int height)
    {
        var window = Egl.ANativeWindow_fromSurface(JNIEnv.Handle, holder.Surface!.Handle);
        Screen.SetSurface(window);
    }

    public void SurfaceDestroyed(ISurfaceHolder holder) => Screen.ClearSurface();
}

internal static class GameRunner
{
    public static void Run(Android.Content.Res.AssetManager assets, string files)
    {
        try
        {
            var game = Path.Combine(files, "game");
            CopyAssets(assets, "game", game);
            var saves = Path.Combine(files, "saves");
            Directory.CreateDirectory(saves);
            Directory.SetCurrentDirectory(game);

            Bolt.Window.PlatformOverride = () =>
            {
                Silk.NET.Windowing.Window.Add(AndroidPlatform.Instance);
                InputWindowExtensions.Add(AndroidInputPlatform.Instance);
            };

            var options = new BlitzRunOptions
            {
                Debug = false,
                CommandLine = System.Environment.GetEnvironmentVariable("BOLT_ARGS") ?? "",
                WorkingDirectory = game,
                SaveFolder = saves,
                RefreshRate = 60,
                Fullscreen = FullscreenChoice.Always,
                Compatibility3D = true,
                Mute = true,   // no OpenAL Soft for Android yet
            };
            using var host = new Bolt.Blitz.WindowHost(options) { WaitAtEnd = false, Transcript = new LogWriter() };
            options.Host = host;
            var started = System.Diagnostics.Stopwatch.StartNew();
            Android.Util.Log.Info("Bolt", "program starting");
            BoltGame.Game.Program().Run(options);
            Android.Util.Log.Info("Bolt", $"program ended, exit code {options.Control.ExitCode ?? 0}, {started.Elapsed.TotalSeconds:F1} s");
        }
        catch (Exception e)
        {
            Android.Util.Log.Error("Bolt", e.ToString());
        }
        Java.Lang.JavaSystem.Exit(0);
    }

    static void CopyAssets(Android.Content.Res.AssetManager assets, string from, string to)
    {
        var names = assets.List(from) ?? [];
        if (names.Length == 0)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            using var input = assets.Open(from);
            using var output = File.Create(to);
            input.CopyTo(output);
            return;
        }
        Directory.CreateDirectory(to);
        foreach (var name in names)
            CopyAssets(assets, from + "/" + name, Path.Combine(to, name));
    }
}

/// <summary>Print and the transcript go to logcat (tag Bolt).</summary>
internal sealed class LogWriter : TextWriter
{
    readonly System.Text.StringBuilder _line = new();
    public override System.Text.Encoding Encoding => System.Text.Encoding.UTF8;
    public override void Write(char value)
    {
        if (value == '\n') { Android.Util.Log.Info("Bolt", _line.ToString()); _line.Clear(); }
        else if (value != '\r') _line.Append(value);
    }
}
