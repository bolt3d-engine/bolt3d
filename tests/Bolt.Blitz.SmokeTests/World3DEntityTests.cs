using System.Globalization;
using Bolt.Blitz.Oracle;
using Bolt.Scene;

namespace Bolt.Blitz.SmokeTests;

/// <summary>
/// The entity commands (Task B2) as Blitz programs after <c>Graphics3D 320,240,0,2</c>. Every printed value was confirmed
/// on Blitz3D 1.98 (tools/BlitzOracle, 2026-11-26); with BOLT_ORACLE=1 each program runs on real Blitz3D again and both
/// outputs are checked against the recorded one. The value sets are those of the world layer's EntityTests (W2): the
/// parent p at 3,-2,5 turned 30,45,60 and scaled 2,0.5,1.5, its child c at 1,2,3 turned 10,20,30 and scaled 2,3,4, the
/// other parent q at -4,1,2 turned -20,100,5 and scaled 1,3,0.25. Error texts are Blitz3D's debug-mode texts from
/// bbblitz3d.cpp, or Bolt's own where Blitz3D has none (the oracle runs the release build, which has no checks), so the
/// error tests are Bolt-only.
/// </summary>
/// <remarks>A value written <c>~v</c> in an expected output is a known x87 difference (owner's ruling of 2026-11-26): real
/// Blitz3D printed v, but evaluates some expressions at extended precision, and the single-precision port differs in the
/// last bits, which cancellation can magnify into the printed digits. It is compared within 2e-5 (relative, absolute below
/// 1); two named exceptions: <c>RollNoise</c> values are noise around 0, and an angle of -180 may come out as 180. Every
/// other value must print exactly the same.</remarks>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DEntityTests
{
    /// <summary>Prints, per entity, LP (EntityX/Y/Z), GP (the same global), LR (EntityPitch/Yaw/Roll), GR (the same
    /// global) and M0..M2 (GetMatElement rows 0..2).</summary>
    const string Show = """

        Function Show(e)
            Print "LP "+EntityX(e)+" "+EntityY(e)+" "+EntityZ(e)
            Print "GP "+EntityX(e,1)+" "+EntityY(e,1)+" "+EntityZ(e,1)
            Print "LR "+EntityPitch(e)+" "+EntityYaw(e)+" "+EntityRoll(e)
            Print "GR "+EntityPitch(e,1)+" "+EntityYaw(e,1)+" "+EntityRoll(e,1)
            For r=0 To 2
                Print "M"+r+" "+GetMatElement(e,r,0)+" "+GetMatElement(e,r,1)+" "+GetMatElement(e,r,2)
            Next
        End Function

        Function Tf()
            Print TFormedX()+" "+TFormedY()+" "+TFormedZ()
        End Function
        """;

    // ---------------------------------------------------------------- comparison

    static bool UseOracle
    {
        get
        {
            if (Environment.GetEnvironmentVariable("BOLT_ORACLE") != "1") return false;
            Assert.True(Blitz3DOracle.IsAvailable, "BOLT_ORACLE=1 but real Blitz3D was not found.");
            return true;
        }
    }

    /// <summary>Runs <paramref name="program"/> (with the Show and Tf functions appended) in Bolt, and on real Blitz3D
    /// with BOLT_ORACLE=1, and checks each output against <paramref name="expected"/> value by value.</summary>
    static void Prints(string program, string expected)
    {
        var source = program + Show;
        AssertPrinted(expected, GraphicsRun.Run(source).Output, "Bolt");
        if (UseOracle) AssertPrinted(expected, Blitz3DOracle.Run(source, drawText: true), "Blitz3D");
    }

    static void AssertPrinted(string expected, string actual, string who)
    {
        var e = Lines(expected);
        var a = Lines(actual);
        var mismatches = new List<string>();
        for (var n = 0; n < Math.Max(e.Length, a.Length); n++)
        {
            var el = n < e.Length ? e[n] : "<none>";
            var al = n < a.Length ? a[n] : "<none>";
            if (!LineMatches(el, al)) mismatches.Add($"line {n + 1}: expected [{el}], {who} printed [{al}]");
        }
        Assert.True(mismatches.Count == 0, string.Join("\n", mismatches));
    }

    static string[] Lines(string text) => text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n').Select(l => l.Trim()).ToArray();

    static bool LineMatches(string expected, string actual)
    {
        var e = expected.Split(' ');
        var a = actual.Split(' ');
        if (e.Length != a.Length) return false;
        for (var n = 0; n < e.Length; n++)
        {
            // Off Windows x64 every number gets the tolerance of the ~ values: the C library's sines and ARM64's vector
            // instructions round the last digit differently (docs/testing.md).
            if (!e[n].StartsWith('~') && (Recordings.ReferenceMaths || e[n] == a[n]))
            {
                if (e[n] != a[n]) return false;
                continue;
            }
            if (!float.TryParse(e[n].TrimStart('~'), NumberStyles.Float, CultureInfo.InvariantCulture, out var ev) ||
                !float.TryParse(a[n], NumberStyles.Float, CultureInfo.InvariantCulture, out var av))
                return false;
            var close = MathF.Abs(av - ev) <= 2e-5f * MathF.Max(1, MathF.Abs(ev))
                || (RollNoise.Contains(e[n].TrimStart('~')) && MathF.Abs(av) < 1e-4f)
                || (MathF.Abs(ev) == 180 && MathF.Abs(av) == 180);   // AngleWrap: -180 and 180 are the same angle
            if (!close) return false;
        }
        return true;
    }

    /// <summary>Expected values that are rounding noise around 0, not a number Blitz3D computes to its last digits: the
    /// global roll of the entity pointed straight up under the turned, scaled parent (Blitz3D 1.16147e-005, Bolt
    /// 2.03256e-005). Such a value matches anything below 1e-4 in size.</summary>
    static readonly HashSet<string> RollNoise = ["1.16147e-005"];

    static string Error(string source) => GraphicsRun.Fails(source).BlitzMessage;

    // ---------------------------------------------------------------- transforms

    [Fact]
    public void Position_rotation_scale_move_translate_and_turn_locally_and_globally() => Prints("""
        Graphics3D 320,240,0,2
        p=CreatePivot()
        PositionEntity p,3,-2,5 : RotateEntity p,30,45,60 : ScaleEntity p,2,0.5,1.5
        c=CreatePivot(p)
        PositionEntity c,1,2,3 : RotateEntity c,10,20,30 : ScaleEntity c,2,3,4
        Show p
        Show c
        g=CreatePivot(p)
        PositionEntity g,1,2,3,1 : RotateEntity g,10,20,30,1 : ScaleEntity g,2,3,4,1
        Show g
        m=CreatePivot(p) : RotateEntity m,10,20,30
        MoveEntity m,1,2,3 : Show m
        TranslateEntity m,1,2,3 : Show m
        TranslateEntity m,1,2,3,1 : Show m
        TurnEntity m,5,10,15 : Show m
        TurnEntity m,5,10,15,1 : Show m
        End
        """, """
        LP 3.0 -2.0 5.0
        GP 3.0 -2.0 5.0
        LR 30.0 45.0 60.0
        GR 30.0 45.0 60.0
        M0 0.0947342 1.5 1.31948
        M1 -0.394575 0.216506 -0.217798
        M2 -0.918559 -0.75 0.918559
        LP 1.0 2.0 3.0
        GP -0.450091 -2.31699 8.63956
        LR 10.0 20.0 30.0
        GR 52.234 46.6869 90.6371
        M0 -0.934055 1.99884 2.54876
        M1 -1.07588 -1.72499 -2.70255
        M2 -3.25376 -4.94758 1.77375
        LP 0.792893 8.36308 -1.33333
        GP 1.0 2.0 3.0
        LR 12.2686 -28.3721 -35.6931
        GR 10.0 20.0 30.0
        M0 0.741774 1.23136 0.534628
        M1 -0.84928 6.95355 2.98525
        M2 -1.76514 0.0151191 3.8633
        LP -1.26893 1.6772 3.09464
        GP -0.624603 -5.86126 5.80299
        LR 10.0 20.0 30.0
        GR 52.234 46.6869 90.6371
        M0 -0.467028 0.999422 1.27438
        M1 -0.358626 -0.574998 -0.900849
        M2 -0.813441 -1.23689 0.443437
        LP -0.268932 3.6772 6.09464
        GP -4.07469 -6.17824 9.44255
        LR 10.0 20.0 30.0
        GR 52.234 46.6869 90.6371
        M0 -0.467028 0.999422 1.27438
        M1 -0.358626 -0.574998 -0.900849
        M2 -0.813441 -1.23689 0.443437
        LP 1.49436 1.21737 6.24447
        GP -3.07469 -4.17824 12.4426
        LR 10.0 20.0 30.0
        GR 52.234 46.6869 90.6371
        M0 -0.467028 0.999422 1.27438
        M1 -0.358626 -0.574998 -0.900849
        M2 -0.813441 -1.23689 0.443437
        LP 1.49436 1.21737 6.24447
        GP -3.07469 -4.17824 12.4426
        LR 19.261 26.4613 43.7987
        GR 61.7499 35.8397 115.211
        M0 -0.689407 0.563589 1.05922
        M1 -0.250103 -0.869599 -1.19346
        M2 -0.685989 -1.33624 0.293101
        LP 1.49436 1.21737 6.24447
        GP -3.07469 -4.17824 12.4426
        LR 27.8214 36.5899 54.0133
        GR 72.2761 17.494 146.472
        M0 -0.859253 0.0348598 0.769896
        M1 -0.0413055 -0.91063 -1.42691
        M2 -0.518065 -1.4244 0.0583258
        """);

    /// <summary>PointEntity under a turned, scaled parent (with roll, straight up, straight down, at its own position, a
    /// child pointed at its parent's position) and AlignToVector on each axis, at rate 0.5, with a zero vector (no
    /// change), exactly opposite on each axis, already aligned, and an axis number other than 1 and 2 (the Z axis).</summary>
    [Fact]
    public void PointEntity_and_AlignToVector() => Prints("""
        Graphics3D 320,240,0,2
        p=CreatePivot()
        PositionEntity p,3,-2,5 : RotateEntity p,30,45,60 : ScaleEntity p,2,0.5,1.5
        c=CreatePivot(p)
        PositionEntity c,1,2,3 : RotateEntity c,10,20,30
        t=CreatePivot()
        PositionEntity t,5,-1,7 : PointEntity c,t : Rot c
        PointEntity c,t,30 : Rot c
        PositionEntity t,1,50,1 : PointEntity c,t : Rot c
        PositionEntity t,EntityX(c,1),EntityY(c,1)-10,EntityZ(c,1) : PointEntity c,t : Rot c
        PointEntity c,c : Rot c
        k=CreatePivot(c) : PointEntity k,c,45 : Rot k
        Al p,1,2,3,1,1
        Al p,1,2,3,2,1
        Al p,1,2,3,3,1
        Al p,1,2,3,2,0.5
        Al p,0,0,0,3,1
        Al 0,0,0,-1,3,1
        Al 0,-1,0,0,1,0.5
        Al 0,0,-1,0,2,1
        Al 0,0,0,1,3,1
        Al 0,0,1,0,7,1
        End

        Function Al(par,x#,y#,z#,axis,rate#)
            a=CreatePivot(par)
            If par Then RotateEntity a,10,20,30
            AlignToVector a,x,y,z,axis,rate
            Rot a
            FreeEntity a
        End Function

        Function Rot(e)
            Print "LR "+EntityPitch(e)+" "+EntityYaw(e)+" "+EntityRoll(e)
            Print "GR "+EntityPitch(e,1)+" "+EntityYaw(e,1)+" "+EntityRoll(e,1)
            For r=0 To 2
                Print "M"+r+" "+GetMatElement(e,r,0)+" "+GetMatElement(e,r,1)+" "+GetMatElement(e,r,2)
            Next
        End Function
        """, """
        LR 31.0887 -178.119 48.8124
        GR -13.029 -106.743 7.01067e-006
        M0 0.0611768 -0.521094 -1.36859
        M1 0.139283 1.50343 0.594863
        M2 0.992609 0.5723 -0.636647
        LR 31.0887 -178.119 78.8124
        GR -13.029 -106.743 30.0
        M0 0.122622 0.300436 -0.8878
        M1 0.0900338 1.56256 1.19946
        M2 ~0.992609 0.5723 -0.636647
        LR -28.0076 -132.794 104.033
        GR -81.5459 -169.252 ~1.16147e-005
        M0 -0.801767 -0.434479 0.0374432
        M1 -0.428039 0.591718 1.6094
        M2 ~0.427044 1.52331 0.201603
        LR 25.6589 56.3099 -118.898
        GR 90.0 180.0 -180.0
        M0 0.878366 0.359474 -0.328125
        M1 -0.328125 0.436021 1.52788
        M2 -0.359474 -1.59375 -0.436021
        LR 25.8232 -47.1324 -61.2461
        GR 0.0 0.0 0.0
        M0 0.878366 0.359474 -0.328125
        M1 0.359474 1.59375 0.436021
        M2 -0.328125 0.436021 1.52788
        LR 0.0 0.0 45.0
        GR 0.0 0.0 45.0
        M0 0.875285 1.38114 0.0762938
        M1 -0.366912 0.872765 0.540333
        M2 -0.328125 0.436021 1.52788
        LR 8.78305 6.72904 -19.4271
        GR 40.0684 39.4257 44.3043
        M0 0.163815 1.29756 1.3704
        M1 -0.505212 0.535465 0.377753
        M2 -0.852255 -0.942858 0.781994
        LR -17.4682 -2.6416 -110.157
        GR 18.2692 59.5137 -55.7437
        M0 0.0487897 -0.913771 ~0.0311119
        M1 0.163815 1.29756 1.3704
        M2 -0.989544 -0.583718 0.867897
        LR 19.1904 -86.3536 67.3135
        GR -32.3115 -18.435 107.618
        M0 0.0230233 0.953656 -0.0939025
        M1 -0.990479 -0.515989 0.863363
        M2 0.163815 1.29756 1.3704
        LR -11.4052 18.6231 -37.4039
        GR 37.8512 ~69.5261 6.85416
        M0 ~-0.0349504 ~0.667089 1.40992
        M1 -0.289409 ~1.07344 0.697561
        M2 -0.960955 -1.12343 0.397162
        LR 10.0 20.0 30.0
        GR 52.234 46.6869 90.6371
        M0 -0.467028 0.999422 1.27438
        M1 -0.358626 -0.574998 -0.900849
        M2 -0.813441 -1.23689 0.443437
        LR 5.00896e-006 -180.0 180.0
        GR 5.00896e-006 -180.0 180.0
        M0 1.0 0.0 0.0
        M1 0.0 -1.0 8.74228e-008
        M2 0.0 -8.74228e-008 -1.0
        LR 0.0 90.0 0.0
        GR 0.0 90.0 0.0
        M0 -1.19209e-007 0.0 1.0
        M1 0.0 1.0 0.0
        M2 -1.0 0.0 -1.19209e-007
        LR 0.0 0.0 180.0
        GR 0.0 0.0 180.0
        M0 -1.0 8.74228e-008 0.0
        M1 -8.74228e-008 -1.0 0.0
        M2 0.0 0.0 1.0
        LR 0.0 0.0 0.0
        GR 0.0 0.0 0.0
        M0 1.0 0.0 0.0
        M1 0.0 1.0 0.0
        M2 0.0 0.0 1.0
        LR -90.0 -180.0 180.0
        GR -90.0 -180.0 180.0
        M0 1.0 0.0 0.0
        M1 0.0 -1.19209e-007 -1.0
        M2 0.0 1.0 -1.19209e-007
        """);

    // ---------------------------------------------------------------- hierarchy, names, classes, copies

    /// <summary>CountChildren, GetChild (1-based; 0, negative and past the end give 0), FindChild (the entity itself
    /// first, then depth first; case-sensitive), names, GetParent, EntityParent locally and globally and back to the
    /// root, EntityClass of every kind and of copies (a copy of a camera or light is a Pivot), the primitives at their
    /// segment limits, CopyEntity of a tree and under another parent, FreeEntity 0 and of a subtree, Hide and Show.</summary>
    [Fact]
    public void Hierarchy_names_classes_and_copies() => Prints("""
        Graphics3D 320,240,0,2
        p=CreatePivot() : NameEntity p,"root"
        a=CreatePivot(p) : NameEntity a,"a"
        b=CreateCube(p) : NameEntity b,"b"
        a1=CreatePivot(a) : NameEntity a1,"deep"
        b1=CreatePivot(b) : NameEntity b1,"deep"
        Print CountChildren(p)+" "+CountChildren(a)+" "+CountChildren(a1)
        Print (GetChild(p,1)=a)+" "+(GetChild(p,2)=b)+" "+GetChild(p,3)+" "+GetChild(p,0)+" "+GetChild(p,-1)
        Print (FindChild(p,"deep")=a1)+" "+(FindChild(p,"root")=p)+" "+FindChild(p,"none")+" "+(FindChild(b,"deep")=b1)+" "+FindChild(p,"DEEP")+" "+(FindChild(p,"")=0)
        Print EntityName(p)+"|"+EntityName(CreatePivot())+"|"
        Print (GetParent(a1)=a)+" "+GetParent(p)
        EntityParent a1,b : Print CountChildren(a)+" "+CountChildren(b)+" "+(GetChild(b,2)=a1)+" "+(GetParent(a1)=b)
        EntityParent a1,0 : Print GetParent(a1)+" "+CountChildren(b)
        s=CreateSphere() : cy=CreateCylinder() : co=CreateCone() : cam=CreateCamera() : l=CreateLight()
        Print EntityClass(p)+" "+EntityClass(b)+" "+EntityClass(s)+" "+EntityClass(cy)+" "+EntityClass(co)+" "+EntityClass(cam)+" "+EntityClass(l)
        Print EntityClass(CopyEntity(cam))+" "+EntityClass(CopyEntity(l))+" "+EntityClass(CopyEntity(s))+" "+EntityClass(CopyEntity(p))
        s2=CreateSphere(2) : s3=CreateSphere(100,p) : cy2=CreateCylinder(3,0) : co2=CreateCone(100,1,p) : CreateCylinder(100,1)
        Print CountChildren(p)
        cp=CopyEntity(p)
        Print CountChildren(cp)+" "+EntityName(cp)+" "+EntityName(GetChild(cp,1))+" "+EntityName(GetChild(GetChild(cp,2),1))+" "+GetParent(cp)+" "+(GetChild(cp,1)<>a)
        cq=CopyEntity(a,b) : Print (GetParent(cq)=b)+" "+CountChildren(b)
        FreeEntity 0
        FreeEntity a
        Print CountChildren(p)+" "+(GetChild(p,1)=b)
        q=CreatePivot() : PositionEntity q,-4,1,2 : RotateEntity q,-20,100,5 : ScaleEntity q,1,3,0.25
        pp=CreatePivot() : PositionEntity pp,3,-2,5 : RotateEntity pp,30,45,60 : ScaleEntity pp,2,0.5,1.5
        c=CreatePivot(pp) : PositionEntity c,1,2,3 : RotateEntity c,10,20,30 : ScaleEntity c,2,3,4
        EntityParent c,q : Show c
        EntityParent c,0 : Show c
        d=CreatePivot(pp) : PositionEntity d,1,2,3 : RotateEntity d,10,20,30 : ScaleEntity d,2,3,4
        EntityParent d,q,0 : Show d
        EntityParent d,q : Show d
        e=CopyEntity(d,pp) : Show e
        HideEntity pp : ShowEntity pp
        End
        """, """
        2 1 0
        1 1 0 0 0
        1 1 0 1 0 1
        root||
        1 0
        0 2 1 1
        0 1
        Pivot Mesh Mesh Mesh Mesh Camera Light
        Pivot Pivot Mesh Pivot
        4
        4 root a deep 0 1
        1 2
        3 1
        LP 5.76664 -0.67909 -22.0121
        GP -0.450091 -2.31699 8.63956
        LR 23.3266 -23.7446 86.7253
        GR 3.0332 76.208 83.1225
        M0 4.58052 14.0296 ~0.649827
        M1 0.379817 0.475564 -3.97365
        M2 -3.25376 -4.94758 1.77375
        LP -0.450091 -2.31699 8.63956
        GP -0.450091 -2.31699 8.63956
        LR 53.1661 ~61.4036 114.456
        GR 53.1661 ~61.4036 114.456
        M0 -12.3772 8.06161 -0.218254
        M1 -0.581943 -0.997719 -3.85049
        M2 -3.25376 -4.94758 1.77375
        LP 1.0 2.0 3.0
        GP -2.73363 6.95512 2.70386
        LR 10.0 20.0 30.0
        GR -7.2599 118.844 41.2743
        M0 0.636 2.95873 1.43701
        M1 2.93696 7.04977 -1.74337
        M2 -1.39361 -1.74449 -1.42419
        LP 1.0 2.0 3.0
        GP -2.73363 6.95512 2.70386
        LR 10.0 20.0 30.0
        GR -7.2599 118.844 41.2743
        M0 0.636 2.95873 1.43701
        M1 2.93696 7.04977 -1.74337
        M2 -1.39361 -1.74449 -1.42419
        LP 1.0 2.0 3.0
        GP -0.450091 -2.31699 8.63956
        LR 10.0 20.0 30.0
        GR 52.234 46.6869 90.6371
        M0 -0.934055 1.99884 2.54876
        M1 -1.07588 -1.72499 -2.70255
        M2 -3.25376 -4.94758 1.77375
        """);

    // ---------------------------------------------------------------- queries

    /// <summary>TFormPoint/Vector/Normal between entities and the world, TFormedX/Y/Z, EntityDistance, DeltaYaw and
    /// DeltaPitch (with wrap-around, at the same position, from a child), VectorYaw/VectorPitch, and EntityInView for
    /// models (box corners: partly in view counts) and pivots (position), behind, beyond the far range, before the near
    /// one, the camera itself, a hidden entity (still in view) and after turning the camera.</summary>
    [Fact]
    public void TForm_distance_deltas_vector_angles_and_EntityInView() => Prints("""
        Graphics3D 320,240,0,2
        p=CreatePivot()
        PositionEntity p,3,-2,5 : RotateEntity p,30,45,60 : ScaleEntity p,2,0.5,1.5
        c=CreatePivot(p)
        PositionEntity c,1,2,3 : RotateEntity c,10,20,30 : ScaleEntity c,2,3,4
        q=CreatePivot() : PositionEntity q,-4,1,2 : RotateEntity q,-20,100,5 : ScaleEntity q,1,3,0.25
        TFormPoint 1,2,3,c,q : Tf
        TFormVector 1,2,3,c,q : Tf
        TFormNormal 1,2,3,c,q : Tf
        TFormPoint 1,2,3,0,c : Tf
        TFormPoint 1,2,3,c,0 : Tf
        TFormVector -1,0.5,2,q,0 : Tf
        TFormNormal -1,0.5,2,0,q : Tf
        TFormPoint 1,2,3,0,0 : Tf
        TFormNormal 1,2,3,0,0 : Tf
        TFormNormal 0,0,0,0,0 : Tf
        Print EntityDistance(c,q)+" "+EntityDistance(p,c)+" "+EntityDistance(q,q)
        s=CreatePivot() : PositionEntity s,1,2,3 : RotateEntity s,20,170,0
        t=CreatePivot()
        Delta s,t,5,2,3
        Delta s,t,1,2,-10
        Delta s,t,1,10,3
        Delta s,t,-3,-4,8
        Delta s,t,1,2,3
        Delta c,t,0,0,0
        Print VectorYaw(1,2,3)+" "+VectorPitch(1,2,3)
        Print VectorYaw(0,0,0)+" "+VectorPitch(0,0,0)
        Print VectorYaw(0,1,0)+" "+VectorPitch(0,1,0)+" "+VectorYaw(0,-1,0)+" "+VectorPitch(0,-1,0)
        Print VectorYaw(-1,0,0)+" "+VectorPitch(-1,0,0)+" "+VectorYaw(0,0,-1)+" "+VectorPitch(0,0,-1)
        cam=CreateCamera()
        cube=CreateCube() : PositionEntity cube,0,0,5
        behind=CreateCube() : PositionEntity behind,0,0,-5
        edge=CreateCube() : PositionEntity edge,5.5,0,5
        out=CreateCube() : PositionEntity out,7,0,5
        pv=CreatePivot() : PositionEntity pv,0,0,5
        pv2=CreatePivot() : PositionEntity pv2,5.5,0,5
        far=CreatePivot() : PositionEntity far,0,0,2000
        near=CreatePivot() : PositionEntity near,0,0,0.5
        Print EntityInView(cube,cam)+" "+EntityInView(behind,cam)+" "+EntityInView(edge,cam)+" "+EntityInView(out,cam)
        Print EntityInView(pv,cam)+" "+EntityInView(pv2,cam)+" "+EntityInView(far,cam)+" "+EntityInView(near,cam)+" "+EntityInView(cam,cam)
        HideEntity cube : Print EntityInView(cube,cam)
        TurnEntity cam,0,180,0 : Print EntityInView(cube,cam)+" "+EntityInView(behind,cam)
        End

        Function Delta(s,t,x#,y#,z#)
            PositionEntity t,x,y,z
            Print DeltaYaw(s,t)+" "+DeltaPitch(s,t)
        End Function
        """, """
        8.70841 -7.28705 1.64335
        2.94177 -6.60796 23.6555
        -0.0896316 -0.915214 0.392874
        0.66687 1.88784 -1.26133
        -13.2972 -18.6109 11.1045
        0.206938 1.49329 -1.10782
        0.992143 0.0883781 0.0885495
        1.0 2.0 3.0
        0.267261 0.534522 0.801784
        NaN NaN NaN
        8.22727 5.02494 0.0
        100.0 -20.0
        10.0 -20.0
        -170.0 -110.0
        -131.34 23.1384
        -170.0 -20.0
        121.579 -68.1592
        -18.4349 -32.3115
        0.0 0.0
        0.0 -90.0 0.0 90.0
        90.0 0.0 -180.0 0.0
        1 0 1 1
        1 0 0 0 0
        1
        0 1
        """);

    // ---------------------------------------------------------------- Review Focus 5: degenerate transforms

    /// <summary>A parent scaled to 0 on one axis (local and global setters under it, TForm into and out of it, distance
    /// and deltas: NaN where Blitz3D gives NaN), an entity scaled to 0 on every axis, a parent with a negative scale
    /// (and EntityParent off it, which loses the reflection), pitch at +-90 (RotateEntity, TurnEntity, MoveEntity),
    /// PointEntity at its own position (faces +Z, with roll), AlignToVector with a zero vector (no change).</summary>
    [Fact]
    public void Degenerate_transforms_give_Blitz3D_numbers_including_NaN() => Prints("""
        Graphics3D 320,240,0,2
        z=CreatePivot() : PositionEntity z,1,1,1 : RotateEntity z,0,30,0 : ScaleEntity z,0,1,1
        k=CreatePivot(z) : PositionEntity k,1,2,3
        Show k
        PositionEntity k,1,2,3,1 : Show k
        j=CreatePivot(z) : ScaleEntity j,1,1,1,1 : RotateEntity j,10,0,0,1 : Show j
        TFormPoint 1,2,3,0,z : Tf
        TFormPoint 1,2,3,z,0 : Tf
        TFormNormal 1,2,3,z,0 : Tf
        TFormNormal 1,2,3,0,z : Tf
        Print EntityDistance(k,z)+" "+DeltaYaw(z,k)+" "+DeltaPitch(z,k)
        o=CreatePivot() : ScaleEntity o,0,0,0
        MoveEntity o,1,2,3 : Print DeltaYaw(o,z)+" "+DeltaPitch(o,z)
        Show o
        n=CreatePivot() : PositionEntity n,1,1,1 : RotateEntity n,0,30,0 : ScaleEntity n,-1,1,1
        w=CreatePivot(n) : PositionEntity w,1,2,3 : RotateEntity w,10,20,30
        Show n
        Show w
        EntityParent w,0 : Show w
        v=CreatePivot()
        RotateEntity v,90,30,0 : Show v
        RotateEntity v,-90,30,0 : Show v
        TurnEntity v,0,10,0 : Show v
        TurnEntity v,0,0,10 : Show v
        RotateEntity v,90,0,0 : MoveEntity v,0,0,1 : Show v
        u=CreatePivot() : PositionEntity u,1,2,3 : RotateEntity u,10,20,30
        t=CreatePivot() : PositionEntity t,1,2,3
        PointEntity u,t : Show u
        RotateEntity u,10,20,30 : PointEntity u,t,45 : Show u
        RotateEntity u,10,20,30 : AlignToVector u,0,0,0,3 : Show u
        AlignToVector u,0,0,0,1,0.5 : Show u
        End
        """, """
        LP 1.0 2.0 3.0
        GP -0.5 3.0 3.59808
        LR 0.0 0.0 0.0
        GR 0.0 30.0 0.0
        M0 0.0 0.0 0.0
        M1 0.0 1.0 0.0
        M2 -0.5 0.0 0.866025
        LP NaN NaN NaN
        GP NaN NaN NaN
        LR 0.0 0.0 0.0
        GR 0.0 30.0 0.0
        M0 0.0 0.0 0.0
        M1 0.0 1.0 0.0
        M2 -0.5 0.0 0.866025
        LP 0.0 0.0 0.0
        GP 1.0 1.0 1.0
        LR 10.0 -30.0 0.0
        GR 10.0 -1.72729e-006 1.51118e-007
        M0 NaN NaN NaN
        M1 -0.0751919 0.984808 0.130236
        M2 -0.426434 -0.173648 0.738606
        NaN NaN NaN
        -0.5 3.0 3.59808
        0.866025 0.0 0.5
        NaN NaN NaN
        NaN NaN NaN
        -180.0 26.5651
        LP 1.0 2.0 3.0
        GP 1.0 2.0 3.0
        LR 0.0 0.0 0.0
        GR 0.0 0.0 0.0
        M0 0.0 0.0 0.0
        M1 0.0 0.0 0.0
        M2 0.0 0.0 0.0
        LP 1.0 1.0 1.0
        GP 1.0 1.0 1.0
        LR 0.0 30.0 0.0
        GR 0.0 30.0 0.0
        M0 -0.866025 0.0 -0.5
        M1 0.0 1.0 0.0
        M2 -0.5 0.0 0.866025
        LP 1.0 2.0 3.0
        GP -1.36603 3.0 3.09808
        LR 10.0 20.0 30.0
        GR 10.0 50.0 30.0
        M0 -0.867945 0.492404 -0.0648788
        M1 0.46629 0.852868 0.234923
        M2 -0.17101 -0.173648 0.969846
        LP -1.36603 3.0 3.09808
        GP -1.36603 3.0 3.09808
        LR 10.0 10.0 -30.0
        GR 10.0 10.0 -30.0
        M0 0.867945 -0.492404 0.0648787
        M1 0.46629 0.852868 0.234923
        M2 -0.17101 -0.173648 0.969846
        LP 0.0 0.0 0.0
        GP 0.0 0.0 0.0
        LR 90.0 -180.0 180.0
        GR 90.0 -180.0 180.0
        M0 0.866025 0.0 0.5
        M1 -0.5 -1.19209e-007 0.866025
        M2 0.0 -1.0 -1.19209e-007
        LP 0.0 0.0 0.0
        GP 0.0 0.0 0.0
        LR -90.0 -180.0 180.0
        GR -90.0 -180.0 180.0
        M0 0.866025 0.0 0.5
        M1 0.5 -1.19209e-007 -0.866025
        M2 0.0 1.0 -1.19209e-007
        LP 0.0 0.0 0.0
        GP 0.0 0.0 0.0
        LR -80.0 120.0 90.0
        GR -80.0 120.0 90.0
        M0 0.852868 0.173648 0.492404
        M1 0.5 -1.19209e-007 -0.866025
        M2 -0.150384 0.984808 -0.0868242
        LP 0.0 0.0 0.0
        GP 0.0 0.0 0.0
        LR -80.0 120.0 100.0
        GR -80.0 120.0 100.0
        M0 0.926736 0.17101 0.334539
        M1 0.344305 -0.0301539 -0.938374
        M2 -0.150384 0.984808 -0.0868243
        LP 0.0 -1.0 0.0
        GP 0.0 -1.0 0.0
        LR 90.0 180.0 -180.0
        GR 90.0 180.0 -180.0
        M0 1.0 0.0 0.0
        M1 0.0 -1.19209e-007 1.0
        M2 0.0 -1.0 -1.19209e-007
        LP 1.0 2.0 3.0
        GP 1.0 2.0 3.0
        LR 0.0 0.0 0.0
        GR 0.0 0.0 0.0
        M0 1.0 0.0 0.0
        M1 0.0 1.0 0.0
        M2 0.0 0.0 1.0
        LP 1.0 2.0 3.0
        GP 1.0 2.0 3.0
        LR 0.0 0.0 45.0
        GR 0.0 0.0 45.0
        M0 0.707107 0.707107 0.0
        M1 -0.707107 0.707107 0.0
        M2 0.0 0.0 1.0
        LP 1.0 2.0 3.0
        GP 1.0 2.0 3.0
        LR 10.0 20.0 30.0
        GR 10.0 20.0 30.0
        M0 0.784102 0.492404 0.377786
        M1 -0.521281 0.852868 -0.0296956
        M2 -0.336824 -0.173648 0.925417
        LP 1.0 2.0 3.0
        GP 1.0 2.0 3.0
        LR 10.0 20.0 30.0
        GR 10.0 20.0 30.0
        M0 0.784102 0.492404 0.377786
        M1 -0.521281 0.852868 -0.0296956
        M2 -0.336824 -0.173648 0.925417
        """);

    // ---------------------------------------------------------------- properties

    /// <summary>The model properties (no Blitz3D command reads them back), the order of a model and a camera, Hide/Show,
    /// an empty name, and GetMatElement rows 3 and above (the position, as bbGetMatElement's <c>row&lt;3 ? m[row] :
    /// v</c>).</summary>
    [Fact]
    public void Properties_names_and_GetMatElement_rows_from_3() => Prints("""
        Graphics3D 320,240,0,2
        c=CreateCube()
        cam=CreateCamera()
        p=CreatePivot()
        EntityAlpha c,0.5 : EntityShininess c,0.75 : EntityBlend c,3 : EntityFX c,1+16 : EntityAutoFade c,10,20
        EntityOrder c,-1 : EntityOrder cam,2
        HideEntity c : HideEntity p : ShowEntity c : ShowEntity p
        EntityColor c,10,20,30
        NameEntity p,"pivot" : NameEntity p,"" : Print "["+EntityName(p)+"]"
        Print GetMatElement(p,3,0)+" "+GetMatElement(p,4,1)+" "+GetMatElement(p,9,2)
        PositionEntity p,1,2,3
        Print GetMatElement(p,3,0)+" "+GetMatElement(p,4,1)+" "+GetMatElement(p,9,2)
        Print "ok"
        End
        """, """
        []
        0.0 0.0 0.0
        1.0 2.0 3.0
        ok
        """);

    /// <summary>The same property commands reach the world layer (Bolt only: Blitz3D has no command reading them).</summary>
    [Fact]
    public void The_property_commands_set_the_world_layer_state()
    {
        var output = GraphicsRun.Run("""
            Graphics3D 320,240,0,2
            c=CreateCube() : cam=CreateCamera() : p=CreatePivot(c)
            Print ProbeModel(c)+" "+ProbeEntity(c)+" "+ProbeEntity(cam)+" "+ProbeEntity(p)
            EntityAlpha c,0.5 : EntityShininess c,0.75 : EntityBlend c,3 : EntityFX c,17 : EntityAutoFade c,10,20
            EntityOrder c,-1 : EntityOrder cam,2
            HideEntity c
            Print ProbeModel(c)+" "+ProbeEntity(c)+" "+ProbeEntity(cam)+" "+ProbeEntity(p)
            ShowEntity c
            Print ProbeEntity(c)+" "+ProbeEntity(p)
            """, null, typeof(EntityProbe)).Output;
        Assert.Equal("""
            1 0 0 0 none 0:shown 0:shown 0:shown
            0.5 0.75 3 17 10-20 -1:hidden 2:shown 0:in-hidden
            -1:shown 0:shown

            """, output);
    }

    // ---------------------------------------------------------------- Review Focus 2: freeing things in use

    [Theory]
    [InlineData("p=CreatePivot() : c=CreatePivot(p) : FreeEntity p : PositionEntity c,1,2,3")]
    [InlineData("p=CreatePivot() : c=CreateCube(p) : g=CreatePivot(c) : FreeEntity p : Print EntityX(g)")]
    [InlineData("p=CreatePivot() : c=CreatePivot(p) : d=CopyEntity(p) : FreeEntity p : Print CountChildren(d) : Print GetParent(c)")]
    [InlineData("p=CreatePivot() : FreeEntity p : FreeEntity p")]
    [InlineData("p=CreatePivot() : FreeEntity p : Print EntityName(p)")]
    [InlineData("cam=CreateCamera() : FreeEntity cam : RenderWorld : Print EntityInView(CreatePivot(),cam)")]
    [InlineData("c=CreateCube() : t=CreatePivot() : FreeEntity t : PointEntity c,t")]
    [InlineData("c=CreateCube() : t=CreatePivot() : FreeEntity t : TFormPoint 0,0,0,c,t")]
    [InlineData("c=CreateCube() : t=CreatePivot() : FreeEntity t : EntityParent c,t", "Parent entity does not exist")]
    [InlineData("c=CreateCube() : t=CreatePivot() : FreeEntity t : CopyEntity c,t", "Parent entity does not exist")]
    public void An_entity_freed_directly_or_with_its_parent_does_not_exist(string program, string message = "Entity does not exist") =>
        Assert.Equal(message, Error("Graphics3D 320,240,0,2\n" + program));

    /// <summary>Freeing the camera being rendered: the next RenderWorld draws nothing and does not fail; freeing a
    /// parent frees its subtree only, and copies keep living.</summary>
    [Fact]
    public void Freeing_the_camera_and_a_parent_leaves_the_rest_working() =>
        Assert.Equal("1 1\n2 1\nrendered\n", GraphicsRun.Run("""
            Graphics3D 320,240,0,2
            cam=CreateCamera() : cube=CreateCube()
            PositionEntity cube,0,0,5
            p=CreatePivot() : c=CreatePivot(p) : d=CopyEntity(p,cube)
            RenderWorld
            FreeEntity p
            Print CountChildren(cube)+" "+CountChildren(d)
            FreeEntity cam
            RenderWorld
            cam2=CreateCamera(cube)
            Print CountChildren(cube)+" "+CountChildren(d)
            RenderWorld
            Print "rendered"
            """).Output);

    // ---------------------------------------------------------------- other errors

    [Theory]
    [InlineData("p=CreatePivot() : EntityParent p,p", "Entity cannot be parented to itself!")]
    [InlineData("p=CreatePivot() : c=CreatePivot(p) : g=CreatePivot(c) : EntityParent p,g,0", "Entity cannot be parented to itself!")]
    [InlineData("s=CreateSphere(1)", "Illegal number of segments: 1 (allowed 2-100)")]
    [InlineData("s=CreateSphere(101)", "Illegal number of segments: 101 (allowed 2-100)")]
    [InlineData("s=CreateCylinder(2)", "Illegal number of segments: 2 (allowed 3-100)")]
    [InlineData("s=CreateCylinder(101,0)", "Illegal number of segments: 101 (allowed 3-100)")]
    [InlineData("s=CreateCone(-5)", "Illegal number of segments: -5 (allowed 3-100)")]
    [InlineData("s=CreateCone(101,1)", "Illegal number of segments: 101 (allowed 3-100)")]
    [InlineData("s=CreateSphere(1,99)", "Parent entity does not exist")]
    [InlineData("s=CreatePivot(99)", "Parent entity does not exist")]
    [InlineData("p=CreatePivot() : EntityAlpha p,0.5", "Entity is not a model")]
    [InlineData("l=CreateLight() : EntityFX l,1", "Entity is not a model")]
    [InlineData("p=CreatePivot() : EntityOrder p,1", "Entity is not a model or camera")]
    [InlineData("l=CreateLight() : EntityOrder l,1", "Entity is not a model or camera")]
    [InlineData("c=CreateCube() : p=CreatePivot() : Print EntityInView(c,p)", "Entity is not a camera")]
    [InlineData("p=CreatePivot() : Print GetMatElement(p,-1,0)", "GetMatElement index out of range")]
    [InlineData("p=CreatePivot() : Print GetMatElement(p,0,3)", "GetMatElement index out of range")]
    [InlineData("p=CreatePivot() : Print GetMatElement(p,3,-1)", "GetMatElement index out of range")]
    public void Entity_command_errors(string program, string message) =>
        Assert.Equal(message, Error("Graphics3D 320,240,0,2\n" + program));

    [Fact]
    public void The_segment_check_is_on_in_release_mode_too()
    {
        var e = Assert.Throws<BlitzRuntimeException>(() =>
            GraphicsRun.RunWithOptions(o => o.Debug = false, "Graphics3D 320,240,0,2\ns=CreateSphere(0)"));
        Assert.Equal("Illegal number of segments: 0 (allowed 2-100)", e.BlitzMessage);
    }

    // ---------------------------------------------------------------- NaN warnings

    const string NaNs = """
        Graphics3D 320,240,0,2
        z=CreatePivot() : ScaleEntity z,0,1,1
        k=CreatePivot(z)
        PositionEntity k,1,2,3,1
        x#=EntityX(k) : y#=EntityX(k,1)
        TFormPoint 1,2,3,0,z : TFormPoint 1,2,3,0,z
        TFormNormal 0,0,0,0,0
        a=CreatePivot() : EntityParent a,z
        Print "done"
        """;

    static string DebugLogOf(bool debug)
    {
        var log = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(log));
        try
        {
            Assert.Equal("done\n", GraphicsRun.RunWithOptions(o => o.Debug = debug, NaNs).Output);
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        return log.ToString();
    }

    [Fact]
    public void A_command_that_produces_NaN_warns_once_per_command_in_debug_mode() =>
        Assert.Equal("""
            PositionEntity produced NaN: an entity above it is scaled to 0 on an axis
            EntityX produced NaN: an entity above it is scaled to 0 on an axis
            TFormPoint produced NaN: an entity is scaled to 0 on an axis, or a normal is zero
            TFormNormal produced NaN: an entity is scaled to 0 on an axis, or a normal is zero
            EntityParent produced NaN: an entity above it is scaled to 0 on an axis

            """, DebugLogOf(debug: true));

    [Fact]
    public void The_NaN_warning_is_not_written_in_release_mode() => Assert.Equal("", DebugLogOf(debug: false));

    /// <summary>TurnEntity warns like the other transform setters when the rotation it leaves is NaN (here from a NaN
    /// angle: turning is done on quaternions, so a parent scaled to 0 does not make it NaN), once per run.</summary>
    [Fact]
    public void TurnEntity_warns_when_it_produces_NaN()
    {
        var log = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(log));
        try
        {
            Assert.Equal("NaN\n", GraphicsRun.Run("""
                Graphics3D 320,240,0,2
                k=CreatePivot()
                n#=Sqr(-1)
                TurnEntity k,n,20,30
                TurnEntity k,10,20,30,1
                Print EntityPitch(k)
                """).Output);
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        Assert.StartsWith("TurnEntity produced NaN: an entity above it is scaled to 0 on an axis\n", log.ToString());
        Assert.Single(log.ToString().Split('\n'), l => l.StartsWith("TurnEntity"));
    }

    /// <summary>The transform setters look for NaN only while a warning could still be written: never in release mode,
    /// and not again for a command that already warned (they are called every frame).</summary>
    [Theory]
    [InlineData(false, "0")]
    [InlineData(true, "3")]   // ScaleEntity (no NaN), PositionEntity, the first MoveEntity; the last two warned, so the other 999 do not look
    public void The_NaN_check_of_the_setters_runs_only_while_it_could_warn(bool debug, string scans)
    {
        var (_, output) = GraphicsRun.RunWithOptions(o =>
        {
            o.Debug = debug;
            o.Commands.Add(typeof(EntityProbe));
        }, """
            Graphics3D 320,240,0,2
            z=CreatePivot() : ScaleEntity z,0,1,1
            k=CreatePivot(z)
            PositionEntity k,1,2,3,1
            For i=1 To 1000
                MoveEntity k,1,0,0
            Next
            Print ProbeNaNScans()
            """);
        Assert.Equal(scans + "\n", output);
    }
}

/// <summary>Reads back world-layer state the Blitz commands set but Blitz3D cannot read.</summary>
public static class EntityProbe
{
    /// <summary>How many times the transform setters looked for NaN in this run.</summary>
    [BlitzCommand] public static int ProbeNaNScans(BlitzRuntime runtime) => EntityCommands.NaNScans(runtime);

    /// <summary>"alpha shininess blend fx fade" of a model.</summary>
    [BlitzCommand] public static string ProbeModel(BlitzRuntime runtime, int entity)
    {
        var m = Blitz3DState.Of(runtime).Model(entity);
        var fade = m.HasAutoFade ? $"{m.AutoFadeNear}-{m.AutoFadeFar}" : "none";
        return FormattableString.Invariant($"{m.Alpha} {m.Shininess} {(int)m.Blend} {(int)m.Effects} {fade}");
    }

    /// <summary>"order:shown", "order:hidden" or "order:in-hidden" (shown itself, under a hidden ancestor).</summary>
    [BlitzCommand] public static string ProbeEntity(BlitzRuntime runtime, int entity)
    {
        var e = Blitz3DState.Of(runtime).Entity(entity);
        return $"{e.Order}:{(e.Hidden ? "hidden" : e.IsVisible ? "shown" : "in-hidden")}";
    }
}
