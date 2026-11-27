using Bolt.Scene;

namespace Bolt.Tests.Scene;

/// <summary>
/// What freeing and copying leave behind when something goes wrong on the way (engine behaviour of our own; Blitz3D
/// has no such cases): <see cref="Entity.Free"/> called again from inside <see cref="World.EntityFreeing"/>, a copy
/// that fails half way, the records a freed entity held, and <see cref="World.ReleaseGraphics"/> when one entity's
/// release throws.
/// </summary>
public class EntityLifetimeTests
{
    /// <summary>An entity that logs its release, and can fail to be copied or to release its graphics.</summary>
    sealed class Probe : Entity
    {
        readonly List<string> _log;
        readonly string _name;

        public bool FailClone, FailReleaseGraphics;

        public Probe(World w, List<string> log, string name) : base(w)
        {
            _log = log;
            _name = name;
        }

        Probe(Probe source) : base(source)
        {
            _log = source._log;
            _name = source._name + "'";
        }

        private protected override Entity Clone() =>
            FailClone ? throw new InvalidOperationException("clone failed") : new Probe(this);

        private protected override void OnFreed() => _log.Add(_name);

        private protected override void ReleaseGraphics()
        {
            if (FailReleaseGraphics) throw new InvalidOperationException("release failed");
            _log.Add("graphics " + _name);
        }
    }

    // ---------------------------------------------------------------- Free from inside EntityFreeing

    [Fact]
    public void Freeing_the_parent_from_the_freeing_event_releases_each_entity_once()
    {
        var w = new World();
        var log = new List<string>();
        var parent = new Probe(w, log, "parent");
        parent.AttachTo(null);
        var child = new Probe(w, log, "child");
        child.AttachTo(parent);
        var mirror = w.CreateMirror(parent);
        var sprite = w.CreateSprite(child);
        var done = false;
        w.EntityFreeing += e =>
        {
            if (e != child || done) return;
            done = true;
            parent.Free();   // against the event's contract: frees the child again from inside its own Free
        };

        child.Free();

        Assert.Equal(["child", "parent"], log.Order());
        Assert.True(parent.IsFreed && child.IsFreed && mirror.IsFreed && sprite.IsFreed);
        Assert.Equal(0, w.MirrorCount);
        Assert.Equal(0, w.SpriteQuads.Sprites);
        Assert.Empty(w.Entities);
    }

    [Fact]
    public void Freeing_the_entity_itself_from_the_freeing_event_releases_it_once()
    {
        var w = new World();
        var keep = w.CreateMirror();
        var mirror = w.CreateMirror();
        var sprite = w.CreateSprite(mirror);
        w.CreateSprite();
        var done = false;
        w.EntityFreeing += e =>
        {
            if (e != mirror || done) return;
            done = true;
            mirror.Free();
        };

        mirror.Free();

        Assert.True(mirror.IsFreed && sprite.IsFreed);
        Assert.False(keep.IsFreed);
        Assert.Equal(1, w.MirrorCount);
        Assert.Equal(1, w.SpriteQuads.Sprites);
        Assert.Equal(2, w.Entities.Count);
    }

    // ---------------------------------------------------------------- a copy that fails half way

    [Fact]
    public void A_copy_that_fails_half_way_leaves_nothing_behind()
    {
        var w = new World();
        var log = new List<string>();
        var root = w.CreateMirror();
        var sprite = w.CreateSprite(root);
        var model = w.CreateModel(sprite);
        w.CreateListener(root);
        w.CreateMirror(root);
        new Probe(w, log, "bomb") { FailClone = true }.AttachTo(root);
        Assert.Throws<InvalidOperationException>(() => root.Copy());

        Assert.Equal(2, w.MirrorCount);
        Assert.Equal(1, w.SpriteQuads.Sprites);
        Assert.Single(w.Listeners);
        Assert.Equal(1, model.Mesh.References);
        Assert.Equal(6, w.Entities.Count);
        Assert.Empty(log);

        // the source is whole: with the failure gone it copies
        ((Probe)root.Children[^1]).FailClone = false;
        var copy = root.Copy();
        Assert.Equal(4, w.MirrorCount);
        Assert.Equal(2, w.SpriteQuads.Sprites);
        Assert.Equal(2, w.Listeners.Count);
        Assert.Equal(2, model.Mesh.References);
        copy.Free();
        Assert.Equal(2, w.MirrorCount);
        Assert.Equal(["bomb'"], log);
    }

    // ---------------------------------------------------------------- a freed entity's records

    [Fact]
    public void A_freed_entity_lets_go_of_its_collision_records()
    {
        var w = new World();
        w.Collisions(1, 2, 1, 1);
        var wall = w.CreatePivot();
        wall.CollisionType = 2;
        var ball = w.CreatePivot();
        ball.SetPosition(0, 5, 0);
        ball.CollisionType = 1;
        ball.SetPosition(0, 0.5f, 0);
        w.Update();
        var ofBall = ball.Collisions;
        var ofWall = wall.Collisions;
        Assert.Same(wall, Assert.Single(ofBall).Entity);
        Assert.Same(ball, Assert.Single(ofWall).Entity);

        ball.Free();

        Assert.Empty(ofBall);                               // the freed entity no longer holds the wall
        Assert.Same(ball, Assert.Single(ofWall).Entity);    // the other entity's record stays, as documented
        Assert.Null(wall.Collided(1));
    }

    // ---------------------------------------------------------------- ReleaseGraphics

    [Fact]
    public void ReleaseGraphics_reaches_every_entity_even_when_one_throws()
    {
        var w = new World();
        var log = new List<string>();
        new Probe(w, log, "a").AttachTo(null);
        new Probe(w, log, "b") { FailReleaseGraphics = true }.AttachTo(null);
        new Probe(w, log, "c").AttachTo(null);

        Assert.Throws<InvalidOperationException>(w.ReleaseGraphics);

        Assert.Equal(["graphics a", "graphics c"], log);
    }
}
