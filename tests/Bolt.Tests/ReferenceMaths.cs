using System.Runtime.InteropServices;

namespace Bolt.Tests;

/// <summary>Whether this machine computes single-precision results bit for bit as the machine the numbers recorded
/// from real Blitz3D were compared on (Windows, x64).</summary>
/// <remarks>The tests that compare with recorded Blitz3D output demand the same six printed digits, except for values
/// marked <c>~</c>. That holds on Windows x64. Elsewhere <c>MathF.Sin</c>, <c>Cos</c>, <c>Atan2</c> and the like come
/// from another C library (glibc, Apple's libm) and ARM64 has other vector instructions, so results differ in the last
/// bit, and where cancellation magnifies that, in the last printed digits (measured 2026-12-03 on Fedora x64 and
/// macOS ARM64: at most 2.4e-5 relative, in the ten-collision cascade of <c>CollideLoopTests</c> S13). Such
/// differences are documented, not chased (docs/blitz-differences.md, "Numbers"): off the reference platform every
/// recorded number is compared with the tolerance its test already gives to a <c>~</c> value, so a wrong value still
/// fails there.</remarks>
internal static class ReferenceMaths
{
    public static bool Exact { get; } = OperatingSystem.IsWindows() && RuntimeInformation.ProcessArchitecture == Architecture.X64;
}
