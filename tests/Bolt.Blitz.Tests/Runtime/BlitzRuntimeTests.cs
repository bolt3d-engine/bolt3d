namespace Bolt.Blitz.Tests.Runtime;

public class BlitzRuntimeTests
{
    public class Counter { public int N; }
    public class Other { }

    static BlitzRuntime Make() => new(new TestHost(), new BlitzRunOptions());

    [Fact] public void Host_and_options_are_kept()
    {
        var h = new TestHost();
        var o = new BlitzRunOptions();
        var r = new BlitzRuntime(h, o);
        Assert.Same(h, r.Host);
        Assert.Same(o, r.Options);
    }

    [Fact] public void Options_have_the_documented_defaults()
    {
        var o = new BlitzRunOptions();
        Assert.True(o.Debug);
        Assert.Equal("", o.CommandLine);
        Assert.Empty(o.Commands);
        Assert.Null(o.Host);
        Assert.Equal(60, o.RefreshRate);
        Assert.Null(o.WorkingDirectory);
    }

    [Fact] public void State_returns_one_instance_per_type_per_runtime()
    {
        var r = Make();
        var a = r.State<Counter>();
        a.N = 5;
        Assert.Same(a, r.State<Counter>());
        Assert.NotSame(a, Make().State<Counter>());
        Assert.IsType<Other>(r.State<Other>());
    }

    [Fact] public void Current_throws_outside_Enter()
    {
        Assert.Throws<InvalidOperationException>(() => BlitzRuntime.Current);
    }

    [Fact] public void Enter_sets_Current_until_disposed()
    {
        var r = Make();
        using (BlitzRuntime.Enter(r))
            Assert.Same(r, BlitzRuntime.Current);
        Assert.Throws<InvalidOperationException>(() => BlitzRuntime.Current);
    }

    [Fact] public void Nested_Enter_throws_and_leaves_the_first_in_place()
    {
        var r = Make();
        using (BlitzRuntime.Enter(r))
        {
            Assert.Throws<InvalidOperationException>(() => BlitzRuntime.Enter(Make()));
            Assert.Same(r, BlitzRuntime.Current);
        }
        using (BlitzRuntime.Enter(Make())) { }
    }
}
