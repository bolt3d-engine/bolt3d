using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;
using System.Text;
using Bolt.Scene;
using Bolt.Tests.Scene.Loading;

namespace Bolt.Tests.Scene;

/// <summary>
/// Quake 3 levels as entities (<see cref="World.LoadBsp(string, float, Entity?, string?, bool)"/>, <see cref="BspModel"/>;
/// blitz3d/q3bspmodel.cpp, q3bsprep.cpp): loading and its refusals, the texture search, the render state each surface
/// draws with (lightmaps or vertex glow, the level's own ambient light, the entity brush ignored), culling, copies and
/// the lifetime of the GPU objects on the recording fake device.
/// </summary>
[Collection("GraphicsDevice")]
public sealed class BspModelTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("bolt-bsp-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    static readonly Color WallColour = new(200, 100, 50), FloorColour = new(40, 80, 160);

    string Maps => Path.Combine(_dir, "maps");

    /// <summary>Writes <paramref name="writer"/> (default <see cref="BspWriter.Room"/>) as <c>maps/room.bsp</c>, with
    /// <c>maps/wall.png</c> and <c>maps/floor.png</c> unless told not to.</summary>
    string WriteLevel(BspWriter? writer = null, bool pictures = true)
    {
        Directory.CreateDirectory(Maps);
        var path = Path.Combine(Maps, "room.bsp");
        File.WriteAllBytes(path, (writer ?? BspWriter.Room()).Build());
        if (pictures)
        {
            Pictures.Png(Path.Combine(Maps, "wall.png"), WallColour);
            Pictures.Png(Path.Combine(Maps, "floor.png"), FloorColour);
        }
        return path;
    }

    /// <summary>A world with a camera at the origin looking along +Z (inside the room), far 1000.</summary>
    static (World World, CameraEntity Camera) Scene()
    {
        var w = new World();
        var cam = w.CreateCamera();
        cam.Far = 1000;
        return (w, cam);
    }

    static List<DrawItem> Items(World w) => [.. Assert.Single(w.BuildRenderList(1, 64, 64).Cameras).Items];

    static CombinedBrush Combined(DrawItem item)
    {
        var c = new CombinedBrush();
        item.Source.Combine(item, c);
        return c;
    }

    /// <summary>The combined brush of the item whose texture layer (layer 1 with lightmaps, else 0) is named
    /// <paramref name="picture"/>.</summary>
    static CombinedBrush WithPicture(List<DrawItem> items, string picture) =>
        items.Select(Combined).Single(c => c.Textures.Any(t => t is not null && t.Name.EndsWith(picture, StringComparison.Ordinal)));

    // ------------------------------------------------------------------ loading

    [Fact]
    public void Missing_file_bad_magic_malformed()
    {
        using var w = new World();
        Assert.Null(w.LoadBsp(Path.Combine(_dir, "none.bsp"), 0, null, null, out var problem));
        Assert.Null(problem);

        var junk = Path.Combine(_dir, "junk.bsp");
        File.WriteAllBytes(junk, Encoding.ASCII.GetBytes("not a level at all, just some bytes"));
        Assert.Null(w.LoadBsp(junk, 0, null, null, out problem));
        Assert.Null(problem);

        var cut = Path.Combine(_dir, "cut.bsp");
        File.WriteAllBytes(cut, BspWriter.Room().Build().AsSpan(0, 40).ToArray());
        Assert.Null(w.LoadBsp(cut, 0, null, null, out problem));
        Assert.NotNull(problem);
        Assert.Null(w.LoadBsp(cut));
        Assert.Empty(w.Entities);
    }

    [Fact]
    public void A_level_loads_under_its_parent_and_checks_the_parent_first()
    {
        using var w = new World();
        var path = WriteLevel();
        var p = w.CreatePivot();
        var level = w.LoadBsp(path, 0, p)!;
        Assert.Same(p, level.Parent);
        Assert.Equal(2, level.SurfaceCount);
        Assert.True(level.UseLightmaps);
        Assert.Equal(Vector3.Zero, level.AmbientRgb);
        Assert.Empty(level.Surfaces);

        Assert.Throws<ArgumentNullException>(() => w.LoadBsp(null!));
        p.Free();
        Assert.Throws<ObjectDisposedException>(() => w.LoadBsp(Path.Combine(_dir, "none.bsp"), 0, p));
        using var other = new World();
        Assert.Throws<ArgumentException>(() => w.LoadBsp(path, 0, other.CreatePivot()));
        var freed = w.LoadBsp(path)!;
        freed.Free();
        Assert.Throws<ObjectDisposedException>(() => freed.UseLightmaps = false);
        Assert.Throws<ObjectDisposedException>(() => _ = freed.AmbientRgb);
    }

    // ------------------------------------------------------------------ render state

    [Fact]
    public void Room_draws_two_items()
    {
        var (w, _) = Scene();
        using var _w = w;
        var level = w.LoadBsp(WriteLevel())!;
        var items = Items(w);
        Assert.Equal(2, items.Count);
        foreach (var item in items)
        {
            Assert.Same(level, item.Entity);
            Assert.Same(level, item.Source);
            Assert.Equal(MaterialBlend.Replace, item.Blend);
            Assert.False(item.Transparent);
            Assert.Equal(1, item.Alpha);
            Assert.Equal(level.WorldMatrix, item.Transform);
        }

        foreach (var (picture, colour) in new[] { ("wall.png", WallColour), ("floor.png", FloorColour) })
        {
            var c = WithPicture(items, picture);
            Assert.Equal(2, c.LayerCount);
            var lightmap = c.Textures[0]!;
            Assert.Equal((128, 128), (lightmap.Width, lightmap.Height));
            Assert.Equal(LayerBlend.Add, lightmap.Blend);
            Assert.Equal(TextureFlags.Color | TextureFlags.Mipmap | TextureFlags.ClampU | TextureFlags.ClampV, lightmap.Flags);
            Assert.Equal(TextureCoordSource.Uv0, lightmap.CoordSource);
            var texture = c.Textures[1]!;
            Assert.Equal(Path.Combine(Maps, picture), texture.Name);
            Assert.Equal(TextureCoordSource.Uv1, texture.CoordSource);
            Assert.Equal(LayerBlend.Multiply, texture.Blend);
            // Blitz3D's Texture( name,1 ) goes through the texture filters, whose default adds mipmap
            Assert.Equal(TextureFlags.Color | TextureFlags.Mipmap, texture.Flags);
            Assert.Equal(MaterialEffects.NoDirectionalLights, c.Effects);
            Assert.Equal(Vector3.One, c.Rgb);
            Assert.Equal(1, c.Alpha);
            Assert.Equal(0, c.Shininess);
            Assert.Equal(MaterialBlend.Replace, c.Blend);
            Assert.Equal(MaterialBlend.Replace, c.RequestedBlend);
            Assert.Equal(Vector2.Zero, c.Sway);
            Assert.Equal(Vector3.Zero, c.Ambient);
            Assert.Equal(new[] { 0, 0 }, c.Frames.Take(2).ToArray());
            Assert.All(c.Textures.Skip(2), Assert.Null);
        }
    }

    [Fact]
    public void Texture_flags_follow_the_texture_filters()
    {
        var (w, _) = Scene();
        using var _w = w;
        w.Textures.ClearFilters();
        w.LoadBsp(WriteLevel());
        Assert.Equal(TextureFlags.Color, WithPicture(Items(w), "wall.png").Textures[1]!.Flags);
    }

    /// <summary>The vertices of a surface: lightmap uv in set 0, texture uv in set 1, the file's colour with alpha
    /// 255.</summary>
    [Fact]
    public void Surface_vertices_carry_both_uv_sets_and_the_colour()
    {
        using var w = new World();
        var writer = BspWriter.Room();
        writer.Vertices[0] = writer.Vertices[0] with { TextureUv = new(0.25f, 0.5f), LightmapUv = new(0.75f, 0.125f), A = 7 };
        var level = w.LoadBsp(WriteLevel(writer))!;
        var vertices = level.SurfaceVertices(0);
        Assert.Equal(16, vertices.Length);   // the four walls, four corners each
        Assert.Single(vertices, v => v.TexCoord0 == new Vector2(0.75f, 0.125f) && v.TexCoord1 == new Vector2(0.25f, 0.5f)
                                     && v.Color == new Color(255, 64, 64, 255));
        Assert.All(vertices, v => Assert.Equal(255, v.Color.A));
    }

    [Fact]
    public void Lightmaps_off_uses_glow()
    {
        var (w, _) = Scene();
        using var _w = w;
        var level = w.LoadBsp(WriteLevel())!;
        level.UseLightmaps = false;
        Assert.False(level.UseLightmaps);
        foreach (var picture in new[] { "wall.png", "floor.png" })
        {
            var c = WithPicture(Items(w), picture);
            Assert.Equal(1, c.LayerCount);
            Assert.Equal(Path.Combine(Maps, picture), c.Textures[0]!.Name);
            Assert.Null(c.Textures[1]);
            Assert.Equal(MaterialEffects.NoDirectionalLights | MaterialEffects.VertexGlow, c.Effects);
        }
        level.UseLightmaps = true;
        Assert.Equal(MaterialEffects.NoDirectionalLights, WithPicture(Items(w), "wall.png").Effects);
    }

    [Fact]
    public void A_surface_without_a_lightmap_glows_with_lightmaps_on()
    {
        var (w, _) = Scene();
        using var _w = w;
        var writer = BspWriter.Room();
        for (var f = 4; f < 6; f++) writer.Faces[f] = writer.Faces[f] with { Lightmap = -1 };   // floor and ceiling
        w.LoadBsp(WriteLevel(writer));
        var items = Items(w);
        var floor = WithPicture(items, "floor.png");
        Assert.Equal(MaterialEffects.NoDirectionalLights | MaterialEffects.VertexGlow, floor.Effects);
        Assert.Equal(1, floor.LayerCount);
        Assert.EndsWith("floor.png", floor.Textures[0]!.Name);
        var wall = WithPicture(items, "wall.png");
        Assert.Equal(MaterialEffects.NoDirectionalLights, wall.Effects);
        Assert.Equal(128, wall.Textures[0]!.Width);
    }

    [Fact]
    public void Ambient_reaches_the_combined_brush()
    {
        var (w, _) = Scene();
        using var _w = w;
        var level = w.LoadBsp(WriteLevel())!;
        Assert.Equal(Vector3.Zero, level.AmbientRgb);
        level.AmbientRgb = new Vector3(0.25f, 0.5f, 0.75f);
        Assert.All(Items(w), i => Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), Combined(i).Ambient));
        level.UseLightmaps = false;
        Assert.All(Items(w), i => Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), Combined(i).Ambient));
        level.AmbientRgb = new Vector3(float.NaN, -1, 2);
        Assert.Equal(new Vector3(0, 0, 1), level.AmbientRgb);
        level.AmbientRgb = new Vector3(float.PositiveInfinity, float.NegativeInfinity, 0.5f);
        Assert.Equal(new Vector3(1, 0, 0.5f), level.AmbientRgb);
    }

    [Fact]
    public void Entity_brush_is_ignored()
    {
        var (w, _) = Scene();
        using var _w = w;
        var level = w.LoadBsp(WriteLevel())!;
        string State() => string.Join("|", Items(w).Select(i =>
        {
            var c = Combined(i);
            return $"{i.Blend} {i.Alpha} {i.Transparent} {c.Rgb} {c.Alpha} {c.Shininess} {c.Blend} {c.Effects} {c.LayerCount} " +
                   $"{c.Sway} {c.Ambient} " + string.Join(",", c.Textures.Select(t => t?.Name ?? "-"));
        }));
        var plain = State();
        var texture = WorldTexture.Create(4, 4);
        level.Color = new Color(10, 20, 30);
        level.SetTexture(texture, 0, 0);
        level.SetTexture(texture, 0, 3);
        level.Effects = MaterialEffects.FullBright | MaterialEffects.VertexAlpha;
        level.Blend = MaterialBlend.Add;
        level.Shininess = 1;
        level.Sway = (2, 3);
        Assert.Equal(plain, State());
        level.Alpha = 0.5f;
        Assert.Equal(plain, State());
        level.Alpha = 0;
        Assert.Empty(Items(w));
        texture.Free();
    }

    /// <summary>brush.cpp <c>getBlend</c> on each surface's brush: a masked texture in layer 0 sets the alpha test.
    /// With lightmaps layer 0 is the lightmap, so the level texture's mask sets nothing; glowing, layer 0 is the
    /// texture. A masked texture is not transparent, so the blend stays Replace.</summary>
    [Fact]
    public void A_masked_level_texture_alpha_tests_when_it_is_layer_0()
    {
        var (w, _) = Scene();
        using var _w = w;
        w.Textures.AddFilter("wall", TextureFlags.Masked);
        var level = w.LoadBsp(WriteLevel())!;
        var wall = WithPicture(Items(w), "wall.png");
        Assert.Equal(TextureFlags.Masked, wall.Textures[1]!.Flags & TextureFlags.Masked);
        Assert.Equal(MaterialEffects.NoDirectionalLights, wall.Effects);
        Assert.Equal(MaterialBlend.Replace, wall.Blend);

        level.UseLightmaps = false;
        var items = Items(w);
        wall = WithPicture(items, "wall.png");
        Assert.Equal(MaterialEffects.NoDirectionalLights | MaterialEffects.VertexGlow | Brush.AlphaTestEffect, wall.Effects);
        Assert.Equal(MaterialBlend.Replace, wall.Blend);
        Assert.Equal(MaterialEffects.NoDirectionalLights | MaterialEffects.VertexGlow, WithPicture(items, "floor.png").Effects);
        Assert.All(items, i => Assert.False(i.Transparent));
    }

    /// <summary>brush.cpp <c>getBlend</c>: a surface whose only layer is a transparent texture (alpha flag) blends
    /// with alpha, so its item goes to the transparent queue; with a lightmap under it (two layers) it does not.</summary>
    [Fact]
    public void An_alpha_texture_alone_on_a_surface_blends()
    {
        var (w, _) = Scene();
        using var _w = w;
        w.Textures.AddFilter("wall", TextureFlags.Alpha);
        var writer = BspWriter.Room();
        writer.Faces[0] = writer.Faces[0] with { Lightmap = -1 };   // the +z wall: a surface of its own, one layer
        var level = w.LoadBsp(WriteLevel(writer))!;

        void Check(int alphaItems)
        {
            var items = Items(w);
            Assert.Equal(alphaItems, items.Count(i => i.Transparent));
            foreach (var item in items)
            {
                var c = Combined(item);
                var expected = c.LayerCount == 1 && c.Textures[0]!.Name.EndsWith("wall.png", StringComparison.Ordinal)
                    ? MaterialBlend.Alpha : MaterialBlend.Replace;
                Assert.Equal(expected, c.Blend);
                Assert.Equal(expected, item.Blend);
                Assert.Equal(expected != MaterialBlend.Replace, item.Transparent);
                Assert.Equal(MaterialBlend.Replace, c.RequestedBlend);
            }
        }

        Assert.Equal(3, level.SurfaceCount);
        Check(1);   // the unlit wall; the lit walls have the lightmap in layer 0
        level.UseLightmaps = false;
        Check(2);   // both wall surfaces glow with the texture alone
    }

    // ------------------------------------------------------------------ the texture search

    /// <summary>q3bsprep.cpp createTextures with bbLoadBSP's texture path: each of <c>.tga</c>, <c>.jpg</c>,
    /// <c>.png</c>, <c>.dds</c> in turn, each looked for as the name's last part beside the level, then as written from
    /// the current folder.</summary>
    [Fact]
    public void Texture_search()
    {
        var writer = BspWriter.Room();
        writer.Textures[0] = ("textures/base/wall", 0, BspWriter.ContentsSolid);
        var level = WriteLevel(writer, pictures: false);
        var cwd = Path.Combine(_dir, "cwd");
        var deep = Path.Combine(cwd, "textures", "base");
        Directory.CreateDirectory(deep);

        Pictures.Png(Path.Combine(Maps, "floor.png"), FloorColour);

        string? Found()
        {
            var (w, _) = Scene();
            using var _w = w;
            Assert.NotNull(w.LoadBsp(level, 0, null, cwd));
            var wall = Items(w).Select(Combined).Single(c => c.Textures[1]?.Name.EndsWith("floor.png", StringComparison.Ordinal) != true);
            Assert.Equal(128, wall.Textures[0]!.Width);
            Assert.Equal(wall.Textures[1] is null ? 1 : 2, wall.LayerCount);
            return wall.Textures[1]?.Name;
        }

        Pictures.Png(Path.Combine(Maps, "wall.png"), WallColour);
        Pictures.Png(Path.Combine(deep, "wall.png"), FloorColour);
        Assert.Equal(Path.Combine(Maps, "wall.png"), Found());
        File.Delete(Path.Combine(Maps, "wall.png"));
        Assert.Equal(Path.Combine(deep, "wall.png"), Found());
        File.Delete(Path.Combine(deep, "wall.png"));
        Assert.Null(Found());

        Pictures.Png(Path.Combine(Maps, "wall.png"), WallColour);
        Pictures.Tga(Path.Combine(Maps, "wall.tga"), WallColour);
        Assert.Equal(Path.Combine(Maps, "wall.tga"), Found());
        // a file that cannot be decoded is passed over
        File.WriteAllBytes(Path.Combine(Maps, "wall.tga"), [1, 2, 3]);
        Assert.Equal(Path.Combine(Maps, "wall.png"), Found());
    }

    /// <summary>Only the textures some drawn surface uses are looked for: a real map lists many shaders no face draws
    /// with, each costing up to eight file probes.</summary>
    [Fact]
    public void A_texture_no_surface_uses_is_not_loaded()
    {
        var writer = BspWriter.Room();
        writer.Textures.Add(("spare", 0, BspWriter.ContentsSolid));   // named by no face
        var path = WriteLevel(writer);
        Pictures.Png(Path.Combine(Maps, "spare.png"), WallColour);
        var (w, _) = Scene();
        using var _w = w;
        Assert.NotNull(w.LoadBsp(path));
        Assert.Equal(2, w.Textures.CachedCount);   // wall and floor
        var items = Items(w);
        Assert.NotNull(WithPicture(items, "wall.png"));
        Assert.NotNull(WithPicture(items, "floor.png"));
    }

    /// <summary>Hostile texture names load the level without an exception and leave the wall untextured: a path out of
    /// the level's folder, absolute and network paths (looked for only beside the level, by the name's last part, so no
    /// other machine is contacted), a name filling its 64 bytes with no terminator, characters no file name may have,
    /// and an empty name.</summary>
    [Fact]
    public void Hostile_texture_names_load_untextured()
    {
        string[] names = [@"..\..\secret", @"C:\Windows\x", @"\server\share\x", @"\\server\share\x", "//server/share/x",
            "a<b>c:d\"e|f?g*h\u0001", "", Unterminated];
        foreach (var name in names)
        {
            var writer = BspWriter.Room();
            writer.Textures[0] = (name, 0, BspWriter.ContentsSolid);
            var path = WriteLevel(writer, pictures: false);
            if (name == Unterminated)
            {
                var bytes = File.ReadAllBytes(path);
                var textures = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(8 + BspWriter.LumpTextures * 8));
                Encoding.ASCII.GetBytes(name).CopyTo(bytes, textures);   // all 64 bytes, no zero after them
                File.WriteAllBytes(path, bytes);
            }
            Pictures.Png(Path.Combine(Maps, "floor.png"), FloorColour);
            var (w, _) = Scene();
            using var _w = w;
            Assert.NotNull(w.LoadBsp(path, 0, null, Maps));
            var combined = Items(w).Select(Combined).ToList();
            Assert.Equal(2, combined.Count);
            Assert.Single(combined, c => c.Textures[1] is null);   // the walls
            Assert.NotNull(WithPicture(Items(w), "floor.png"));
            Assert.Equal(1, w.Textures.CachedCount);   // the floor alone
        }
    }

    /// <summary>A texture name of all <see cref="BspWriter.TextureNameSize"/> bytes.</summary>
    static readonly string Unterminated = new('n', BspWriter.TextureNameSize);

    /// <summary>The Blitz layer's compatibility mode: a level's textures stretched to power-of-two sides, as every
    /// texture Blitz3D loads; without it the picture's own size is kept.</summary>
    [Fact]
    public void Textures_take_power_of_two_sides_when_asked()
    {
        var level = WriteLevel();
        Pictures.Png(Path.Combine(Maps, "wall.png"), WallColour, side: 3);
        foreach (var (powerOfTwo, side) in new[] { (false, 3), (true, 4) })
        {
            var (w, _) = Scene();
            using var _w = w;
            Assert.NotNull(w.LoadBsp(level, powerOfTwo: powerOfTwo));
            Assert.Equal(side, WithPicture(Items(w), "wall.png").Textures[1]!.Width);
        }
    }

    // ------------------------------------------------------------------ culling

    [Fact]
    public void Nothing_to_draw_level_loads_and_draws_nothing()
    {
        var (w, _) = Scene();
        using var _w = w;
        var writer = new BspWriter();
        writer.Textures.Add(("sky", BspWriter.FlagSky, BspWriter.ContentsSolid));
        writer.AddQuad(0, -1, new(0, 0, 0), new(0, 10, 0), new(10, 10, 0), new(10, 0, 0));
        writer.Leaves.Add((0, [0]));
        var level = w.LoadBsp(WriteLevel(writer, pictures: false))!;
        Assert.Equal(0, level.SurfaceCount);
        Assert.Empty(Items(w));
        var empty = new BspWriter();
        empty.Leaves.Add((0, []));
        File.WriteAllBytes(Path.Combine(_dir, "empty.bsp"), empty.Build());
        Assert.NotNull(w.LoadBsp(Path.Combine(_dir, "empty.bsp")));
        Assert.Empty(Items(w));
    }

    [Fact]
    public void Hidden_level_and_out_of_view_level_give_no_items()
    {
        var (w, cam) = Scene();
        using var _w = w;
        var level = w.LoadBsp(WriteLevel())!;
        level.Hidden = true;
        Assert.Empty(Items(w));
        level.Hidden = false;
        Assert.Equal(2, Items(w).Count);
        cam.SetPosition(0, 0, -2000);
        cam.SetRotation(0, 180, 0);   // looking away
        Assert.Empty(Items(w));
        level.AutoFade(10, 20);
        cam.SetRotation(0, 0, 0);
        cam.SetPosition(0, 0, -600);   // in view, but faded out
        Assert.Empty(Items(w));
    }

    /// <summary>One quad 300 units ahead (Bolt +Z): a parent turned half round puts it behind the camera, and the cull
    /// uses the transformed box.</summary>
    [Fact]
    public void A_level_turned_by_its_parent_is_culled_with_the_transformed_box()
    {
        var (w, _) = Scene();
        using var _w = w;
        var writer = new BspWriter();
        writer.Textures.Add(("wall", 0, BspWriter.ContentsSolid));
        writer.AddQuad(0, -1, BspWriter.ToQuake(new(-10, -10, 300)), BspWriter.ToQuake(new(-10, 10, 300)),
            BspWriter.ToQuake(new(10, 10, 300)), BspWriter.ToQuake(new(10, -10, 300)));
        writer.Leaves.Add((0, [0]));
        var path = WriteLevel(writer);
        var ahead = w.LoadBsp(path)!;
        Assert.Single(Items(w));
        var parent = w.CreatePivot();
        ahead.Parent = parent;
        parent.SetRotation(0, 180, 0);
        Assert.Empty(Items(w));
        var turned = w.CreatePivot();
        turned.SetRotation(0, 180, 0);
        var behind = w.LoadBsp(path, 0, turned)!;
        behind.SetRotation(0, 180, 0);   // turned back by itself
        Assert.Same(behind, Assert.Single(Items(w)).Entity);
    }

    // ------------------------------------------------------------------ copies and kinds

    [Fact]
    public void Not_a_mesh()
    {
        using var w = new World();
        var warnings = new List<string>();
        w.Warning += (key, _) => warnings.Add(key);
        var level = w.LoadBsp(WriteLevel())!;
        Assert.False(level.IsMeshModel);
        Assert.False(level.IsMesh);
        var copy = Assert.IsType<BspModel>(level.CopyInstance());
        Assert.False(copy.IsInstanced);
        Assert.False(level.IsInstanced);
        level.CopyInstance();
        Assert.Equal(["InstanceOfBspModel"], warnings);
    }

    [Fact]
    public void Copy_shares_the_level()
    {
        var (w, _) = Scene();
        using var _w = w;
        var level = w.LoadBsp(WriteLevel())!;
        var copy = level.Copy();
        Assert.IsType<BspModel>(copy);
        Assert.Equal(2, copy.SurfaceCount);
        copy.UseLightmaps = false;
        Assert.False(level.UseLightmaps);
        level.AmbientRgb = new Vector3(0.5f);
        Assert.Equal(new Vector3(0.5f), copy.AmbientRgb);
        Assert.Equal(4, Items(w).Count);
        level.Free();
        var items = Items(w);
        Assert.Equal(2, items.Count);
        Assert.All(items, i => Assert.Same(copy, i.Entity));
        Assert.Equal(new Vector3(0.5f), Combined(items[0]).Ambient);
    }

    // ------------------------------------------------------------------ GPU objects (fake device)

    const int Size = 64;

    static (World World, FakeGpuDevice Fake, TestFrame Frame, DeviceScope Scope) DeviceScene()
    {
        var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["uLayerInfo"] = 8;
        var tf = new TestFrame(fake, Size, Size);
        var w = new World();
        w.SetDefaultViewport(0, 0, Size, Size);
        w.CreateCamera().Far = 1000;
        return (w, fake, tf, scope);
    }

    /// <summary>The ids in <paramref name="fake"/>'s calls from <paramref name="from"/> on of the lines starting with
    /// <paramref name="verb"/>.</summary>
    static HashSet<int> Ids(FakeGpuDevice fake, int from, string verb) =>
        [.. fake.Calls.Skip(from).Where(c => c.StartsWith(verb + " ", StringComparison.Ordinal))
            .Select(c => int.Parse(c.Split(' ')[1]))];

    static int Count(FakeGpuDevice fake, string line) => fake.Calls.Count(c => c == line);

    [Fact]
    public void Freeing_both_copies_disposes_each_mesh_and_texture_once()
    {
        var (w, fake, tf, scope) = DeviceScene();
        using var s = scope;
        using var f = tf;
        w.Render(tf.Frame);   // the renderer's own objects first

        var before = fake.Calls.Count;
        var level = w.LoadBsp(WriteLevel())!;
        var textures = Ids(fake, before, "SetTextureSampling");
        Assert.Equal(3, textures.Count);   // wall, floor, one lightmap
        var copy = level.Copy();
        copy.Hidden = true;

        before = fake.Calls.Count;
        fake.DrawCalls.Clear();
        w.Render(tf.Frame);
        var meshes = fake.DrawCalls.Select(d => d.VertexBuffer.Id).ToHashSet();
        Assert.Equal(2, meshes.Count);
        Assert.Subset(Ids(fake, before, "UpdateBuffer"), meshes);   // made by this render

        level.Free();
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("Destroy", StringComparison.Ordinal)
                                               && (textures.Contains(int.Parse(c.Split(' ')[1])) || meshes.Contains(int.Parse(c.Split(' ')[1]))));
        copy.Hidden = false;
        fake.DrawCalls.Clear();
        w.Render(tf.Frame);
        Assert.Equal(meshes, fake.DrawCalls.Select(d => d.VertexBuffer.Id).ToHashSet());   // the same meshes, kept

        copy.Free();
        foreach (var id in textures) Assert.Equal(1, Count(fake, $"DestroyTexture {id}"));
        foreach (var id in meshes) Assert.Equal(1, Count(fake, $"DestroyBuffer {id}"));
        w.Dispose();
        foreach (var id in textures) Assert.Equal(1, Count(fake, $"DestroyTexture {id}"));
        foreach (var id in meshes) Assert.Equal(1, Count(fake, $"DestroyBuffer {id}"));
    }

    [Fact]
    public void Releasing_the_graphics_and_clearing_the_world_remake_and_free_the_meshes()
    {
        var (w, fake, tf, scope) = DeviceScene();
        using var s = scope;
        using var f = tf;
        var before = fake.Calls.Count;
        w.LoadBsp(WriteLevel());
        var textures = Ids(fake, before, "SetTextureSampling");
        w.Render(tf.Frame);
        var meshes = fake.DrawCalls.Select(d => d.VertexBuffer.Id).ToHashSet();
        Assert.Equal(2, meshes.Count);

        w.ReleaseGraphics();
        foreach (var id in meshes) Assert.Equal(1, Count(fake, $"DestroyBuffer {id}"));
        foreach (var id in textures) Assert.Equal(0, Count(fake, $"DestroyTexture {id}"));   // textures are not the renderer's
        fake.DrawCalls.Clear();
        w.Render(tf.Frame);   // made again
        var again = fake.DrawCalls.Select(d => d.VertexBuffer.Id).ToHashSet();
        Assert.Equal(2, again.Count);
        Assert.Empty(again.Intersect(meshes));

        w.Clear();
        foreach (var id in again) Assert.Equal(1, Count(fake, $"DestroyBuffer {id}"));
        foreach (var id in meshes) Assert.Equal(1, Count(fake, $"DestroyBuffer {id}"));
        foreach (var id in textures) Assert.Equal(1, Count(fake, $"DestroyTexture {id}"));
        w.Dispose();
    }

    [Fact]
    public void Lightmap_pixels_reach_the_gpu()
    {
        var (w, fake, tf, scope) = DeviceScene();
        using var s = scope;
        using var f = tf;
        var level = w.LoadBsp(WriteLevel())!;
        w.Render(tf.Frame);
        var lightmap = WithPicture(Items(w), "wall.png").Textures[0]!;
        var pixels = lightmap.GetPixels();
        // the room's lightmap: red 64 + x, green 64 + y, blue 128 (gamma 0 maps through Blitz3D's table)
        var expected = Bolt.Scene.Loading.BspFile.GammaTable(0);
        Assert.Equal(new Color(expected[64 + 5], expected[64 + 7], expected[128], 255), pixels[7 * 128 + 5]);
        GC.KeepAlive(level);
        w.Dispose();
    }
}

/// <summary>Small picture files for tests: one colour, 2x2 unless told otherwise.</summary>
internal static class Pictures
{
    public static void Png(string path, Color colour, int side = 2)
    {
        var raw = new byte[(side * 3 + 1) * side];
        for (var y = 0; y < side; y++)
            for (var x = 0; x < side; x++)
            {
                var at = y * (side * 3 + 1) + 1 + x * 3;
                (raw[at], raw[at + 1], raw[at + 2]) = (colour.R, colour.G, colour.B);
            }
        using var compressed = new MemoryStream();
        using (var z = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true)) z.Write(raw);
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, side);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), side);
        header[8] = 8;   // bit depth
        header[9] = 2;   // RGB
        using var file = File.Create(path);
        file.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
        Chunk(file, "IHDR"u8, header);
        Chunk(file, "IDAT"u8, compressed.ToArray());
        Chunk(file, "IEND"u8, []);
    }

    /// <summary>An uncompressed 24-bit TGA (image type 2), rows bottom first.</summary>
    public static void Tga(string path, Color colour)
    {
        const int side = 2;
        var data = new byte[18 + side * side * 3];
        data[2] = 2;
        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(12), side);
        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(14), side);
        data[16] = 24;
        for (var k = 0; k < side * side; k++)
            (data[18 + k * 3], data[19 + k * 3], data[20 + k * 3]) = (colour.B, colour.G, colour.R);
        File.WriteAllBytes(path, data);
    }

    static void Chunk(Stream file, ReadOnlySpan<byte> type, byte[] data)
    {
        Span<byte> four = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(four, data.Length);
        file.Write(four);
        var typed = new byte[4 + data.Length];
        type.CopyTo(typed);
        data.CopyTo(typed, 4);
        file.Write(typed);
        BinaryPrimitives.WriteUInt32BigEndian(four, Crc(typed));
        file.Write(four);
    }

    static uint Crc(byte[] bytes)
    {
        var c = 0xFFFFFFFFu;
        foreach (var b in bytes)
        {
            c ^= b;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
        }
        return c ^ 0xFFFFFFFFu;
    }
}
