using Silk.NET.OpenAL;

namespace Bolt.Audio;

/// <summary>OpenAL Soft's loopback device (ALC_SOFT_loopback), which mixes into memory when asked instead of playing:
/// for tests of what is heard. Silk.NET has no binding for it.</summary>
internal sealed unsafe partial class OpenAlBackend
{
    private delegate* unmanaged[Cdecl]<Device*, void*, int, void> _render;

    /// <summary>A backend that renders 16-bit stereo at <paramref name="sampleRate"/> through <see cref="Render"/>;
    /// null when OpenAL Soft is not there.</summary>
    internal static OpenAlBackend? TryOpenLoopback(int sampleRate)
    {
        const int frequency = 0x1007, channels = 0x1990, stereo = 0x1501, type = 0x1991, int16 = 0x1402;
        var backend = TryOpen(alc =>
        {
            var open = (delegate* unmanaged[Cdecl]<byte*, Device*>)alc.GetProcAddress(null, "alcLoopbackOpenDeviceSOFT");
            return open == null ? null : open(null);
        }, [frequency, sampleRate, channels, stereo, type, int16]);
        if (backend is null) return null;
        backend._render = (delegate* unmanaged[Cdecl]<Device*, void*, int, void>)backend._alc.GetProcAddress(
            backend._device, "alcRenderSamplesSOFT");
        return backend;
    }

    /// <summary>Mixes the next stretch of sound into interleaved stereo samples (loopback devices only).</summary>
    internal void Render(Span<short> samples)
    {
        fixed (short* data = samples) _render(_device, data, samples.Length / 2);
    }
}
