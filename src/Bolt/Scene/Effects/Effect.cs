using System.Collections.ObjectModel;

namespace Bolt.Scene;

/// <summary>
/// A camera effect: something done to the picture a camera has drawn, after all its items, inside the camera's
/// rectangle on its target (a glow, a blur, a colour change). Add it to <see cref="CameraEntity.Effects"/>; the effects
/// of a camera run in the list's order, each on the picture the one before left. One effect may be on several cameras,
/// of several worlds. An effect belongs to the program, not to a world: it lives until <see cref="Dispose()"/>, which
/// also takes it off every camera.
/// </summary>
/// <remarks>
/// <para><b>Writing one.</b> Derive from this class, make the effect's shaders in the constructor with
/// <see cref="CreateShader"/> (GLSL that defines <c>vec4 effect(vec2 uv)</c>; see <see cref="EffectShader"/> for what
/// it may use) and draw with them in <see cref="Apply"/>: set the shader's own uniforms from the effect's properties
/// (<see cref="EffectShader.Set(string, float)"/> and its overloads), then call <see cref="EffectPass.Draw"/>. An effect
/// of several passes uses <see cref="EffectPass.Scratch"/> and <see cref="EffectPass.DrawInto"/>.</para>
/// <para>Shader programs are compiled at the first pass that uses them, on the graphics device of that moment, and
/// released by <see cref="Dispose()"/>, by <see cref="ReleaseGraphics"/> and by <see cref="World.ReleaseGraphics"/> of a
/// world that has the effect on a camera; after a release, or on another graphics device, they are compiled again when
/// next used. An effect that is on no camera, or not enabled, costs nothing.</para>
/// <para>Like everything that draws, an effect is used on the graphics thread.</para>
/// </remarks>
public abstract class Effect : IDisposable
{
    readonly List<WeakReference<CameraEntity>> _cameras = [];   // weak: an effect does not keep a camera or its world alive
    readonly List<EffectShader> _shaders = [];

    /// <summary>Whether the effect runs; true by default. A camera whose effects are all switched off (or that has
    /// none) is drawn exactly as a camera without effects.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Whether <see cref="Dispose()"/> was called: the effect is on no camera and cannot be added to one.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>
    /// Changes the picture of one camera: called once per render of each camera the effect is on while it is
    /// <see cref="Enabled"/>, in the order of <see cref="CameraEntity.Effects"/>, after everything of the camera was
    /// drawn. Set the uniforms of the effect's shaders and call <see cref="EffectPass.Draw"/> (once per pass over the
    /// picture); an effect that draws nothing leaves the picture as it was. <paramref name="pass"/> is valid during
    /// this call only. An exception thrown here ends the render and reaches the caller of <see cref="World.Render"/>.
    /// The camera's world cannot be rendered from here (<see cref="World.Render"/>, <see cref="CameraEntity.RenderTo"/>
    /// and <see cref="World.RenderCubeMap(Frame, WorldTexture, System.Numerics.Vector3, Entity?)"/> throw
    /// <see cref="InvalidOperationException"/>): the render in progress holds what they would change.
    /// </summary>
    protected abstract void Apply(EffectPass pass);

    internal void Run(EffectPass pass) => Apply(pass);

    /// <summary>
    /// A shader of this effect from GLSL that defines <c>vec4 effect(vec2 uv)</c>; see <see cref="EffectShader"/> for
    /// the inputs and helpers the text may use. Nothing is compiled here (no graphics device is needed): that happens
    /// at the shader's first pass. The shader belongs to the effect and is released with it. Call it in the
    /// constructor, once per shader.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="body"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">The effect was disposed.</exception>
    protected EffectShader CreateShader(string body)
    {
        ArgumentNullException.ThrowIfNull(body);
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        var shader = new EffectShader(body);
        _shaders.Add(shader);
        return shader;
    }

    /// <summary>Frees the shader programs of this effect; they are compiled again when next used. For a program about
    /// to close its window (graphics device) while keeping the effect.</summary>
    public void ReleaseGraphics() => Cleanup.ForEach(_shaders, s => s.Release());

    /// <summary>On how many cameras the effect is (for tests).</summary>
    internal int CameraCount
    {
        get
        {
            _cameras.RemoveAll(r => !r.TryGetTarget(out _));
            return _cameras.Count;
        }
    }

    /// <summary>How many camera references the effect holds, dead ones included (for tests).</summary>
    internal int CameraReferenceCount => _cameras.Count;

    internal void Attached(CameraEntity camera)
    {
        _cameras.RemoveAll(r => !r.TryGetTarget(out _));   // cameras collected without being freed
        _cameras.Add(new WeakReference<CameraEntity>(camera));
    }

    internal void Detached(CameraEntity camera) =>
        _cameras.RemoveAll(r => !r.TryGetTarget(out var c) || ReferenceEquals(c, camera));

    /// <summary>
    /// Takes the effect off every camera it is on, in every world, and frees its shader programs. Afterwards it cannot
    /// be added to a camera (<see cref="ObjectDisposedException"/>). Disposing it again does nothing. An effect disposed
    /// from inside another effect's <see cref="Apply"/> does not run in that render any more.
    /// </summary>
    public void Dispose()
    {
        if (IsDisposed) return;
        IsDisposed = true;
        GC.SuppressFinalize(this);
        Cleanup.All(
            () =>
            {
                var cameras = _cameras.ToArray();
                _cameras.Clear();
                foreach (var r in cameras)
                    if (r.TryGetTarget(out var camera)) camera.EffectList?.Forget(this);
            },
            () => Cleanup.ForEach(_shaders, s => s.Dispose()),
            () => Dispose(true));
    }

    /// <summary>Called once by <see cref="Dispose()"/>, after the effect left its cameras and its shaders were freed:
    /// a derived effect lets go of what else it holds (an event it listens to, a texture it shares).</summary>
    protected virtual void Dispose(bool disposing)
    {
    }
}

/// <summary><see cref="CameraEntity.Effects"/>: the effects of one camera in the order they run. Each effect is in
/// the list once; the effect is told which cameras it is on.</summary>
internal sealed class CameraEffectList(CameraEntity camera) : Collection<Effect>
{
    /// <summary>Whether an effect of the list is switched on: the camera's passes then go through the scene picture.</summary>
    public bool AnyEnabled
    {
        get
        {
            var items = (List<Effect>)Items;
            for (var i = 0; i < items.Count; i++)
                if (items[i].Enabled) return true;
            return false;
        }
    }

    /// <summary>A disposed effect leaves the list.</summary>
    public void Forget(Effect effect) => ((List<Effect>)Items).Remove(effect);

    /// <summary>The camera was freed: its effects no longer know it.</summary>
    public void CameraFreed()
    {
        var all = Items.ToArray();
        Items.Clear();
        foreach (var e in all) e.Detached(camera);
    }

    void Check(Effect item)
    {
        camera.ThrowIfFreed();
        ArgumentNullException.ThrowIfNull(item);
        ObjectDisposedException.ThrowIf(item.IsDisposed, item);
    }

    protected override void InsertItem(int index, Effect item)
    {
        Check(item);
        if (Contains(item)) return;
        base.InsertItem(index, item);
        item.Attached(camera);
    }

    protected override void SetItem(int index, Effect item)
    {
        Check(item);
        if (Contains(item)) return;
        var old = this[index];
        base.SetItem(index, item);
        old.Detached(camera);
        item.Attached(camera);
    }

    protected override void RemoveItem(int index)
    {
        var old = this[index];
        base.RemoveItem(index);
        old.Detached(camera);
    }

    protected override void ClearItems() => CameraFreed();
}
