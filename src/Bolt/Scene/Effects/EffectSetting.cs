namespace Bolt.Scene;

/// <summary>The checks the setters of the engine's own camera effects share.</summary>
internal static class EffectSetting
{
    /// <summary>The largest radius of a blur, in pixels of a 480-pixel-high picture.</summary>
    public const float MaxRadius = 64;

    /// <summary><paramref name="value"/> when it is a finite number of 0 or more.</summary>
    /// <exception cref="ArgumentOutOfRangeException">NaN, negative or infinite.</exception>
    public static float NotNegative(float value, string name) =>
        float.IsFinite(value) && value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(name, value, "The value must be a finite number of 0 or more.");

    /// <summary><paramref name="value"/> when it is a finite number more than 0.</summary>
    /// <exception cref="ArgumentOutOfRangeException">NaN, 0, negative or infinite.</exception>
    public static float Positive(float value, string name) =>
        float.IsFinite(value) && value > 0
            ? value
            : throw new ArgumentOutOfRangeException(name, value, "The value must be a finite number more than 0.");

    /// <summary><paramref name="value"/> when it is a finite number (of either sign).</summary>
    /// <exception cref="ArgumentOutOfRangeException">NaN or infinite.</exception>
    public static float Finite(float value, string name) =>
        float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(name, value, "The value must be a finite number.");

    /// <summary><paramref name="value"/> clamped to 0..1 (positive infinity gives 1).</summary>
    /// <exception cref="ArgumentOutOfRangeException">NaN or negative.</exception>
    public static float Fraction(float value, string name) =>
        value >= 0   // false for NaN
            ? Math.Min(value, 1)
            : throw new ArgumentOutOfRangeException(name, value, "The value must be 0 or more.");

    /// <summary><paramref name="value"/> clamped to 0..<see cref="MaxRadius"/> (positive infinity gives the largest).</summary>
    /// <exception cref="ArgumentOutOfRangeException">NaN or negative.</exception>
    public static float Radius(float value, string name) =>
        value >= 0   // false for NaN
            ? Math.Min(value, MaxRadius)
            : throw new ArgumentOutOfRangeException(name, value, "The radius must be 0 or more.");
}
