using SilkButtonName = Silk.NET.Input.ButtonName;
using SilkKey = Silk.NET.Input.Key;
using SilkMouseButton = Silk.NET.Input.MouseButton;

namespace Bolt.Tests.Input;

// Bolt's input enums must keep Silk.NET's numeric values so the platform layer can cast.
public class SilkEnumParityTests
{
    [Fact] public void Key_matches_silk() => AssertSame<Key, SilkKey>();
    [Fact] public void MouseButton_matches_silk() => AssertSame<MouseButton, SilkMouseButton>();
    [Fact] public void GamepadButton_matches_silk_ButtonName() => AssertSame<GamepadButton, SilkButtonName>();

    private static void AssertSame<TBolt, TSilk>() where TBolt : struct, Enum where TSilk : struct, Enum
    {
        var bolt = Table<TBolt>();
        var silk = Table<TSilk>();
        foreach (var (name, value) in silk)
        {
            Assert.True(bolt.TryGetValue(name, out var v), $"{typeof(TBolt).Name} is missing member {name}");
            Assert.True(value == v, $"{typeof(TBolt).Name}.{name} = {v}, Silk has {value}");
        }
        Assert.Equal(silk.Count, bolt.Count);
    }

    private static Dictionary<string, long> Table<T>() where T : struct, Enum =>
        Enum.GetNames<T>().ToDictionary(n => n, n => Convert.ToInt64(Enum.Parse<T>(n)));
}
