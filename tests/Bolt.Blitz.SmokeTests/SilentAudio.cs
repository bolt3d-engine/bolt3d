using System.Runtime.CompilerServices;
using Bolt.Audio;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Tests never make sound: before any test runs, the process-wide sound device is replaced by the silent null
/// backend (sounds still play and end in real time), unless BOLT_AUDIO_TESTS=1 asks for the real device. Tests that need
/// a manual clock install their own null backend and put this one back afterwards. (A <c>bolt</c> process started by
/// CliTests is a separate process: pass <c>--mute</c> to it when its program uses sound.)</summary>
static class SilentAudio
{
#pragma warning disable CA2255 // a test assembly: the guard must run before any test can open the real device
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void Install()
    {
        if (Environment.GetEnvironmentVariable("BOLT_AUDIO_TESTS") != "1")
            AudioDevice.UseNullBackend();
    }
}
