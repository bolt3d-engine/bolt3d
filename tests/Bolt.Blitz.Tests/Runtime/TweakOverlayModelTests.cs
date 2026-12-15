namespace Bolt.Blitz.Tests.Runtime;

/// <summary>What the tweaks overlay shows and does, apart from drawing: groups from the names, one step of Left or Right,
/// the mark of a changed value, the value's text.</summary>
public sealed class TweakOverlayModelTests : IDisposable
{
    readonly string dir = Directory.CreateTempSubdirectory("bolt-overlay-").FullName;
    readonly TweakTable table = new();

    public TweakOverlayModelTests() => table.BeginRun(dir);

    public void Dispose() => Directory.Delete(dir, true);

    TweakEntry Add(string name, float value = 1, float low = 0, float high = 2, TweakKind kind = TweakKind.Float)
    {
        table.Get(name, kind, value, low, high);
        return table.Entries.Single(e => e.Name == name);
    }

    [Fact] public void Groups_follow_the_first_use()
    {
        Add("jump");
        Add("player/speed");
        Add("enemy/turn");
        Add("Player/jump2");
        var groups = TweakOverlayModel.Groups(table.Entries);
        Assert.Equal(["", "PLAYER", "ENEMY"], groups.Select(g => g.Heading));
        Assert.Equal(["jump"], groups[0].Entries.Select(e => e.Name));
        Assert.Equal(["player/speed", "Player/jump2"], groups[1].Entries.Select(e => e.Name));
        Assert.Equal(["enemy/turn"], groups[2].Entries.Select(e => e.Name));
    }

    [Fact] public void Names_without_a_slash_come_first_even_when_asked_for_later()
    {
        Add("player/speed");
        Add("jump");
        Assert.Equal(["", "PLAYER"], TweakOverlayModel.Groups(table.Entries).Select(g => g.Heading));
    }

    [Fact] public void Nested_names_group_by_the_last_slash()
    {
        Add("a/b/c");
        Assert.Equal("A/B", Assert.Single(TweakOverlayModel.Groups(table.Entries)).Heading);
        Assert.Equal("c", TweakOverlayModel.ShortName("a/b/c"));
        Assert.Equal("jump", TweakOverlayModel.ShortName("jump"));
    }

    [Fact] public void An_int_steps_by_at_least_one()
    {
        var e = Add("lives", 2, 0, 3, TweakKind.Int);
        Assert.Equal(3, TweakOverlayModel.Step(e, +1));
        table.Set(e.Name, 3);
        Assert.Equal(3, TweakOverlayModel.Step(e, +1));
        Assert.Equal(2, TweakOverlayModel.Step(e, -1));
    }

    [Fact] public void A_wide_int_steps_by_a_whole_twentieth()
    {
        var e = Add("hp", 50, 0, 100, TweakKind.Int);
        Assert.Equal(55, TweakOverlayModel.Step(e, +1));
    }

    [Fact] public void A_float_steps_by_a_twentieth()
    {
        var e = Add("gravity", 0.6f, 0.1f, 2.1f);
        Assert.Equal(0.5f, TweakOverlayModel.Step(e, -1), 1e-5f);
    }

    [Fact] public void A_step_starts_from_the_clamped_value()
    {
        table.Overrides["speed"] = "9";
        table.BeginRun(dir);
        var e = Add("speed", 1, 0, 2);
        Assert.Equal(9, e.Value);
        Assert.Equal(1.9f, TweakOverlayModel.Step(e, -1), 1e-5f);
    }

    [Fact] public void A_switch_flips()
    {
        var e = Add("fog", 1, 0, 1, TweakKind.Switch);
        Assert.Equal(0, TweakOverlayModel.Step(e, +1));
        table.Set(e.Name, 0);
        Assert.Equal(1, TweakOverlayModel.Step(e, -1));
    }

    [Fact] public void Reset_gives_the_default_even_out_of_range()
    {
        table.Overrides["speed"] = "9";
        table.BeginRun(dir);
        var e = Add("speed", 1, 0, 2);
        Assert.True(TweakOverlayModel.IsChanged(e));
        table.Set(e.Name, e.Default);
        Assert.Equal(1, e.Value);
        Assert.False(TweakOverlayModel.IsChanged(e));
    }

    [Fact] public void Value_text()
    {
        Assert.Equal("0.5", TweakOverlayModel.ValueText(Add("a", 0.5f)));
        Assert.Equal("12", TweakOverlayModel.ValueText(Add("b", 12, 0, 20, TweakKind.Int)));
        Assert.Equal("on", TweakOverlayModel.ValueText(Add("c", 1, 0, 1, TweakKind.Switch)));
        Assert.Equal("off", TweakOverlayModel.ValueText(Add("d", 0, 0, 1, TweakKind.Switch)));
        Assert.Equal("0.123", TweakOverlayModel.ValueText(Add("e", 0.123456f)));
        Assert.Equal("-2", TweakOverlayModel.ValueText(Add("f", -2, -5, 5)));
    }
}
