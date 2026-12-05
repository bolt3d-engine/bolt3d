namespace Bolt.Physics;

/// <summary>
/// Solver and contact settings that follow the world's gravity and its smallest dynamic body, so a world in
/// centimetres or in kilometres behaves like one in metres. <see cref="For"/> computes them.
/// </summary>
/// <param name="MaxRecoveryVelocity">Fastest speed at which penetration is pushed apart.</param>
/// <param name="SleepThreshold">Speed below which a body may fall asleep.</param>
/// <param name="BounceThreshold">Impact speed below which a contact does not bounce.</param>
/// <param name="Substeps">Solver substeps per fixed step.</param>
/// <param name="ContactHz">Contact spring frequency.</param>
internal readonly record struct PhysicsSettings(
    float MaxRecoveryVelocity, float SleepThreshold, float BounceThreshold, int Substeps, float ContactHz)
{
    /// <summary>The settings for a gravity of length <paramref name="gravityLength"/> and a smallest dynamic body of
    /// size <paramref name="smallestDynamicSize"/> (0 or less when there is none).</summary>
    internal static PhysicsSettings For(float gravityLength, float smallestDynamicSize)
    {
        var k = Math.Max(gravityLength, 9.81f) / 9.81f;
        var r = smallestDynamicSize > 0 ? gravityLength / smallestDynamicSize : 0f;
        var (substeps, hz) = r >= 500 ? (8, 240f) : r >= 50 ? (4, 120f) : (1, 30f);
        return new PhysicsSettings(2 * k, 0.01f * k * k, k, substeps, hz);
    }
}
