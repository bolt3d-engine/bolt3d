using System.Numerics;
using Bolt.Scene;

namespace Bolt.Tests.Scene;

/// <summary>
/// Which surfaces <see cref="MeshOps.AddMesh"/> merges and <see cref="Model.FindSurface"/> finds: Blitz3D compares the
/// whole render state byte by byte (meshmodel.cpp <c>findSurface</c>, brush.cpp <c>operator&lt;</c> over gxscene.h
/// <c>RenderState</c>): colour, shininess, alpha, effective blend, effects, and per layer the frame, the texture's
/// matrix (none until the texture is ever scaled, moved or rotated; then that texture's own), its blend and its
/// coordinate set. Confirmed on Blitz3D 1.98 (tools/BlitzOracle, 2026-11-27) with <see cref="Program"/>.
/// </summary>
public sealed class SurfaceMergeTests : IDisposable
{
    /// <summary>The probe; <c>Try</c> prints the label, CountSurfaces after AddMesh, and whether FindSurface found
    /// the second brush's surface in the first mesh before it.</summary>
    const string Program = """
        Graphics3D 320,240,0,2
        Function Tri(s)
        	a=AddVertex(s,0,0,0) : b=AddVertex(s,0,1,0) : c=AddVertex(s,1,0,0)
        	AddTriangle s,a,b,c
        End Function
        Function Try(label$,ba,bb)
        	ma=CreateMesh() : sa=CreateSurface(ma,ba) : Tri(sa)
        	mb=CreateMesh() : sb=CreateSurface(mb,bb) : Tri(sb)
        	f=FindSurface(ma,bb)<>0
        	AddMesh mb,ma
        	Print label+" "+CountSurfaces(ma)+" "+f
        	FreeEntity ma : FreeEntity mb
        End Function
        Function TexBrush(t)
        	b=CreateBrush() : BrushTexture b,t
        	Return b
        End Function

        t1=LoadTexture("t.bmp")
        b1=TexBrush(t1)
        Try("same",b1,TexBrush(t1))
        t2=LoadTexture("t.bmp")
        Try("twoloads",b1,TexBrush(t2))
        TextureBlend t2,3
        Try("blend3",b1,TexBrush(t2))
        TextureBlend t2,2
        Try("blend2back",b1,TexBrush(t2))
        TextureCoords t2,1
        Try("coords1",b1,TexBrush(t2))
        TextureCoords t2,0
        Try("coords0back",b1,TexBrush(t2))
        FreeTexture t2

        t2=LoadTexture("t.bmp")
        ScaleTexture t2,1,1
        Try("scale11",b1,TexBrush(t2))
        FreeTexture t2
        t2=LoadTexture("t.bmp")
        PositionTexture t2,0.5,0
        Try("pos",b1,TexBrush(t2))
        FreeTexture t2
        t2=LoadTexture("t.bmp")
        RotateTexture t2,30
        Try("rot",b1,TexBrush(t2))
        FreeTexture t2

        t3=LoadTexture("t.bmp") : ScaleTexture t3,2,2
        b3=TexBrush(t3)
        Try("scaledsame",b3,TexBrush(t3))
        t4=LoadTexture("t.bmp") : ScaleTexture t4,2,2
        Try("scaledtwo",b3,TexBrush(t4))

        ; scaled after the surfaces exist
        t5=LoadTexture("t.bmp")
        b5=TexBrush(t5)
        ma=CreateMesh() : sa=CreateSurface(ma,b1) : Tri(sa)
        mb=CreateMesh() : sb=CreateSurface(mb,b5) : Tri(sb)
        ScaleTexture t5,3,3
        AddMesh mb,ma
        Print "scaledlater "+CountSurfaces(ma)
        FreeEntity ma : FreeEntity mb

        ; layer 1 differs only in blend
        t6=LoadTexture("t.bmp") : TextureBlend t6,3
        bx=CreateBrush() : BrushTexture bx,t1,0,0 : BrushTexture bx,t1,0,1
        by=CreateBrush() : BrushTexture by,t1,0,0 : BrushTexture by,t6,0,1
        Try("layer1blend",bx,by)

        ; brush properties
        bp=CreateBrush()
        bq=CreateBrush() : BrushColor bq,255,255,254
        Try("color",bp,bq)
        bq=CreateBrush() : BrushAlpha bq,0.5
        Try("alpha",bp,bq)
        bq=CreateBrush() : BrushShininess bq,0.5
        Try("shine",bp,bq)
        bq=CreateBrush() : BrushBlend bq,3
        Try("bblend",bp,bq)
        bq=CreateBrush() : BrushBlend bq,1
        Try("bblend1",bp,bq)
        bq=CreateBrush() : BrushFX bq,1
        Try("fx",bp,bq)
        bq=CreateBrush() : BrushColor bq,255,255,255 : BrushAlpha bq,1
        Try("plain",bp,bq)
        End
        """;

    /// <summary>What <see cref="Program"/> printed on Blitz3D 1.98 (t.bmp a 4x4 24-bit image).</summary>
    const string Printed = """
        same 1 1
        twoloads 1 1
        blend3 2 0
        blend2back 1 1
        coords1 2 0
        coords0back 1 1
        scale11 2 0
        pos 2 0
        rot 2 0
        scaledsame 1 1
        scaledtwo 2 0
        scaledlater 2
        layer1blend 2 0
        color 2 0
        alpha 2 0
        shine 2 0
        bblend 2 0
        bblend1 1 1
        fx 2 0
        plain 1 1
        """;

    readonly string _dir = Directory.CreateTempSubdirectory("bolt-merge-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    [Fact]
    public void Surfaces_merge_only_when_their_whole_render_state_is_equal()
    {
        var file = Path.Combine(_dir, "t.bmp");
        var bmp = new byte[102];
        bmp[0] = (byte)'B'; bmp[1] = (byte)'M';
        BitConverter.GetBytes(102).CopyTo(bmp, 2);
        BitConverter.GetBytes(54).CopyTo(bmp, 10);
        BitConverter.GetBytes(40).CopyTo(bmp, 14);
        BitConverter.GetBytes(4).CopyTo(bmp, 18);
        BitConverter.GetBytes(4).CopyTo(bmp, 22);
        BitConverter.GetBytes((ushort)1).CopyTo(bmp, 26);
        BitConverter.GetBytes((ushort)24).CopyTo(bmp, 28);
        for (var i = 54; i < 102; i++) bmp[i] = (byte)(i * 37 % 256);
        File.WriteAllBytes(file, bmp);

        using var w = new World();
        var output = new List<string>();
        WorldTexture Load() => w.Textures.Load(file, w.Textures.Filter(file, TextureFlags.Color));
        static Brush TexBrush(WorldTexture t)
        {
            var b = new Brush();
            b.SetTexture(t);
            return b;
        }
        static void Tri(Surface s) => s.AddTriangle(s.AddVertex(0, 0, 0), s.AddVertex(0, 1, 0), s.AddVertex(1, 0, 0));
        void Try(string label, Brush ba, Brush bb)
        {
            var ma = w.CreateModel();
            Tri(ma.CreateSurface(ba));
            var mb = w.CreateModel();
            Tri(mb.CreateSurface(bb));
            var found = ma.FindSurface(bb) is not null;
            MeshOps.AddMesh(mb, ma);
            output.Add($"{label} {ma.Surfaces.Count} {(found ? 1 : 0)}");
            ma.Free();
            mb.Free();
        }

        var t1 = Load();
        var b1 = TexBrush(t1);
        Try("same", b1, TexBrush(t1));
        var t2 = Load();
        Try("twoloads", b1, TexBrush(t2));
        t2.Blend = (LayerBlend)3;
        Try("blend3", b1, TexBrush(t2));
        t2.Blend = (LayerBlend)2;
        Try("blend2back", b1, TexBrush(t2));
        t2.CoordSet = 1;
        Try("coords1", b1, TexBrush(t2));
        t2.CoordSet = 0;
        Try("coords0back", b1, TexBrush(t2));
        t2.Free();

        t2 = Load();
        t2.Scale = Vector2.One;
        Try("scale11", b1, TexBrush(t2));
        t2.Free();
        t2 = Load();
        t2.Position = new Vector2(0.5f, 0);
        Try("pos", b1, TexBrush(t2));
        t2.Free();
        t2 = Load();
        t2.RotationDegrees = 30;
        Try("rot", b1, TexBrush(t2));
        t2.Free();

        var t3 = Load();
        t3.Scale = new Vector2(2, 2);
        var b3 = TexBrush(t3);
        Try("scaledsame", b3, TexBrush(t3));
        var t4 = Load();
        t4.Scale = new Vector2(2, 2);
        Try("scaledtwo", b3, TexBrush(t4));

        var t5 = Load();
        var b5 = TexBrush(t5);
        var a = w.CreateModel();
        Tri(a.CreateSurface(b1));
        var b = w.CreateModel();
        Tri(b.CreateSurface(b5));
        t5.Scale = new Vector2(3, 3);
        MeshOps.AddMesh(b, a);
        output.Add($"scaledlater {a.Surfaces.Count}");
        a.Free();
        b.Free();

        var t6 = Load();
        t6.Blend = (LayerBlend)3;
        var bx = new Brush();
        bx.SetTexture(t1, 0, 0);
        bx.SetTexture(t1, 0, 1);
        var by = new Brush();
        by.SetTexture(t1, 0, 0);
        by.SetTexture(t6, 0, 1);
        Try("layer1blend", bx, by);

        var bp = new Brush();
        Try("color", bp, new Brush(new Color(255, 255, 254)));
        Try("alpha", bp, new Brush { Alpha = 0.5f });
        Try("shine", bp, new Brush { Shininess = 0.5f });
        Try("bblend", bp, new Brush { Blend = (MaterialBlend)3 });
        Try("bblend1", bp, new Brush { Blend = (MaterialBlend)1 });
        Try("fx", bp, new Brush { Effects = (MaterialEffects)1 });
        Try("plain", bp, new Brush(new Color(255, 255, 255)) { Alpha = 1 });

        Assert.Equal(Printed.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), output);
    }
}
