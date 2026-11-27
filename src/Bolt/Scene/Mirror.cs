using Bolt.Scene.Geom;

namespace Bolt.Scene;

/// <summary>
/// A mirror, as Blitz3D's (blitz3d/mirror.cpp, an entity with nothing of its own, and world.cpp <c>render</c>): the
/// plane y = 0 of its own space reflects the whole scene for every camera. Before each camera's own pass the scene
/// is drawn once per visible mirror, in entity order, with the camera reflected through that plane
/// (<see cref="Reflect"/>) and triangle winding flipped; as in Blitz3D nothing is clipped at the mirror plane, so
/// what lies below it shows in the reflection too, and a plane (<see cref="Plane"/>) is back-facing there.
/// Unlike Blitz3D the reflection is drawn into a smaller picture (<see cref="World.MirrorScale"/>) that becomes the
/// background of the camera's pass, after its clear: it shares no depth with the camera's pass, so reflected
/// geometry never hides real geometry.
/// </summary>
/// <remarks>Copying a mirror gives a mirror (mirror.h <c>clone</c>; EntityClass "Mirror", confirmed on Blitz3D
/// 1.98).</remarks>
public sealed class Mirror : Entity
{
    internal Mirror(World world) : base(world) => world.MirrorCount++;

    Mirror(Mirror source) : base(source) => World.MirrorCount++;

    /// <inheritdoc/>
    public override Mirror Copy(Entity? parent = null) => (Mirror)base.Copy(parent);

    private protected override Entity Clone() => new Mirror(this);

    /// <summary>The last mirror of the world freed: the renderer's mirror target goes with it.</summary>
    private protected override void OnFreed()
    {
        if (--World.MirrorCount == 0) World.Renderer?.ReleaseMirrorTarget();
    }

    /// <summary>world.cpp <c>render(Camera*, Mirror*)</c>: the camera's render transform reflected through the
    /// mirror's plane, <c>t * scale(1,-1,1) * -t * camera</c> with <c>t</c> the mirror's render transform.</summary>
    internal static BTransform Reflect(BTransform mirror, BTransform camera) =>
        mirror * new BTransform(BMatrix.Scale(1, -1, 1)) * mirror.Inverse() * camera;
}
