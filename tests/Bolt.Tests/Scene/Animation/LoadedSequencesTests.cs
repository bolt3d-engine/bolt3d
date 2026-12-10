using Bolt.Scene;
using Bolt.Scene.Animation;
using Bolt.Scene.Geom;
using Bolt.Scene.Loading;

namespace Bolt.Tests.Scene.Animation;

/// <summary>
/// A loaded animation with more than one sequence (as a glTF file's several animations): the animator built from it
/// holds sequence 0 and then each further sequence in order, and plays, extracts from and measures them as any other.
/// </summary>
public sealed class LoadedSequencesTests : IDisposable
{
    readonly World _world = new();

    public void Dispose() => _world.Dispose();

    (Entity E1, Entity E2, LoadedAnimation Animation) TwoSequences()
    {
        var e1 = _world.CreatePivot();
        var e2 = _world.CreatePivot();
        var moves = new LoadedNodeKeys.Builder();
        moves.SetPosition(0, new BVector(0, 0, 0));
        moves.SetPosition(10, new BVector(10, 0, 0));
        var turns = new LoadedNodeKeys.Builder();
        turns.SetRotation(0, BQuat.FromYaw(1));
        var more = new LoadedSequence(20, [new LoadedNodeKeys(e1), turns.Build(e2)]);
        var animation = new LoadedAnimation(10, [moves.Build(e1), new LoadedNodeKeys(e2)], [more]);
        return (e1, e2, animation);
    }

    [Fact]
    public void Animator_MoreSequences_AddedAfterSequenceZero()
    {
        var (_, _, animation) = TwoSequences();
        var animator = new Animator(animation);
        Assert.Equal(2, animator.SequenceCount);
        Assert.Single(animation.MoreSequences);
    }

    [Fact]
    public void SetAnimTime_SequenceZero_PosesItsKeys()
    {
        var (e1, _, animation) = TwoSequences();
        var animator = new Animator(animation);
        animator.SetAnimTime(5, 0);
        Assert.Equal(5f, e1.LocalPosition.X, 4);
    }

    [Fact]
    public void Animate_SequenceOne_HasItsLength()
    {
        var (_, _, animation) = TwoSequences();
        var animator = new Animator(animation);
        animator.Animate(1, 1, 1, 0);
        Assert.Equal(20, animator.AnimLen);
    }

    [Fact]
    public void ExtractSeq_FromSequenceOne_AddsSequenceTwo()
    {
        var (_, _, animation) = TwoSequences();
        var animator = new Animator(animation);
        Assert.True(animator.ExtractSeq(0, 5, 1));
        Assert.Equal(3, animator.SequenceCount);
        animator.Animate(1, 1, 2, 0);
        Assert.Equal(5, animator.AnimLen);
    }

    [Fact]
    public void Animator_SequenceWithOtherNodeCount_Throws()
    {
        var e1 = _world.CreatePivot();
        var e2 = _world.CreatePivot();
        var more = new LoadedSequence(20, [new LoadedNodeKeys(e1)]);
        var animation = new LoadedAnimation(10, [new LoadedNodeKeys(e1), new LoadedNodeKeys(e2)], [more]);
        Assert.Throws<ArgumentException>(() => new Animator(animation));
    }

    [Fact]
    public void Animator_SequenceWithOtherNodes_Throws()
    {
        var e1 = _world.CreatePivot();
        var e2 = _world.CreatePivot();
        var e3 = _world.CreatePivot();
        // as many nodes as the first, but the second slot names another entity
        var more = new LoadedSequence(20, [new LoadedNodeKeys(e1), new LoadedNodeKeys(e3)]);
        var animation = new LoadedAnimation(10, [new LoadedNodeKeys(e1), new LoadedNodeKeys(e2)], [more]);
        Assert.Throws<ArgumentException>(() => new Animator(animation));
    }

    [Fact]
    public void SetAnimTime_SequenceOne_MovesItsEntity()
    {
        var (e1, e2, animation) = TwoSequences();
        var animator = new Animator(animation);
        e1.SetPosition(7, 0, 0);
        animator.SetAnimTime(5, 1);
        // sequence 1 turns e2 only; e1 has no keys there and stays where it was put
        Assert.Equal(BQuat.FromYaw(1).W, e2.LocalRotation.W, 5);
        Assert.Equal(BQuat.FromYaw(1).V.Y, e2.LocalRotation.V.Y, 5);
        Assert.Equal(7f, e1.LocalPosition.X, 5);
    }

    [Fact]
    public void LoadedAnimation_WithoutMore_HasNoMoreSequences()
    {
        var e1 = _world.CreatePivot();
        var animation = new LoadedAnimation(10, [new LoadedNodeKeys(e1)]);
        Assert.Empty(animation.MoreSequences);
        Assert.Equal(1, new Animator(animation).SequenceCount);
    }
}
