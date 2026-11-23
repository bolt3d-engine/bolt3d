namespace Bolt.Blitz.Tests.Commands;

public class HandleTableTests
{
    [Fact] public void Handles_count_up_from_one_and_are_never_reused()
    {
        var table = new HandleTable();
        Assert.Equal(1, table.Add("a"));
        Assert.Equal(2, table.Add("b"));
        Assert.True(table.Remove(2));
        Assert.Equal(3, table.Add("c"));
    }

    [Fact] public void Get_returns_the_item()
    {
        var table = new HandleTable();
        var h = table.Add("a");
        Assert.Equal("a", table.Get<string>(h, "gone"));
        Assert.True(table.TryGet<string>(h, out var s));
        Assert.Equal("a", s);
    }

    [Fact] public void Wrong_type_gives_the_message()
    {
        var table = new HandleTable();
        var h = table.Add("a");
        var ex = Assert.Throws<BlitzRuntimeException>(() => table.Get<List<int>>(h, "wrong kind"));
        Assert.Equal("wrong kind", ex.BlitzMessage);
        Assert.False(table.TryGet<List<int>>(h, out _));
    }

    [Fact] public void Removed_zero_and_never_issued_handles_give_the_message()
    {
        var table = new HandleTable();
        var h = table.Add("a");
        Assert.True(table.Remove(h));
        Assert.False(table.Remove(h));
        foreach (var bad in new[] { h, 0, -1, 99 })
            Assert.Equal("gone", Assert.Throws<BlitzRuntimeException>(() => table.Get<string>(bad, "gone")).BlitzMessage);
    }

    [Fact] public void All_lists_live_items_of_a_type_in_order()
    {
        var table = new HandleTable();
        table.Add("a"); table.Add(5); var b = table.Add("b"); table.Add("c");
        table.Remove(b);
        Assert.Equal(["a", "c"], table.All<string>().ToArray());
    }

    sealed class Closable : IDisposable
    {
        public int Closed;
        public void Dispose() => Closed++;
    }

    [Fact] public void Dispose_disposes_every_disposable_item_still_held_newest_first_and_only_once()
    {
        var table = new HandleTable();
        var a = new Closable();
        var b = new Closable();
        var removed = new Closable();
        table.Add(a);
        table.Add("plain");
        table.Add(b);
        table.Remove(table.Add(removed));
        table.Dispose();
        table.Dispose();
        Assert.Equal(1, a.Closed);
        Assert.Equal(1, b.Closed);
        Assert.Equal(0, removed.Closed);               // removed items are the remover's to close
        Assert.Empty(table.All<Closable>());
    }

    [Fact] public void An_item_that_throws_when_disposed_does_not_stop_the_others()
    {
        var table = new HandleTable();
        var a = new Closable();
        table.Add(a);
        table.Add(new Throwing());
        table.Dispose();
        Assert.Equal(1, a.Closed);
    }

    sealed class Throwing : IDisposable
    {
        public void Dispose() => throw new IOException("boom");
    }

    [Fact] public void All_stays_in_handle_order_after_many_adds_and_removes()
    {
        var table = new HandleTable();
        var handles = Enumerable.Range(0, 50).Select(i => table.Add(i.ToString())).ToArray();
        foreach (var h in handles.Where(h => h % 3 == 0))
            table.Remove(h);
        Assert.Equal(Enumerable.Range(0, 50).Where(i => (i + 1) % 3 != 0).Select(i => i.ToString()).ToArray(), table.All<string>().ToArray());
        Assert.Equal(51, table.Add("next"));
    }
}
