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

    public class Third { }

    [Fact] public void State_keeps_one_instance_for_each_of_three_types_and_Handles_is_the_HandleTable_state()
    {
        var r = Make();
        var a = r.State<Counter>();
        var b = r.State<Other>();
        var c = r.State<Third>();
        Assert.Same(a, r.State<Counter>());
        Assert.Same(b, r.State<Other>());
        Assert.Same(c, r.State<Third>());
        Assert.NotSame(a, Make().State<Counter>());
        Assert.Same(r.Handles, r.State<HandleTable>());
        Assert.NotSame(r.Handles, Make().Handles);
    }

    [Fact] public void State_is_safe_from_several_threads()
    {
        var r = Make();
        var seen = new Counter[16];
        Parallel.For(0, seen.Length, i => seen[i] = r.State<Counter>());
        Assert.All(seen, s => Assert.Same(seen[0], s));
    }

    public sealed class Tracked : IDisposable
    {
        public static List<string> Log = new();
        public int Disposed;
        public void Dispose() { Disposed++; Log.Add(GetType().Name); }
    }
    public sealed class First : IDisposable { public void Dispose() => Tracked.Log.Add("First"); }
    public sealed class Second : IDisposable { public void Dispose() => Tracked.Log.Add("Second"); }

    [Fact] public void Dispose_disposes_disposable_states_in_reverse_creation_order_once()
    {
        Tracked.Log = new();
        var r = Make();
        r.State<First>();
        r.State<Counter>();                 // not disposable: ignored
        r.State<Second>();
        r.Dispose();
        r.Dispose();                        // idempotent
        Assert.Equal(["Second", "First"], Tracked.Log);
    }

    public sealed class Older : IDisposable
    {
        public static List<string> Log = new();
        public void Dispose() => Log.Add("Older");
    }
    public sealed class Throwing : IDisposable
    {
        public void Dispose() { Older.Log.Add("Throwing"); throw new InvalidOperationException("first"); }
    }
    public sealed class ThrowingToo : IDisposable
    {
        public void Dispose() { Older.Log.Add("ThrowingToo"); throw new InvalidOperationException("second"); }
    }

    [Fact] public void Dispose_goes_on_to_the_older_states_when_one_throws_and_raises_the_first_exception_afterwards()
    {
        Older.Log = new();
        var r = Make();
        var item = new Tracked();
        r.Handles.Add(item);                // the handle table is the oldest state
        r.State<Older>();
        r.State<ThrowingToo>();
        r.State<Throwing>();                // newest: disposed first
        var thrown = Assert.Throws<InvalidOperationException>(r.Dispose);
        Assert.Equal("first", thrown.Message);
        Assert.Equal(["Throwing", "ThrowingToo", "Older"], Older.Log);
        Assert.Equal(1, item.Disposed);
        r.Dispose();                        // still idempotent
        Assert.Equal(["Throwing", "ThrowingToo", "Older"], Older.Log);
    }

    [Fact] public void Dispose_disposes_the_handles_the_run_still_holds()
    {
        var r = Make();
        var item = new Tracked();
        r.Handles.Add(item);
        r.Dispose();
        r.Dispose();
        Assert.Equal(1, item.Disposed);
    }
}
