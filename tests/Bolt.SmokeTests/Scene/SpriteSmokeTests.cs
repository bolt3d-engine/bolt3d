using System.Numerics;
using Bolt.Scene;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// Sprites on the real GPU: the pixels each view mode covers under a turned camera and the blends LoadSprite chooses,
/// against what real Blitz3D drew (confirmed on Blitz3D 1.98, tools/BlitzOracle, 2026-11-26: the same scenes in a
/// Graphics3D 320,240,0,2 window, read back with ReadPixelFast; not pictures, but which pixels are covered and their
/// colours), plus the two sprite baselines. Opens a window on screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class SpriteSmokeTests(GpuFixture fixture) : IDisposable
{
    private const int Width = 320, Height = 240;
    private readonly string _dir = Directory.CreateTempSubdirectory("bolt-s1-smoke-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private Color[] Render(World w, int width = Width, int height = Height)
    {
        using var rt = RenderTarget.Create(width, height, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        w.Render(f);
        var pixels = new Color[width * height];
        f.ReadPixels(0, 0, width, height, pixels);
        return pixels;
    }

    private static void Near(Color expected, Color actual, string what)
    {
        bool near = Math.Abs(expected.R - actual.R) <= 2 && Math.Abs(expected.G - actual.G) <= 2
            && Math.Abs(expected.B - actual.B) <= 2;
        Assert.True(near, $"Expected {expected} but read {actual} {what}.");
    }

    // ---------------------------------------------------------------- covered pixels per view mode

    /// <summary>
    /// The Blitz program (spans of red > 128 per row, each sprite shown alone):
    /// <code>
    /// cam=CreateCamera() : PositionEntity cam,1,2,-3 : RotateEntity cam,20,30,15
    /// spr(i)=CreateSprite() : EntityColor spr(i),255,0,0 : TFormPoint 0,0,5,cam,0 : PositionEntity spr(i),TFormedX(),TFormedY(),TFormedZ()
    /// ; 2: ScaleEntity 3,3,3 : ScaleSprite 1.5,0.75 : RotateSprite 30 : HandleSprite 0.5,-0.25
    /// ; 3: SpriteViewMode 2 : RotateEntity 30,55,20 : ScaleEntity 1.2,0.8,1 : HandleSprite -0.5,0.5
    /// ; 4: SpriteViewMode 3 : RotateEntity 0,10,25 : ScaleSprite 1.25,1.5
    /// ; 5: SpriteViewMode 4 : RotateSprite 20 : ScaleSprite 1.5,1
    /// ; 6: SpriteViewMode 4 : RotateEntity 30,-40,10 : HandleSprite 0.25,0.5
    /// </code>
    /// </summary>
    private static Sprite Configure(World w, CameraEntity cam, int n)
    {
        var s = w.CreateSprite();
        s.Color = new Color(255, 0, 0);
        var at = Entity.TFormPoint(new Vector3(0, 0, 5), cam, null);
        s.SetPosition(at.X, at.Y, at.Z);
        switch (n)
        {
            case 2:
                s.SetScale(3, 3, 3);
                (s.ScaleX, s.ScaleY, s.Rotation, s.HandleX, s.HandleY) = (1.5f, 0.75f, 30, 0.5f, -0.25f);
                break;
            case 3:
                s.ViewMode = SpriteViewMode.Fixed;
                s.SetRotation(30, 55, 20);
                s.SetScale(1.2f, 0.8f, 1);
                (s.HandleX, s.HandleY) = (-0.5f, 0.5f);
                break;
            case 4:
                s.ViewMode = SpriteViewMode.Upright;
                s.SetRotation(0, 10, 25);
                (s.ScaleX, s.ScaleY) = (1.25f, 1.5f);
                break;
            case 5:
                s.ViewMode = SpriteViewMode.UprightYaw;
                (s.Rotation, s.ScaleX) = (20, 1.5f);
                break;
            case 6:
                s.ViewMode = SpriteViewMode.UprightYaw;
                s.SetRotation(30, -40, 10);
                (s.HandleX, s.HandleY) = (0.25f, 0.5f);
                break;
        }
        return s;
    }

    /// <summary>The pixels Blitz3D covered, from its printed spans (row:first-last).</summary>
    private static bool[] Mask(string printed)
    {
        var mask = new bool[Width * Height];
        foreach (var p in printed.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var colon = p.IndexOf(':');
            var dash = p.IndexOf('-', colon);
            int row = int.Parse(p[..colon]), min = int.Parse(p[(colon + 1)..dash]), max = int.Parse(p[(dash + 1)..]);
            for (int x = min; x <= max; x++) mask[row * Width + x] = true;
        }
        return mask;
    }

    private static bool[] Mask(Color[] pixels) => pixels.Select(c => c.R > 128).ToArray();

    /// <summary>
    /// Every pixel one picture covers and the other does not has a covered neighbour (8 around it) in the other: the
    /// edges are at most one pixel apart. A span-by-span comparison would not do: Direct3D 7 samples a pixel at its
    /// corner (integer coordinates) and OpenGL at its centre, so the whole picture sits half a pixel up and left of
    /// Blitz3D's, which moves the ends of a span on a shallow edge by several pixels in one row (rasterising our
    /// corners with Direct3D's rule gives Blitz3D's spans exactly).
    /// </summary>
    private static List<string> FurtherThanOnePixel(bool[] a, bool[] b, string what)
    {
        var off = new List<string>();
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                if (!a[y * Width + x] || b[y * Width + x] || Near(b, x, y)) continue;
                off.Add($"({x},{y}) {what}");
            }
        return off;

        static bool Near(bool[] m, int x, int y)
        {
            for (int j = Math.Max(0, y - 1); j <= Math.Min(Height - 1, y + 1); j++)
                for (int i = Math.Max(0, x - 1); i <= Math.Min(Width - 1, x + 1); i++)
                    if (m[j * Width + i]) return true;
            return false;
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void Each_view_mode_covers_the_pixels_Blitz3D_covers(int n) => GpuThread.Run(() =>
    {
        using var w = new World();
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.SetPosition(1, 2, -3);
        cam.SetRotation(20, 30, 15);
        cam.ClearColor = Color.Black;
        Configure(w, cam, n);

        var blitz = Mask(BlitzSpans[n - 1]);
        var ours = Mask(Render(w));
        var off = FurtherThanOnePixel(ours, blitz, "covered here, not near Blitz3D's");
        off.AddRange(FurtherThanOnePixel(blitz, ours, "covered by Blitz3D, not near ours"));
        Assert.True(off.Count == 0, $"{off.Count} pixels: " + string.Join("; ", off.Take(20)));
        Assert.InRange(ours.Count(c => c), blitz.Count(c => c) * 0.97, blitz.Count(c => c) * 1.03);
    });

    // ---------------------------------------------------------------- blends of CreateSprite and LoadSprite

    private static WorldTexture Texture(int size, Func<int, int, Color> pixel, TextureFlags flags)
    {
        var t = WorldTexture.Create(size, size, flags);
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = pixel(x, y);
        t.GetFrame()!.SetPixels(0, 0, size, size, pixels);
        return t;
    }

    /// <summary>
    /// The Blitz program: camera at the origin clearing to (40,80,120); a created sprite coloured (200,100,50); LoadSprite
    /// of a 32x16 file of (100,50,25) with the default flags; LoadSprite of a masked file (left half black, right half
    /// (220,30,30)) with flags 4; LoadSprite of a file of (200,100,0) at alpha 128 with flags 2; LoadSprite of a file
    /// with red, green, blue and white quarters (flags 4); the plain file again at EntityAlpha 0.5; a created sprite at
    /// EntityAlpha 0.5. Blitz3D read: (200,100,50) replaced; (140,130,145) added; background where black, (220,30,30)
    /// beside; (120,90,60) alpha blended; the quarters red, green, blue, white from top left as the image; (90,105,133)
    /// (added at half alpha); (120,90,85); 14 triangles; the 32x16 sprite covers 64x64 pixels as a created one.
    /// Here the files are PNG files without alpha written by the test; the alpha texture, which needs an alpha channel, is
    /// made in code and given to CreateSprite(texture, flags), which is what LoadSprite does after loading.
    /// </summary>
    private string ImageFile(int width, int height, Func<int, int, Color> pixel)
    {
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = pixel(x, y);
        var path = Path.Combine(_dir, $"t{Directory.GetFiles(_dir).Length}.png");
        PictureBaseline.WritePng(path, pixels, width, height);
        return path;
    }

    [Fact] public void Created_and_loaded_sprites_blend_as_in_Blitz3D() => GpuThread.Run(() =>
    {
        using var w = new World();
        w.SetDefaultViewport(0, 0, Width, Height);
        w.CreateCamera().ClearColor = new Color(40, 80, 120);
        var plainFile = ImageFile(32, 16, (_, _) => new Color(100, 50, 25));
        var maskedFile = ImageFile(32, 32, (x, _) => x < 16 ? new Color(0, 0, 0) : new Color(220, 30, 30));
        var quartersFile = ImageFile(32, 32, (x, y) => y < 16 ? (x < 16 ? new Color(255, 0, 0) : new Color(0, 255, 0))
            : (x < 16 ? new Color(0, 0, 255) : Color.White));

        var created = w.CreateSprite();
        created.Color = new Color(200, 100, 50);
        created.SetPosition(-3.75f, 1.5f, 5);
        var plain = w.LoadSprite(plainFile)!;
        plain.SetPosition(-1.25f, 1.5f, 5);
        w.LoadSprite(maskedFile, TextureFlags.Masked)!.SetPosition(1.25f, 1.5f, 5);
        var alphaTexture = Texture(32, (_, _) => new Color(200, 100, 0, 128), TextureFlags.Alpha);
        w.CreateSprite(alphaTexture, TextureFlags.Alpha).SetPosition(3.75f, 1.5f, 5);
        alphaTexture.Free();
        w.LoadSprite(quartersFile, TextureFlags.Masked)!.SetPosition(0, -2, 5);
        var halfPlain = w.LoadSprite(plainFile)!;
        halfPlain.Alpha = 0.5f;
        halfPlain.SetPosition(-3.75f, -2, 5);
        var halfCreated = w.CreateSprite();
        halfCreated.Color = new Color(200, 100, 50);
        halfCreated.Alpha = 0.5f;
        halfCreated.SetPosition(3.75f, -2, 5);

        var p = Render(w);
        Color At(int x, int y) => p[y * Width + x];
        const int top = 72;   // 120 - 1.5 * 32
        Near(new Color(200, 100, 50), At(40 - 16, top), "on the created sprite");
        Near(new Color(200, 100, 50), At(40 + 16, top), "on the created sprite");
        Near(new Color(140, 130, 145), At(120 - 16, top), "on the plain loaded sprite (added)");
        Near(new Color(40, 80, 120), At(200 - 16, top), "on the masked sprite's black half");
        Near(new Color(220, 30, 30), At(200 + 16, top), "on the masked sprite's coloured half");
        Near(new Color(120, 90, 60), At(280, top), "on the alpha sprite");
        Near(new Color(255, 0, 0), At(160 - 16, 184 - 16), "top left of the quarters");
        Near(new Color(0, 255, 0), At(160 + 16, 184 - 16), "top right of the quarters");
        Near(new Color(0, 0, 255), At(160 - 16, 184 + 16), "bottom left of the quarters");
        Near(Color.White, At(160 + 16, 184 + 16), "bottom right of the quarters");
        Near(new Color(90, 105, 133), At(40, 184), "on the plain sprite at alpha 0.5");
        Near(new Color(120, 90, 85), At(280, 184), "on the created sprite at alpha 0.5");
        Assert.Equal(14, w.TrianglesRendered);

        // the 32x16 file draws 64x64 pixels, as a created sprite (Blitz3D: 88..151 x 40..103)
        var background = new Color(40, 80, 120);
        int left = Enumerable.Range(80, 80).First(x => At(x, top) != background);
        int right = Enumerable.Range(80, 80).Last(x => At(x, top) != background);
        int up = Enumerable.Range(30, 80).First(y => At(136, y) != background);
        int down = Enumerable.Range(30, 80).Last(y => At(136, y) != background);
        Assert.True(Math.Abs(left - 88) <= 1 && Math.Abs(right - 151) <= 1, $"columns {left}..{right}");
        Assert.True(Math.Abs(up - 40) <= 1 && Math.Abs(down - 103) <= 1, $"rows {up}..{down}");
    });

    [Fact] public void An_additive_sprite_adds_its_colour_to_what_is_behind_it() => GpuThread.Run(() =>
    {
        using var w = new World();
        w.SetDefaultViewport(0, 0, 64, 64);
        w.CreateCamera().ClearColor = Color.Black;
        var wall = w.CreateCube();
        wall.Color = new Color(100, 40, 10);
        wall.Effects = MaterialEffects.FullBright;
        wall.SetScale(10, 10, 0.1f);
        wall.SetPosition(0, 0, 8);
        var glow = w.CreateSprite();
        glow.Color = new Color(50, 100, 200);
        glow.Blend = MaterialBlend.Add;
        glow.SetPosition(0, 0, 5);
        var p = Render(w, 64, 64);
        Near(new Color(150, 140, 210), p[32 * 64 + 32], "where the sprite is over the wall");
        Near(new Color(100, 40, 10), p[2 * 64 + 2], "on the wall beside it");
    });

    // ---------------------------------------------------------------- the shared quad's life

    [Fact] public void The_shared_quad_is_made_on_draw_remade_after_a_release_and_freed_with_the_last_sprite() => GpuThread.Run(() =>
    {
        using var w = new World();
        w.SetDefaultViewport(0, 0, 64, 64);
        w.CreateCamera().ClearColor = Color.Black;
        var a = w.CreateSprite();
        a.SetPosition(0, 0, 5);
        a.Color = new Color(0, 255, 0);
        var b = a.Copy();
        b.SetPosition(-1.5f, 0, 5);
        Assert.False(w.SpriteQuads.HasMeshes);
        Near(new Color(0, 255, 0), Render(w, 64, 64)[32 * 64 + 32], "on the sprite");
        Assert.Equal(4, w.TrianglesRendered);   // one draw of two triangles per sprite
        Assert.True(w.SpriteQuads.HasMeshes);

        w.ReleaseGraphics();
        Assert.False(w.SpriteQuads.HasMeshes);
        Near(new Color(0, 255, 0), Render(w, 64, 64)[32 * 64 + 32], "on the sprite after a release");

        a.Free();
        Assert.True(w.SpriteQuads.HasMeshes);
        b.Free();
        Assert.False(w.SpriteQuads.HasMeshes);
        Assert.Equal(0, w.SpriteQuads.Sprites);
    });

    // ---------------------------------------------------------------- baselines

    private static WorldTexture Glow() => Texture(32, (x, y) =>
    {
        float d = MathF.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f)) / 16;
        var v = (byte)(255 * Math.Clamp(1 - d, 0, 1));
        return new Color(v, v, v);
    }, TextureFlags.Color);

    private static WorldTexture Arrow() => Texture(32, (x, y) =>
        (y < 12 && Math.Abs(x - 15.5f) < y + 1) || (y >= 12 && x >= 11 && x <= 20) ? new Color(250, 220, 60)
        : x < 2 || y < 2 || x > 29 || y > 29 ? new Color(60, 160, 255) : new Color(0, 0, 0, 0), TextureFlags.Color | TextureFlags.Masked);

    /// <summary>The four view modes side by side under a camera pitched down and rolled: free (faces and rolls with
    /// the camera), fixed (turned 30 on its own), upright (stands, faces the camera's direction), upright 2 (turned by
    /// the camera's yaw only); each a masked arrow on a blue frame, over a grey floor.</summary>
    [Fact] public void The_four_view_modes_look_as_recorded() => GpuThread.Run(() =>
    {
        const int width = 256, height = 192;
        using var w = new World();
        w.SetDefaultViewport(0, 0, width, height);
        var cam = w.CreateCamera();
        cam.ClearColor = new Color(20, 24, 40);
        cam.SetPosition(0, 4, -7);
        cam.SetRotation(30, 10, 12);
        var floor = w.CreateCube();
        floor.SetScale(6, 0.05f, 4);
        floor.SetPosition(0, -1.2f, 0);
        floor.Color = new Color(110, 110, 110);
        floor.Effects = MaterialEffects.FullBright;
        var arrow = Arrow();
        var modes = new[] { SpriteViewMode.Free, SpriteViewMode.Fixed, SpriteViewMode.Upright, SpriteViewMode.UprightYaw };
        for (int i = 0; i < 4; i++)
        {
            var s = w.CreateSprite(arrow, TextureFlags.Masked);
            s.ViewMode = modes[i];
            s.SetPosition(-3.3f + i * 2.2f, 0, 0);
            s.SetRotation(0, 30, 0);
            s.ScaleX = s.ScaleY = 0.9f;
        }
        arrow.Free();
        PictureBaseline.Check("sprites-view-modes", Render(w, width, height), width, height);
    });

    /// <summary>Additive glows (a soft round texture loaded the LoadSprite way, flags 1: added) in red, green and blue
    /// overlapping over a checkered wall, one rotated and stretched, one with a handle at its edge; white where all
    /// three add up.</summary>
    [Fact] public void Additive_sprites_over_a_background_look_as_recorded() => GpuThread.Run(() =>
    {
        const int width = 256, height = 192;
        using var w = new World();
        w.SetDefaultViewport(0, 0, width, height);
        var cam = w.CreateCamera();
        cam.ClearColor = new Color(10, 10, 10);
        cam.SetPosition(0, 0, -6);
        var checker = Texture(32, (x, y) => (x / 8 + y / 8) % 2 == 0 ? new Color(90, 90, 90) : new Color(30, 40, 70), TextureFlags.Color);
        var wall = w.CreateCube();
        wall.SetScale(6, 4, 0.1f);
        wall.SetPosition(0, 0, 3);
        wall.SetTexture(checker);
        wall.Effects = MaterialEffects.FullBright;
        var glow = Glow();
        var colours = new[] { new Color(255, 60, 60), new Color(60, 255, 60), new Color(60, 60, 255) };
        for (int i = 0; i < 3; i++)
        {
            var s = w.CreateSprite(glow, TextureFlags.Color);
            s.Color = colours[i];
            s.SetPosition(MathF.Cos(i * 2.094f) * 0.8f, MathF.Sin(i * 2.094f) * 0.8f, 0);
            s.ScaleX = s.ScaleY = 1.6f;
        }
        var stretched = w.CreateSprite(glow, TextureFlags.Color);
        stretched.Color = new Color(255, 200, 80);
        stretched.SetPosition(-3, -1.5f, 0);
        (stretched.ScaleX, stretched.ScaleY, stretched.Rotation) = (1.5f, 0.4f, 30);
        var handled = w.CreateSprite(glow, TextureFlags.Color);
        handled.Color = new Color(80, 200, 255);
        handled.SetPosition(3, -1.5f, 0);
        (handled.HandleX, handled.HandleY) = (1, 1);
        glow.Free();
        checker.Free();
        PictureBaseline.Check("sprites-additive", Render(w, width, height), width, height);
    });

    /// <summary>The spans printed by real Blitz3D for sprites 1..6 (row:first-last of red above 128).</summary>
    private static readonly string[] BlitzSpans =
    [
        "88:128-191 89:128-191 90:128-191 91:128-191 92:128-191 93:128-191 94:128-191 95:128-191 96:128-191 97:128-191 98:128-191 99:128-191 100:128-191 101:128-191 102:128-191 103:128-191 104:128-191 105:128-191 106:128-191 107:128-191 108:128-191 109:128-191 110:128-191 111:128-191 112:128-191 113:128-191 114:128-191 115:128-191 116:128-191 117:128-191 118:128-191 119:128-191 120:128-191 121:128-191 122:128-191 123:128-191 124:128-191 125:128-191 126:128-191 127:128-191 128:128-191 129:128-191 130:128-191 131:128-191 132:128-191 133:128-191 134:128-191 135:128-191 136:128-191 137:128-191 138:128-191 139:128-191 140:128-191 141:128-191 142:128-191 143:128-191 144:128-191 145:128-191 146:128-191 147:128-191 148:128-191 149:128-191 150:128-191 151:128-191",
        "83:165-166 84:163-166 85:161-167 86:159-168 87:158-168 88:156-169 89:154-169 90:152-170 91:151-170 92:149-171 93:147-172 94:146-172 95:144-173 96:142-173 97:140-174 98:139-175 99:137-175 100:135-176 101:133-176 102:132-177 103:130-177 104:128-178 105:126-179 106:125-179 107:123-180 108:121-180 109:120-181 110:118-181 111:116-182 112:114-183 113:113-183 114:111-184 115:109-184 116:107-185 117:106-185 118:104-186 119:102-187 120:100-187 121:99-188 122:97-188 123:95-189 124:94-189 125:92-187 126:90-185 127:88-183 128:87-182 129:85-180 130:83-178 131:84-176 132:84-175 133:85-173 134:85-171 135:86-170 136:87-168 137:87-166 138:88-164 139:88-163 140:89-161 141:89-159 142:90-157 143:91-156 144:91-154 145:92-152 146:92-150 147:93-149 148:94-147 149:94-145 150:95-144 151:95-142 152:96-140 153:96-138 154:97-137 155:98-135 156:98-133 157:99-131 158:99-130 159:100-128 160:100-126 161:101-124 162:102-123 163:102-121 164:103-119 165:103-118 166:104-116 167:104-114 168:105-112 169:106-111 170:106-109 171:107-107",
        "97:200-200 98:196-201 99:192-201 100:188-201 101:184-201 102:180-202 103:176-202 104:172-202 105:168-203 106:164-203 107:160-203 108:156-203 109:152-204 110:148-204 111:143-204 112:139-204 113:139-205 114:140-205 115:140-205 116:140-206 117:141-206 118:141-206 119:141-206 120:141-207 121:142-207 122:142-207 123:142-208 124:143-208 125:143-208 126:143-208 127:143-209 128:144-209 129:144-209 130:144-209 131:145-210 132:145-210 133:145-210 134:145-211 135:146-211 136:146-211 137:146-211 138:146-212 139:147-212 140:147-211 141:147-209 142:148-206 143:148-204 144:148-201 145:148-199 146:149-196 147:149-194 148:149-191 149:150-189 150:150-187 151:150-184 152:150-182 153:151-179 154:151-177 155:151-174 156:152-172 157:152-169 158:152-167 159:152-165 160:153-162 161:153-160 162:153-157 163:153-155",
        "67:189-192 68:183-192 69:176-192 70:170-192 71:163-192 72:157-193 73:150-193 74:144-193 75:137-193 76:131-193 77:124-193 78:118-193 79:114-194 80:114-194 81:114-194 82:114-194 83:114-194 84:114-194 85:115-195 86:115-195 87:115-195 88:115-195 89:115-195 90:115-195 91:116-195 92:116-196 93:116-196 94:116-196 95:116-196 96:116-196 97:116-196 98:117-197 99:117-197 100:117-197 101:117-197 102:117-197 103:117-197 104:118-198 105:118-198 106:118-198 107:118-198 108:118-198 109:118-198 110:118-198 111:119-199 112:119-199 113:119-199 114:119-199 115:119-199 116:119-199 117:120-200 118:120-200 119:120-200 120:120-200 121:120-200 122:120-200 123:120-200 124:121-201 125:121-201 126:121-201 127:121-201 128:121-201 129:121-201 130:122-202 131:122-202 132:122-202 133:122-202 134:122-202 135:122-202 136:122-202 137:123-203 138:123-203 139:123-203 140:123-203 141:123-203 142:123-203 143:124-204 144:124-204 145:124-204 146:124-204 147:124-204 148:124-204 149:125-204 150:125-205 151:125-205 152:125-205 153:125-205 154:125-205 155:125-205 156:126-206 157:126-206 158:126-206 159:126-206 160:126-206 161:126-206 162:127-202 163:127-196 164:127-189 165:127-183 166:127-176 167:127-170 168:127-163 169:128-157 170:128-150 171:128-144 172:128-137 173:128-131",
        "83:209-209 84:198-209 85:188-209 86:177-209 87:166-209 88:155-209 89:144-209 90:133-209 91:122-209 92:111-209 93:108-209 94:109-209 95:109-209 96:109-209 97:109-209 98:109-209 99:110-209 100:110-209 101:110-209 102:110-209 103:110-209 104:111-209 105:111-209 106:111-209 107:111-209 108:111-209 109:112-209 110:112-209 111:112-209 112:112-209 113:112-209 114:113-209 115:113-209 116:113-209 117:113-209 118:113-209 119:114-209 120:114-209 121:114-209 122:114-209 123:115-209 124:115-209 125:115-209 126:115-209 127:115-209 128:116-209 129:116-209 130:116-209 131:116-209 132:116-209 133:117-209 134:117-209 135:117-209 136:117-209 137:117-209 138:118-209 139:118-209 140:118-209 141:118-209 142:118-209 143:119-209 144:119-209 145:119-209 146:119-209 147:120-190 148:120-169 149:120-148 150:120-126",
        "99:140-140 100:139-143 101:139-147 102:138-151 103:138-155 104:137-159 105:137-162 106:136-166 107:136-170 108:135-174 109:135-178 110:134-181 111:134-185 112:133-186 113:133-186 114:132-186 115:132-185 116:131-185 117:130-184 118:130-184 119:129-183 120:129-183 121:128-182 122:128-182 123:127-181 124:127-181 125:126-181 126:126-180 127:125-180 128:125-179 129:124-179 130:124-178 131:123-178 132:123-177 133:122-177 134:122-176 135:121-176 136:121-176 137:120-175 138:120-175 139:119-174 140:119-174 141:118-173 142:118-173 143:117-172 144:116-172 145:116-171 146:115-171 147:115-171 148:114-170 149:114-170 150:115-169 151:116-169 152:118-168 153:120-168 154:121-167 155:123-167 156:124-166 157:126-166 158:128-166 159:129-165 160:131-165 161:133-164 162:134-164 163:136-163 164:137-163 165:139-162 166:141-162 167:142-161 168:144-161 169:146-161 170:147-160 171:149-160 172:150-159 173:152-159 174:154-158 175:155-158 176:157-157",
    ];
}
