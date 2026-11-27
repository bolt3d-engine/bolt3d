using System.Numerics;
using Bolt.Scene;
using Bolt.Scene.Collision;

namespace Bolt.Tests.Scene;

/// <summary>
/// <see cref="World.Update"/> as blitz3d/world.cpp <c>World::update</c>: the enabled entities (not hidden, own or
/// ancestor) in tree order, and for each in turn its begin-update step, the world's collide step, its end-update
/// step, then its velocity (object.cpp <c>endUpdate</c>: world distance moved since the last update or reset,
/// divided by the elapsed time, with no guard against 0). The reset points are those of bbblitz3d.cpp: creation and
/// copy (<c>insert</c>), <c>ShowEntity</c> and a non-global <c>EntityParent</c>.
/// </summary>
public class UpdateOrderTests
{
    /// <summary>An entity kind that writes its update steps into a shared log.</summary>
    sealed class Probe : Entity
    {
        readonly List<string> _log;

        public Probe(World world, List<string> log, string name, Entity? parent) : base(world)
        {
            _log = log;
            Name = name;
            AttachTo(parent);
        }

        Probe(Probe source) : base(source) => _log = source._log;

        private protected override Entity Clone() => new Probe(this);

        private protected override void BeginUpdate(float elapsed) => _log.Add($"begin {Name} {elapsed}");

        private protected override void EndUpdate(float elapsed) => _log.Add($"end {Name} {elapsed}");
    }

    /// <summary>A collider that writes what the world asks of it into the same log.</summary>
    sealed class RecordingCollider(List<string> log) : ICollider
    {
        public void Begin(IReadOnlyList<Entity> enabled) =>
            log.Add("start " + string.Join(",", enabled.Select(e => e.Name)));

        public void Collide(Entity entity, float elapsed) => log.Add($"collide {entity.Name} {elapsed}");

        public void End() => log.Add("finish");
    }

    [Fact]
    public void Each_enabled_entity_in_tree_order_begins_collides_and_ends_before_the_next()
    {
        var w = new World();
        var log = new List<string>();
        w.Collider = new RecordingCollider(log);

        // a            (root, first created)
        //   b
        //     c
        //   hidden     (hidden: it and its child are skipped)
        //     d
        //   p          (a pivot: not a probe, but still collided)
        // e            (second root)
        var a = new Probe(w, log, "a", null);
        var b = new Probe(w, log, "b", a);
        _ = new Probe(w, log, "c", b);
        var hidden = new Probe(w, log, "hidden", a);
        _ = new Probe(w, log, "d", hidden);
        w.CreatePivot(a).Name = "p";
        _ = new Probe(w, log, "e", null);
        hidden.Hidden = true;

        w.Update(2);

        Assert.Equal(
        [
            "start a,b,c,p,e",
            "begin a 2", "collide a 2", "end a 2",
            "begin b 2", "collide b 2", "end b 2",
            "begin c 2", "collide c 2", "end c 2",
            "collide p 2",
            "begin e 2", "collide e 2", "end e 2",
            "finish",
        ], log);
    }

    [Fact]
    public void Update_takes_one_frame_by_default_and_moves_nothing_without_collisions()
    {
        var w = new World();
        var log = new List<string>();
        var a = new Probe(w, log, "a", null);
        a.SetPosition(1, 2, 3);

        w.Update();

        Assert.Equal(["begin a 1", "end a 1"], log);
        Assert.Equal(new Vector3(1, 2, 3), a.GetPosition());
    }

    [Fact]
    public void Velocity_is_the_world_distance_moved_divided_by_elapsed()
    {
        var w = new World();
        var parent = w.CreatePivot();
        parent.SetScale(2, 2, 2);
        var e = w.CreatePivot(parent);
        Assert.Equal(Vector3.Zero, e.Velocity);

        e.SetPosition(1.5f, 0, 0);                           // 3 in world space
        w.Update(1);
        Assert.Equal(new Vector3(3, 0, 0), e.Velocity);

        e.Move(0, 2, 0);                                     // 4 in world space
        w.Update(2);
        Assert.Equal(new Vector3(0, 2, 0), e.Velocity);

        w.Update(2);                                         // not moved
        Assert.Equal(Vector3.Zero, e.Velocity);

        e.Move(0, 0, 1);                                     // 2 in world space, elapsed 0: 2/0
        w.Update(0);
        Assert.Equal(float.PositiveInfinity, e.Velocity.Z);
        Assert.True(float.IsNaN(e.Velocity.X) && float.IsNaN(e.Velocity.Y));   // 0/0

        w.Update(0);                                         // not moved, elapsed 0: 0/0 on every axis
        Assert.True(float.IsNaN(e.Velocity.X) && float.IsNaN(e.Velocity.Y) && float.IsNaN(e.Velocity.Z));
    }

    [Fact]
    public void A_new_entity_starts_from_where_it_was_created()
    {
        var w = new World();
        var parent = w.CreatePivot();
        parent.SetPosition(10, 0, 0);
        var e = w.CreatePivot(parent);                       // created at world x 10: no velocity from the parent's offset
        e.SetPosition(1, 0, 0);
        w.Update(1);
        Assert.Equal(new Vector3(1, 0, 0), e.Velocity);
    }

    [Fact]
    public void A_hidden_entity_keeps_its_velocity_and_showing_it_resets_it()
    {
        var w = new World();
        var e = w.CreatePivot();
        e.SetPosition(1, 0, 0);
        w.Update(1);
        Assert.Equal(new Vector3(1, 0, 0), e.Velocity);

        e.Hidden = true;                                     // HideEntity: not updated
        e.SetPosition(5, 0, 0);
        w.Update(1);
        Assert.Equal(new Vector3(1, 0, 0), e.Velocity);

        e.Hidden = false;                                    // ShowEntity resets: no jump from 1 to 5
        Assert.Equal(Vector3.Zero, e.Velocity);
        w.Update(1);
        Assert.Equal(Vector3.Zero, e.Velocity);
    }

    [Fact]
    public void Reparenting_keeping_the_local_transform_resets_and_keeping_the_global_one_does_not()
    {
        var w = new World();
        var other = w.CreatePivot();
        other.SetPosition(0, 10, 0);
        var e = w.CreatePivot();
        e.SetPosition(1, 0, 0);

        e.SetParent(other, keepGlobal: true);                // EntityParent e,other,1: no reset
        w.Update(1);
        Assert.Equal(new Vector3(1, 0, 0), e.Velocity);

        e.SetParent(null, keepGlobal: false);                // EntityParent e,0,0: reset, then jumps from y 10 to 0
        w.Update(1);
        Assert.Equal(Vector3.Zero, e.Velocity);
    }

    [Fact]
    public void A_copy_starts_from_where_it_was_copied_to()
    {
        var w = new World();
        var e = w.CreatePivot();
        e.SetPosition(1, 0, 0);
        w.Update(1);
        var target = w.CreatePivot();
        target.SetPosition(0, 0, 7);

        var copy = e.Copy(target);                           // CopyEntity e,target: at world (1,0,7), reset there
        Assert.Equal(Vector3.Zero, copy.Velocity);
        w.Update(1);
        Assert.Equal(Vector3.Zero, copy.Velocity);
    }

    /// <summary>An entity kind whose update hooks run a test action and log themselves.</summary>
    sealed class Hook : Entity
    {
        readonly List<string> _log;
        public Action? OnBegin;

        public Hook(World world, List<string> log, string name) : base(world)
        {
            _log = log;
            Name = name;
        }

        private protected override Entity Clone() => new Hook(World, _log, Name);

        internal override void ClearCollisions() => _log.Add($"clear {Name}");

        private protected override void BeginUpdate(float elapsed)
        {
            _log.Add($"begin {Name}");
            OnBegin?.Invoke();
        }

        private protected override void EndUpdate(float elapsed) => _log.Add($"end {Name}");
    }

    [Fact]
    public void Clearing_collisions_is_the_first_step_of_each_entitys_own_turn()
    {
        var w = new World();
        var log = new List<string>();
        var a = new Hook(w, log, "a"); a.AttachTo(null);
        var b = new Hook(w, log, "b"); b.AttachTo(null);

        w.Update(1);

        Assert.Equal(["clear a", "begin a", "end a", "clear b", "begin b", "end b"], log);
    }

    [Fact]
    public void An_entity_freed_during_the_update_gets_no_later_hooks()
    {
        var w = new World();
        var log = new List<string>();
        var a = new Hook(w, log, "a"); a.AttachTo(null);
        var b = new Hook(w, log, "b"); b.AttachTo(null);
        var c = new Hook(w, log, "c"); c.AttachTo(null);
        a.OnBegin = b.Free;

        w.Update(1);

        Assert.True(b.IsFreed);
        Assert.Equal(["clear a", "begin a", "end a", "clear c", "begin c", "end c"], log);
    }

    [Fact]
    public void An_entity_created_during_the_update_is_not_updated_in_that_walk()
    {
        var w = new World();
        var log = new List<string>();
        var a = new Hook(w, log, "a"); a.AttachTo(null);
        Hook? created = null;
        a.OnBegin = () => { created = new Hook(w, log, "new"); created.AttachTo(null); };

        w.Update(1);
        Assert.Equal(["clear a", "begin a", "end a"], log);

        a.OnBegin = null;
        log.Clear();
        w.Update(1);
        Assert.Equal(["clear a", "begin a", "end a", "clear new", "begin new", "end new"], log);
        Assert.NotNull(created);
    }

    [Fact]
    public void Updating_the_world_from_a_hook_throws_and_the_world_stays_usable()
    {
        var w = new World();
        var log = new List<string>();
        var a = new Hook(w, log, "a"); a.AttachTo(null);
        a.OnBegin = () => w.Update(1);

        Assert.Throws<InvalidOperationException>(() => w.Update(1));

        a.OnBegin = null;
        log.Clear();
        w.Update(1);
        Assert.Equal(["clear a", "begin a", "end a"], log);
    }

    [Fact]
    public void A_tree_built_detached_and_attached_later_has_no_velocity_anywhere()
    {
        var w = new World();
        var log = new List<string>();
        var root = new Hook(w, log, "root");                 // built the way a loader or Copy builds: not yet attached
        var child = new Hook(w, log, "child");
        child.AttachTo(root);
        var grandchild = new Hook(w, log, "grandchild");
        grandchild.AttachTo(child);
        root.SetPosition(5, 0, 0);
        child.SetPosition(0, 3, 0);
        grandchild.SetPosition(0, 0, 2);

        root.AttachTo(null);
        w.Update(1);

        Assert.Equal(Vector3.Zero, root.Velocity);
        Assert.Equal(Vector3.Zero, child.Velocity);
        Assert.Equal(Vector3.Zero, grandchild.Velocity);
    }

    [Fact]
    public void Velocity_of_a_freed_entity_throws()
    {
        var w = new World();
        var e = w.CreatePivot();
        e.Free();
        Assert.Throws<ObjectDisposedException>(() => e.Velocity);
    }

    [Fact]
    public void The_world_collider_by_default_moves_nothing()
    {
        var w = new World();
        Assert.IsType<CollideLoop>(w.Collider);
        var m = w.CreateCube();
        m.SetPosition(0, 0, 5);
        w.Update(1);
        Assert.Equal(new Vector3(0, 0, 5), m.GetPosition(global: true));
    }
}
