using System.Numerics;
using System.Runtime.CompilerServices;

namespace Bolt.Blitz;

/// <summary>The 2D physics commands (Bolt's own; real Blitz3D has none): bodies made from images, boxes, circles and
/// lines (CreateBody, CreateBoxBody, CreateCircleBody, CreateLineBody, FreeBody), their place and turn (PositionBody,
/// RotateBody, BodyX, BodyY, BodyAngle), the world's steps, gravity and scale (UpdateBodies, BodyGravity,
/// PixelsPerUnit), pushes, forces, velocity and spin (PushBody, ForceBody, BodyVelocity, BodyVelocityX/Y, SpinBody,
/// BodySpin), the surface (BodyFriction, BodyBounce, BodyBullet), sleeping (BodyAsleep, WakeBody), contacts
/// (CountBodyCollisions, BodyCollisionBody, BodyCollisionX/Y), the pick (BodyPick, BodyPickX/Y), joints
/// (CreateBodyPin, CreateBodyWeld, CreateBodySpring, BodyJointLimits, FreeBodyJoint) and drawing (DrawBody).
/// Everything is in pixels, pixels per second and degrees clockwise on screen (y down). A program's own function of
/// the same name replaces any of them, as for any Blitz3D command.
///
/// Every command needs a window (as images do) and nothing else: no Graphics call, no 3D mode. Its numbers are checked
/// by one rule. The command checks its own float arguments: one that is not finite (NaN or infinity), and only that,
/// is "&lt;Command&gt;: every number must be finite". Its handles ("Body does not exist", "Body joint does not exist"),
/// ranges and body kinds have their own messages ("&lt;Command&gt;: ..."). A finite number the physics still refuses
/// (too large or too small for its scale, its mass or its speed bound) is "&lt;Command&gt;: a number is too large or
/// too small for the physics": every call that passes a number to the physics goes through <see cref="Physics"/>,
/// which turns the library's <see cref="ArgumentOutOfRangeException"/> into that error. So no exception of the physics
/// library reaches a program. The run's 2D world is made by the first command that needs it and is disposed, with
/// every body handle, when the display closes (Graphics, Graphics3D, EndGraphics, the end of the run).
///
/// A program that runs none of these never loads Bolt.Physics or Aether: no type of theirs appears in this class, which
/// the command registry reflects over, nor in its run state. They are named only inside <see cref="BodyBridge"/>, whose
/// methods are not inlined and are compiled the first time a 2D command reaches the physics.</summary>
[BlitzCommands]
public static class BodyCommands
{
    /// <summary>The run's 2D physics: the world (made by the first command that needs it) and every body and joint handle
    /// issued in it. Names no physics type.</summary>
    sealed class RunState
    {
        /// <summary>The <c>PhysicsWorld2D</c>; null until a command needs it and after the display closed.</summary>
        internal IDisposable? World;

        /// <summary>The body and joint handles issued in <see cref="World"/>, removed from the run's handles by
        /// <see cref="Close"/>.</summary>
        internal readonly HashSet<int> Issued = new();

        /// <summary>Where the last pick hit, in pixels.</summary>
        internal float PickX, PickY;

        /// <summary>The run, set by the first command (<see cref="Open"/>), which also hooks <see cref="Close"/> to the
        /// display's closing.</summary>
        internal BlitzRuntime? Runtime;

        /// <summary>Disposes the world and forgets every body and joint handle; the next world starts with no gravity and
        /// 32 pixels per unit.</summary>
        internal void Close()
        {
            try
            {
                World?.Dispose();
            }
            finally
            {
                if (Runtime is { } runtime)
                    foreach (var handle in Issued)
                        runtime.Handles.Remove(handle);
                Issued.Clear();
                World = null;
                PickX = PickY = 0;
            }
        }
    }

    /// <summary>The run's 2D state, after "This command needs a window"; the first call hooks the state's
    /// <see cref="RunState.Close"/> to the display's closing.</summary>
    static RunState Open(BlitzRuntime runtime)
    {
        var graphics = runtime.Graphics;
        var state = runtime.State<RunState>();
        if (state.Runtime is null)
        {
            state.Runtime = runtime;
            graphics.DisplayClosing += state.Close;
        }
        return state;
    }

    /// <summary>The run's world, made now if there is none.</summary>
    static IDisposable World(RunState state) => state.World ??= BodyBridge.NewWorld();

    /// <summary>The run's current 2D world (a <c>PhysicsWorld2D</c>), or null: for tests.</summary>
    internal static IDisposable? World2DOf(BlitzRuntime runtime) => runtime.State<RunState>().World;

    /// <summary>The live body of <paramref name="handle"/> (as an object: its type is named only in the bridge), or
    /// "Body does not exist".</summary>
    static object Body(RunState state, BlitzRuntime runtime, int handle) =>
        state.World is not null && state.Issued.Contains(handle)
            ? BodyBridge.Body(runtime.Handles, handle)
            : throw new BlitzRuntimeException("Body does not exist");

    /// <summary>Gives a new body its handle.</summary>
    static int Issue(RunState state, BlitzRuntime runtime, object body)
    {
        var handle = BodyBridge.Issue(runtime.Handles, body);
        state.Issued.Add(handle);
        return handle;
    }

    /// <summary>Calls <paramref name="call"/> with <paramref name="args"/>: the one way a command passes a number to the
    /// physics. A finite number the physics refuses (its <see cref="ArgumentOutOfRangeException"/>) becomes
    /// "&lt;Command&gt;: a number is too large or too small for the physics". Names no physics type.</summary>
    static TResult Physics<TArgs, TResult>(string command, TArgs args, Func<TArgs, TResult> call)
    {
        try
        {
            return call(args);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new BlitzRuntimeException($"{command}: a number is too large or too small for the physics");
        }
    }

    // ----- bodies -----

    /// <summary>CreateBody: a body the size of the image (frame 0), its origin at the image's handle, read once. Mass 0
    /// is static. Shape 3 (the default) is a box of the image's size; 1 is a circle of radius half the smaller side, on the
    /// image's middle. The image may be freed afterwards; the body stays.</summary>
    [BlitzCommand] public static int CreateBody(BlitzRuntime runtime, int image, float mass, int shape = 3)
    {
        var state = Open(runtime);
        var img = ImageCommands.Image(runtime, image, 0);
        Finite(nameof(CreateBody), mass);
        Mass(nameof(CreateBody), mass);
        if (shape is not (1 or 3))
            throw new BlitzRuntimeException("CreateBody: shape must be 1 (circle) or 3 (box)");
        var (w, h, hx, hy) = ((float)img.Width, (float)img.Height, img.HandleX, img.HandleY);
        var look = new BodyLook(img, hx, hy);
        var world = World(state);
        var body = shape == 3
            ? Physics(nameof(CreateBody), (world, w, h, mass, origin: new Vector2(hx, hy), look),
                static a => BodyBridge.CreateBox(a.world, a.w, a.h, a.mass, a.origin, a.look))
            : Physics(nameof(CreateBody), (world, radius: MathF.Min(w, h) / 2, mass, centre: new Vector2(w / 2 - hx, h / 2 - hy), look),
                static a => BodyBridge.CreateCircle(a.world, a.radius, a.mass, a.centre, a.look));
        return Issue(state, runtime, body);
    }

    /// <summary>CreateBoxBody: a box of <paramref name="width"/> x <paramref name="height"/> pixels, its origin at its
    /// centre, at 0,0. Mass 0 is static.</summary>
    [BlitzCommand] public static int CreateBoxBody(BlitzRuntime runtime, float width, float height, float mass)
    {
        var state = Open(runtime);
        Finite(nameof(CreateBoxBody), width, height, mass);
        if (width <= 0 || height <= 0)
            throw new BlitzRuntimeException("CreateBoxBody: width and height must be more than 0");
        Mass(nameof(CreateBoxBody), mass);
        var body = Physics(nameof(CreateBoxBody), (world: World(state), width, height, mass),
            static a => BodyBridge.CreateBox(a.world, a.width, a.height, a.mass, new Vector2(a.width / 2, a.height / 2), null));
        return Issue(state, runtime, body);
    }

    /// <summary>CreateCircleBody: a circle of <paramref name="radius"/> pixels, its origin at its centre, at 0,0. Mass 0
    /// is static.</summary>
    [BlitzCommand] public static int CreateCircleBody(BlitzRuntime runtime, float radius, float mass)
    {
        var state = Open(runtime);
        Finite(nameof(CreateCircleBody), radius, mass);
        if (radius <= 0)
            throw new BlitzRuntimeException("CreateCircleBody: radius must be more than 0");
        Mass(nameof(CreateCircleBody), mass);
        var body = Physics(nameof(CreateCircleBody), (world: World(state), radius, mass),
            static a => BodyBridge.CreateCircle(a.world, a.radius, a.mass, Vector2.Zero, null));
        return Issue(state, runtime, body);
    }

    /// <summary>CreateLineBody: a static line from x1,y1 to x2,y2; its origin is the midpoint, its angle 0.</summary>
    [BlitzCommand] public static int CreateLineBody(BlitzRuntime runtime, float x1, float y1, float x2, float y2)
    {
        var state = Open(runtime);
        Finite(nameof(CreateLineBody), x1, y1, x2, y2);
        if (x1 == x2 && y1 == y2)
            throw new BlitzRuntimeException("CreateLineBody: the two ends must not be the same point");
        var body = Physics(nameof(CreateLineBody), (world: World(state), from: new Vector2(x1, y1), to: new Vector2(x2, y2)),
            static a => BodyBridge.CreateLine(a.world, a.from, a.to));
        return Issue(state, runtime, body);
    }

    /// <summary>FreeBody: removes the body and its joints; what touched it wakes. Its handle and its joints' handles are
    /// gone.</summary>
    [BlitzCommand] public static void FreeBody(BlitzRuntime runtime, int body)
    {
        var state = Open(runtime);
        var b = Body(state, runtime, body);
        foreach (var handle in BodyBridge.Remove(state.World!, b))
        {
            runtime.Handles.Remove(handle);
            state.Issued.Remove(handle);
        }
    }

    // ----- place and turn -----

    /// <summary>PositionBody: puts the body's origin at x,y. A dynamic body jumps there, keeping its velocity; a static
    /// body reads the new place at once and is swept there by the next UpdateBodies, carrying and pushing what touches
    /// it.</summary>
    [BlitzCommand] public static void PositionBody(BlitzRuntime runtime, int body, float x, float y)
    {
        var state = Open(runtime);
        var b = Body(state, runtime, body);
        Finite(nameof(PositionBody), x, y);
        Physics(nameof(PositionBody), (b, position: new Vector2(x, y)),
            static a => { BodyBridge.SetPosition(a.b, a.position); return 0; });
    }

    /// <summary>RotateBody: turns the body to <paramref name="angle"/> degrees, clockwise on screen, about its origin; as
    /// PositionBody for a static body.</summary>
    [BlitzCommand] public static void RotateBody(BlitzRuntime runtime, int body, float angle)
    {
        var state = Open(runtime);
        var b = Body(state, runtime, body);
        Finite(nameof(RotateBody), angle);
        Physics(nameof(RotateBody), (b, angle), static a => { BodyBridge.SetAngle(a.b, a.angle); return 0; });
    }

    /// <summary>BodyX: the x of the body's origin, in pixels.</summary>
    [BlitzCommand] public static float BodyX(BlitzRuntime runtime, int body)
    {
        var state = Open(runtime);
        return BodyBridge.Position(Body(state, runtime, body)).X;
    }

    /// <summary>BodyY: the y of the body's origin, in pixels (down the screen).</summary>
    [BlitzCommand] public static float BodyY(BlitzRuntime runtime, int body)
    {
        var state = Open(runtime);
        return BodyBridge.Position(Body(state, runtime, body)).Y;
    }

    /// <summary>BodyAngle: the body's turn, in degrees clockwise on screen, from -180 up to 180.</summary>
    [BlitzCommand] public static float BodyAngle(BlitzRuntime runtime, int body)
    {
        var state = Open(runtime);
        return BodyBridge.Angle(Body(state, runtime, body));
    }

    // ----- the world -----

    /// <summary>UpdateBodies: steps the 2D world by <paramref name="elapsed"/> sixtieths of a second, in at most 10
    /// steps of at most 1/60 s; none for 0 or less. Nothing without a world.</summary>
    [BlitzCommand] public static void UpdateBodies(BlitzRuntime runtime, float elapsed = 1)
    {
        var state = Open(runtime);
        Finite(nameof(UpdateBodies), elapsed);
        if (state.World is { } world)
            Physics(nameof(UpdateBodies), (world, elapsed), static a => { BodyBridge.Update(a.world, a.elapsed); return 0; });
    }

    /// <summary>BodyGravity: gravity for every body, in pixels per second squared (y down). None until called. A change
    /// wakes every sleeping body.</summary>
    [BlitzCommand] public static void BodyGravity(BlitzRuntime runtime, float x, float y)
    {
        var state = Open(runtime);
        Finite(nameof(BodyGravity), x, y);
        Physics(nameof(BodyGravity), (world: World(state), gravity: new Vector2(x, y)),
            static a => { BodyBridge.Gravity(a.world, a.gravity); return 0; });
    }

    /// <summary>PixelsPerUnit: how many pixels make one of the physics' units (default 32); it sets the top speed (2
    /// units a step) and the slowest arrival that bounces (1 unit a second). Only while no body exists.</summary>
    [BlitzCommand] public static void PixelsPerUnit(BlitzRuntime runtime, float pixels)
    {
        var state = Open(runtime);
        Finite(nameof(PixelsPerUnit), pixels);
        if (pixels <= 0)
            throw new BlitzRuntimeException("PixelsPerUnit: pixels must be more than 0");
        if (state.World is { } world && BodyBridge.HasBodies(world))
            throw new BlitzRuntimeException("PixelsPerUnit: it can only be changed while no body exists");
        Physics(nameof(PixelsPerUnit), (world: World(state), pixels),
            static a => { BodyBridge.SetPixelsPerUnit(a.world, a.pixels); return 0; });
    }

    // ----- moving bodies -----

    /// <summary>PushBody: an impulse, once: the velocity changes by x,y / mass pixels per second. With px, py it hits at
    /// that point (in pixels) and so also turns the body.</summary>
    [BlitzCommand] public static void PushBody(BlitzRuntime runtime, int body, float x, float y,
        float px = float.NaN, float py = float.NaN)
    {
        var state = Open(runtime);
        var b = Body(state, runtime, body);
        Finite(nameof(PushBody), x, y);
        var point = Point(nameof(PushBody), px, py);
        Dynamic(b, nameof(PushBody));
        Physics(nameof(PushBody), (b, impulse: new Vector2(x, y), point),
            static a => { BodyBridge.Push(a.b, a.impulse, a.point); return 0; });
    }

    /// <summary>ForceBody: a force (mass x pixels per second squared) during the next UpdateBodies only; with px, py it
    /// acts at that point.</summary>
    [BlitzCommand] public static void ForceBody(BlitzRuntime runtime, int body, float x, float y,
        float px = float.NaN, float py = float.NaN)
    {
        var state = Open(runtime);
        var b = Body(state, runtime, body);
        Finite(nameof(ForceBody), x, y);
        var point = Point(nameof(ForceBody), px, py);
        Dynamic(b, nameof(ForceBody));
        Physics(nameof(ForceBody), (b, force: new Vector2(x, y), point),
            static a => { BodyBridge.Force(a.b, a.force, a.point); return 0; });
    }

    /// <summary>BodyVelocity: sets the velocity, in pixels per second; wakes the body.</summary>
    [BlitzCommand] public static void BodyVelocity(BlitzRuntime runtime, int body, float x, float y)
    {
        var state = Open(runtime);
        var b = Body(state, runtime, body);
        Finite(nameof(BodyVelocity), x, y);
        Dynamic(b, nameof(BodyVelocity));
        Physics(nameof(BodyVelocity), (b, velocity: new Vector2(x, y)),
            static a => { BodyBridge.SetVelocity(a.b, a.velocity); return 0; });
    }

    /// <summary>BodyVelocityX: the velocity's x, in pixels per second (0 for a static body).</summary>
    [BlitzCommand] public static float BodyVelocityX(BlitzRuntime runtime, int body)
    {
        var state = Open(runtime);
        return BodyBridge.Velocity(Body(state, runtime, body)).X;
    }

    /// <summary>BodyVelocityY: the velocity's y, in pixels per second (0 for a static body).</summary>
    [BlitzCommand] public static float BodyVelocityY(BlitzRuntime runtime, int body)
    {
        var state = Open(runtime);
        return BodyBridge.Velocity(Body(state, runtime, body)).Y;
    }

    /// <summary>SpinBody: sets how fast the body turns, in degrees per second, clockwise positive; wakes the body.</summary>
    [BlitzCommand] public static void SpinBody(BlitzRuntime runtime, int body, float degrees_per_second)
    {
        var state = Open(runtime);
        var b = Body(state, runtime, body);
        Finite(nameof(SpinBody), degrees_per_second);
        Dynamic(b, nameof(SpinBody));
        Physics(nameof(SpinBody), (b, degrees_per_second),
            static a => { BodyBridge.SetSpin(a.b, a.degrees_per_second); return 0; });
    }

    /// <summary>BodySpin: how fast the body turns, in degrees per second (0 for a static body).</summary>
    [BlitzCommand] public static float BodySpin(BlitzRuntime runtime, int body)
    {
        var state = Open(runtime);
        return BodyBridge.Spin(Body(state, runtime, body));
    }

    // ----- surface and sleep -----

    /// <summary>BodyFriction: 0 = ice, 1 = rubber (more is allowed); default 0.5. A pair uses the square root of the
    /// product of their frictions. Applies at once and wakes what touches the body.</summary>
    [BlitzCommand] public static void BodyFriction(BlitzRuntime runtime, int body, float friction)
    {
        var state = Open(runtime);
        var b = Body(state, runtime, body);
        Finite(nameof(BodyFriction), friction);
        if (friction < 0)
            throw new BlitzRuntimeException("BodyFriction: friction must be 0 or more");
        Physics(nameof(BodyFriction), (b, friction), static a => { BodyBridge.SetFriction(a.b, a.friction); return 0; });
    }

    /// <summary>BodyBounce: 0 = none, 1 = keeps bouncing; default 0. A pair uses the larger bounce. Applies at once and
    /// wakes what touches the body.</summary>
    [BlitzCommand] public static void BodyBounce(BlitzRuntime runtime, int body, float bounce)
    {
        var state = Open(runtime);
        var b = Body(state, runtime, body);
        Finite(nameof(BodyBounce), bounce);
        if (bounce is < 0 or > 1)
            throw new BlitzRuntimeException("BodyBounce: bounce must be between 0 and 1");
        Physics(nameof(BodyBounce), (b, bounce), static a => { BodyBridge.SetBounce(a.b, a.bounce); return 0; });
    }

    /// <summary>BodyBullet: with <paramref name="enable"/> other than 0 the body is kept from passing through thin moving
    /// bodies too, not only static ones, at some cost. No effect on a static body.</summary>
    [BlitzCommand] public static void BodyBullet(BlitzRuntime runtime, int body, int enable)
    {
        var state = Open(runtime);
        BodyBridge.SetBullet(Body(state, runtime, body), enable != 0);
    }

    /// <summary>BodyAsleep: 1 when the body rests and is not being simulated until something touches it (never for a
    /// static body), else 0.</summary>
    [BlitzCommand] public static int BodyAsleep(BlitzRuntime runtime, int body)
    {
        var state = Open(runtime);
        return BodyBridge.Asleep(Body(state, runtime, body)) ? 1 : 0;
    }

    /// <summary>WakeBody: wakes the body (nothing for a static body).</summary>
    [BlitzCommand] public static void WakeBody(BlitzRuntime runtime, int body)
    {
        var state = Open(runtime);
        BodyBridge.Wake(Body(state, runtime, body));
    }

    // ----- contacts -----

    /// <summary>CountBodyCollisions: how many other bodies the body touched in the last UpdateBodies that took a step
    /// (one record per body; a pair asleep at rest reports nothing).</summary>
    [BlitzCommand] public static int CountBodyCollisions(BlitzRuntime runtime, int body)
    {
        var state = Open(runtime);
        return BodyBridge.ContactCount(Body(state, runtime, body));
    }

    /// <summary>BodyCollisionBody: the handle of the other body of collision <paramref name="index"/> (from 1).</summary>
    [BlitzCommand] public static int BodyCollisionBody(BlitzRuntime runtime, int body, int index)
    {
        var state = Open(runtime);
        return Collision(nameof(BodyCollisionBody), Body(state, runtime, body), index).Handle;
    }

    /// <summary>BodyCollisionX: the x of the contact point of collision <paramref name="index"/>, in pixels (midway
    /// between the two shapes).</summary>
    [BlitzCommand] public static float BodyCollisionX(BlitzRuntime runtime, int body, int index)
    {
        var state = Open(runtime);
        return Collision(nameof(BodyCollisionX), Body(state, runtime, body), index).Point.X;
    }

    /// <summary>BodyCollisionY: the y of the contact point of collision <paramref name="index"/>, in pixels.</summary>
    [BlitzCommand] public static float BodyCollisionY(BlitzRuntime runtime, int body, int index)
    {
        var state = Open(runtime);
        return Collision(nameof(BodyCollisionY), Body(state, runtime, body), index).Point.Y;
    }

    static (int Handle, Vector2 Point) Collision(string command, object body, int index) =>
        index < 1 || index > BodyBridge.ContactCount(body)
            ? throw new BlitzRuntimeException("Collision index out of range")
            : Physics(command, (body, index: index - 1), static a => BodyBridge.ContactAt(a.body, a.index));

    // ----- pick -----

    /// <summary>BodyPick: the body a line from x1,y1 to x2,y2 (pixels) hits first, or 0; static bodies and lines count,
    /// and a body the line starts inside is passed through. BodyPickX and BodyPickY then give where it hit (0, 0 after a
    /// miss).</summary>
    [BlitzCommand] public static int BodyPick(BlitzRuntime runtime, float x1, float y1, float x2, float y2)
    {
        var state = Open(runtime);
        Finite(nameof(BodyPick), x1, y1, x2, y2);
        var (handle, point) = state.World is { } world
            ? Physics(nameof(BodyPick), (world, from: new Vector2(x1, y1), to: new Vector2(x2, y2)),
                static a => BodyBridge.Pick(a.world, a.from, a.to))
            : (0, Vector2.Zero);
        (state.PickX, state.PickY) = (point.X, point.Y);
        return handle;
    }

    /// <summary>BodyPickX: the x of the last BodyPick's hit, in pixels.</summary>
    [BlitzCommand] public static float BodyPickX(BlitzRuntime runtime) => Open(runtime).PickX;

    /// <summary>BodyPickY: the y of the last BodyPick's hit, in pixels.</summary>
    [BlitzCommand] public static float BodyPickY(BlitzRuntime runtime) => Open(runtime).PickY;

    // ----- joints -----

    /// <summary>CreateBodyPin: pins body1 to body2 (0 is the world) at x,y: they turn freely about that point. Joined
    /// bodies never collide with each other. Returns the joint's handle.</summary>
    [BlitzCommand] public static int CreateBodyPin(BlitzRuntime runtime, int body1, int body2, float x, float y)
    {
        var state = Open(runtime);
        var (b1, b2) = Pair(state, runtime, body1, body2, true);
        Finite(nameof(CreateBodyPin), x, y);
        Joinable(nameof(CreateBodyPin), body1, body2, b1, b2);
        var joint = Physics(nameof(CreateBodyPin), (world: state.World!, b1, b2, point: new Vector2(x, y)),
            static a => BodyBridge.CreatePin(a.world, a.b1, a.b2, a.point));
        return IssueJoint(state, runtime, joint);
    }

    /// <summary>CreateBodyWeld: welds body1 to body2 (0 is the world): they keep the distance and angle they have now.
    /// Returns the joint's handle.</summary>
    [BlitzCommand] public static int CreateBodyWeld(BlitzRuntime runtime, int body1, int body2)
    {
        var state = Open(runtime);
        var (b1, b2) = Pair(state, runtime, body1, body2, true);
        Joinable(nameof(CreateBodyWeld), body1, body2, b1, b2);
        return IssueJoint(state, runtime, BodyBridge.CreateWeld(state.World!, b1, b2));
    }

    /// <summary>CreateBodySpring: a spring between the two bodies' centres of mass, of rest <paramref name="length"/>
    /// pixels, oscillating <paramref name="frequency"/> times a second (0 is a rigid rod; above 30 is used as 30) with
    /// <paramref name="damping"/> (0 none, 1 just enough not to overshoot). Both bodies must exist; a spring to a fixed
    /// point is made to a static body. Returns the joint's handle.</summary>
    [BlitzCommand] public static int CreateBodySpring(BlitzRuntime runtime, int body1, int body2, float length,
        float frequency, float damping)
    {
        var state = Open(runtime);
        var (b1, b2) = Pair(state, runtime, body1, body2, false);
        Finite(nameof(CreateBodySpring), length, frequency, damping);
        if (length <= 0 || BodyBridge.UnderflowsToZero(state.World!, length))
            throw new BlitzRuntimeException("CreateBodySpring: length must be more than 0");
        if (frequency < 0)
            throw new BlitzRuntimeException("CreateBodySpring: frequency must be 0 or more");
        if (damping < 0)
            throw new BlitzRuntimeException("CreateBodySpring: damping must be 0 or more");
        Joinable(nameof(CreateBodySpring), body1, body2, b1, b2);
        var joint = Physics(nameof(CreateBodySpring), (world: state.World!, b1, b2: b2!, length, frequency, damping),
            static a => BodyBridge.CreateSpring(a.world, a.b1, a.b2, a.length, a.frequency, a.damping));
        return IssueJoint(state, runtime, joint);
    }

    /// <summary>BodyJointLimits: limits a pin to <paramref name="min"/> .. <paramref name="max"/> degrees: how far
    /// body1 may turn, clockwise positive, relative to body2 (or the world) from where it was when the pin was made. A
    /// bar that reaches a limit slowly may stop up to 2 degrees short, and a range under 4 degrees locks the pin.</summary>
    [BlitzCommand] public static void BodyJointLimits(BlitzRuntime runtime, int joint, float min, float max)
    {
        var state = Open(runtime);
        var j = Joint(state, runtime, joint);
        Finite(nameof(BodyJointLimits), min, max);
        if (min > max)
            throw new BlitzRuntimeException("BodyJointLimits: min must not be above max");
        if (!BodyBridge.IsPin(j))
            throw new BlitzRuntimeException("BodyJointLimits: only a pin has limits");
        Physics(nameof(BodyJointLimits), (j, min, max), static a => { BodyBridge.SetLimits(a.j, a.min, a.max); return 0; });
    }

    /// <summary>FreeBodyJoint: removes the joint; its bodies wake. Its handle is gone.</summary>
    [BlitzCommand] public static void FreeBodyJoint(BlitzRuntime runtime, int joint)
    {
        var state = Open(runtime);
        var j = Joint(state, runtime, joint);
        BodyBridge.RemoveJoint(state.World!, j);
        runtime.Handles.Remove(joint);
        state.Issued.Remove(joint);
    }

    /// <summary>The live joint of <paramref name="handle"/>, or "Body joint does not exist".</summary>
    static object Joint(RunState state, BlitzRuntime runtime, int handle) =>
        state.World is not null && state.Issued.Contains(handle)
            ? BodyBridge.Joint(runtime.Handles, handle)
            : throw new BlitzRuntimeException("Body joint does not exist");

    /// <summary>The two bodies of a joint; <paramref name="worldAllowed"/> lets handle 0 of body2 mean the world (null).
    /// body1 must exist.</summary>
    static (object, object?) Pair(RunState state, BlitzRuntime runtime, int body1, int body2, bool worldAllowed)
    {
        var b1 = Body(state, runtime, body1);
        return (b1, worldAllowed && body2 == 0 ? null : Body(state, runtime, body2));
    }

    /// <summary>The checks of any joint that need the bodies: two different bodies, one of them dynamic.</summary>
    static void Joinable(string command, int body1, int body2, object b1, object? b2)
    {
        if (body1 == body2)
            throw new BlitzRuntimeException($"{command}: a joint needs two different bodies");
        if (BodyBridge.IsStatic(b1) && (b2 is null || BodyBridge.IsStatic(b2)))
            throw new BlitzRuntimeException($"{command}: a joint needs a body with mass above 0");
    }

    /// <summary>Gives a new joint its handle.</summary>
    static int IssueJoint(RunState state, BlitzRuntime runtime, object joint)
    {
        var handle = BodyBridge.IssueJoint(runtime.Handles, joint);
        state.Issued.Add(handle);
        return handle;
    }

    // ----- drawing -----

    /// <summary>DrawBody: draws the frame of the image the body was made from (CreateBody) on the current buffer, its
    /// handle (as read when the body was made) at BodyX, BodyY rounded to whole pixels, turned by BodyAngle; masked as
    /// DrawImage, and at angle 0 exactly what DrawImage draws there. One quad in the sprite batch: no turned image is
    /// made.</summary>
    [BlitzCommand] public static void DrawBody(BlitzRuntime runtime, int body, int frame = 0)
    {
        var state = Open(runtime);
        var b = Body(state, runtime, body);
        if (BodyBridge.Tag(b) is not BodyLook look)
            throw new BlitzRuntimeException("DrawBody: this body has no image; make it with CreateBody");
        if (look.Image.IsDisposed)
            throw new BlitzRuntimeException("DrawBody: the body's image was freed");
        if (frame < 0 || frame >= look.Image.FrameCount)
            throw new BlitzRuntimeException("Image frame out of range");
        var position = BodyBridge.Position(b);
        var graphics = runtime.Graphics;
        graphics.DrawImageTurned(graphics.Current, look.Image, frame, BlitzConvert.ToInt(position.X),
            BlitzConvert.ToInt(position.Y), look.HandleX, look.HandleY, BodyBridge.Angle(b));
    }

    // ----- argument checks -----

    static void Finite(string command, float a, float b = 0, float c = 0, float d = 0)
    {
        if (!float.IsFinite(a) || !float.IsFinite(b) || !float.IsFinite(c) || !float.IsFinite(d))
            throw new BlitzRuntimeException($"{command}: every number must be finite");
    }

    static void Mass(string command, float mass)
    {
        if (mass < 0)
            throw new BlitzRuntimeException($"{command}: mass must be 0 or more");
    }

    /// <summary>The optional point: none when px, py were both left out (their NaN defaults). The arguments given are
    /// those up to the last one that is not NaN; each must be finite, and there must be both.</summary>
    static Vector2? Point(string command, float px, float py)
    {
        var given = !float.IsNaN(py) ? 2 : !float.IsNaN(px) ? 1 : 0;
        if (given == 0)
            return null;
        if (!float.IsFinite(px) || (given == 2 && !float.IsFinite(py)))
            throw new BlitzRuntimeException($"{command}: every number must be finite");
        if (given < 2)
            throw new BlitzRuntimeException($"{command}: give both px and py or none");
        return new Vector2(px, py);
    }

    /// <summary>"&lt;Command&gt;: a static body (mass 0) cannot be moved this way" for a static body.</summary>
    static void Dynamic(object body, string command)
    {
        if (BodyBridge.IsStatic(body))
            throw new BlitzRuntimeException($"{command}: a static body (mass 0) cannot be moved this way");
    }
}

/// <summary>What a body made by CreateBody draws (its <c>Body2D.Tag</c>): the image and the handle it had when the body
/// was made. The image may be freed later; the body keeps this record.</summary>
internal sealed record BodyLook(BlitzImage Image, int HandleX, int HandleY);

/// <summary>The only code of Bolt.Blitz that names a 2D type of Bolt.Physics. Each method is compiled (and so loads the
/// physics assemblies) the first time a 2D command calls it, and is never inlined into its caller, whose own compilation
/// would otherwise load them. Worlds and bodies travel through <see cref="BodyCommands"/> as <see cref="IDisposable"/> and
/// <see cref="object"/>. Arguments arrive checked with the commands' messages; a finite number the physics still refuses
/// leaves as the library's <see cref="ArgumentOutOfRangeException"/>, which <c>BodyCommands.Physics</c> turns into the
/// command's error.</summary>
internal static class BodyBridge
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static IDisposable NewWorld() => new Bolt.Physics.PhysicsWorld2D();

    /// <summary>The live body of <paramref name="handle"/>, or "Body does not exist" (a handle of another kind, or a body
    /// removed).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static object Body(HandleTable handles, int handle) =>
        handles.TryGet<Bolt.Physics.Body2D>(handle, out var body) && !body.IsRemoved
            ? body
            : throw new BlitzRuntimeException("Body does not exist");

    /// <summary>Adds the body to the run's handles and stores the handle in it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static int Issue(HandleTable handles, object body)
    {
        var b = (Bolt.Physics.Body2D)body;
        b.Handle = handles.Add(b);
        return b.Handle;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static object CreateBox(IDisposable world, float width, float height, float mass, Vector2 origin, object? tag)
    {
        var body = W(world).CreateBox(width, height, mass, origin);
        body.Tag = tag;
        return body;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static object CreateCircle(IDisposable world, float radius, float mass, Vector2 centre, object? tag)
    {
        var body = W(world).CreateCircle(radius, mass, centre);
        body.Tag = tag;
        return body;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static object CreateLine(IDisposable world, Vector2 from, Vector2 to) => W(world).CreateLine(from, to);

    /// <summary>Removes the body; returns its handle and those of the joints removed with it that were issued (not
    /// 0).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static List<int> Remove(IDisposable world, object body)
    {
        var b = B(body);
        var handles = new List<int> { b.Handle };
        foreach (var joint in W(world).RemoveBody(b))
            if (joint.Handle != 0)
                handles.Add(joint.Handle);
        return handles;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool HasBodies(IDisposable world) => W(world).BodyCount > 0;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void SetPixelsPerUnit(IDisposable world, float pixels) => W(world).PixelsPerUnit = pixels;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Gravity(IDisposable world, Vector2 gravity) => W(world).Gravity = gravity;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Update(IDisposable world, float elapsed) => W(world).Update(elapsed);

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void SetPosition(object body, Vector2 position) => B(body).Position = position;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void SetAngle(object body, float angle) => B(body).Angle = angle;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static Vector2 Position(object body) => B(body).Position;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static float Angle(object body) => B(body).Angle;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool IsStatic(object body) => B(body).IsStatic;

    /// <summary>The body's tag: a <see cref="BodyLook"/> for a body made by CreateBody.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static object? Tag(object body) => B(body).Tag;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Push(object body, Vector2 impulse, Vector2? point) => B(body).Push(impulse, point);

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Force(object body, Vector2 force, Vector2? point) => B(body).Force(force, point);

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void SetVelocity(object body, Vector2 velocity) => B(body).Velocity = velocity;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static Vector2 Velocity(object body) => B(body).Velocity;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void SetSpin(object body, float spin) => B(body).Spin = spin;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static float Spin(object body) => B(body).Spin;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void SetFriction(object body, float friction) => B(body).Friction = friction;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void SetBounce(object body, float bounce) => B(body).Bounce = bounce;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void SetBullet(object body, bool bullet) => B(body).Bullet = bullet;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool Asleep(object body) => B(body).Asleep;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Wake(object body) => B(body).Wake();

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static int ContactCount(object body) => B(body).Contacts.Count;

    /// <summary>The other body's handle and the point of the contact record at <paramref name="index"/> (from 0).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static (int Handle, Vector2 Point) ContactAt(object body, int index)
    {
        var record = B(body).Contacts[index];
        return (record.Other.Handle, record.Point);
    }

    /// <summary>The body hit first (its handle, or 0) and where.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static (int Handle, Vector2 Point) Pick(IDisposable world, Vector2 from, Vector2 to)
    {
        var hit = W(world).Pick(from, to, out var point);
        return hit is null ? (0, Vector2.Zero) : (hit.Handle, point);
    }

    /// <summary>The live joint of <paramref name="handle"/>, or "Body joint does not exist".</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static object Joint(HandleTable handles, int handle) =>
        handles.TryGet<Bolt.Physics.BodyJoint2D>(handle, out var joint) && !joint.IsRemoved
            ? joint
            : throw new BlitzRuntimeException("Body joint does not exist");

    /// <summary>Adds the joint to the run's handles and stores the handle in it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static int IssueJoint(HandleTable handles, object joint)
    {
        var j = (Bolt.Physics.BodyJoint2D)joint;
        j.Handle = handles.Add(j);
        return j.Handle;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static object CreatePin(IDisposable world, object body1, object? body2, Vector2 point) =>
        W(world).CreatePin(B(body1), body2 is null ? null : B(body2), point);

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static object CreateWeld(IDisposable world, object body1, object? body2) =>
        W(world).CreateWeld(B(body1), body2 is null ? null : B(body2));

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static object CreateSpring(IDisposable world, object body1, object body2, float length, float frequency,
        float damping) =>
        W(world).CreateSpring(B(body1), B(body2), length, frequency, damping);

    /// <summary>Whether a positive <paramref name="pixels"/> is 0 in the world's units (it underflows at the
    /// scale).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool UnderflowsToZero(IDisposable world, float pixels) => pixels / W(world).PixelsPerUnit <= 0;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool IsPin(object joint) => ((Bolt.Physics.BodyJoint2D)joint).Kind == Bolt.Physics.BodyJointKind.Pin;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void SetLimits(object joint, float min, float max) =>
        ((Bolt.Physics.BodyJoint2D)joint).SetLimits(min, max);

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void RemoveJoint(IDisposable world, object joint) =>
        W(world).RemoveJoint((Bolt.Physics.BodyJoint2D)joint);

    static Bolt.Physics.PhysicsWorld2D W(IDisposable world) => (Bolt.Physics.PhysicsWorld2D)world;

    static Bolt.Physics.Body2D B(object body) => (Bolt.Physics.Body2D)body;
}
