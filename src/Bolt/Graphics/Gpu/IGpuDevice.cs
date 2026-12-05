namespace Bolt.Graphics.Gpu;

/// <summary>
/// The thin seam between the engine and the graphics API. 2D samplers are named uTexture0..uTexture7 (units 0..7), cube
/// samplers uCube0..uCube6 (units 8..14; uCube7 starts on 14 and may be set to any of them), and uShadowAtlas reads unit 15 (a draw's <see cref="DrawCall.ShadowTexture"/>). Cube faces are given as <see cref="CubeFace"/> with pixels top row first; how
/// they are stored and which API face each one is lives in the device (see <see cref="CubeTexture"/> for the contract).
/// </summary>
internal interface IGpuDevice : IDisposable
{
    int MaxCubeTextureSize { get; }                                               // largest side of a cube map
    GpuHandle CreateCubeTexture(int size);                                        // six uninitialised faces, linear filtering, no mipmaps yet
    void UpdateCubeFace(GpuHandle cube, CubeFace face, int x, int y, int width, int height, ReadOnlySpan<byte> rgba);   // top-left origin, top row first
    void ReadCubeFacePixels(GpuHandle cube, CubeFace face, int x, int y, int width, int height, Span<byte> rgba);       // top-left origin, top row first; leaves the current target alone
    GpuHandle CreateCubeFaceRenderTarget(GpuHandle cube, CubeFace face, bool withDepth);   // draws into one face (level 0); its own depth renderbuffer
    // GenerateMipmaps and DestroyTexture take cube handles too.
    int MaxTextureSize { get; }                                                   // largest width or height of a texture
    float MaxAnisotropy { get; }                                                  // largest texture anisotropy; 1 where unsupported
    int MaxVertexUniformVectors { get; }                                          // vec4 uniform slots a vertex shader can have
    int MaxVertexAttributes { get; }                                              // vertex attribute locations (GL_MAX_VERTEX_ATTRIBS, 16 at least)
    GpuHandle CreateTexture(in TextureDesc desc, ReadOnlySpan<byte> rgba);        // empty span = uninitialised; pixels for Rgba8 only
    void UpdateTexture(GpuHandle texture, int x, int y, int width, int height, ReadOnlySpan<byte> rgba);   // Rgba8 only
    void SetTextureSampling(GpuHandle texture, TextureFilter filter, TextureWrap wrapU, TextureWrap wrapV, float anisotropy);
    void SetTextureCompare(GpuHandle texture, bool compare);                      // Depth24 only: LEQUAL comparison, linear filtering while on
    // A top-down Rgba8 texture becomes bottom-up (IsTextureBottomUp true) keeping its picture: its rows are flipped in place.
    // Already bottom-up: nothing happens. Used before an existing texture becomes a render target's colour texture.
    void MakeTextureBottomUp(GpuHandle texture);
    void GenerateMipmaps(GpuHandle texture);
    void DestroyTexture(GpuHandle texture);
    GpuHandle CreateShader(string vertexSource, string fragmentSource);           // throws ShaderException
    void SetUniform(GpuHandle shader, string name, UniformKind kind, ReadOnlySpan<float> values);
    int UniformArrayLength(GpuHandle shader, string name);                        // elements from name on ("a" or "a[k]"); 0 = no such uniform
    void SetUniformArray(GpuHandle shader, string name, UniformKind kind, ReadOnlySpan<float> values);   // whole elements, from name on
    void DestroyShader(GpuHandle shader);
    GpuHandle CreateBuffer(BufferKind kind, int sizeInBytes, bool dynamic);
    void UpdateBuffer(GpuHandle buffer, ReadOnlySpan<byte> data);                 // may grow the buffer
    void ReadBuffer(GpuHandle buffer, Span<byte> destination);                    // the first destination.Length bytes; waits for the GPU
    void DestroyBuffer(GpuHandle buffer);
    GpuHandle CreateRenderTarget(GpuHandle colorTexture, bool withDepth);         // marks the colour texture bottom-up (no flip)
    // Draws depth into a Depth24 texture (marked bottom-up); colourTexture default = depth only, no colour output.
    GpuHandle CreateDepthTextureRenderTarget(GpuHandle colorTexture, GpuHandle depthTexture);
    int MaxSamples { get; }                                                       // most samples a multisampled target can have; 1 or less = none
    GpuHandle CreateMultisampleRenderTarget(int width, int height, int samples, bool withDepth);   // colour (and depth) in multisampled renderbuffers
    void DestroyRenderTarget(GpuHandle target);
    // Copies colour between targets (default handle = window), rectangles top-left with each side's own height; resolves
    // a multisampled source. Nearest-pixel when sizes differ. The caller has checked the GL rules (see Frame.Blit).
    // Leaves the current target, viewport and scissor as the frame expects them.
    void BlitColor(GpuHandle source, int sourceHeight, (int X, int Y, int W, int H) from,
        GpuHandle destination, int destinationHeight, (int X, int Y, int W, int H) to);
    // Copies the whole depth of one target into another of the same size (default handle = window), nearest; resolves a
    // multisampled source. The caller has checked sizes and samples. Leaves the current target, viewport and scissor alone.
    void BlitDepth(GpuHandle source, GpuHandle destination, int width, int height);
    void SetTarget(GpuHandle target, int width, int height);                      // default handle = window; resets the viewport to the whole target
    void SetViewport(int x, int y, int width, int height);                        // current target, top-left origin
    bool IsTextureBottomUp(GpuHandle texture);                                    // true when row 0 in GPU memory is the image's bottom row
    void Clear(Color color, bool clearDepth);                                     // the whole current target
    void ClearViewport(Color? color, bool clearDepth);                            // the current viewport's rectangle only; null colour = keep colour
    void Draw(in DrawCall call);                                                  // InstanceCount > 0: that many copies, InstanceLayout's attributes advancing per copy
    void ReadPixels(int x, int y, int width, int height, Span<byte> rgba);        // current target, top-left origin
    void ReadTexturePixels(GpuHandle texture, int x, int y, int width, int height, Span<byte> rgba);   // top-left origin, top row first, whatever IsTextureBottomUp says; leaves the current target alone
}
