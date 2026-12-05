using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuUtilities.Memory;
using Bolt.Scene;
using Bolt.Scene.Geom;

namespace Bolt.Physics;

/// <summary>Moves poses between an entity and its body. Coordinates are Bolt's world coordinates, unchanged; the
/// rotation goes through <see cref="Entity.WorldMatrix"/> with the scale divided out. Before the steps of an update it
/// gives physics what the program did to the entity since the last one, found by comparing the entity's world matrix
/// with <see cref="EntityBody.Seen"/>: teleports, moved statics, rescales, hiding and showing.</summary>
internal static class BodySync
{
    /// <summary>The pose of a body whose shape is centred on <paramref name="centre"/> (entity space) of
    /// <paramref name="entity"/>, from the entity's world transform.</summary>
    internal static RigidPose PoseOf(Entity entity, Vector3 centre)
    {
        var m = entity.WorldMatrix;
        return new RigidPose(Vector3.Transform(centre, m), RotationOf(m, entity.GetScale(true)));
    }

    /// <summary>The rotation of the world matrix <paramref name="m"/> (rows are the world images of the X, Y and Z
    /// axes) of an entity of world scale <paramref name="scale"/>: each axis normalised, and turned round where its
    /// scale is negative so that the scale's reflection is not taken for a rotation. If a reflection is still left (a
    /// parent's negative scale under a rotation), the X axis is turned round as well. Identity when an axis has no
    /// length.</summary>
    internal static Quaternion RotationOf(Matrix4x4 m, Vector3 scale)
    {
        var x = Axis(new Vector3(m.M11, m.M12, m.M13), scale.X);
        var y = Axis(new Vector3(m.M21, m.M22, m.M23), scale.Y);
        var z = Axis(new Vector3(m.M31, m.M32, m.M33), scale.Z);
        if (x is not { } i || y is not { } j || z is not { } k) return Quaternion.Identity;
        if (Vector3.Dot(Vector3.Cross(i, j), k) < 0) i = -i;
        var rotation = new Matrix4x4(
            i.X, i.Y, i.Z, 0,
            j.X, j.Y, j.Z, 0,
            k.X, k.Y, k.Z, 0,
            0, 0, 0, 1);
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(rotation));
    }

    static Vector3? Axis(Vector3 row, float scale)
    {
        var length = row.Length();
        if (!(length > 0) || !float.IsFinite(length)) return null;
        return scale < 0 ? -row / length : row / length;
    }

    /// <summary>Places <paramref name="entity"/> so that its shape, centred on <paramref name="centre"/>, is at
    /// <paramref name="pose"/>: the world rotation becomes the pose's, the scale is kept.</summary>
    internal static void MoveEntity(Entity entity, in RigidPose pose, Vector3 centre)
    {
        var origin = pose.Position - Vector3.Transform(centre * entity.GetScale(true), pose.Orientation);
        var rotation = BQuat.FromNumerics(pose.Orientation);
        entity.SetLocalRotation(entity.Parent is { } parent ? -parent.WorldRotation * rotation : rotation);
        entity.SetPosition(origin.X, origin.Y, origin.Z, global: true);
    }

    /// <summary>A static moved faster than this, in units per second, is put at its new place without pushing: a
    /// reposition, not a move (Bepu cannot sweep a body that far in one step).</summary>
    internal const float MaxSweepSpeed = 100000;

    /// <summary>Whether a body centred on <paramref name="centre"/> (entity space) can be placed from the world
    /// matrix <paramref name="m"/>: every element of it is finite, and so is the body's centre in the world. A body
    /// whose entity cannot be placed is kept out of the simulation, as a hidden one is, so that no number that is not
    /// finite reaches Bepu from an entity's transform.</summary>
    internal static bool Placeable(in Matrix4x4 m, Vector3 centre)
    {
        if (!(float.IsFinite(m.M11) && float.IsFinite(m.M12) && float.IsFinite(m.M13) && float.IsFinite(m.M14)
              && float.IsFinite(m.M21) && float.IsFinite(m.M22) && float.IsFinite(m.M23) && float.IsFinite(m.M24)
              && float.IsFinite(m.M31) && float.IsFinite(m.M32) && float.IsFinite(m.M33) && float.IsFinite(m.M34)
              && float.IsFinite(m.M41) && float.IsFinite(m.M42) && float.IsFinite(m.M43) && float.IsFinite(m.M44)))
            return false;
        var position = Vector3.Transform(centre, m);
        return float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z);
    }

    /// <summary>Before the steps of an update that simulates <paramref name="seconds"/> (0 when it takes no step):
    /// takes the body out while the entity or an ancestor is hidden, while it has no size (scaled to 0 on an axis), or
    /// while its world transform is not finite (<see cref="Placeable"/>), and puts it back when it is shown, has a size
    /// and can be placed; otherwise, if the entity's world matrix is not the one physics last wrote or saw, rebuilds
    /// the shape for a new scale (through <see cref="ShapeBuilder.Build"/>, taking the mesh as it is now), then
    /// teleports a dynamic body (velocity kept, woken with what touches it) or moves a static one. A body out of the
    /// simulation is neither read from nor written to its entity. A shape that cannot be rebuilt (a mesh whose
    /// triangles have no area left at the new scale, or a hull with no volume left) takes the body out, as no size
    /// does, and is not tried again while the entity keeps that scale and (for a terrain) those heights. A terrain body
    /// whose heights changed since its shape was built (<see cref="ShapeBuilder.IsStale"/>) is rebuilt as for a new
    /// scale, once however many heights changed, even when its matrix is unchanged (a hidden one when it is shown
    /// again). True when the shape was rebuilt.</summary>
    internal static bool Prepare(Simulation simulation, BufferPool pool, EntityBody body, float seconds, float sleepThreshold)
    {
        var entity = body.Entity;
        var scale = entity.GetScale(true);
        // already tried at this scale and source version: not built again until one of them changes
        var failed = body.FailedScale == scale && body.FailedVersion == ShapeBuilder.SourceVersionOf(body);
        var rebuild = !failed && (scale != body.Scale || ShapeBuilder.IsStale(body));
        var measured = rebuild ? ShapeBuilder.TryMeasure(entity, body.Requested, body.Mass) : null;
        var matrix = entity.WorldMatrix;
        if (!entity.IsVisible || failed || rebuild && measured is null || !Placeable(matrix, body.Centre))
        {
            if (!body.Out) TakeOut(simulation, body);
            return false;
        }
        if (!body.Out && matrix == body.Seen && !rebuild) return false;
        var resized = measured is not null;
        // the joints' offsets are for the old shape: they connect again from their stored points after the loop
        if (resized) body.Owner.JointSet.Disconnect(body);
        if (measured is { } size && !Resize(simulation, pool, body, size, scale))
        {
            (body.FailedScale, body.FailedVersion) = (scale, ShapeBuilder.SourceVersionOf(body));
            body.FailedRebuilds++;
            if (!body.Out) TakeOut(simulation, body);
            return false;
        }
        // back in, or rebuilt: a failure key left from before would keep a later rebuild at that scale from being tried
        if (resized || body.Out) (body.FailedScale, body.FailedVersion) = (null, 0);
        if (body.Out) Add(simulation, body, sleepThreshold);
        else if (!body.IsStatic) Teleport(simulation, body);
        else if (resized) Place(simulation, body);
        else Move(simulation, body, seconds, sleepThreshold);
        body.Seen = matrix;
        return resized;
    }

    /// <summary>Puts <paramref name="body"/> into the simulation at its entity's pose, at rest and awake: a Bepu
    /// dynamic body, a kinematic one for a static that has moved, otherwise a Bepu static.</summary>
    internal static void Add(Simulation simulation, EntityBody body, float sleepThreshold)
    {
        var pose = PoseOf(body.Entity, body.Centre);
        var collidable = new CollidableDescription(body.ShapeIndex);
        var activity = new BodyActivityDescription(sleepThreshold);
        if (!body.IsStatic)
            body.Body = simulation.Bodies.Add(BodyDescription.CreateDynamic(pose, body.Inertia, collidable, activity));
        else if (body.Kinematic)
            body.Body = simulation.Bodies.Add(BodyDescription.CreateKinematic(pose, collidable, activity));
        else
            body.Static = simulation.Statics.Add(new StaticDescription(pose, body.ShapeIndex));
        body.Out = false;
    }

    /// <summary>Takes <paramref name="body"/> out of the simulation (its shape stays in the shape set), its joints'
    /// constraints first.</summary>
    internal static void TakeOut(Simulation simulation, EntityBody body)
    {
        body.Owner.JointSet.Disconnect(body);
        if (body.IsStatic && !body.Kinematic) simulation.Statics.Remove(body.Static);
        else simulation.Bodies.Remove(body.Body);
        body.Out = true;
        body.Target = null;
    }

    /// <summary>After the steps: a static that moved during them is put exactly where its entity is and stops, so a
    /// platform the program stops moving does not keep pushing.</summary>
    internal static void FinishMove(Simulation simulation, EntityBody body)
    {
        if (body.Target is not { } target) return;
        var reference = simulation.Bodies[body.Body];
        reference.Pose = target;
        reference.Velocity = default;
        body.Target = null;
    }

    /// <summary>A new shape of the size <paramref name="measured"/> for the entity's new world
    /// <paramref name="scale"/>, with the same mass; velocity and pose are left alone, and the old shape is disposed.
    /// False, with nothing changed, when the shape cannot be built (<see cref="BodyRefusedException"/>).</summary>
    static bool Resize(Simulation simulation, BufferPool pool, EntityBody body, in ShapeBuilder.Measured measured, Vector3 scale)
    {
        ShapeBuilder.Built built;
        try
        {
            built = ShapeBuilder.Build(simulation, pool, body.Entity, measured, body.Mass);
        }
        catch (BodyRefusedException)
        {
            return false;
        }
        var (old, index, inertia) = (body.ShapeIndex, built.Shape, built.Inertia);
        (body.ShapeIndex, body.Inertia, body.Shape, body.Size, body.Scale) = (index, inertia, measured.Shape, measured.Size, scale);
        (body.Centre, body.SourceVersion) = (built.Centre, built.Version);
        body.TriangleCount = measured.Shape == BodyShape.Polygons ? built.Count : 0;
        body.HullPointCount = measured.Shape == BodyShape.Hull ? built.Count : 0;
        if (!body.Out)
        {
            if (body.IsStatic && !body.Kinematic)
            {
                simulation.Statics.SetShape(body.Static, index);
            }
            else
            {
                simulation.Bodies.SetShape(body.Body, index);
                if (!body.IsStatic) simulation.Bodies[body.Body].SetLocalInertia(inertia);
            }
        }
        simulation.Shapes.RemoveAndDispose(old, pool);
        return true;
    }

    /// <summary>A dynamic body is put at its entity's pose, keeping its velocity, and woken with its island.</summary>
    static void Teleport(Simulation simulation, EntityBody body)
    {
        var reference = simulation.Bodies[body.Body];
        reference.Awake = true;
        reference.Pose = PoseOf(body.Entity, body.Centre);
    }

    /// <summary>A rescaled static is put at its entity's pose without motion (its centre moves with the scale when
    /// it is off the entity's origin).</summary>
    static void Place(Simulation simulation, EntityBody body)
    {
        var pose = PoseOf(body.Entity, body.Centre);
        if (body.Kinematic)
        {
            var reference = simulation.Bodies[body.Body];
            reference.Awake = true;
            reference.Pose = pose;
        }
        else
        {
            simulation.Statics.ApplyDescription(body.Static, new StaticDescription(pose, body.ShapeIndex));
        }
    }

    /// <summary>A static the program moved: from the first move on it is a Bepu kinematic body, which for this update
    /// moves from where it was to its entity's pose at the velocity that takes it there in
    /// <paramref name="seconds"/>, carrying and pushing what touches it. With no step it is simply put there, and so it
    /// is when that velocity is not finite or faster than <see cref="MaxSweepSpeed"/>: a reposition, which pushes
    /// nothing.</summary>
    static void Move(Simulation simulation, EntityBody body, float seconds, float sleepThreshold)
    {
        if (!body.Kinematic) MakeKinematic(simulation, body, sleepThreshold);
        var reference = simulation.Bodies[body.Body];
        var to = PoseOf(body.Entity, body.Centre);
        reference.Awake = true;
        var velocity = seconds > 0 ? VelocityBetween(reference.Pose, to, seconds) : default;
        if (seconds > 0 && Sweepable(velocity))
        {
            reference.Velocity = velocity;
            body.Target = to;
        }
        else
        {
            reference.Pose = to;
            reference.Velocity = default;
        }
    }

    /// <summary>A static body in the simulation becomes a Bepu kinematic body where its Bepu static was: when the
    /// program first moves it, or when it gets a joint (Bepu joins bodies only).</summary>
    internal static void MakeKinematic(Simulation simulation, EntityBody body, float sleepThreshold)
    {
        var from = simulation.Statics[body.Static].Pose;
        simulation.Statics.Remove(body.Static);
        body.Body = simulation.Bodies.Add(BodyDescription.CreateKinematic(from, new CollidableDescription(body.ShapeIndex),
            new BodyActivityDescription(sleepThreshold)));
        body.Kinematic = true;
    }

    /// <summary>Whether a moved static may be swept at <paramref name="velocity"/>: finite, and no faster than
    /// <see cref="MaxSweepSpeed"/>.</summary>
    static bool Sweepable(in BodyVelocity velocity)
    {
        var (linear, angular) = (velocity.Linear, velocity.Angular);
        return float.IsFinite(linear.X) && float.IsFinite(linear.Y) && float.IsFinite(linear.Z)
               && float.IsFinite(angular.X) && float.IsFinite(angular.Y) && float.IsFinite(angular.Z)
               && linear.Length() <= MaxSweepSpeed;
    }

    /// <summary>The constant velocity that takes <paramref name="from"/> to <paramref name="to"/> in
    /// <paramref name="seconds"/>, turning the short way round.</summary>
    static BodyVelocity VelocityBetween(in RigidPose from, in RigidPose to, float seconds)
    {
        var turn = Quaternion.Normalize(to.Orientation * Quaternion.Conjugate(from.Orientation));
        if (turn.W < 0) turn = -turn;
        var axis = new Vector3(turn.X, turn.Y, turn.Z);
        var sin = axis.Length();
        var angular = sin > 0 ? axis / sin * (2 * MathF.Atan2(sin, turn.W) / seconds) : Vector3.Zero;
        return new BodyVelocity((to.Position - from.Position) / seconds, angular);
    }
}
