using System.Numerics;
using Bolt.Scene.Collision;
using Bolt.Scene.Geom;
using Bolt.Scene.Loading;

namespace Bolt.Scene;

/// <summary>
/// A Quake 2 <c>.md2</c> model (blitz3d/md2model.cpp, md2rep.cpp), made by <see cref="World.LoadMd2"/>: a model with
/// no surfaces of its own that draws one of the file's frames, or a blend of two, and plays them with its own clock
/// (<see cref="AnimateMd2"/>, advanced by <see cref="World.Update"/>). Colour, alpha, blend, effects and textures are
/// the model's (the entity brush; the file's skin names are ignored, as in Blitz3D, so a skin is given with
/// <see cref="Model.SetTexture"/>), and it is queued as any model.
/// </summary>
/// <remarks>
/// <para>Not a mesh model (<see cref="Model.IsMeshModel"/> false; Blitz3D's <c>EntityClass</c> is "MD2"): its surface
/// list stays empty, polygon collisions and picks never hit it, and it is in a camera's view by its position.</para>
/// <para>The clock is separate from the entity animation every entity can have (<see cref="Entity.Animate"/>,
/// <see cref="Entity.AnimTime"/>, ...), as in Blitz3D, where <c>AnimTime</c> of an MD2 model is -1 while
/// <c>MD2AnimTime</c> runs. That is why the members here carry "Md2" in their names.</para>
/// <para>Drawing: the frames are blended in the shader through a morphed engine mesh (<see cref="Mesh.CreateMorphed"/>)
/// holding the two frames around the current time, shared by the model and its copies (as md2rep.cpp's one
/// <c>gxMesh</c>) and filled again when a draw needs another pair. Frames are not tweened by
/// <see cref="World.Capture"/>, as in Blitz3D.</para>
/// </remarks>
public sealed class Md2Model : Model, IDrawSource
{
    const int ModeLoop = 1, ModePingPong = 2, Transition = 0x8000;

    /// <summary>The default brush, combined with the entity's: gives the entity brush alone (md2rep.cpp enqueues the
    /// mesh with the model's render brush). Never changed.</summary>
    static readonly Brush Plain = new();

    static long transitionsStarted;

    Md2Frames? _frames;   // null once freed

    // md2model.h: anim_mode, anim_time, anim_speed, anim_first, anim_last, anim_len, render_t, render_a, render_b,
    // trans_time, trans_speed, trans_verts
    int _animMode;
    float _animTime, _animSpeed;
    int _animFirst, _animLast, _animLen;
    float _renderT;
    int _renderA, _renderB;
    float _transTime, _transSpeed;
    BVector[]? _transCoords, _transNormals;
    long _transStamp;   // which captured pose _transCoords holds (to know when the engine mesh must be filled again)

    /// <summary>md2model.cpp <c>MD2Model( file )</c>: stopped at frame 0.</summary>
    internal Md2Model(World world, Md2Data data) : base(world)
    {
        _frames = new Md2Frames(data);
    }

    /// <summary>md2model.cpp copy constructor: the same frames (one more reference), the model's brush and settings
    /// (<see cref="Model"/>), and a clock of its own, stopped at frame 0.</summary>
    Md2Model(Md2Model source) : base(source)
    {
        _frames = source.Frames;
        _frames.References++;
    }

    private protected override Entity Clone() => new Md2Model(this);

    /// <inheritdoc/>
    public override Md2Model Copy(Entity? parent = null) => (Md2Model)base.Copy(parent);

    /// <summary>Not a mesh model (md2model.h has no <c>getMeshModel</c>).</summary>
    internal override bool IsMeshModel => false;

    Md2Frames Frames
    {
        get { ThrowIfFreed(); return _frames!; }
    }

    /// <summary>The file's frames, shared with the copies (for tests).</summary>
    internal Md2Data FrameData => Frames.Data;

    /// <summary>Releases the brush (as a model), then this model's share of the frames and their engine mesh.</summary>
    private protected override void OnFreed()
    {
        var frames = _frames;
        _frames = null;
        Cleanup.All(() => base.OnFreed(), () => frames?.Release());
    }

    // ------------------------------------------------------------------ the clock (md2model.cpp)

    /// <summary>
    /// Blitz3D's <c>AnimateMD2</c> (md2model.cpp <c>startMD2Anim</c>): plays frames <paramref name="firstFrame"/> to
    /// <paramref name="lastFrame"/> (swapped when the wrong way round, each clamped to the file's frames) in
    /// <paramref name="mode"/> 1 loop, 2 ping-pong, 3 one-shot (0 stops; other values play once and stop at an end),
    /// <paramref name="speed"/> frames per unit of <see cref="World.Update"/>'s elapsed time (negative plays backwards,
    /// starting at the last frame unless looping). With speed 0 or one frame the model shows the first frame and does
    /// not animate. A <paramref name="transition"/> above 0 first blends from the pose being drawn to the new start
    /// over that many updates (whatever their elapsed time), counting as animating. NaN compares as on Blitz3D's x87: a
    /// NaN speed counts as 0 (the model stops at its start), and a NaN time (from a NaN elapsed time) ends a one-shot at
    /// the first frame while loop and ping-pong stay at NaN, animating.
    /// </summary>
    public void AnimateMd2(int mode = 1, float speed = 1, int firstFrame = 0, int lastFrame = 9999, float transition = 0)
    {
        var frames = Frames;
        int first = firstFrame, last = lastFrame;
        if (last < first) (first, last) = (last, first);

        if (first < 0) first = 0;
        else if (first >= frames.Count) first = frames.Count - 1;

        if (last < 0) last = 0;
        else if (last >= frames.Count) last = frames.Count - 1;

        if (transition > 0)
        {
            if (_transCoords is null)
            {
                _transCoords = new BVector[frames.Data.VertexCount];
                _transNormals = new BVector[frames.Data.VertexCount];
            }
            if ((_animMode & Transition) != 0) frames.BlendTowards(_transCoords, _transNormals!, (int)_animTime, _transTime);
            else frames.Blend(_transCoords, _transNormals!, _renderA, _renderB, _renderT);
            _transStamp = Interlocked.Increment(ref transitionsStarted);
            _transSpeed = 1.0f / transition;
            _transTime = 0;
            mode |= Transition;
        }
        else if ((mode & Transition) != 0 && _transCoords is null)
        {
            // A mode with the transition bit given by the program (any negative mode has it): Blitz3D blends from a
            // pose it never kept (no trans_verts yet: it crashes). Keep the pose being drawn instead.
            _transCoords = new BVector[frames.Data.VertexCount];
            _transNormals = new BVector[frames.Data.VertexCount];
            frames.Blend(_transCoords, _transNormals, _renderA, _renderB, _renderT);
            _transStamp = Interlocked.Increment(ref transitionsStarted);
        }

        _animFirst = first;
        _animLast = last;
        _animLen = last - first;
        _animSpeed = speed;
        _animTime = ((mode & 0x7fff) == ModeLoop || _animSpeed >= 0) ? _animFirst : _animLast;
        _animMode = mode;

        if (IsZeroX87(_animSpeed) || _animLen == 0)
        {
            _renderA = _renderB = (int)_animTime;
            _renderT = 0;
            _animMode &= Transition;
        }
    }

    /// <summary>Blitz3D's <c>MD2AnimTime</c>: the current frame, with its fraction; 0 before any
    /// <see cref="AnimateMd2"/> and for a copy.</summary>
    public float Md2AnimTime
    {
        get { ThrowIfFreed(); return _animTime; }
    }

    /// <summary>Blitz3D's <c>MD2AnimLength</c>: the number of frames in the file.</summary>
    public int Md2AnimLength => Frames.Count;

    /// <summary>Blitz3D's <c>MD2Animating</c>: playing or blending a transition.</summary>
    public bool Md2Animating
    {
        get { ThrowIfFreed(); return _animMode != 0; }
    }

    /// <summary>Whether a transition is being blended (for tests).</summary>
    internal bool InTransition => (_animMode & Transition) != 0;

    /// <summary>The frames drawn outside a transition and the blend between them, md2model.cpp's
    /// <c>render_a</c>, <c>render_b</c>, <c>render_t</c> (for tests).</summary>
    internal (int A, int B, float T) DrawnFrames => (_renderA, _renderB, _renderT);

    /// <summary>md2model.cpp <c>animate</c>, after the entity's own animation (<see cref="Entity.Update"/>): a transition
    /// moves on by its step per update; otherwise the time moves by speed times <paramref name="elapsed"/>, wrapping,
    /// bouncing or stopping at the ends, and the drawn pair follows it.</summary>
    private protected override void BeginUpdate(float elapsed)
    {
        if (_animMode == 0) return;
        if ((_animMode & Transition) != 0)
        {
            _transTime += _transSpeed;
            if (_transTime < 1) return;
            _animMode &= ~Transition;
            if (_animMode == 0) return;
        }
        _animTime = _animTime + _animSpeed * elapsed;
        if (BGeom.LessX87(_animTime, _animFirst))   // measured: a NaN time ends a one-shot at the first frame
        {
            switch (_animMode)
            {
                case ModeLoop:
                    _animTime += _animLen;
                    break;
                case ModePingPong:
                    _animTime = _animFirst + (_animFirst - _animTime);
                    _animSpeed = -_animSpeed;
                    break;
                default:
                    _animTime = _animFirst;
                    _animMode = 0;
                    break;
            }
        }
        else if (_animTime >= _animLast)
        {
            switch (_animMode)
            {
                case ModeLoop:
                    _animTime -= _animLen;
                    break;
                case ModePingPong:
                    _animTime = _animLast - (_animTime - _animLast);
                    _animSpeed = -_animSpeed;
                    break;
                default:
                    _animTime = _animLast;
                    _animMode = 0;
                    break;
            }
        }
        _renderA = (int)MathF.Floor(_animTime);
        _renderB = _renderA + 1;
        if (_animMode == ModeLoop && _renderB == _animLast) _renderB = _animFirst;
        _renderT = _animTime - _renderA;
    }

    /// <summary>C++ <c>!x</c> on a float as the Blitz3D 1.98 binary evaluates it on the x87: true for 0 and for NaN
    /// (measured: <c>AnimateMD2 m,1,NaN</c> stops at once at the first frame).</summary>
    static bool IsZeroX87(float x) => !(x < 0 || x > 0);

    // ------------------------------------------------------------------ drawing (md2model.cpp render, md2rep.cpp)

    /// <summary>
    /// What a draw of this model uses (md2model.cpp <c>render</c>): in a transition, the pose kept when it started into
    /// <paramref name="first"/>, the frame the time is at into <paramref name="second"/>, and the transition's progress
    /// returned; otherwise the drawn pair (<see cref="DrawnFrames"/>) and its blend. A frame number outside the file
    /// (only NaN or huge speeds and times give one; Blitz3D reads outside its frames there) is clamped to it.
    /// </summary>
    internal float FillDrawFrames(Span<Vertex3D> first, Span<MorphTarget> second)
    {
        var frames = Frames;
        if (InTransition)
        {
            frames.FillFirst(first, _transCoords!, _transNormals!);
            frames.FillSecond(second, (int)_animTime);
            return _transTime;
        }
        frames.FillFirst(first, _renderA);
        frames.FillSecond(second, _renderB);
        return _renderT;
    }

    /// <summary>Which pose the engine mesh must hold for this model now: the drawn pair, or the transition's kept pose
    /// and target frame.</summary>
    internal (int A, int B, long Transition) DrawKey =>
        InTransition ? (-1, (int)_animTime, _transStamp) : (_renderA, _renderB, 0);

    /// <summary>The blend factor of the draw (<see cref="FillDrawFrames"/>'s result).</summary>
    float Morph => InTransition ? _transTime : _renderT;

    /// <summary>model.cpp <c>doAutoFade</c>, then md2model.cpp <c>render</c>: nothing when the model fades out or the box
    /// around all its frames is outside the view; otherwise one item, queued by the entity brush's blend.</summary>
    private protected override void CollectDrawItems(RenderCollector collector)
    {
        var t = collector.RenderTform(this);
        if (!AutoFadeAlpha(collector.Eye, t.V, out var alpha)) return;
        var frames = Frames;
        if (frames.Data.TriangleCount == 0 || frames.Box.Empty) return;
        if (!new BFrustum(collector.WorldFrustum, t.Inverse()).Cull(frames.Box)) return;
        var combined = collector.Combined;
        Plain.Combine(BrushState, alpha, combined);
        collector.Add(this, null, combined.Blend, alpha, t.ToNumerics());
    }

    void IDrawSource.Combine(in DrawItem item, CombinedBrush into) => Plain.Combine(BrushState, item.Alpha, into);

    Mesh IDrawSource.GetMesh(in DrawItem item, out int triangles)
    {
        var frames = Frames;
        triangles = frames.Data.TriangleCount;
        return frames.MeshFor(this);
    }

    DrawExtras IDrawSource.GetExtras(in DrawItem item) => new(default, Morph);

    /// <summary>MD2 models have no polygons to hit (md2model.cpp has no <c>collide</c>).</summary>
    private protected override bool HitTest(in HitQuery query, ref HitResult result) => false;

    /// <summary>Frees the engine mesh of the frames (shared with the copies; made again when next drawn).</summary>
    private protected override void ReleaseGraphics() => Frames.ReleaseMesh();
}

/// <summary>
/// md2rep.cpp <c>MD2Rep</c> with md2model.cpp's reference count: the file's frames shared by a model and its copies,
/// the box around all frames, and the one morphed engine mesh they all draw, filled with the pair of frames the model
/// being drawn needs.
/// </summary>
internal sealed class Md2Frames
{
    readonly uint[] _indices;
    Mesh? _mesh;
    (int A, int B, long Transition) _filled;
    Vertex3D[]? _first;
    MorphTarget[]? _second;
    Vector3[]? _positions, _normals;

    public Md2Frames(Md2Data data)
    {
        Data = data;
        _indices = new uint[data.Triangles.Length];
        for (var i = 0; i < _indices.Length; i++) _indices[i] = (uint)data.Triangles[i];   // checked by Md2Data
        var box = new BBox();
        if (data.VertexCount > 0)
        {
            box.Update(BVector.FromNumerics(data.BoundsMin));
            box.Update(BVector.FromNumerics(data.BoundsMax));
        }
        Box = box;
    }

    public Md2Data Data { get; }

    /// <summary>md2rep.cpp <c>numFrames</c> (at least 1: <see cref="World.LoadMd2"/> refuses a file without frames).</summary>
    public int Count => Data.FrameCount;

    /// <summary>md2rep.cpp <c>getBox</c>: around every vertex of every frame; empty without vertices.</summary>
    public BBox Box { get; }

    /// <summary>The number of models sharing these frames.</summary>
    public int References = 1;

    /// <summary>The frame number clamped to the file's frames.</summary>
    int Clamp(int frame) => Math.Clamp(frame, 0, Count - 1);

    void Decode(int frame)
    {
        var n = Data.VertexCount;
        _positions ??= new Vector3[n];
        _normals ??= new Vector3[n];
        Data.DecodeFrame(Clamp(frame), _positions, _normals);
    }

    /// <summary>md2rep.cpp <c>render( Vert*, int a, int b, float t )</c>: each vertex <c>(b - a) * t + a</c>, positions
    /// and normals (not normalised).</summary>
    public void Blend(BVector[] coords, BVector[] normals, int a, int b, float t)
    {
        Decode(a);
        var n = Data.VertexCount;
        var pa = new BVector[n];
        var na = new BVector[n];
        for (var k = 0; k < n; k++)
        {
            pa[k] = BVector.FromNumerics(_positions![k]);
            na[k] = BVector.FromNumerics(_normals![k]);
        }
        Decode(b);
        for (var k = 0; k < n; k++)
        {
            var pb = BVector.FromNumerics(_positions![k]);
            var nb = BVector.FromNumerics(_normals![k]);
            coords[k] = (pb - pa[k]) * t + pa[k];
            normals[k] = (nb - na[k]) * t + na[k];
        }
    }

    /// <summary>md2rep.cpp <c>render( Vert*, int frame, float time )</c>: each vertex moved towards that frame,
    /// <c>v += (frame - v) * time</c>.</summary>
    public void BlendTowards(BVector[] coords, BVector[] normals, int frame, float time)
    {
        Decode(frame);
        for (var k = 0; k < Data.VertexCount; k++)
        {
            coords[k] = coords[k] + (BVector.FromNumerics(_positions![k]) - coords[k]) * time;
            normals[k] = normals[k] + (BVector.FromNumerics(_normals![k]) - normals[k]) * time;
        }
    }

    /// <summary>A frame as the first frame of the morphed mesh: position, normal, texture coordinates in set 0 (set 1
    /// zero, md2rep.cpp's static <c>tex_coords[1]</c>), white (gxMesh <c>setVertex</c> without a colour).</summary>
    public void FillFirst(Span<Vertex3D> into, int frame)
    {
        Decode(frame);
        var uv = Data.TexCoords;
        for (var k = 0; k < Data.VertexCount; k++)
            into[k] = new Vertex3D { Position = _positions![k], Normal = _normals![k], Color = Color.White, TexCoord0 = uv[k] };
    }

    /// <summary>A kept pose (a transition's start) as the first frame of the morphed mesh, as <see cref="FillFirst(Span{Vertex3D}, int)"/>.</summary>
    public void FillFirst(Span<Vertex3D> into, BVector[] coords, BVector[] normals)
    {
        var uv = Data.TexCoords;
        for (var k = 0; k < Data.VertexCount; k++)
            into[k] = new Vertex3D
            {
                Position = coords[k].ToNumerics(), Normal = normals[k].ToNumerics(), Color = Color.White, TexCoord0 = uv[k],
            };
    }

    /// <summary>A frame as the second frame of the morphed mesh.</summary>
    public void FillSecond(Span<MorphTarget> into, int frame)
    {
        Decode(frame);
        for (var k = 0; k < Data.VertexCount; k++)
            into[k] = new MorphTarget { Position = _positions![k], Normal = _normals![k] };
    }

    /// <summary>The engine mesh holding the pose <paramref name="model"/> draws now (<see cref="Md2Model.DrawKey"/>),
    /// made on first use and filled again only when the last model drawn needed another pose.</summary>
    public Mesh MeshFor(Md2Model model)
    {
        var key = model.DrawKey;
        if (_mesh is { IsDisposed: false } mesh && _filled == key) return mesh;
        var n = Data.VertexCount;
        _first ??= new Vertex3D[n];
        _second ??= new MorphTarget[n];
        model.FillDrawFrames(_first, _second);
        if (_mesh is { IsDisposed: false })
        {
            _mesh.Update(_first, _indices);
            _mesh.UpdateMorph(_second);
        }
        else
        {
            _mesh = Mesh.CreateMorphed(_first, _second, _indices, dynamic: true);
        }
        _filled = key;
        return _mesh;
    }

    /// <summary>Frees the engine mesh (made again when next drawn).</summary>
    public void ReleaseMesh()
    {
        var mesh = _mesh;
        _mesh = null;
        mesh?.Dispose();
    }

    /// <summary>One model fewer; the last frees the engine mesh.</summary>
    public void Release()
    {
        if (--References > 0) return;
        ReleaseMesh();
    }
}
