namespace Bolt;

internal sealed partial class ClassicShader
{
    /// <summary>
    /// The camera's clip plane (<see cref="Camera.ClipPlane"/>, <see cref="ShaderFeatures.ClipPlane"/>): on for every
    /// draw of a camera that has one, whatever else the draw is (lit either way, cube, skinned, morphed, instanced or
    /// depth only). Each pixel whose interpolated world position lies on the plane's far side
    /// (<c>dot(p, plane.xyz) + plane.w &lt; 0</c>) is dropped once the layers are done, so the cut is exact to the pixel
    /// at any angle and needs no <c>gl_ClipDistance</c>. A plane with a NaN in it drops nothing (the comparison is false).
    /// </summary>
    internal static readonly ShaderPiece ClipPlanePiece = new(ShaderFeatures.ClipPlane,
        IsOn: context => context.Camera.ClipPlane.HasValue,
        FragmentDeclarations: "uniform vec4 clipPlane;   // world plane: xyz the normal, w the offset",
        FragmentStart: "if (dot(vWorldPosition, clipPlane.xyz) + clipPlane.w < 0.0) dropped = true;",
        Send: (uniforms, context) => uniforms.Set("clipPlane", context.Camera.ClipPlane!.Value));
}
