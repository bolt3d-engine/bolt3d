using System.Numerics;
using System.Runtime.CompilerServices;

namespace Bolt.Blitz;

/// <summary>The 2D physics commands (Bolt's own; real Blitz3D has none): bodies made from images, boxes, circles and
/// lines (CreateBody, CreateBoxBody, CreateCircleBody, CreateLineBody, FreeBody), their place and turn (PositionBody,
/// RotateBody, BodyX, BodyY, BodyAngle), the world's steps, gravity and scale (UpdateBodies, BodyGravity, PixelsPerUnit),
/// pushes, forces, velocity and spin (PushBody, ForceBody, BodyVelocity, BodyVelocityX/Y, SpinBody, BodySpin), the surface
/// (BodyFriction, BodyBounce, BodyBullet), sleeping (BodyAsleep, WakeBody) and drawing (DrawBody). Everything is in pixels, pixels per second
/// and degrees clockwise on screen (y down). A program's own function of the same name replaces any of them, as for any
/// Blitz3D command.
///
/// Every command needs a window (as images do) and nothing else: no Graphics call, no 3D mode. It then resolves its body
/// handle ("Body does not exist"), checks that every number is finite, then the ranges, then what needs the physics, each
/// with its own message ("&lt;Command&gt;: ..."), so no exception of the physics library reaches a program for any of
/// these. The run's 2D world is made by the first command that needs it and is disposed, with every body handle, when the
/// display closes (Graphics, Graphics3D, EndGraphics, the end of the run).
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
            ? BodyBridge.CreateBox(world, w, h, mass, new Vector2(hx, hy), look)
            : BodyBridge.CreateCircle(world, MathF.Min(w, h) / 2, mass, new Vector2(w / 2 - hx, h / 2 - hy), look);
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
        var body = BodyBridge.CreateBox(World(state), width, height, mass, new Vector2(width / 2, height / 2), null);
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
        var body = BodyBridge.CreateCircle(World(state), radius, mass, Vector2.Zero, null);
        return Issue(state, runtime, body);
    }

    /// <summary>CreateLineBody: a static line from x1,y1 to x2,y2; its origin is the midpoint, its angle 0.</summary>
    [BlitzCommand] public static int CreateLineBody(BlitzRuntime runtime, float x1, float y1, float x2, float y2)
    {
        var state = Open(runtime);
        Finite(nameof(CreateLineBody), x1, y1, x2, y2);
        if (x1 == x2 && y1 == y2)
            throw new BlitzRuntimeException("CreateLineBody: the two ends must not be the same point");
        var body = BodyBridge.CreateLine(World(state), new Vector2(x1, y1), new Vector2(x2, y2));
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
        BodyBridge.SetPosition(b, new Vector2(x, y));
    }

    /// <summary>RotateBody: turns the body to <paramref name="angle"/> degrees, clockwise on screen, about its origin; as
    /// PositionBody for a static body.</summary>
    [BlitzCommand] public static void RotateBody(BlitzRuntime runtime, int body, float angle)
    {
        var state = Open(runtime);
        var b = Body(state, runtime, body);
        Finite(nameof(RotateBody), angle);
        BodyBridge.SetAngle(b, angle);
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
            BodyBridge.Update(world, elapsed);
    }

    /// <summary>BodyGravity: gravity for every body, in pixels per second squared (y down). None until called. A change
    /// wakes every sleeping body.</summary>
    [BlitzCommand] public static void BodyGravity(BlitzRuntime runtime, float x, float y)
    {
        var state = Open(runtime);
        Finite(nameof(BodyGravity), x, y);
        BodyBridge.Gravity(World(state), new Vector2(x, y));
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
        BodyBridge.SetPixelsPerUnit(World(state), pixels);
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
        BodyBridge.Push(b, new Vector2(x, y), point);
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
        BodyBridge.Force(b, new Vector2(x, y), point);
    }

    /// <summary>BodyVelocity: sets the velocity, in pixels per second; wakes the body.</summary>
    [BlitzCommand] public static void BodyVelocity(BlitzRuntime runtime, int body, float x, float y)
    {
        var state = Open(runtime);
        var b = Body(state, runtime, body);
        Finite(nameof(BodyVelocity), x, y);
        Dynamic(b, nameof(BodyVelocity));
        BodyBridge.SetVelocity(b, new Vector2(x, y));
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
        BodyBridge.SetSpin(b, degrees_per_second);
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
        BodyBridge.SetFriction(b, friction);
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
        BodyBridge.SetBounce(b, bounce);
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
/// <see cref="object"/>. Arguments arrive checked with the commands' messages.</summary>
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

    static Bolt.Physics.PhysicsWorld2D W(IDisposable world) => (Bolt.Physics.PhysicsWorld2D)world;

    static Bolt.Physics.Body2D B(object body) => (Bolt.Physics.Body2D)body;
}
