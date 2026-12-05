using Silk.NET.OpenGL;

namespace Bolt.Graphics.Gpu.OpenGl;

internal sealed partial class GlDevice
{
    private sealed class TargetRecord
    {
        public int ColorTextureId;       // 0 for a multisampled or depth-only target; the cube for a face target
        public CubeFace? Face;           // face targets only: the cube face drawn into
        public uint ColorRenderbuffer;   // multisampled targets only
        public uint DepthRenderbuffer;   // 0 = none; renderbuffers are shared between contexts
        public int DepthTextureId;       // 0 = none; a Depth24 texture used instead of a depth renderbuffer
    }

    private readonly Dictionary<int, TargetRecord> _targets = new();

    private int _maxSamples = -1;

    /// <summary>GL_MAX_SAMPLES of the context, asked once.</summary>
    public int MaxSamples => _maxSamples >= 0 ? _maxSamples : _maxSamples = Math.Max(1, _gl.GetInteger((GetPName)GLEnum.MaxSamples));

    public GpuHandle CreateMultisampleRenderTarget(int width, int height, int samples, bool withDepth)
    {
        // Multisampled renderbuffers, not multisample textures: those are not in GL ES 3.0.
        var record = new TargetRecord { ColorRenderbuffer = MultisampleRenderbuffer(InternalFormat.Rgba8, width, height, samples) };
        if (withDepth) record.DepthRenderbuffer = MultisampleRenderbuffer(InternalFormat.Depth24Stencil8, width, height, samples);
        var handle = NextHandle();
        _targets.Add(handle.Id, record);
        BuildFramebufferNow(handle, record);
        return handle;
    }

    private uint MultisampleRenderbuffer(InternalFormat format, int width, int height, int samples)
    {
        uint name = _gl.GenRenderbuffer();
        _gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, name);
        _gl.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer, (uint)samples, format, (uint)width, (uint)height);
        _gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, 0);
        return name;
    }

    /// <summary>Builds the framebuffer in the current context now so an incomplete one fails at creation, not mid-frame.</summary>
    private void BuildFramebufferNow(GpuHandle handle, TargetRecord record)
    {
        var s = Cur;
        int previous = s.TargetId;
        try
        {
            GetFramebuffer(s, handle.Id, record);
            CheckGl("creating a render target");
        }
        catch
        {
            DestroyRenderTarget(handle);
            throw;
        }
        finally
        {
            // Building it bound it; go back to whatever the frame was drawing into.
            s.TargetId = -1;
            if (previous >= 0) BindTargetFramebuffer(s, new GpuHandle(previous));
        }
    }

    public void BlitColor(GpuHandle source, int sourceHeight, (int X, int Y, int W, int H) from,
        GpuHandle destination, int destinationHeight, (int X, int Y, int W, int H) to)
    {
        var s = Cur;
        int previous = s.TargetId;
        try
        {
            uint read = FramebufferOf(s, source), draw = FramebufferOf(s, destination);
            _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, read);
            _gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, draw);
            SetScissor(s, null);   // the scissor test applies to blits
            SetColorMask(s, true);   // the colour mask does not, by the specification; not every driver agrees
            // Window and render targets are stored the same way up (see the class remarks): convert each with its own height.
            int fromY = sourceHeight - from.Y - from.H, toY = destinationHeight - to.Y - to.H;
            _gl.BlitFramebuffer(from.X, fromY, from.X + from.W, fromY + from.H, to.X, toY, to.X + to.W, toY + to.H,
                ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest);
            CheckGl("copying pixels between targets");
        }
        finally
        {
            RestoreTarget(s, previous);
        }
    }

    public void BlitDepth(GpuHandle source, GpuHandle destination, int width, int height)
    {
        var s = Cur;
        int previous = s.TargetId;
        try
        {
            uint read = FramebufferOf(s, source), draw = FramebufferOf(s, destination);
            _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, read);
            _gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, draw);
            SetScissor(s, null);   // the scissor test applies to blits
            // By the spec only the pixel ownership and scissor tests affect a blit, so the depth write mask should not
            // matter; it is opened anyway (a cached, cheap state) in case a driver applies it, as Clear needs it opened.
            SetDepthMask(s, true);
            // Depth blits must be whole-pixel (nearest) and, from a multisampled source, the same size: the caller checked.
            _gl.BlitFramebuffer(0, 0, width, height, 0, 0, width, height, ClearBufferMask.DepthBufferBit, BlitFramebufferFilter.Nearest);
            CheckGl("copying depth between targets");
        }
        finally
        {
            RestoreTarget(s, previous);
        }
    }

    /// <summary>Gives drawing (and reading) back the frame's target after a blit bound other framebuffers.</summary>
    private void RestoreTarget(ContextState s, int previous)
    {
        uint current = 0;
        if (previous > 0 && !s.Fbos.TryGetValue(previous, out current)) previous = -1;
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, current);
        s.TargetId = previous;
    }

    /// <summary>The framebuffer of a target (0 = window) in this context; building it may change the bound one.</summary>
    private uint FramebufferOf(ContextState s, GpuHandle target)
    {
        if (!target.IsValid) return 0;
        if (s.Fbos.TryGetValue(target.Id, out uint fbo)) return fbo;
        if (!_targets.TryGetValue(target.Id, out var record))
            throw new InvalidOperationException($"Render target handle {target.Id} does not exist on this device.");
        return GetFramebuffer(s, target.Id, record);
    }

    public GpuHandle CreateRenderTarget(GpuHandle colorTexture, bool withDepth)
    {
        var color = GetTexture(colorTexture);
        var record = new TargetRecord { ColorTextureId = colorTexture.Id };
        if (withDepth)
        {
            record.DepthRenderbuffer = _gl.GenRenderbuffer();
            _gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, record.DepthRenderbuffer);
            _gl.RenderbufferStorage(RenderbufferTarget.Renderbuffer, InternalFormat.Depth24Stencil8, (uint)color.Width, (uint)color.Height);
            _gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, 0);
        }
        color.BottomUp = true;
        var handle = NextHandle();
        _targets.Add(handle.Id, record);
        BuildFramebufferNow(handle, record);
        return handle;
    }

    public GpuHandle CreateDepthTextureRenderTarget(GpuHandle colorTexture, GpuHandle depthTexture)
    {
        var depth = GetTexture(depthTexture);
        if (depth.Format != TextureFormat.Depth24 || depth.IsCube)
            throw new InvalidOperationException($"A render target's depth texture must be Depth24, not {depth.Format}.");
        TextureRecord? color = null;
        if (colorTexture.IsValid)
        {
            color = GetTexture(colorTexture);
            if (color.Format != TextureFormat.Rgba8 || color.IsCube || color.Width != depth.Width || color.Height != depth.Height)
                throw new InvalidOperationException(
                    $"A render target's colour texture must be RGBA8 and the depth texture's size ({depth.Width}x{depth.Height}).");
        }
        var record = new TargetRecord { ColorTextureId = colorTexture.Id, DepthTextureId = depthTexture.Id };
        var handle = NextHandle();
        _targets.Add(handle.Id, record);
        BuildFramebufferNow(handle, record);
        if (color != null) color.BottomUp = true;
        depth.BottomUp = true;
        return handle;
    }

    public void DestroyRenderTarget(GpuHandle target)
    {
        if (!_targets.Remove(target.Id, out var record)) return;
        foreach (var state in _contexts.Values)
        {
            if (!state.Fbos.Remove(target.Id, out uint fbo)) continue;
            if (state.TargetId == target.Id) state.TargetId = -1;
            if (ReferenceEquals(state, _current)) _gl.DeleteFramebuffer(fbo);
            else state.PendingFboDeletes.Add(fbo);
        }
        if (record.DepthRenderbuffer != 0) _gl.DeleteRenderbuffer(record.DepthRenderbuffer);
        if (record.ColorRenderbuffer != 0) _gl.DeleteRenderbuffer(record.ColorRenderbuffer);
    }

    /// <summary>The framebuffer of a render target in this context, built on first use. Leaves it bound.</summary>
    private uint GetFramebuffer(ContextState s, int id, TargetRecord record)
    {
        if (s.Fbos.TryGetValue(id, out uint fbo))
        {
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, fbo);
            return fbo;
        }
        fbo = _gl.GenFramebuffer();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, fbo);
        s.TargetId = -1;
        if (record.ColorRenderbuffer != 0)
            _gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
                RenderbufferTarget.Renderbuffer, record.ColorRenderbuffer);
        else if (record.ColorTextureId != 0)
            _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
                record.Face is { } face ? GlCubeFace(face) : TextureTarget.Texture2D,
                GetTexture(new GpuHandle(record.ColorTextureId)).Name, 0);
        else
        {
            // Depth only: no colour is drawn or read (desktop OpenGL counts a missing colour buffer as incomplete otherwise).
            Span<GLEnum> none = [GLEnum.None];
            _gl.DrawBuffers(1, none);
            _gl.ReadBuffer(ReadBufferMode.None);
        }
        if (record.DepthRenderbuffer != 0)
            _gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthStencilAttachment,
                RenderbufferTarget.Renderbuffer, record.DepthRenderbuffer);
        else if (record.DepthTextureId != 0)
            _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthStencilAttachment,
                TextureTarget.Texture2D, GetTexture(new GpuHandle(record.DepthTextureId)).Name, 0);
        var status = _gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        if (status != GLEnum.FramebufferComplete)
        {
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
            _gl.DeleteFramebuffer(fbo);
            throw new InvalidOperationException($"The graphics driver rejected the render target ({status}). Try a smaller size.");
        }
        s.Fbos.Add(id, fbo);
        return fbo;
    }

    private void BindTargetFramebuffer(ContextState s, GpuHandle target)
    {
        if (!target.IsValid) _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        else
        {
            if (!_targets.TryGetValue(target.Id, out var record))
                throw new InvalidOperationException($"Render target handle {target.Id} does not exist on this device.");
            GetFramebuffer(s, target.Id, record);
        }
        s.TargetId = target.Id;
    }

    public void SetTarget(GpuHandle target, int width, int height)
    {
        var s = Cur;
        if (s.TargetId != target.Id)
        {
            BindTargetFramebuffer(s, target);
            s.TargetWidth = -1;
        }
        if (s.TargetWidth != width || s.TargetHeight != height)
        {
            s.TargetWidth = width;
            s.TargetHeight = height;
            s.ScissorBox = (-1, -1, -1, -1);   // its conversion depends on the height
        }
        ApplyViewport(s, (0, 0, Math.Max(0, width), Math.Max(0, height)));
    }

    public void SetViewport(int x, int y, int width, int height)
    {
        var s = Cur;
        width = Math.Max(0, width);
        height = Math.Max(0, height);
        ApplyViewport(s, (x, s.TargetHeight - y - height, width, height));
    }

    private void ApplyViewport(ContextState s, (int X, int Y, int W, int H) box)
    {
        if (s.ViewportBox == box) return;
        _gl.Viewport(box.X, box.Y, (uint)box.W, (uint)box.H);
        s.ViewportBox = box;
    }

    public void Clear(Color color, bool clearDepth)
    {
        var s = Cur;
        SetScissor(s, null);   // clear always fills the whole target
        SetColorMask(s, true);
        _gl.ClearColor(color.R / 255f, color.G / 255f, color.B / 255f, color.A / 255f);
        var mask = ClearBufferMask.ColorBufferBit;
        if (clearDepth)
        {
            SetDepthMask(s, true);
            mask |= ClearBufferMask.DepthBufferBit;
        }
        _gl.Clear(mask);
        CheckGl("clearing");
    }

    public void ClearViewport(Color? color, bool clearDepth)
    {
        if (color == null && !clearDepth) return;
        var s = Cur;
        SetScissorBox(s, s.ViewportBox);   // OpenGL clears ignore the viewport but honour the scissor
        var mask = default(ClearBufferMask);
        if (color is { } c)
        {
            SetColorMask(s, true);
            _gl.ClearColor(c.R / 255f, c.G / 255f, c.B / 255f, c.A / 255f);
            mask |= ClearBufferMask.ColorBufferBit;
        }
        if (clearDepth)
        {
            SetDepthMask(s, true);
            mask |= ClearBufferMask.DepthBufferBit;
        }
        _gl.Clear(mask);
        CheckGl("clearing the viewport");
    }

    public unsafe void Draw(in DrawCall call)
    {
        if (call.IndexCount <= 0) return;
        var s = Cur;
        var program = GetProgram(call.Shader);
        if (Diagnostics.Enabled)
        {
            CheckAttributes(program, call.Layout);
            if (call.ExtraLayout != null) CheckAttributes(program, call.ExtraLayout);
            if (call.InstanceCount > 0 && call.InstanceLayout != null) CheckAttributes(program, call.InstanceLayout);
        }
        UseProgram(call.Shader.Id, program.Name);
        for (int i = 0; i < call.TextureCount; i++)
        {
            var handle = call.Textures[i];
            BindTexture(s, i, handle.Id, GetTexture(handle));
        }
        for (int i = 0; i < call.CubeTextureCount; i++)
        {
            var handle = call.CubeTextures[i];
            BindTexture(s, CubeUnitBase + i, handle.Id, GetTexture(handle));
        }
        if (call.ShadowTexture.IsValid) BindTexture(s, ShadowUnit, call.ShadowTexture.Id, GetTexture(call.ShadowTexture));
        ApplyState(s, call.State);
        BindVertexArray(s, call);
        var indices = (void*)((nint)call.IndexStart * sizeof(uint));
        if (call.InstanceCount > 0)
        {
            _gl.DrawElementsInstanced(PrimitiveType.Triangles, (uint)call.IndexCount, DrawElementsType.UnsignedInt, indices,
                (uint)call.InstanceCount);
            CheckGl($"drawing {call.InstanceCount} instances");
        }
        else
        {
            _gl.DrawElements(PrimitiveType.Triangles, (uint)call.IndexCount, DrawElementsType.UnsignedInt, indices);
            CheckGl("drawing");
        }
    }

    /// <summary>
    /// Element i of a layout feeds attribute location FirstLocation + i. Once per shader and layout, checks that every
    /// element name the program has is at that location; a name the program lacks (unused or optimised out) is fine.
    /// </summary>
    private void CheckAttributes(ProgramRecord program, VertexLayout layout)
    {
        if (program.CheckedLayouts.Contains(layout)) return;
        for (int i = 0; i < layout.Elements.Count; i++)
        {
            string name = layout.Elements[i].Name;
            int expected = layout.FirstLocation + i;
            int location = _gl.GetAttribLocation(program.Name, name);
            if (location >= 0 && location != expected)
                throw new InvalidOperationException(
                    $"Vertex attribute '{name}' is element {i} of the vertex layout, so the shader must read it from location {expected}, " +
                    $"but the shader has it at location {location}. Add layout(location = {expected}) to its declaration in the vertex shader.");
        }
        program.CheckedLayouts.Add(layout);
    }

    public unsafe void ReadPixels(int x, int y, int width, int height, Span<byte> rgba)
    {
        var s = Cur;
        if (width < 1 || height < 1) return;
        int rowBytes = width * 4;
        if (rgba.Length < rowBytes * height)
            throw new ArgumentException($"Reading {width}x{height} pixels needs {rowBytes * height} bytes.", nameof(rgba));
        fixed (byte* p = rgba)
            _gl.ReadPixels(x, s.TargetHeight - y - height, (uint)width, (uint)height, PixelFormat.Rgba, PixelType.UnsignedByte, p);
        // OpenGL returns the bottom row first; put the top row first.
        FlipRows(rgba[..(rowBytes * height)], rowBytes);
    }

    /// <summary>
    /// Reads a rectangle of a texture (top-left origin, top row first) through a framebuffer bound for reading only (the
    /// render target's own when the texture is one, a temporary one otherwise), so the target being drawn to is not disturbed.
    /// </summary>
    public unsafe void ReadTexturePixels(GpuHandle texture, int x, int y, int width, int height, Span<byte> rgba)
    {
        var record = GetTexture(texture);
        ThrowUnlessRgba8(record);
        if (width < 1 || height < 1) return;
        int rowBytes = width * 4;
        if (rgba.Length < rowBytes * height)
            throw new ArgumentException($"Reading {width}x{height} pixels needs {rowBytes * height} bytes.", nameof(rgba));
        var s = Cur;
        // A render target's colour texture is read through the target's own cached framebuffer; any other texture
        // gets a temporary one.
        int ownerId = 0;
        TargetRecord? owner = null;
        foreach (var (id, t) in _targets)
            if (t.ColorTextureId == texture.Id && t.Face == null) { ownerId = id; owner = t; break; }
        int previousTarget = s.TargetId;
        bool temporary = owner == null;
        uint fbo = 0;
        try
        {
            if (owner != null) fbo = s.Fbos.TryGetValue(ownerId, out uint cached) ? cached : GetFramebuffer(s, ownerId, owner);
            else
            {
                fbo = _gl.GenFramebuffer();
                _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, fbo);
                _gl.FramebufferTexture2D(FramebufferTarget.ReadFramebuffer, FramebufferAttachment.ColorAttachment0,
                    TextureTarget.Texture2D, record.Name, 0);
                var status = _gl.CheckFramebufferStatus(FramebufferTarget.ReadFramebuffer);
                if (status != GLEnum.FramebufferComplete)
                    throw new InvalidOperationException($"The graphics driver cannot read this texture back ({status}).");
            }
            _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, fbo);
            // A render target's texture has the image's bottom row at OpenGL row 0; any other texture has the top row there.
            int glY = record.BottomUp ? record.Height - y - height : y;
            fixed (byte* p = rgba)
                _gl.ReadPixels(x, glY, (uint)width, (uint)height, PixelFormat.Rgba, PixelType.UnsignedByte, p);
            CheckGl("reading texture pixels");
        }
        finally
        {
            // Building the target's framebuffer bound it for drawing too; give drawing back its target.
            if (s.TargetId != previousTarget)
            {
                s.TargetId = previousTarget;
                if (previousTarget == 0) _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
                else if (previousTarget > 0 && s.Fbos.TryGetValue(previousTarget, out uint draw))
                    _gl.BindFramebuffer(FramebufferTarget.Framebuffer, draw);
            }
            // Put the read binding back to match the draw target, then drop the temporary framebuffer.
            uint current = s.TargetId > 0 && s.Fbos.TryGetValue(s.TargetId, out uint f) ? f : 0;
            _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, current);
            if (temporary && fbo != 0) _gl.DeleteFramebuffer(fbo);
        }
        if (record.BottomUp) FlipRows(rgba[..(rowBytes * height)], rowBytes);
    }

    private static void FlipRows(Span<byte> rgba, int rowBytes)
    {
        int height = rgba.Length / rowBytes;
        if (height < 2) return;
        Span<byte> tmp = rowBytes <= 1024 ? stackalloc byte[rowBytes] : new byte[rowBytes];
        for (int top = 0, bottom = height - 1; top < bottom; top++, bottom--)
        {
            var a = rgba.Slice(top * rowBytes, rowBytes);
            var b = rgba.Slice(bottom * rowBytes, rowBytes);
            a.CopyTo(tmp);
            b.CopyTo(a);
            tmp.CopyTo(b);
        }
    }

    private void BindVertexArray(ContextState s, in DrawCall call)
    {
        // The divisor is vertex array state, so an instanced draw has a vertex array of its own (the instance buffer is in
        // the key) and a plain draw of the same geometry never sees per-instance attributes.
        bool instanced = call.InstanceCount > 0 && call.InstanceBuffer.IsValid && call.InstanceLayout != null;
        var key = new VaoKey(call.VertexBuffer.Id, call.IndexBuffer.Id, call.Layout, call.ExtraVertexBuffer.Id, call.ExtraLayout,
            instanced ? call.InstanceBuffer.Id : 0, instanced ? call.InstanceLayout : null);
        if (!s.Vaos.TryGetValue(key, out uint vao))
        {
            var ib = GetBuffer(call.IndexBuffer);
            vao = _gl.GenVertexArray();
            _gl.BindVertexArray(vao);
            s.BoundVao = vao;
            Attributes(call.VertexBuffer, call.Layout);
            if (call.ExtraVertexBuffer.IsValid && call.ExtraLayout != null) Attributes(call.ExtraVertexBuffer, call.ExtraLayout);
            if (instanced) Attributes(call.InstanceBuffer, call.InstanceLayout!, divisor: 1);
            _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, ib.Name);
            s.Vaos.Add(key, vao);
            return;
        }
        if (s.BoundVao == vao) return;
        _gl.BindVertexArray(vao);
        s.BoundVao = vao;
    }

    /// <summary>
    /// Points the bound vertex array's attributes FirstLocation.. at one vertex buffer, as the layout describes. A divisor
    /// of 1 advances them once per instance instead of once per vertex; 0 (the vertex array's own default) is not set.
    /// </summary>
    private unsafe void Attributes(GpuHandle vertexBuffer, VertexLayout layout, uint divisor = 0)
    {
        var vb = GetBuffer(vertexBuffer);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, vb.Name);
        for (int i = 0; i < layout.Elements.Count; i++)
        {
            var (size, type, normalized) = layout.Elements[i].Format switch
            {
                VertexFormat.Float1 => (1, VertexAttribPointerType.Float, false),
                VertexFormat.Float2 => (2, VertexAttribPointerType.Float, false),
                VertexFormat.Float3 => (3, VertexAttribPointerType.Float, false),
                VertexFormat.Float4 => (4, VertexAttribPointerType.Float, false),
                VertexFormat.Byte4Normalized => (4, VertexAttribPointerType.UnsignedByte, true),
                VertexFormat.Byte4 => (4, VertexAttribPointerType.UnsignedByte, false),
                _ => throw new ArgumentOutOfRangeException(nameof(layout)),
            };
            uint location = (uint)(layout.FirstLocation + i);
            _gl.EnableVertexAttribArray(location);
            _gl.VertexAttribPointer(location, size, type, normalized, (uint)layout.Stride, (void*)layout.OffsetOf(i));
            if (divisor != 0) _gl.VertexAttribDivisor(location, divisor);
        }
    }

    private void ApplyState(ContextState s, in RenderState state)
    {
        if (s.Blend != state.Blend)
        {
            switch (state.Blend)
            {
                case BlendMode.None:
                    _gl.Disable(EnableCap.Blend);
                    break;
                case BlendMode.Alpha:
                    _gl.Enable(EnableCap.Blend);
                    // Colour: SRC_ALPHA, ONE_MINUS_SRC_ALPHA. Alpha: ONE, ONE_MINUS_SRC_ALPHA, so an opaque
                    // destination stays opaque and a render target's alpha is the coverage of what was drawn.
                    _gl.BlendFuncSeparate(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha,
                        BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);
                    break;
                case BlendMode.Additive:
                    _gl.Enable(EnableCap.Blend);
                    _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.One);
                    break;
                case BlendMode.Multiply:
                    _gl.Enable(EnableCap.Blend);
                    _gl.BlendFunc(BlendingFactor.DstColor, BlendingFactor.Zero);
                    break;
            }
            s.Blend = state.Blend;
        }

        if (s.Depth != state.Depth)
        {
            if (state.Depth == DepthMode.None) _gl.Disable(EnableCap.DepthTest);
            else
            {
                _gl.Enable(EnableCap.DepthTest);
                _gl.DepthFunc(DepthFunction.Lequal);
            }
            s.Depth = state.Depth;
        }
        if (state.Depth != DepthMode.None) SetDepthMask(s, state.Depth == DepthMode.TestAndWrite);

        if (s.Cull != state.Cull)
        {
            if (state.Cull == CullMode.None) _gl.Disable(EnableCap.CullFace);
            else
            {
                _gl.Enable(EnableCap.CullFace);
                _gl.CullFace(state.Cull == CullMode.Back ? TriangleFace.Back : TriangleFace.Front);
            }
            s.Cull = state.Cull;
        }

        SetColorMask(s, state.ColorWrite);

        if (s.Offset != state.Offset)
        {
            if (state.Offset == default) _gl.Disable(EnableCap.PolygonOffsetFill);
            else
            {
                _gl.Enable(EnableCap.PolygonOffsetFill);
                _gl.PolygonOffset(state.Offset.Factor, state.Offset.Units);
            }
            s.Offset = state.Offset;
        }

        SetScissor(s, state.Scissor);
    }

    private void SetDepthMask(ContextState s, bool write)
    {
        if (s.DepthMask == write) return;
        _gl.DepthMask(write);
        s.DepthMask = write;
    }

    /// <summary>Turns writing of all four colour channels on or off (clears and blits need it on).</summary>
    private void SetColorMask(ContextState s, bool write)
    {
        if (s.ColorMask == write) return;
        _gl.ColorMask(write, write, write, write);
        s.ColorMask = write;
    }

    /// <summary>Applies a top-left scissor rectangle, converted for the current target's height; null disables it.</summary>
    private void SetScissor(ContextState s, Rect? scissor)
    {
        if (scissor is not { } r)
        {
            if (s.ScissorOn != false) _gl.Disable(EnableCap.ScissorTest);
            s.ScissorOn = false;
            return;
        }
        int left = (int)MathF.Round(r.X), top = (int)MathF.Round(r.Y);
        int right = (int)MathF.Round(r.X + r.Width), bottom = (int)MathF.Round(r.Y + r.Height);
        SetScissorBox(s, (left, s.TargetHeight - bottom, Math.Max(0, right - left), Math.Max(0, bottom - top)));
    }

    /// <summary>Enables the scissor with a box in OpenGL (bottom-left) coordinates.</summary>
    private void SetScissorBox(ContextState s, (int X, int Y, int W, int H) box)
    {
        if (s.ScissorOn != true) _gl.Enable(EnableCap.ScissorTest);
        s.ScissorOn = true;
        if (s.ScissorBox == box) return;
        _gl.Scissor(box.X, box.Y, (uint)box.W, (uint)box.H);
        s.ScissorBox = box;
    }
}
