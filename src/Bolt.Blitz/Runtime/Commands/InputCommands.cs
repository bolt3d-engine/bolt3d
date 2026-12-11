namespace Bolt.Blitz;

/// <summary>The keyboard, mouse and joystick commands of bbinput.cpp. Keyboard and mouse go to the host; there are no joysticks.</summary>
[BlitzCommands]
public static class InputCommands
{
    const string NoJoystick = "No joystick";

    static bool IsScancode(int key) => key is >= 0 and <= 255;
    static bool IsButton(int button) => button is >= 1 and <= 3;

    [BlitzCommand] public static int KeyDown(BlitzRuntime runtime, int key) =>
        IsScancode(key) && runtime.Host.KeyDown(key) ? 1 : 0;
    [BlitzCommand] public static int KeyHit(BlitzRuntime runtime, int key) =>
        IsScancode(key) ? runtime.Host.KeyHit(key) : 0;
    [BlitzCommand] public static int GetKey(BlitzRuntime runtime) => runtime.Host.GetKey();
    [BlitzCommand] public static int WaitKey(BlitzRuntime runtime) => runtime.Host.WaitKey();
    [BlitzCommand] public static void FlushKeys(BlitzRuntime runtime) => runtime.Host.FlushKeys();

    [BlitzCommand] public static int MouseDown(BlitzRuntime runtime, int button) =>
        IsButton(button) && runtime.Host.MouseDown(button) ? 1 : 0;
    [BlitzCommand] public static int MouseHit(BlitzRuntime runtime, int button) =>
        IsButton(button) ? runtime.Host.MouseHit(button) : 0;
    [BlitzCommand] public static int GetMouse(BlitzRuntime runtime) => runtime.Host.GetMouse();
    [BlitzCommand] public static int WaitMouse(BlitzRuntime runtime) => runtime.Host.WaitMouse();
    [BlitzCommand] public static int MouseWait(BlitzRuntime runtime) => runtime.Host.WaitMouse();
    [BlitzCommand] public static int MouseX(BlitzRuntime runtime) => runtime.Host.MouseX;
    [BlitzCommand] public static int MouseY(BlitzRuntime runtime) => runtime.Host.MouseY;
    [BlitzCommand] public static int MouseZ(BlitzRuntime runtime) => runtime.Host.MouseZ;
    [BlitzCommand] public static int MouseXSpeed(BlitzRuntime runtime) => runtime.Host.MouseXSpeed();
    [BlitzCommand] public static int MouseYSpeed(BlitzRuntime runtime) => runtime.Host.MouseYSpeed();
    [BlitzCommand] public static int MouseZSpeed(BlitzRuntime runtime) => runtime.Host.MouseZSpeed();
    [BlitzCommand] public static void FlushMouse(BlitzRuntime runtime) => runtime.Host.FlushMouse();
    [BlitzCommand] public static void MoveMouse(BlitzRuntime runtime, int x, int y) => runtime.Host.MoveMouse(x, y);

    [BlitzCommand] public static void ShowPointer(BlitzRuntime runtime) => runtime.State<AppState>().PointerVisible = true;
    [BlitzCommand] public static void HidePointer(BlitzRuntime runtime) => runtime.State<AppState>().PointerVisible = false;

    // gxruntime.cpp enableDirectInput: the switch changes how input is read only in exclusive full screen, which Bolt
    // never opens, so here it is only remembered. Either way Blitz3D resets the input devices: pending keys and clicks
    // are thrown away (a key held down stays down here, as after FlushKeys).
    [BlitzCommand] public static void EnableDirectInput(BlitzRuntime runtime, int enable)
    {
        runtime.State<AppState>().DirectInput = enable != 0;
        runtime.Host.FlushKeys();
        runtime.Host.FlushMouse();
    }

    [BlitzCommand] public static int DirectInputEnabled(BlitzRuntime runtime) => runtime.State<AppState>().DirectInput ? 1 : 0;

    // No joystick is ever attached: every port is out of range, as bbinput.cpp answers for one.
    [BlitzCommand] public static int JoyType(int port = 0) => 0;
    [BlitzCommand] public static int JoyDown(int button, int port = 0) => 0;
    [BlitzCommand] public static int JoyHit(int button, int port = 0) => 0;
    [BlitzCommand] public static int GetJoy(int port = 0) => 0;
    [BlitzCommand] public static int WaitJoy(int port = 0) => throw new BlitzRuntimeException(NoJoystick);
    [BlitzCommand] public static int JoyWait(int port = 0) => throw new BlitzRuntimeException(NoJoystick);
    [BlitzCommand] public static void FlushJoy() { }
    [BlitzCommand] public static float JoyX(int port = 0) => 0f;
    [BlitzCommand] public static float JoyY(int port = 0) => 0f;
    [BlitzCommand] public static float JoyZ(int port = 0) => 0f;
    [BlitzCommand] public static float JoyU(int port = 0) => 0f;
    [BlitzCommand] public static float JoyV(int port = 0) => 0f;
    [BlitzCommand] public static float JoyPitch(int port = 0) => 0f;
    [BlitzCommand] public static float JoyYaw(int port = 0) => 0f;
    [BlitzCommand] public static float JoyRoll(int port = 0) => 0f;
    [BlitzCommand] public static int JoyHat(int port = 0) => 0;
    [BlitzCommand] public static int JoyXDir(int port = 0) => 0;
    [BlitzCommand] public static int JoyYDir(int port = 0) => 0;
    [BlitzCommand] public static int JoyZDir(int port = 0) => 0;
    [BlitzCommand] public static int JoyUDir(int port = 0) => 0;
    [BlitzCommand] public static int JoyVDir(int port = 0) => 0;
}
