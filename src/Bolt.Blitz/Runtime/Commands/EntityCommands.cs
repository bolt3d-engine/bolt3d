using System.Numerics;
using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>The entity commands of bbblitz3d.cpp: creating pivots and the sphere, cylinder and cone primitives, copying and
/// freeing, the hierarchy (EntityParent, GetParent, CountChildren, GetChild, FindChild), position, rotation and scale with
/// their getters, the queries between entities and spaces (TFormPoint/Vector/Normal and TFormedX/Y/Z, EntityDistance,
/// DeltaYaw/DeltaPitch, VectorYaw/VectorPitch, EntityInView), names and classes, hiding, order and the model properties.
/// CreateCube, PositionEntity, TurnEntity and EntityColor are in <see cref="World3DCommands"/>.
///
/// Thin: the world layer does the maths (Blitz3D's numbers, NaN included); <see cref="Blitz3DState"/> resolves handles with
/// Blitz3D's debug-mode messages, always on. A command that produces NaN keeps it and writes "&lt;Command&gt; produced NaN:
/// &lt;why&gt;" to the debug log, once per command per run, in debug mode only (owner's ruling of 2026-11-26).</summary>
[BlitzCommands]
public static class EntityCommands
{
    const string ScaledToZero = "an entity above it is scaled to 0 on an axis";
    const string Degenerate = "an entity is scaled to 0 on an axis, or a normal is zero";

    static Blitz3DState S(BlitzRuntime runtime) => Blitz3DState.Of(runtime);

    // ----- creation, copies, freeing -----

    [BlitzCommand] public static int CreatePivot(BlitzRuntime runtime, int parent = 0)
    {
        var state = S(runtime);
        var p = state.Parent(parent);
        return state.HandleOf(state.World.CreatePivot(p));
    }

    /// <summary>CreateSphere: segments 2..100, else "Illegal number of segments: n (allowed 2-100)" in both modes (owner's
    /// ruling; Blitz3D's debug build says only "Illegal number of segments", after checking the parent).</summary>
    [BlitzCommand] public static int CreateSphere(BlitzRuntime runtime, int segments = 8, int parent = 0)
    {
        var state = S(runtime);
        var p = state.Parent(parent);
        CheckSegments(segments, World.MinSphereSegments);
        return state.HandleOf(state.World.CreateSphere(segments, p));
    }

    [BlitzCommand] public static int CreateCylinder(BlitzRuntime runtime, int segments = 8, int solid = 1, int parent = 0)
    {
        var state = S(runtime);
        var p = state.Parent(parent);
        CheckSegments(segments, World.MinCylinderSegments);
        return state.HandleOf(state.World.CreateCylinder(segments, solid != 0, p));
    }

    [BlitzCommand] public static int CreateCone(BlitzRuntime runtime, int segments = 8, int solid = 1, int parent = 0)
    {
        var state = S(runtime);
        var p = state.Parent(parent);
        CheckSegments(segments, World.MinConeSegments);
        return state.HandleOf(state.World.CreateCone(segments, solid != 0, p));
    }

    /// <summary>The world layer clamps segment counts; the Blitz command refuses them, as Blitz3D's debug build does.</summary>
    static void CheckSegments(int segments, int min)
    {
        if (segments < min || segments > World.MaxSegments)
            throw new BlitzRuntimeException($"Illegal number of segments: {segments} (allowed {min}-{World.MaxSegments})");
    }

    /// <summary>CopyEntity: the entity and its subtree, shown, under the parent (a camera or light copies as a pivot).</summary>
    [BlitzCommand] public static int CopyEntity(BlitzRuntime runtime, int entity, int parent = 0)
    {
        var state = S(runtime);
        var e = state.Entity(entity);
        var p = state.Parent(parent);
        return state.HandleOf(e.Copy(p));
    }

    /// <summary>FreeEntity: frees the entity and its subtree; 0 does nothing (bbFreeEntity returns on null).</summary>
    [BlitzCommand] public static void FreeEntity(BlitzRuntime runtime, int entity)
    {
        if (entity == 0)
            return;
        var state = S(runtime);
        state.FreeEntity(state.Entity(entity));
    }

    // ----- hierarchy -----

    /// <summary>EntityParent: keeps the world transform when global (the default), else the local one. Parenting to itself
    /// or a descendant is "Entity cannot be parented to itself!" (Blitz3D's debug check; its release build hangs).</summary>
    [BlitzCommand] public static void EntityParent(BlitzRuntime runtime, int entity, int parent, int global = 1)
    {
        var state = S(runtime);
        var e = state.Entity(entity);
        var p = state.Parent(parent);
        try
        {
            e.SetParent(p, global != 0);
        }
        catch (ArgumentException)
        {
            throw new BlitzRuntimeException("Entity cannot be parented to itself!");
        }
        WarnIfNaN(runtime, nameof(EntityParent), e);
    }

    [BlitzCommand] public static int GetParent(BlitzRuntime runtime, int entity)
    {
        var state = S(runtime);
        return state.HandleOf(state.Entity(entity).Parent);
    }

    [BlitzCommand] public static int CountChildren(BlitzRuntime runtime, int entity) => S(runtime).Entity(entity).Children.Count;

    /// <summary>GetChild: the child at <paramref name="index"/>, counting from 1; 0 for any other index (bbGetChild).</summary>
    [BlitzCommand] public static int GetChild(BlitzRuntime runtime, int entity, int index)
    {
        var state = S(runtime);
        var children = state.Entity(entity).Children;
        return index >= 1 && index <= children.Count ? state.HandleOf(children[index - 1]) : 0;
    }

    /// <summary>FindChild: the entity itself or its first descendant, depth first, with exactly that name; 0 if none.</summary>
    [BlitzCommand] public static int FindChild(BlitzRuntime runtime, int entity, string name)
    {
        var state = S(runtime);
        return state.HandleOf(state.Entity(entity).FindByName(name));
    }

    // ----- transforms -----

    /// <summary>MoveEntity: moves along the entity's own axes. Bolt's optional <paramref name="origin"/> (Milestone 5):
    /// the entity lands at the point measured from that entity's world position along its world axes, its scale ignored,
    /// the entity's rotation left alone (<see cref="Entity.Move(float, float, float, Entity)"/>). 0, the default, or
    /// the entity itself is Blitz3D's command.</summary>
    [BlitzCommand] public static void MoveEntity(BlitzRuntime runtime, int entity, float x, float y, float z, int origin = 0)
    {
        var state = S(runtime);
        var e = state.Entity(entity);
        if (origin == 0)
            e.Move(x, y, z);
        else
            e.Move(x, y, z, state.Entity(origin));
        WarnIfNaN(runtime, nameof(MoveEntity), e);
    }

    [BlitzCommand] public static void TranslateEntity(BlitzRuntime runtime, int entity, float x, float y, float z, int global = 0)
    {
        var e = S(runtime).Entity(entity);
        e.Translate(x, y, z, global != 0);
        WarnIfNaN(runtime, nameof(TranslateEntity), e);
    }

    [BlitzCommand] public static void ScaleEntity(BlitzRuntime runtime, int entity, float x_scale, float y_scale, float z_scale, int global = 0)
    {
        var e = S(runtime).Entity(entity);
        e.SetScale(x_scale, y_scale, z_scale, global != 0);
        WarnIfNaN(runtime, nameof(ScaleEntity), e);
    }

    [BlitzCommand] public static void RotateEntity(BlitzRuntime runtime, int entity, float pitch, float yaw, float roll, int global = 0)
    {
        var e = S(runtime).Entity(entity);
        e.SetRotation(pitch, yaw, roll, global != 0);
        WarnIfNaN(runtime, nameof(RotateEntity), e);
    }

    /// <summary>PointEntity: turns the entity's Z axis towards the target's world position (at its own position: +Z).</summary>
    [BlitzCommand] public static void PointEntity(BlitzRuntime runtime, int entity, int target, float roll = 0)
    {
        var state = S(runtime);
        var e = state.Entity(entity);
        e.PointAt(state.Entity(target), roll);
        WarnIfNaN(runtime, nameof(PointEntity), e);
    }

    /// <summary>AlignToVector: axis 1 is X, 2 is Y, anything else Z; a vector shorter than 1e-6 changes nothing.
    /// (bbAlignToVector has no handle check; Bolt checks, as everywhere.)</summary>
    [BlitzCommand] public static void AlignToVector(BlitzRuntime runtime, int entity, float vector_x, float vector_y, float vector_z, int axis, float rate = 1)
    {
        var e = S(runtime).Entity(entity);
        e.AlignToVector(vector_x, vector_y, vector_z, axis, rate);
        WarnIfNaN(runtime, nameof(AlignToVector), e);
    }

    // ----- getters -----

    [BlitzCommand] public static float EntityX(BlitzRuntime runtime, int entity, int global = 0) =>
        Checked(runtime, nameof(EntityX), S(runtime).Entity(entity).GetX(global != 0), ScaledToZero);

    [BlitzCommand] public static float EntityY(BlitzRuntime runtime, int entity, int global = 0) =>
        Checked(runtime, nameof(EntityY), S(runtime).Entity(entity).GetY(global != 0), ScaledToZero);

    [BlitzCommand] public static float EntityZ(BlitzRuntime runtime, int entity, int global = 0) =>
        Checked(runtime, nameof(EntityZ), S(runtime).Entity(entity).GetZ(global != 0), ScaledToZero);

    [BlitzCommand] public static float EntityPitch(BlitzRuntime runtime, int entity, int global = 0) =>
        Checked(runtime, nameof(EntityPitch), S(runtime).Entity(entity).Pitch(global != 0), ScaledToZero);

    [BlitzCommand] public static float EntityYaw(BlitzRuntime runtime, int entity, int global = 0) =>
        Checked(runtime, nameof(EntityYaw), S(runtime).Entity(entity).Yaw(global != 0), ScaledToZero);

    [BlitzCommand] public static float EntityRoll(BlitzRuntime runtime, int entity, int global = 0) =>
        Checked(runtime, nameof(EntityRoll), S(runtime).Entity(entity).Roll(global != 0), ScaledToZero);

    /// <summary>GetMatElement: rows 0..2 are the world transform's X, Y and Z axes, any row from 3 on is the world position
    /// (bbGetMatElement: <c>row&lt;3 ? m[row][col] : v[col]</c>, confirmed on Blitz3D 1.98 for rows 3, 4 and 9); a
    /// negative row or a column outside 0..2 reads outside the matrix in Blitz3D, so Bolt raises
    /// "GetMatElement index out of range".</summary>
    [BlitzCommand] public static float GetMatElement(BlitzRuntime runtime, int entity, int row, int column)
    {
        var m = S(runtime).Entity(entity).WorldMatrix;
        if (row < 0 || column < 0 || column > 2)
            throw new BlitzRuntimeException("GetMatElement index out of range");
        return Checked(runtime, nameof(GetMatElement), m[Math.Min(row, 3), column], ScaledToZero);
    }

    // ----- queries -----

    /// <summary>The last TFormPoint/Vector/Normal result, read by TFormedX/Y/Z (bbblitz3d.cpp's static <c>tformed</c>:
    /// 0,0,0 until the first one, kept across Graphics3D).</summary>
    sealed class TFormed
    {
        public Vector3 Value;
    }

    /// <summary>Source and destination spaces: 0 is the world, anything else must be an entity (no 3D-mode check, as
    /// bbTFormPoint).</summary>
    static Entity? Space(BlitzRuntime runtime, int handle) => handle == 0 ? null : S(runtime).Entity(handle);

    static void Store(BlitzRuntime runtime, string command, Vector3 result)
    {
        runtime.State<TFormed>().Value = result;
        if (HasNaN(result))
            S(runtime).WarnOnce(command, $"{command} produced NaN: {Degenerate}");
    }

    [BlitzCommand] public static void TFormPoint(BlitzRuntime runtime, float x, float y, float z, int source_entity, int dest_entity) =>
        Store(runtime, nameof(TFormPoint),
            Entity.TFormPoint(new Vector3(x, y, z), Space(runtime, source_entity), Space(runtime, dest_entity)));

    [BlitzCommand] public static void TFormVector(BlitzRuntime runtime, float x, float y, float z, int source_entity, int dest_entity) =>
        Store(runtime, nameof(TFormVector),
            Entity.TFormVector(new Vector3(x, y, z), Space(runtime, source_entity), Space(runtime, dest_entity)));

    [BlitzCommand] public static void TFormNormal(BlitzRuntime runtime, float x, float y, float z, int source_entity, int dest_entity) =>
        Store(runtime, nameof(TFormNormal),
            Entity.TFormNormal(new Vector3(x, y, z), Space(runtime, source_entity), Space(runtime, dest_entity)));

    [BlitzCommand] public static float TFormedX(BlitzRuntime runtime) => runtime.State<TFormed>().Value.X;
    [BlitzCommand] public static float TFormedY(BlitzRuntime runtime) => runtime.State<TFormed>().Value.Y;
    [BlitzCommand] public static float TFormedZ(BlitzRuntime runtime) => runtime.State<TFormed>().Value.Z;

    [BlitzCommand] public static float EntityDistance(BlitzRuntime runtime, int source_entity, int destination_entity)
    {
        var state = S(runtime);
        var from = state.Entity(source_entity);
        return Checked(runtime, nameof(EntityDistance), from.DistanceTo(state.Entity(destination_entity)), ScaledToZero);
    }

    /// <summary>DeltaYaw: the yaw to turn by to face the destination, in [-180,180). (bbDeltaYaw has no handle check; Bolt
    /// checks.)</summary>
    [BlitzCommand] public static float DeltaYaw(BlitzRuntime runtime, int src_entity, int dest_entity)
    {
        var state = S(runtime);
        var from = state.Entity(src_entity);
        return Checked(runtime, nameof(DeltaYaw), from.DeltaYaw(state.Entity(dest_entity)), ScaledToZero);
    }

    [BlitzCommand] public static float DeltaPitch(BlitzRuntime runtime, int src_entity, int dest_entity)
    {
        var state = S(runtime);
        var from = state.Entity(src_entity);
        return Checked(runtime, nameof(DeltaPitch), from.DeltaPitch(state.Entity(dest_entity)), ScaledToZero);
    }

    /// <summary>VectorYaw: needs no 3D mode (bbVectorYaw); 0 for a zero vector.</summary>
    [BlitzCommand] public static float VectorYaw(float x, float y, float z) => Entity.VectorYaw(new Vector3(x, y, z));

    [BlitzCommand] public static float VectorPitch(float x, float y, float z) => Entity.VectorPitch(new Vector3(x, y, z));

    /// <summary>EntityInView: a model when any corner of its mesh's box is in the camera's view volume, another entity when
    /// its position is; hiding is ignored.</summary>
    [BlitzCommand] public static int EntityInView(BlitzRuntime runtime, int entity, int camera)
    {
        var state = S(runtime);
        var e = state.Entity(entity);
        return state.Camera(camera).IsInView(e) ? 1 : 0;
    }

    // ----- state -----

    [BlitzCommand] public static void HideEntity(BlitzRuntime runtime, int entity) => S(runtime).Entity(entity).Hidden = true;

    [BlitzCommand] public static void ShowEntity(BlitzRuntime runtime, int entity) => S(runtime).Entity(entity).Hidden = false;

    [BlitzCommand] public static void NameEntity(BlitzRuntime runtime, int entity, string name) => S(runtime).Entity(entity).Name = name;

    [BlitzCommand] public static string EntityName(BlitzRuntime runtime, int entity) => S(runtime).Entity(entity).Name;

    /// <summary>EntityClass: Blitz3D's class names for the kinds Bolt has ("Pivot", "Light", "Camera", "Listener",
    /// "Sprite", "Terrain", "Plane", "Mirror", "Mesh", "MD2", "BSP"); a copy of a camera, light or terrain is a pivot, as
    /// is any other model that is not a mesh.</summary>
    [BlitzCommand] public static string EntityClass(BlitzRuntime runtime, int entity) => ClassOf(S(runtime).Entity(entity));

    /// <summary>EntityClass's name for an entity.</summary>
    internal static string ClassOf(Entity e) => e switch
    {
        Mirror => "Mirror",
        LightEntity => "Light",
        CameraEntity => "Camera",
        ListenerEntity => "Listener",
        Sprite => "Sprite",
        Terrain => "Terrain",
        Bolt.Scene.Plane => "Plane",
        Model { IsMesh: true } => "Mesh",
        Md2Model => "MD2",
        BspModel => "BSP",
        _ => "Pivot",
    };

    /// <summary>EntityOrder: for models and cameras only ("Entity is not a model or camera").</summary>
    [BlitzCommand] public static void EntityOrder(BlitzRuntime runtime, int entity, int order)
    {
        var e = S(runtime).Entity(entity);
        if (e is not (Model or CameraEntity))
            throw new BlitzRuntimeException("Entity is not a model or camera");
        e.Order = order;
    }

    [BlitzCommand] public static void EntityAlpha(BlitzRuntime runtime, int entity, float alpha) => S(runtime).Model(entity).Alpha = alpha;

    [BlitzCommand] public static void EntityShininess(BlitzRuntime runtime, int entity, float shininess) =>
        S(runtime).Model(entity).Shininess = shininess;

    [BlitzCommand] public static void EntityBlend(BlitzRuntime runtime, int entity, int blend) =>
        S(runtime).Model(entity).Blend = (MaterialBlend)blend;

    [BlitzCommand] public static void EntityFX(BlitzRuntime runtime, int entity, int fx) => S(runtime).Model(entity).Effects = (MaterialEffects)fx;

    [BlitzCommand] public static void EntityAutoFade(BlitzRuntime runtime, int entity, float near, float far) =>
        S(runtime).Model(entity).AutoFade(near, far);

    // ----- NaN warnings -----

    static float Checked(BlitzRuntime runtime, string command, float value, string why)
    {
        if (float.IsNaN(value))
            S(runtime).WarnOnce(command, $"{command} produced NaN: {why}");
        return value;
    }

    /// <summary>After a command that changed <paramref name="entity"/>'s transform: the debug warning when its local
    /// position, scale or rotation became NaN (for example a global setter under a parent scaled to 0 on an axis).
    /// Setters run every frame, so nothing is looked at unless the warning could still be written (debug mode, not
    /// warned yet), and then only the stored fields (<see cref="Entity.TransformHasNaN"/>).</summary>
    internal static void WarnIfNaN(BlitzRuntime runtime, string command, Entity entity)
    {
        var state = S(runtime);
        if (!state.WouldWarn(command))
            return;
        runtime.State<NaNScanCount>().Value++;
        if (entity.TransformHasNaN)
            state.WarnOnce(command, $"{command} produced NaN: {ScaledToZero}");
    }

    /// <summary>How many times the transform setters looked for NaN in this run (for tests).</summary>
    sealed class NaNScanCount
    {
        internal int Value;
    }

    internal static int NaNScans(BlitzRuntime runtime) => runtime.State<NaNScanCount>().Value;

    static bool HasNaN(Vector3 v) => float.IsNaN(v.X) || float.IsNaN(v.Y) || float.IsNaN(v.Z);
}
