namespace Bolt.Blitz.Tests.Runtime;

public class CommandRegistryTests
{
    public static class Good
    {
        [BlitzCommand] public static void Nothing() { }
        [BlitzCommand("Renamed")] public static int Original(int a, float b, string c) => a;
        [BlitzCommand] public static float WithDefaults(BlitzRuntime runtime, int a = 0, float b = 1.5f, string c = "") => b;
        [BlitzCommand] public static string Text(string s) => s;
        public static void NotACommand() { }
    }

    public static class BadDouble { [BlitzCommand] public static double Oops() => 0; }
    public static class BadParameter { [BlitzCommand] public static void Oops(double x) { } }
    public class BadInstance { [BlitzCommand] public void Oops() { } }
    public static class BadRuntimePosition { [BlitzCommand] public static void Oops(int a, BlitzRuntime r) { } }
    public static class DuplicateA { [BlitzCommand] public static void Same() { } }
    public static class DuplicateB { [BlitzCommand("same")] public static void Other() { } }

    static BoundCommand Get(CommandRegistry r, string name)
    {
        Assert.True(r.TryGet(name, out var c), name);
        return c;
    }

    [Fact] public void Maps_void_to_int_and_uses_the_method_name()
    {
        var c = Get(new CommandRegistry([typeof(Good)]), "nothing");
        Assert.Equal("Nothing", c.Signature.Name);
        Assert.Equal(TypeTag.Int, c.Signature.ReturnTag);
        Assert.Empty(c.Signature.Parameters);
        Assert.False(c.TakesRuntime);
    }

    [Fact] public void Uses_the_attribute_name_and_maps_parameter_types()
    {
        var r = new CommandRegistry([typeof(Good)]);
        Assert.False(r.TryGet("Original", out _));
        var c = Get(r, "RENAMED");
        Assert.Equal(TypeTag.Int, c.Signature.ReturnTag);
        Assert.Equal(new[]
        {
            new CommandParameter("a", TypeTag.Int, null),
            new CommandParameter("b", TypeTag.Float, null),
            new CommandParameter("c", TypeTag.String, null),
        }, c.Signature.Parameters);
        Assert.Equal("Original", c.Method.Name);
    }

    [Fact] public void Maps_defaults_and_the_runtime_parameter()
    {
        var c = Get(new CommandRegistry([typeof(Good)]), "WithDefaults");
        Assert.True(c.TakesRuntime);
        Assert.Equal(TypeTag.Float, c.Signature.ReturnTag);
        Assert.Equal(new[]
        {
            new CommandParameter("a", TypeTag.Int, "0"),
            new CommandParameter("b", TypeTag.Float, "1.5"),
            new CommandParameter("c", TypeTag.String, "\"\""),
        }, c.Signature.Parameters);
        Assert.Equal(TypeTag.String, Get(new CommandRegistry([typeof(Good)]), "text").Signature.ReturnTag);
    }

    [Fact] public void Only_attributed_methods_are_commands()
    {
        var r = new CommandRegistry([typeof(Good)]);
        Assert.False(r.TryGet("NotACommand", out _));
        Assert.Equal(4, r.All.Count());
    }

    [Theory]
    [InlineData(typeof(BadDouble), "Oops")]
    [InlineData(typeof(BadParameter), "Oops")]
    [InlineData(typeof(BadInstance), "Oops")]
    [InlineData(typeof(BadRuntimePosition), "Oops")]
    public void Rejects_bad_signatures_naming_the_method(Type type, string method)
    {
        var e = Assert.Throws<ArgumentException>(() => new CommandRegistry([type]));
        Assert.Contains(type.Name + "." + method, e.Message);
    }

    [Fact] public void Rejects_duplicate_names_ignoring_case()
    {
        var e = Assert.Throws<ArgumentException>(() => new CommandRegistry([typeof(DuplicateA), typeof(DuplicateB)]));
        Assert.Contains("Same", e.Message);
        Assert.Contains("Other", e.Message);
    }

    [Fact] public void Built_in_classes_include_the_console_commands()
    {
        Assert.Contains(typeof(ConsoleCommands), CommandRegistry.BuiltInClasses);
        var r = new CommandRegistry(CommandRegistry.BuiltInClasses);
        Assert.True(r.TryGet("print", out var print));
        Assert.True(print.TakesRuntime);
        Assert.Equal("\"\"", print.Signature.Parameters[0].DefaultText);
        Assert.True(r.TryGet("Input", out var input));
        Assert.Equal(TypeTag.String, input.Signature.ReturnTag);
    }
}
