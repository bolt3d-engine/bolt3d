namespace Bolt.Tests.Scene.Collision;

/// <summary>
/// The Blitz programs behind <see cref="CollideLoopTests"/> and what real Blitz3D printed for them, confirmed on
/// Blitz3D 1.98 (tools/BlitzOracle, 2026-11-26). Each program is <see cref="Header"/> + <see cref="Library"/> + its
/// body + <c>End</c> (x1 and x2 were run with the header only: they define their own helpers). <c>U(label)</c> runs <c>UpdateWorld</c>, then prints every registered entity that is not freed:
/// name, global position, <c>CountCollisions</c>, then per collision <c>CollisionX/Y/Z</c>, <c>CollisionNX/NY/NZ</c>,
/// <c>CollisionTime</c>, the name of <c>CollisionEntity</c>, the surface as an index (0 none, -1 not a surface of that
/// entity or the entity is not a mesh, -3 the entity was freed) and <c>CollisionTriangle</c>. A value written <c>~v</c>
/// is a known x87 difference (see <see cref="CollideLoopTests"/>).
/// </summary>
internal static class CollideLoopOracle
{
    public const string Header = """
Graphics3D 320,240,0,2
Global nNames=0
Dim ents(60) : Dim names$(60) : Dim dead(60)
Function Reg(e,n$)
	nNames=nNames+1 : ents(nNames)=e : names(nNames)=n
End Function
Function Who$(e)
	If e=0 Then Return "0"
	For i=1 To nNames
		If ents(i)=e Then Return names(i)
	Next
	Return "?"
End Function
Function IsDead(e)
	For i=1 To nNames
		If ents(i)=e Then Return dead(i)
	Next
	Return 0
End Function
Function SurfIdx(e,s)
	If s=0 Then Return 0
	If e=0 Then Return -2
	If IsDead(e) Then Return -3
	If EntityClass(e)<>"Mesh" Then Return -1
	For i=1 To CountSurfaces(e)
		If GetSurface(e,i)=s Then Return i
	Next
	Return -1
End Function
Function Show(e)
	Print Who(e)+" "+EntityX(e,1)+" "+EntityY(e,1)+" "+EntityZ(e,1)+" "+CountCollisions(e)
	For i=1 To CountCollisions(e)
		c=CollisionEntity(e,i)
		Print "  "+CollisionX(e,i)+" "+CollisionY(e,i)+" "+CollisionZ(e,i)+" "+CollisionNX(e,i)+" "+CollisionNY(e,i)+" "+CollisionNZ(e,i)+" "+CollisionTime(e,i)+" "+Who(c)+" "+SurfIdx(c,CollisionSurface(e,i))+" "+CollisionTriangle(e,i)
	Next
End Function
Function U(label$)
	UpdateWorld
	Print "-- "+label
	For i=1 To nNames
		If Not dead(i) Then Show(ents(i))
	Next
End Function
"""; 

    public const string Library = """
Function Tri(s,x0#,y0#,z0#,x1#,y1#,z1#,x2#,y2#,z2#)
	a=AddVertex(s,x0,y0,z0) : b=AddVertex(s,x1,y1,z1) : c=AddVertex(s,x2,y2,z2)
	AddTriangle s,a,b,c
End Function
Function Wall(x#,y#,z#,t)
	m=CreateMesh() : s=CreateSurface(m)
	Tri(s,-20,-20,0, -20,40,0, 40,-20,0)
	PositionEntity m,x,y,z : EntityType m,t
	Return m
End Function
Function Ball(x#,y#,z#,t,r#)
	b=CreatePivot() : PositionEntity b,x,y,z : EntityType b,t : EntityRadius b,r
	Return b
End Function
Function Boxy(x#,y#,z#,t)
	b=CreatePivot() : PositionEntity b,x,y,z : EntityType b,t : EntityBox b,-1,-1,-1,2,2,2
	Return b
End Function
Function SmallWall(x#,y#,z#,t)
	m=CreateMesh() : s=CreateSurface(m)
	Tri(s,-2,-2,0, -2,4,0, 4,-2,0)
	PositionEntity m,x,y,z : EntityType m,t
	Return m
End Function
""";

    public const string X1Program = """
; degenerate triangles. Each case: its own source type (1..5) against its own mesh type (11..15)
Function Tri(s,x0#,y0#,z0#,x1#,y1#,z1#,x2#,y2#,z2#)
	a=AddVertex(s,x0,y0,z0) : b=AddVertex(s,x1,y1,z1) : c=AddVertex(s,x2,y2,z2)
	AddTriangle s,a,b,c
End Function
; case 1: collinear triangle alone
m1=CreateMesh() : s=CreateSurface(m1) : Tri(s,-1,0,0, 0,0,0, 1,0,0) : EntityType m1,11 : Reg(m1,"m1")
; case 2: two identical points alone
m2=CreateMesh() : s=CreateSurface(m2) : Tri(s,-1,-1,0, -1,-1,0, 1,1,0) : PositionEntity m2,10,0,0 : EntityType m2,12 : Reg(m2,"m2")
; case 3: collinear triangle first, real triangle behind it at z=1
m3=CreateMesh() : s=CreateSurface(m3) : Tri(s,-1,0,0, 0,0,0, 1,0,0) : Tri(s,-2,-2,1, -2,4,1, 4,-2,1) : PositionEntity m3,20,0,0 : EntityType m3,13 : Reg(m3,"m3")
; case 4: real triangle first (z=1), then the collinear one at z=0
m4=CreateMesh() : s=CreateSurface(m4) : Tri(s,-2,-2,1, -2,4,1, 4,-2,1) : Tri(s,-1,0,0, 0,0,0, 1,0,0) : PositionEntity m4,30,0,0 : EntityType m4,14 : Reg(m4,"m4")
; case 5: real triangle at z=1, then a two-point degenerate at z=0, then a real farther one at z=3
m5=CreateMesh() : s=CreateSurface(m5) : Tri(s,-2,-2,1, -2,4,1, 4,-2,1) : Tri(s,-1,-1,0, -1,-1,0, 1,1,0) : Tri(s,-2,-2,3, -2,4,3, 4,-2,3) : PositionEntity m5,40,0,0 : EntityType m5,15 : Reg(m5,"m5")
For k=1 To 5
	p=CreatePivot() : PositionEntity p,(k-1)*10,0,-2 : EntityType p,k : EntityRadius p,0.5 : Reg(p,"p"+k)
	Collisions k,10+k,2,1
Next
For k=1 To 5 : TranslateEntity ents(5+k),0,0,4 : Next
U("move 4")
For k=1 To 5 : TranslateEntity ents(5+k),0,0,1 : Next
U("move 1")
""";

    public const string X1Printed = """
-- move 4
m1 0.0 0.0 0.0 0
m2 10.0 0.0 0.0 0
m3 20.0 0.0 0.0 1
  20.0 0.0 1.0 0.0 0.0 -1.0 0.625 p3 -1 1
m4 30.0 0.0 0.0 1
  30.0 0.0 1.0 0.0 0.0 -1.0 0.625 p4 -1 0
m5 40.0 0.0 0.0 1
  40.0 0.0 1.0 0.0 0.0 -1.0 0.625 p5 -1 0
p1 0.0 0.0 2.0 0
p2 10.0 0.0 2.0 0
p3 20.0 0.0 0.499 1
  20.0 0.0 1.0 0.0 0.0 -1.0 0.625 m3 1 1
p4 30.0 0.0 0.499 1
  30.0 0.0 1.0 0.0 0.0 -1.0 0.625 m4 1 0
p5 40.0 0.0 0.499 1
  40.0 0.0 1.0 0.0 0.0 -1.0 0.625 m5 1 0
-- move 1
m1 0.0 0.0 0.0 0
m2 10.0 0.0 0.0 0
m3 20.0 0.0 0.0 1
  20.0 0.0 1.0 0.0 0.0 -1.0 9.99928e-004 p3 -1 1
m4 30.0 0.0 0.0 1
  30.0 0.0 1.0 0.0 0.0 -1.0 9.99928e-004 p4 -1 0
m5 40.0 0.0 0.0 1
  40.0 0.0 1.0 0.0 0.0 -1.0 9.99928e-004 p5 -1 0
p1 0.0 0.0 3.0 0
p2 10.0 0.0 3.0 0
p3 20.0 0.0 0.499 1
  20.0 0.0 1.0 0.0 0.0 -1.0 9.99928e-004 m3 1 1
p4 30.0 0.0 0.499 1
  30.0 0.0 1.0 0.0 0.0 -1.0 9.99928e-004 m4 1 0
p5 40.0 0.0 0.499 1
  40.0 0.0 1.0 0.0 0.0 -1.0 9.99928e-004 m5 1 0
""";

    public const string X2Program = """
; degenerate motion. A wall: mesh triangle in z=0 facing -z, large.
Function Wall(x#,y#,z#,t)
	m=CreateMesh() : s=CreateSurface(m)
	a=AddVertex(s,-20,-20,0) : b=AddVertex(s,-20,40,0) : c=AddVertex(s,40,-20,0)
	AddTriangle s,a,b,c
	PositionEntity m,x,y,z : EntityType m,t
	Return m
End Function
Function Ball(x#,y#,z#,t,r#)
	b=CreatePivot() : PositionEntity b,x,y,z : EntityType b,t : EntityRadius b,r
	Return b
End Function
Function Boxy(x#,y#,z#,t)
	b=CreatePivot() : PositionEntity b,x,y,z : EntityType b,t : EntityBox b,-1,-1,-1,2,2,2
	Return b
End Function
; destinations: type 10 sphere r1, 11 wall, 12 box, 13 sphere r0
Reg(Ball(0,0,0,10,1),"dS1")
Reg(Ball(100,0,1,10,1),"dS2")
Reg(Ball(200,0,1.5,10,1),"dS3")
Reg(Wall(0,100,0,11),"dW")
Reg(Boxy(0,200,1.5,12),"dB")
Reg(Ball(300,0,1,13,0),"dS0")
nan#=Sqr(-1)
Print "nan "+nan
; type 1: still source overlapping dS1
Reg(Ball(0.5,0,0,1,1),"still")
Collisions 1,10,1,1
; type 2: overlapping sphere dS2 (centre z=1, source at z=0 radius 1 -> overlap 1), moves +z 0.1 and another -z 0.1
Reg(Ball(100,0,0,2,1),"ovS+")
Reg(Ball(100.5,0,0,2,1),"ovS-")
Collisions 2,10,1,2
; type 3: overlapping wall (source z -0.5, r 1), moves +z 0.1 ; and one 0.0005 inside
Reg(Ball(0,100,-0.5,3,1),"ovW")
Reg(Ball(5,100,-0.9995,3,1),"ovW2")
Collisions 3,11,2,2
; type 4: overlapping box (box z 0.5..2.5, source z 0 r1), moves +z 0.1
Reg(Ball(0,200,0,4,1),"ovB")
Collisions 4,12,3,2
; type 5: radius 0 sources vs sphere r1 (dS3 at 200,0,1.5), sphere r0 (dS0 300,0,1), wall, box
Reg(Ball(200,0,0,5,0),"r0S")
Reg(Ball(300,0,0,5,0),"r0S0")
Reg(Ball(10,100,-2,5,0),"r0W")
Reg(Ball(0,200,-2,5,0),"r0B")
Collisions 5,10,1,1
Collisions 5,13,1,1
Collisions 5,11,2,1
Collisions 5,12,3,1
; type 6: NaN motions vs sphere, wall, box
Reg(Ball(400,0,-2,6,1),"nanS")
Reg(Ball(400,0,0,10,1),"dS4")
Reg(Ball(20,100,-2,6,1),"nanW")
Reg(Ball(10,200,-2,6,1),"nanB")
Reg(Boxy(10,200,0,12),"dB2")
Collisions 6,10,1,1
Collisions 6,11,2,1
Collisions 6,12,3,1
U("setup")
TranslateEntity ents(8),0,0,0.1
TranslateEntity ents(9),0,0,-0.1
TranslateEntity ents(10),0,0,0.1
TranslateEntity ents(11),0,0,0.1
TranslateEntity ents(12),0,0,0.1
For k=13 To 16 : TranslateEntity ents(k),0,0,3 : Next
TranslateEntity ents(17),0,nan,3
TranslateEntity ents(19),0,0,nan
TranslateEntity ents(20),nan,nan,nan
U("move")
""";

    public const string X2Printed = """
nan NaN
-- setup
dS1 0.0 0.0 0.0 0
dS2 100.0 0.0 1.0 0
dS3 200.0 0.0 1.5 0
dW 0.0 100.0 0.0 0
dB 0.0 200.0 1.5 0
dS0 300.0 0.0 1.0 0
still 0.5 0.0 0.0 0
ovS+ 100.0 0.0 0.0 0
ovS- 100.5 0.0 0.0 0
ovW 0.0 100.0 -0.5 0
ovW2 5.0 100.0 -0.9995 0
ovB 0.0 200.0 0.0 0
r0S 200.0 0.0 0.0 0
r0S0 300.0 0.0 0.0 0
r0W 10.0 100.0 -2.0 0
r0B 0.0 200.0 -2.0 0
nanS 400.0 0.0 -2.0 0
dS4 400.0 0.0 0.0 0
nanW 20.0 100.0 -2.0 0
nanB 10.0 200.0 -2.0 0
dB2 10.0 200.0 0.0 0
-- move
dS1 0.0 0.0 0.0 0
dS2 100.0 0.0 1.0 0
dS3 200.0 0.0 1.5 1
  200.0 0.0 0.5 0.0 0.0 -1.0 0.166667 r0S 0 65535
dW 0.0 100.0 0.0 2
  5.0 100.0 0.0 0.0 0.0 -1.0 -0.00500023 ovW2 -1 0
  10.0 100.0 0.0 0.0 0.0 -1.0 0.666667 r0W -1 0
dB 0.0 200.0 1.5 1
  0.0 200.0 0.5 0.0 0.0 -1.0 0.833333 r0B 0 65535
dS0 300.0 0.0 1.0 0
still 0.5 0.0 0.0 0
ovS+ 100.0 0.0 0.1 0
ovS- 100.5 0.0 -0.1 0
ovW 0.0 100.0 -0.4 0
ovW2 5.0 100.0 -0.9995 1
  5.0 100.0 0.0 0.0 0.0 -1.0 -0.00500023 dW 1 0
ovB 0.0 200.0 0.1 0
r0S 200.0 0.0 0.499 1
  200.0 0.0 0.5 0.0 0.0 -1.0 0.166667 dS3 0 65535
r0S0 300.0 0.0 3.0 0
r0W 10.0 100.0 -0.00100005 1
  10.0 100.0 0.0 0.0 0.0 -1.0 0.666667 dW 1 0
r0B 0.0 200.0 0.499 1
  0.0 200.0 0.5 0.0 0.0 -1.0 0.833333 dB 0 65535
nanS 400.0 NaN 1.0 0
dS4 400.0 0.0 0.0 0
nanW 20.0 100.0 NaN 0
nanB NaN NaN NaN 0
dB2 10.0 200.0 0.0 0
""";

    public const string X3Program = """
; more NaN: a NaN radius, a NaN destination, an infinite move
nan#=Sqr(-1)
inf#=1000000000.0 : inf=inf*inf*inf*inf*inf
Print "inf "+inf
Reg(SmallWall(0,0,0,10),"wall")
Reg(Ball(10,0,0,11,1),"ball")
Reg(Boxy(20,0,0,12),"box")
dn=Ball(30,0,0,11,1) : PositionEntity dn,30,nan,0 : Reg(dn,"nanDest")
Reg(Ball(0,0,-2,1,1),"rW")
EntityRadius ents(5),nan
Reg(Ball(10,0,-3,1,1),"rS")
EntityRadius ents(6),nan
Reg(Ball(20,0,-3,1,1),"rB")
EntityRadius ents(7),nan
Reg(Ball(30,0,-3,1,1),"toNan")
Reg(Ball(0.5,0.5,-2,1,1),"infW")
Reg(Ball(5,0,-2,1,1),"ry")
EntityRadius ents(10),1,nan
Collisions 1,10,2,1
Collisions 1,11,1,1
Collisions 1,12,3,1
For k=5 To 8 : TranslateEntity ents(k),0,0,3 : Next
TranslateEntity ents(9),0,0,inf
TranslateEntity ents(10),0,0,3
U("move")
""";

    public const string X3Printed = """
inf Infinity
-- move
wall 0.0 0.0 0.0 0
ball 10.0 0.0 0.0 0
box 20.0 0.0 0.0 0
nanDest 30.0 NaN 0.0 0
rW 0.0 0.0 1.0 0
rS 10.0 0.0 0.0 0
rB 20.0 0.0 0.0 0
toNan 30.0 0.0 0.0 0
infW 0.5 0.5 Infinity 0
ry 5.0 0.0 1.0 0
""";

    public const string S1Program = """
; sphere -> sphere, responses 1 2 3; a destination before and after the source in tree order
Reg(Ball(0,0,0,10,1),"dA")
Reg(Ball(0,0,-6,1,1),"stop")
Reg(Ball(0.5,0,6,1,1),"stopB")
Reg(Ball(10,0,0,10,1),"dB")
Reg(Ball(10.6,0,-6,2,1),"slide")
Reg(Ball(20,0,0,10,1),"dC")
Reg(Ball(20,0.6,-6,3,1),"noclimb")
Reg(Ball(30,0.6,-6,2,1),"climb")
Reg(Ball(30,0,0,10,1),"dD")
Reg(Ball(40,0,0,10,2),"dE")
Reg(Ball(40.3,-0.4,-6,2,0.5),"small")
Collisions 1,10,1,1
Collisions 2,10,1,2
Collisions 3,10,1,3
For s=1 To 4
	MoveEntity ents(2),0,0,1.5
	MoveEntity ents(3),0,0,-1.5
	For k=5 To 8 : If k<>6 Then TranslateEntity ents(k),0,0,1.5
	Next
	TranslateEntity ents(11),0,0,1.5
	U("step "+s)
Next
""";

    public const string S1Printed = """
-- step 1
dA 0.0 0.0 0.0 0
stop 0.0 0.0 -4.5 0
stopB 0.5 0.0 4.5 0
dB 10.0 0.0 0.0 0
slide 10.6 0.0 -4.5 0
dC 20.0 0.0 0.0 0
noclimb 20.0 0.6 -4.5 0
climb 30.0 0.6 -4.5 0
dD 30.0 0.0 0.0 0
dE 40.0 0.0 0.0 0
small 40.3 -0.4 -4.5 0
-- step 2
dA 0.0 0.0 0.0 0
stop 0.0 0.0 -3.0 0
stopB 0.5 0.0 3.0 0
dB 10.0 0.0 0.0 0
slide 10.6 0.0 -3.0 0
dC 20.0 0.0 0.0 0
noclimb 20.0 0.6 -3.0 0
climb 30.0 0.6 -3.0 0
dD 30.0 0.0 0.0 0
dE 40.0 0.0 0.0 0
small 40.3 -0.4 -3.0 0
-- step 3
dA 0.0 0.0 0.0 2
  0.0 0.0 -1.0 0.0 0.0 -1.0 0.666667 stop 0 65535
  0.25 0.0 0.968246 0.25 0.0 0.968246 0.709006 stopB 0 65535
stop 0.0 0.0 -2.001 1
  0.0 0.0 -1.0 0.0 0.0 -1.0 0.666667 dA 0 65535
stopB 0.5 0.0 1.93752 1
  0.25 0.0 0.968246 0.25 0.0 0.968246 0.709006 dA 0 65535
dB 10.0 0.0 0.0 1
  10.3 0.0 -0.953939 0.3 0.0 -0.953939 0.728081 slide 0 65535
slide 10.717 0.0 -1.87212 1
  10.3 0.0 -0.953939 0.3 0.0 -0.953939 0.728081 dB 0 65535
dC 20.0 0.0 0.0 1
  20.0 0.3 -0.953939 0.0 0.3 -0.953939 0.728081 noclimb 0 65535
noclimb 20.0 0.717027 -1.87212 1
  20.0 0.3 -0.953939 0.0 0.3 -0.953939 0.728081 dC 0 65535
climb 30.0 0.717027 -1.87212 1
  30.0 0.3 -0.953939 0.0 0.3 -0.953939 0.728081 dD 0 65535
dD 30.0 0.0 0.0 0
dE 40.0 0.0 0.0 1
  40.24 -0.32 -1.95959 0.12 -0.16 -0.979796 0.367007 small 0 65535
small 40.4118 -0.549009 -2.41249 1
  40.24 -0.32 -1.95959 0.12 -0.16 -0.979796 0.367007 dE 0 65535
-- step 4
dA 0.0 0.0 0.0 2
  0.0 0.0 -1.0 0.0 0.0 -1.0 6.66618e-004 stop 0 65535
  0.25 0.0 0.968246 0.25 0.0 0.968246 6.88447e-004 stopB 0 65535
stop 0.0 0.0 -2.001 1
  0.0 0.0 -1.0 0.0 0.0 -1.0 6.66618e-004 dA 0 65535
stopB 0.5 0.0 1.93752 1
  0.25 0.0 0.968246 0.25 0.0 0.968246 6.88447e-004 dA 0 65535
dB 10.0 0.0 0.0 1
  10.3585 0.0 -0.933524 0.358514 0.0 -0.933524 0.00338279 slide 0 65535
slide 11.2177 0.0 -1.67584 1
  10.3585 0.0 -0.933524 0.358514 0.0 -0.933524 0.00338279 dB 0 65535
dC 20.0 0.0 0.0 1
  20.0 0.358514 -0.933524 0.0 0.358514 -0.933524 0.00338289 noclimb 0 65535
noclimb 20.0 1.21771 -1.67584 1
  20.0 0.358514 -0.933524 0.0 0.358514 -0.933524 0.00338289 dC 0 65535
climb 30.0 1.21771 -1.67584 1
  30.0 0.358514 -0.933524 0.0 0.358514 -0.933524 0.00338289 dD 0 65535
dD 30.0 0.0 0.0 0
dE 40.0 0.0 0.0 1
  40.3294 -0.439207 -1.92317 0.164702 -0.219604 -0.961586 ~0.00568379 small 0 65535
small 40.6481 -0.86418 -2.29254 1
  40.3294 -0.439207 -1.92317 0.164702 -0.219604 -0.961586 ~0.00568379 dE 0 65535
""";

    public const string S2Program = """
; sphere -> polygon: cube, sphere mesh, ramp, a floor of two triangles (face, shared edge, corner)
c=CreateCube() : EntityType c,10 : Reg(c,"cube")
sp=CreateSphere(8) : PositionEntity sp,10,0,0 : EntityType sp,10 : Reg(sp,"sph")
r=CreateMesh() : s=CreateSurface(r)
Tri(s,-2,0,-2, -2,0,2, 2,2,-2) : Tri(s,-2,0,2, 2,2,2, 2,2,-2)
PositionEntity r,20,0,0 : EntityType r,10 : Reg(r,"ramp")
f=CreateMesh() : s=CreateSurface(f)
v0=AddVertex(s,-2,0,-2) : v1=AddVertex(s,-2,0,2) : v2=AddVertex(s,2,0,2) : v3=AddVertex(s,2,0,-2)
AddTriangle s,v0,v1,v2 : AddTriangle s,v0,v2,v3
PositionEntity f,40,0,0 : EntityType f,10 : Reg(f,"floor")
Reg(Ball(0.3,0.2,-4,1,0.5),"toCube")
Reg(Ball(10.2,0.3,-4,1,0.5),"toSph")
Reg(Ball(16.5,0.6,0.5,1,0.5),"toRamp")
Reg(Ball(40.5,2,0.7,1,0.5),"face")
Reg(Ball(41,2,1,1,0.5),"edge")
Reg(Ball(42.3,2,-2.2,1,0.5),"corner")
Reg(Ball(46,0.5,0,1,0.5),"side")
Collisions 1,10,2,2
For st=1 To 3
	TranslateEntity ents(5),0,0,1.5
	TranslateEntity ents(6),0,-0.1,1.5
	TranslateEntity ents(7),1.5,0,0
	For k=8 To 10 : TranslateEntity ents(k),0,-0.9,0 : Next
	TranslateEntity ents(11),-1.5,0,0
	U("step "+st)
Next
""";

    public const string S2Printed = """
-- step 1
cube 0.0 0.0 0.0 0
sph 10.0 0.0 0.0 0
ramp 20.0 0.0 0.0 0
floor 40.0 0.0 0.0 0
toCube 0.3 0.2 -2.5 0
toSph 10.2 0.2 -2.5 0
toRamp 18.0 0.6 0.5 0
face 40.5 1.1 0.7 0
edge 41.0 1.1 1.0 0
corner 42.3 1.1 -2.2 0
side 44.5 0.5 0.0 0
-- step 2
cube 0.0 0.0 0.0 1
  0.3 0.2 -1.0 0.0 0.0 -1.0 0.666667 toCube -1 0
sph 10.0 0.0 0.0 1
  10.1043 0.0345075 -0.972398 0.19148 0.191481 -0.962637 0.697523 toSph -1 97
ramp 20.0 0.0 0.0 1
  18.3056 0.152786 0.5 -0.447214 0.894427 0.0 0.0546441 toRamp -1 0
floor 40.0 0.0 0.0 3
  40.5 0.0 0.7 0.0 1.0 0.0 0.666667 face -1 0
  41.0 0.0 1.0 0.0 1.0 0.0 0.666667 edge -1 1
  42.0 2.98023e-008 -2.0 0.599998 0.692822 -0.4 0.837321 corner -1 1
toCube 0.3 0.2 -1.501 1
  0.3 0.2 -1.0 0.0 0.0 -1.0 0.666667 cube 1 0
toSph 10.2849 0.184932 -1.42698 1
  10.1043 0.0345075 -0.972398 0.19148 0.191481 -0.962637 0.697523 sph 1 97
toRamp 19.2159 1.16811 0.5 1
  18.3056 0.152786 0.5 -0.447214 0.894427 0.0 0.0546441 ramp 1 0
face 40.5 0.501 0.7 1
  40.5 0.0 0.7 0.0 1.0 0.0 0.666667 floor 1 0
edge 41.0 0.501 1.0 1
  41.0 0.0 1.0 0.0 1.0 0.0 0.666667 floor 1 1
corner 42.3615 ~0.270971 ~-2.24098 1
  42.0 2.98023e-008 -2.0 0.599998 0.692822 -0.4 0.837321 floor 1 1
side 43.0 0.5 0.0 0
-- step 3
cube 0.0 0.0 0.0 1
  0.3 0.2 -1.0 0.0 0.0 -1.0 6.66698e-004 toCube -1 0
sph 10.0 0.0 0.0 1
  10.1892 0.0891237 -0.94464 0.19148 0.191481 -0.962637 ~6.83592e-004 toSph -1 97
ramp 20.0 0.0 0.0 1
  19.4418 0.720894 0.5 -0.447214 0.894427 0.0 0.00148989 toRamp -1 0
floor 40.0 0.0 0.0 3
  40.5 0.0 0.7 0.0 1.0 0.0 0.0011111 face -1 0
  41.0 0.0 1.0 0.0 1.0 0.0 0.0011111 edge -1 0
  42.0 ~0.0 -2.0 0.722923 ~0.495082 ~-0.48195 ~0.0260338 corner -1 1
toCube 0.3 0.2 -1.501 1
  0.3 0.2 -1.0 0.0 0.0 -1.0 6.66698e-004 cube 1 0
toSph 10.5651 0.365088 -1.33542 1
  10.1892 0.0891237 -0.94464 0.19148 0.191481 -0.962637 ~6.83592e-004 sph 1 97
toRamp 20.4159 1.76811 0.5 1
  19.4418 0.720894 0.5 -0.447214 0.894427 0.0 0.00148989 ramp 1 0
face 40.5 0.501 0.7 1
  40.5 0.0 0.7 0.0 1.0 0.0 0.0011111 floor 1 0
edge 41.0 0.501 1.0 1
  41.0 0.0 1.0 0.0 1.0 0.0 0.0011111 floor 1 0
corner 42.6759 ~-0.413682 -2.45061 1
  42.0 ~0.0 -2.0 0.722923 ~0.495082 ~-0.48195 ~0.0260338 floor 1 1
side 41.5 0.5 0.0 0
""";

    public const string S3Program = """
; sphere -> box: face, edge, corner; rotated and scaled box entity; response 1 and 2
Reg(Boxy(0,0,0,10),"box")
b2=Boxy(10,0,0,10) : RotateEntity b2,0,30,0 : ScaleEntity b2,2,1,0.5 : Reg(b2,"rbox")
b3=CreatePivot() : PositionEntity b3,20,0,0 : EntityType b3,11 : EntityBox b3,0,0,0,1,2,3 : Reg(b3,"obox")
Reg(Ball(0.2,0.3,-4,1,0.5),"face")
Reg(Ball(1.2,0,-4,1,0.5),"edge")
Reg(Ball(1.3,1.3,-4,1,0.5),"corner")
Reg(Ball(10.5,0.2,-4,1,0.5),"rot")
Reg(Ball(23,1,1,2,0.5),"stopX")
Collisions 1,10,3,2
Collisions 2,11,3,1
For st=1 To 3
	For k=4 To 7 : TranslateEntity ents(k),0,0,1.5 : Next
	TranslateEntity ents(8),-1.5,0.1,0.2
	U("step "+st)
Next
""";

    public const string S3Printed = """
-- step 1
box 0.0 0.0 0.0 0
rbox 10.0 0.0 0.0 0
obox 20.0 0.0 0.0 1
  21.0 1.1 1.2 1.0 0.0 0.0 1.0 stopX 0 65535
face 0.2 0.3 -2.5 0
edge 1.2 0.0 -2.5 0
corner 1.3 1.3 -2.5 0
rot 10.5 0.2 -2.5 0
stopX 21.501 1.09993 1.19987 1
  21.0 1.1 1.2 1.0 0.0 0.0 1.0 obox 0 65535
-- step 2
box 0.0 0.0 0.0 3
  0.2 0.3 -1.0 0.0 0.0 -1.0 0.666667 face 0 65535
  1.0 0.0 -1.0 0.4 0.0 -0.916515 0.694495 edge 0 65535
  1.0 1.0 -1.0 0.6 0.6 -0.529151 0.823616 corner 0 65535
rbox 10.0 0.0 0.0 1
  10.25 0.2 -1.01036 0.5 0.0 -0.866025 0.704416 rot 0 65535
obox 20.0 0.0 0.0 1
  21.0 1.1 1.2 1.0 0.0 0.0 6.663e-004 stopX 0 65535
face 0.2 0.3 -1.501 1
  0.2 0.3 -1.0 0.0 0.0 -1.0 0.666667 box 0 65535
edge 1.3684 0.0 -1.38585 1
  1.0 0.0 -1.0 0.4 0.0 -0.916515 0.694495 box 0 65535
corner 1.3846 1.3846 -1.07461 1
  1.0 1.0 -1.0 0.6 0.6 -0.529151 0.823616 box 0 65535
rot 10.6925 0.2 -1.3334 1
  10.25 0.2 -1.01036 0.5 0.0 -0.866025 0.704416 rbox 0 65535
stopX 21.501 1.09993 1.19987 1
  21.0 1.1 1.2 1.0 0.0 0.0 6.663e-004 obox 0 65535
-- step 3
box 0.0 0.0 0.0 2
  0.2 0.3 -1.0 0.0 0.0 -1.0 6.66698e-004 face 0 65535
  1.0 0.0 -1.0 0.7368 0.0 -0.676111 0.031865 edge 0 65535
rbox 10.0 0.0 0.0 1
  10.4425 0.2 -0.89923 0.5 0.0 -0.866025 7.69745e-004 rot 0 65535
obox 20.0 0.0 0.0 1
  21.0 1.1 1.2 1.0 0.0 0.0 6.663e-004 stopX 0 65535
face 0.2 0.3 -1.501 1
  0.2 0.3 -1.0 0.0 0.0 -1.0 6.66698e-004 box 0 65535
edge 2.09256 0.0 -0.550368 1
  1.0 0.0 -1.0 0.7368 0.0 -0.676111 0.031865 box 0 65535
corner 1.3846 1.3846 0.42539 0
rot 11.342 0.2 -0.958398 1
  10.4425 0.2 -0.89923 0.5 0.0 -0.866025 7.69745e-004 rbox 0 65535
stopX 21.501 1.09993 1.19987 1
  21.0 1.1 1.2 1.0 0.0 0.0 6.663e-004 obox 0 65535
""";

    public const string S4Program = """
; walls into a corner (response 2), a slope with response 2 and 3, gravity on the slope
; corner: wall A facing -z at z=0 (from Wall), wall B facing -x at x=3
wa=Wall(0,0,0,10) : Reg(wa,"wallA")
wb=CreateMesh() : s=CreateSurface(wb) : Tri(s,0,-20,-20, 0,-20,40, 0,40,-20) : PositionEntity wb,3,0,0 : EntityType wb,10 : Reg(wb,"wallB")
; slope: rises along +x, 30 degrees-ish, at x 100: y = (x-100)*0.5
sl=CreateMesh() : s=CreateSurface(sl)
Tri(s,-10,-5,-10, -10,-5,10, 10,5,-10) : Tri(s,-10,-5,10, 10,5,10, 10,5,-10)
PositionEntity sl,100,0,0 : EntityType sl,10 : Reg(sl,"slope")
Reg(Ball(0,0,-2,1,1),"corner")
Reg(Ball(100,1.2,0,1,1),"up2")
Reg(Ball(100,1.2,4,2,1),"up3")
Reg(Ball(104,3.5,-4,1,1),"fall2")
Reg(Ball(104,3.5,-8,2,1),"fall3")
Collisions 1,10,2,2
Collisions 2,10,2,3
For st=1 To 4
	TranslateEntity ents(4),0.8,0,1.1
	TranslateEntity ents(5),1,0,0
	TranslateEntity ents(6),1,0,0
	TranslateEntity ents(7),0,-1,0
	TranslateEntity ents(8),0,-1,0
	U("step "+st)
Next
""";

    public const string S4Printed = """
-- step 1
wallA 0.0 0.0 0.0 1
  0.727273 0.0 0.0 0.0 0.0 -1.0 0.909091 corner -1 0
wallB 3.0 0.0 0.0 0
slope 100.0 0.0 0.0 4
  100.611 0.305573 0.0 -0.447214 0.894427 0.0 0.163928 up2 -1 1
  100.611 0.305573 4.0 -0.447214 0.894427 0.0 0.163928 up3 -1 1
  104.447 2.2236 -4.0 -0.447214 0.894427 0.0 0.38197 fall2 -1 1
  104.447 2.2236 -8.0 -0.447214 0.894427 0.0 0.38197 fall3 -1 0
corner 0.8 0.0 -1.001 1
  0.727273 0.0 0.0 0.0 0.0 -1.0 0.909091 wallA 1 0
up2 100.832 1.53532 0.0 1
  100.611 0.305573 0.0 -0.447214 0.894427 0.0 0.163928 slope 1 1
up3 100.832 1.53532 4.0 1
  100.611 0.305573 4.0 -0.447214 0.894427 0.0 0.163928 slope 1 1
fall2 103.752 2.99532 -4.0 1
  104.447 2.2236 -4.0 -0.447214 0.894427 0.0 0.38197 slope 1 1
fall3 104.0 3.11915 -8.0 1
  104.447 2.2236 -8.0 -0.447214 0.894427 0.0 0.38197 slope 1 0
-- step 2
wallA 0.0 0.0 0.0 1
  0.800727 0.0 0.0 0.0 0.0 -1.0 9.09133e-004 corner -1 0
wallB 3.0 0.0 0.0 0
slope 100.0 0.0 0.0 4
  101.282 0.640894 0.0 -0.447214 0.894427 0.0 0.00224337 up2 -1 1
  101.282 0.640894 4.0 -0.447214 0.894427 0.0 0.00224337 up3 -1 1
  104.2 2.09977 -4.0 -0.447214 0.894427 0.0 0.00111742 fall2 -1 1
  104.447 2.2236 -8.0 -0.447214 0.894427 0.0 0.00111742 fall3 -1 0
corner 1.6 0.0 -1.001 1
  0.800727 0.0 0.0 0.0 0.0 -1.0 9.09133e-004 wallA 1 0
up2 101.632 1.93532 0.0 1
  101.282 0.640894 0.0 -0.447214 0.894427 0.0 0.00224337 slope 1 1
up3 101.632 1.93532 4.0 1
  101.282 0.640894 4.0 -0.447214 0.894427 0.0 0.00224337 slope 1 1
fall2 103.352 2.79532 -4.0 1
  104.2 2.09977 -4.0 -0.447214 0.894427 0.0 0.00111742 slope 1 1
fall3 104.0 3.11915 -8.0 1
  104.447 2.2236 -8.0 -0.447214 0.894427 0.0 0.00111742 slope 1 0
-- step 3
wallA 0.0 0.0 0.0 1
  1.60073 0.0 0.0 0.0 0.0 -1.0 9.09133e-004 corner -1 0
wallB 3.0 0.0 0.0 1
  3.0 0.0 -1.001 -1.0 0.0 0.0 0.5 corner -1 0
slope 100.0 0.0 0.0 4
  102.082 1.04089 0.0 -0.447214 0.894427 0.0 0.00223484 up2 -1 1
  102.082 1.04089 4.0 -0.447214 0.894427 0.0 0.00223484 up3 -1 1
  103.8 1.89978 -4.0 -0.447214 0.894427 0.0 0.00111742 fall2 -1 0
  104.447 2.2236 -8.0 -0.447214 0.894427 0.0 0.00111742 fall3 -1 0
corner 1.999 0.0 -1.001 2
  1.60073 0.0 0.0 0.0 0.0 -1.0 9.09133e-004 wallA 1 0
  3.0 0.0 -1.001 -1.0 0.0 0.0 0.5 wallB 1 0
up2 102.432 2.33532 0.0 1
  102.082 1.04089 0.0 -0.447214 0.894427 0.0 0.00223484 slope 1 1
up3 102.432 2.33532 4.0 1
  102.082 1.04089 4.0 -0.447214 0.894427 0.0 0.00223484 slope 1 1
fall2 102.952 2.59532 -4.0 1
  103.8 1.89978 -4.0 -0.447214 0.894427 0.0 0.00111742 slope 1 0
fall3 104.0 3.11915 -8.0 1
  104.447 2.2236 -8.0 -0.447214 0.894427 0.0 0.00111742 slope 1 0
-- step 4
wallA 0.0 0.0 0.0 1
  1.99973 0.0 0.0 0.0 0.0 -1.0 9.09133e-004 corner -1 0
wallB 3.0 0.0 0.0 1
  3.0 0.0 -1.001 -1.0 0.0 0.0 0.00125006 corner -1 0
slope 100.0 0.0 0.0 4
  102.882 1.4409 0.0 -0.447214 0.894427 0.0 0.00224337 up2 -1 1
  102.882 1.4409 4.0 -0.447214 0.894427 0.0 0.00224337 up3 -1 1
  103.4 1.69978 -4.0 -0.447214 0.894427 0.0 0.00111742 fall2 -1 0
  104.447 2.2236 -8.0 -0.447214 0.894427 0.0 0.00111742 fall3 -1 0
corner 1.999 0.0 -1.001 2
  1.99973 0.0 0.0 0.0 0.0 -1.0 9.09133e-004 wallA 1 0
  3.0 0.0 -1.001 -1.0 0.0 0.0 0.00125006 wallB 1 0
up2 103.232 2.73532 0.0 1
  102.882 1.4409 0.0 -0.447214 0.894427 0.0 0.00224337 slope 1 1
up3 103.232 2.73532 4.0 1
  102.882 1.4409 4.0 -0.447214 0.894427 0.0 0.00224337 slope 1 1
fall2 102.552 2.39532 -4.0 1
  103.4 1.69978 -4.0 -0.447214 0.894427 0.0 0.00111742 slope 1 0
fall3 104.0 3.11915 -8.0 1
  104.447 2.2236 -8.0 -0.447214 0.894427 0.0 0.00111742 slope 1 0
""";

    public const string S5Program = """
; ellipsoid radii (x 1, y 0.5 and x 0.5, y 2) against a floor, a sphere and a box; one y radius 0 (= x)
f=CreateMesh() : s=CreateSurface(f) : Tri(s,-20,0,-20, -20,0,20, 20,0,20) : Tri(s,-20,0,-20, 20,0,20, 20,0,-20) : EntityType f,10 : Reg(f,"floor")
Reg(Ball(30,0,0,10,1),"dS")
Reg(Boxy(50,0,0,10),"dB")
e1=Ball(0,3,0,1,1) : EntityRadius e1,1,0.5 : Reg(e1,"flat")
e2=Ball(5,3,0,1,1) : EntityRadius e2,0.5,2 : Reg(e2,"tall")
e3=Ball(10,3,0,1,1) : EntityRadius e3,0.7,0 : Reg(e3,"round")
e4=Ball(30.3,0.2,-4,2,1) : EntityRadius e4,1,0.5 : Reg(e4,"toS")
e5=Ball(50.2,0.4,-4,3,1) : EntityRadius e5,0.5,1.5 : Reg(e5,"toB")
Collisions 1,10,2,2
Collisions 2,10,1,2
Collisions 3,10,3,2
For st=1 To 3
	For k=4 To 6 : TranslateEntity ents(k),0.1,-1.2,0 : Next
	TranslateEntity ents(7),0,0,1.5
	TranslateEntity ents(8),0,0,1.5
	U("step "+st)
Next
""";

    public const string S5Printed = """
-- step 1
floor 0.0 0.0 0.0 1
  5.08333 0.0 0.0 0.0 1.0 0.0 0.833333 tall -1 1
dS 30.0 0.0 0.0 0
dB 50.0 0.0 0.0 0
flat 0.1 1.8 0.0 0
tall 5.1 2.004 0.0 1
  5.08333 0.0 0.0 0.0 1.0 0.0 0.833333 floor 1 1
round 10.1 1.8 0.0 0
toS 30.3 0.2 -2.5 0
toB 50.2 0.4 -2.5 0
-- step 2
floor 0.0 0.0 0.0 2
  5.10033 0.0 0.0 0.0 1.0 0.0 0.00333329 tall -1 1
  10.1917 5.96046e-008 0.0 0.0 1.0 0.0 0.916667 round -1 1
dS 30.0 0.0 0.0 1
  30.15 0.1 -0.968246 0.15 0.2 -0.968246 0.375672 toS 0 65535
dB 50.0 0.0 0.0 1
  50.2 0.4 -1.0 0.0 0.0 -1.0 0.666667 toB 0 65535
flat 0.2 0.6 0.0 0
tall 5.2 2.004 0.0 1
  5.10033 0.0 0.0 0.0 1.0 0.0 0.00333329 floor 1 1
round 10.2 0.701 0.0 1
  10.1917 5.96046e-008 0.0 0.0 1.0 0.0 0.916667 floor 1 1
toS 30.4362 0.290775 -1.87893 1
  30.15 0.1 -0.968246 0.15 0.2 -0.968246 0.375672 dS 0 65535
toB 50.2 0.4 -1.501 1
  50.2 0.4 -1.0 0.0 0.0 -1.0 0.666667 dB 0 65535
-- step 3
floor 0.0 0.0 0.0 3
  0.208333 0.0 0.0 0.0 1.0 0.0 0.0833333 flat -1 1
  5.20033 0.0 0.0 0.0 1.0 0.0 0.00333329 tall -1 1
  10.2001 0.0 0.0 0.0 1.0 0.0 8.33372e-004 round -1 1
dS 30.0 0.0 0.0 1
  30.2181 0.145388 -0.931606 0.218081 0.290775 -0.931606 0.0104775 toS 0 65535
dB 50.0 0.0 0.0 1
  50.2 0.4 -1.0 0.0 0.0 -1.0 6.66698e-004 toB 0 65535
flat 0.3 0.5005 0.0 1
  0.208333 0.0 0.0 0.0 1.0 0.0 0.0833333 floor 1 1
tall 5.3 2.004 0.0 1
  5.20033 0.0 0.0 0.0 1.0 0.0 0.00333329 floor 1 1
round 10.3 0.701 0.0 1
  10.2001 0.0 0.0 0.0 1.0 0.0 8.33372e-004 floor 1 1
toS 30.7379 0.491958 -1.66806 1
  30.2181 0.145388 -0.931606 0.218081 0.290775 -0.931606 0.0104775 dS 0 65535
toB 50.2 0.4 -1.501 1
  50.2 0.4 -1.0 0.0 0.0 -1.0 6.66698e-004 dB 0 65535
""";

    public const string S6Program = """
; a type colliding with itself; two balls moving into each other; and a third resting one
Reg(Ball(0,0,-3,1,1),"a")
Reg(Ball(0.4,0,3,1,1),"b")
Reg(Ball(5,0,0,1,1),"rest")
Reg(Ball(5,0,-4,1,1),"c")
Collisions 1,1,1,2
For st=1 To 3
	TranslateEntity ents(1),0,0,1
	TranslateEntity ents(2),0,0,-1
	TranslateEntity ents(4),0,0,1.2
	U("step "+st)
Next
""";

    public const string S6Printed = """
-- step 1
a 0.0 0.0 -2.0 0
b 0.4 0.0 2.0 0
rest 5.0 0.0 0.0 0
c 5.0 0.0 -2.8 0
-- step 2
a 0.0 0.0 -1.0 0
b 0.4 0.0 1.0 0
rest 5.0 0.0 0.0 1
  5.0 0.0 -1.0 0.0 0.0 -1.0 0.666667 c 0 65535
c 5.0 0.0 -2.001 1
  5.0 0.0 -1.0 0.0 0.0 -1.0 0.666667 rest 0 65535
-- step 3
a -0.188241 0.0 -0.922188 2
  0.2 0.0 0.0202041 -0.2 0.0 -0.979796 0.0404081 b 0 65535
  0.10588 0.0 0.0335804 0.29412 0.0 0.955768 0.0106512 b 0 65535
b 0.678411 0.0 0.904719 1
  0.10588 0.0 0.0335804 0.29412 0.0 0.955768 0.0106512 a 0 65535
rest 5.0 0.0 0.0 1
  5.0 0.0 -1.0 0.0 0.0 -1.0 8.33306e-004 c 0 65535
c 5.0 0.0 -2.001 1
  5.0 0.0 -1.0 0.0 0.0 -1.0 8.33306e-004 rest 0 65535
""";

    public const string S7Program = """
; moving, rotated and scaled targets. A moving cube before the source in tree order and one after it.
c1=CreateCube() : EntityType c1,10 : Reg(c1,"early")
Reg(Ball(0,0,-4,1,0.5),"s1")
Reg(Ball(10,0,-4,1,0.5),"s2")
c2=CreateCube() : PositionEntity c2,10,0,0 : EntityType c2,10 : Reg(c2,"late")
c3=CreateCube() : PositionEntity c3,20,0,0 : RotateEntity c3,0,45,0 : ScaleEntity c3,1,2,1 : EntityType c3,10 : Reg(c3,"rotsc")
Reg(Ball(20.3,0.5,-5,1,0.5),"s3")
sp=CreateSphere(8) : PositionEntity sp,30,0,0 : ScaleEntity sp,2,1,1 : EntityType sp,11 : Reg(sp,"scsph")
Reg(Ball(31.4,0.2,-5,1,0.5),"s4")
c5=Ball(40,0,0,11,1) : ScaleEntity c5,3,3,3 : Reg(c5,"scball")
Reg(Ball(40,0,-5,2,0.5),"s5")
Collisions 1,10,2,2
Collisions 1,11,2,2
Collisions 2,11,1,1
For st=1 To 4
	TranslateEntity c1,0,0,-0.3
	TranslateEntity c2,0,0,-0.3
	TranslateEntity ents(2),0,0,0.6
	TranslateEntity ents(3),0,0,0.6
	For k=6 To 10 Step 2 : TranslateEntity ents(k),0,0,1.2 : Next
	U("step "+st)
Next
""";

    public const string S7Printed = """
-- step 1
early 0.0 0.0 -0.3 0
s1 0.0 0.0 -3.4 0
s2 10.0 0.0 -3.4 0
late 10.0 0.0 -0.3 0
rotsc 20.0 0.0 0.0 0
s3 20.3 0.5 -3.8 0
scsph 30.0 0.0 0.0 0
s4 31.4 0.2 -3.8 0
scball 40.0 0.0 0.0 0
s5 40.0 0.0 -3.8 0
-- step 2
early 0.0 0.0 -0.6 0
s1 0.0 0.0 -2.8 0
s2 10.0 0.0 -2.8 0
late 10.0 0.0 -0.6 0
rotsc 20.0 0.0 0.0 0
s3 20.3 0.5 -2.6 0
scsph 30.0 0.0 0.0 0
s4 31.4 0.2 -2.6 0
scball 40.0 0.0 0.0 0
s5 40.0 0.0 -2.6 0
-- step 3
early 0.0 0.0 -0.9 1
  0.0 0.0 -1.9 0.0 0.0 -1.0 0.666667 s1 -1 1
s1 0.0 0.0 -2.401 1
  0.0 0.0 -1.9 0.0 0.0 -1.0 0.666667 early 1 1
s2 10.0 0.0 -2.2 0
late 10.0 0.0 -0.9 0
rotsc 20.0 0.0 0.0 1
  20.0 0.5 -1.41421 0.599998 0.0 -0.800001 0.654822 s3 -1 6
s3 20.4994 0.5 -1.6659 1
  20.0 0.5 -1.41421 0.599998 0.0 -0.800001 0.654822 rotsc 1 6
scsph 30.0 0.0 0.0 0
s4 31.4 0.2 -1.4 0
scball 40.0 0.0 0.0 1
  40.0 0.0 -1.0 0.0 0.0 -1.0 0.916666 s5 0 65535
s5 40.0 0.0 -1.501 1
  40.0 0.0 -1.0 0.0 0.0 -1.0 0.916666 scball 0 65535
-- step 4
early 0.0 0.0 -1.2 0
s1 0.0 0.0 -1.801 0
s2 10.0 0.0 -1.6 0
late 10.0 0.0 -1.2 0
rotsc 20.0 0.0 0.0 1
  20.1459 0.5 -1.26835 0.707107 0.0 -0.707107 0.0366666 s3 -1 1
s3 21.0781 0.5 -1.04461 1
  20.1459 0.5 -1.26835 0.707107 0.0 -0.707107 0.0366666 rotsc 1 1
scsph 30.0 0.0 0.0 1
  31.2453 0.0913861 ~-0.742081 0.309307 0.217228 -0.925819 0.162507 s4 -1 99
s4 31.6881 0.402335 -1.06235 1
  31.2453 0.0913861 ~-0.742081 0.309307 0.217228 -0.925819 0.162507 scsph 1 99
scball 40.0 0.0 0.0 1
  40.0 0.0 -1.0 0.0 0.0 -1.0 8.33472e-004 s5 0 65535
s5 40.0 0.0 -1.501 1
  40.0 0.0 -1.0 0.0 0.0 -1.0 8.33472e-004 scball 0 65535
""";

    public const string S8Program = """
; parent moves, its child collides afterwards (child sweeps from its previous world position)
Reg(Wall(0,0,0,10),"wall")
p=CreatePivot() : PositionEntity p,0,0,-3 : Reg(p,"parent")
ch=CreatePivot(p) : PositionEntity ch,0.5,0,0 : EntityType ch,1 : EntityRadius ch,1 : Reg(ch,"child")
p2=CreatePivot() : PositionEntity p2,10,0,-3 : EntityType p2,1 : EntityRadius p2,1 : Reg(p2,"cparent")
ch2=CreatePivot(p2) : PositionEntity ch2,0,0,1 : EntityType ch2,1 : EntityRadius ch2,0.5 : Reg(ch2,"cchild")
p3=CreatePivot() : PositionEntity p3,20,0,-3 : ScaleEntity p3,2,2,2 : RotateEntity p3,0,30,0 : Reg(p3,"sparent")
ch3=CreatePivot(p3) : PositionEntity ch3,0.25,0,0 : EntityType ch3,1 : EntityRadius ch3,1 : Reg(ch3,"schild")
Collisions 1,10,2,2
For st=1 To 3
	TranslateEntity p,0,0,1
	TranslateEntity p2,0.1,0,1
	TranslateEntity p3,0,0,1
	U("step "+st)
	Print "local "+EntityX(ch)+" "+EntityY(ch)+" "+EntityZ(ch)+" / "+EntityX(ch2)+" "+EntityY(ch2)+" "+EntityZ(ch2)+" / "+EntityX(ch3)+" "+EntityY(ch3)+" "+EntityZ(ch3)
Next
""";

    public const string S8Printed = """
-- step 1
wall 0.0 0.0 0.0 0
parent 0.0 0.0 -2.0 0
child 0.5 0.0 -2.0 0
cparent 10.1 0.0 -2.0 0
cchild 10.1 0.0 -1.0 0
sparent 20.0 0.0 -2.0 0
schild 20.433 0.0 -1.75 0
local 0.5 0.0 0.0 / 0.0 0.0 1.0 / 0.25 0.0 0.0
-- step 2
wall 0.0 0.0 0.0 4
  0.5 0.0 0.0 0.0 0.0 -1.0 1.0 child -1 0
  10.2 0.0 0.0 0.0 0.0 -1.0 1.0 cparent -1 0
  10.1501 0.0 0.0 0.0 0.0 -1.0 0.500501 cchild -1 0
  20.2165 -0.216507 0.0 0.216507 0.216507 -0.951972 0.798028 schild -1 0
parent 0.0 0.0 -1.0 0
child 0.5 0.0 -1.001 1
  0.5 0.0 0.0 0.0 0.0 -1.0 1.0 wall 1 0
cparent 10.2 0.0 -1.001 1
  10.2 0.0 0.0 0.0 0.0 -1.0 1.0 wall 1 0
cchild 10.2 0.0 -0.501 1
  10.1501 0.0 0.0 0.0 0.0 -1.0 0.500501 wall 1 0
sparent 20.0 0.0 -1.0 0
schild 20.4749 0.0418445 -0.933989 1
  20.2165 -0.216507 0.0 0.216507 0.216507 -0.951972 0.798028 wall 1 0
local 0.5 0.0 -0.00100005 / 0.0 0.0 0.5 / 0.222122 0.0209222 -0.0901308
-- step 3
wall 0.0 0.0 0.0 3
  0.5 0.0 0.0 0.0 0.0 -1.0 0.00100005 child -1 0
  10.2001 0.0 0.0 0.0 0.0 -1.0 0.00100005 cparent -1 0
  20.2165 -0.216506 0.0 0.25835 0.25835 -0.930865 0.00312346 schild -1 0
parent 0.0 0.0 0.0 0
child 0.5 0.0 -1.001 1
  0.5 0.0 0.0 0.0 0.0 -1.0 0.00100005 wall 1 0
cparent 10.3 0.0 -1.001 1
  10.2001 0.0 0.0 0.0 0.0 -1.0 0.00100005 wall 1 0
cchild 10.3 0.0 -0.501 0
sparent 20.0 0.0 0.0 0
schild 20.7149 0.281841 ~-0.798723 1
  20.2165 -0.216506 0.0 0.25835 0.25835 -0.930865 0.00312346 wall 1 0
local 0.5 0.0 -1.001 / 0.0 0.0 0.5 / 0.109859 0.14092 ~-0.52457
""";

    public const string S9Program = """
; rules: a rule added twice (the second is ignored), ClearCollisions, a new rule afterwards; EntityCollided
c=CreateCube() : EntityType c,10 : Reg(c,"cube")
Reg(Wall(10,0,0,11),"wall")
Reg(Ball(0.5,0,-5,1,0.5),"a")
Reg(Ball(10,0,-5,1,0.5),"b")
Collisions 1,10,1,1
Collisions 1,10,2,2
Collisions 1,11,2,2
Print "type "+GetEntityType(ents(3))+" "+GetEntityType(ents(1))+" "+GetEntityType(ents(2))
For st=1 To 2
	TranslateEntity ents(3),0,0,2
	TranslateEntity ents(4),0,0,2
	U("step "+st)
	Print "collided "+Who(EntityCollided(ents(3),10))+" "+Who(EntityCollided(ents(3),11))+" "+Who(EntityCollided(ents(4),11))+" "+Who(EntityCollided(ents(2),1))
Next
ClearCollisions
PositionEntity ents(3),0.5,0,-3 : ResetEntity ents(3)
PositionEntity ents(4),10,0,-3 : ResetEntity ents(4)
TranslateEntity ents(3),0,0,2
TranslateEntity ents(4),0,0,2
U("cleared")
Collisions 1,10,2,1
TranslateEntity ents(3),0,0,1
TranslateEntity ents(4),0,0,4
U("new rule")
""";

    public const string S9Printed = """
type 1 10 11
-- step 1
cube 0.0 0.0 0.0 0
wall 10.0 0.0 0.0 0
a 0.5 0.0 -3.0 0
b 10.0 0.0 -3.0 0
collided 0 0 0 0
-- step 2
cube 0.0 0.0 0.0 1
  0.333333 0.0 -0.942809 0.333333 0.0 -0.942809 0.792893 a 0 65535
wall 10.0 0.0 0.0 0
a 0.5 0.0 -1.41527 1
  0.333333 0.0 -0.942809 0.333333 0.0 -0.942809 0.792893 cube 0 65535
b 10.0 0.0 -1.0 0
collided cube 0 0 0
-- cleared
cube 0.0 0.0 0.0 0
wall 10.0 0.0 0.0 0
a 0.5 0.0 -1.0 0
b 10.0 0.0 -1.0 0
-- new rule
cube 0.0 0.0 0.0 0
wall 10.0 0.0 0.0 0
a 0.5 0.0 0.0 0
b 10.0 0.0 3.0 0
""";

    public const string S10Program = """
; ResetEntity, EntityType resets, EntityType recursive (polygon walls, stop)
Reg(SmallWall(0,0,0,10),"w0")
Reg(SmallWall(5,0,0,10),"w5")
Reg(SmallWall(10,0,0,10),"w10")
Reg(SmallWall(15,0,0,10),"w15")
Reg(SmallWall(20,0,0,10),"w20")
Reg(Ball(0,0,-2,1,1),"reset")
Reg(Ball(5,0,-2,1,1),"noreset")
Reg(Ball(10,0,-2,1,1),"retype")
p=CreatePivot() : PositionEntity p,15,0,-2 : Reg(p,"par")
k1=CreatePivot(p) : PositionEntity k1,0,0,0 : EntityRadius k1,0.5 : Reg(k1,"kid1")
k2=CreatePivot(k1) : PositionEntity k2,5,0,0 : Reg(k2,"kid2")
Collisions 1,10,2,1
U("start")
PositionEntity ents(6),0,0,3 : ResetEntity ents(6)
PositionEntity ents(7),5,0,3
PositionEntity ents(8),10,0,3 : EntityType ents(8),1
EntityType p,1,True
Print "types "+GetEntityType(p)+" "+GetEntityType(k1)+" "+GetEntityType(k2)
U("teleported")
PositionEntity ents(6),0,0,-2
PositionEntity ents(7),5,0,-2
PositionEntity ents(8),10,0,-2
U("back")
PositionEntity p,15,0,3
U("parent through")
PositionEntity p,15,0,-2
EntityType p,0
U("parent untyped")
EntityType p,0,True
PositionEntity p,15,0,3
U("untyped")
""";

    public const string S10Printed = """
-- start
w0 0.0 0.0 0.0 0
w5 5.0 0.0 0.0 0
w10 10.0 0.0 0.0 0
w15 15.0 0.0 0.0 0
w20 20.0 0.0 0.0 0
reset 0.0 0.0 -2.0 0
noreset 5.0 0.0 -2.0 0
retype 10.0 0.0 -2.0 0
par 15.0 0.0 -2.0 0
kid1 15.0 0.0 -2.0 0
kid2 20.0 0.0 -2.0 0
types 1 1 1
-- teleported
w0 0.0 0.0 0.0 0
w5 5.0 0.0 0.0 1
  5.0 0.0 0.0 0.0 0.0 -1.0 0.2 noreset -1 0
w10 10.0 0.0 0.0 0
w15 15.0 0.0 0.0 0
w20 20.0 0.0 0.0 0
reset 0.0 0.0 3.0 0
noreset 5.0 0.0 -1.001 1
  5.0 0.0 0.0 0.0 0.0 -1.0 0.2 w5 1 0
retype 10.0 0.0 3.0 0
par 15.0 0.0 -2.0 0
kid1 15.0 0.0 -2.0 0
kid2 20.0 0.0 -2.0 0
-- back
w0 0.0 0.0 0.0 0
w5 5.0 0.0 0.0 0
w10 10.0 0.0 0.0 0
w15 15.0 0.0 0.0 0
w20 20.0 0.0 0.0 0
reset 0.0 0.0 -2.0 0
noreset 5.0 0.0 -2.0 0
retype 10.0 0.0 -2.0 0
par 15.0 0.0 -2.0 0
kid1 15.0 0.0 -2.0 0
kid2 20.0 0.0 -2.0 0
-- parent through
w0 0.0 0.0 0.0 0
w5 5.0 0.0 0.0 0
w10 10.0 0.0 0.0 0
w15 15.0 0.0 0.0 1
  15.0 0.0 0.0 0.0 0.0 -1.0 0.2 par -1 0
w20 20.0 0.0 0.0 0
reset 0.0 0.0 -2.0 0
noreset 5.0 0.0 -2.0 0
retype 10.0 0.0 -2.0 0
par 15.0 0.0 -1.001 1
  15.0 0.0 0.0 0.0 0.0 -1.0 0.2 w15 1 0
kid1 15.0 0.0 -1.001 0
kid2 20.0 0.0 -1.001 0
-- parent untyped
w0 0.0 0.0 0.0 0
w5 5.0 0.0 0.0 0
w10 10.0 0.0 0.0 0
w15 15.0 0.0 0.0 0
w20 20.0 0.0 0.0 0
reset 0.0 0.0 -2.0 0
noreset 5.0 0.0 -2.0 0
retype 10.0 0.0 -2.0 0
par 15.0 0.0 -2.0 0
kid1 15.0 0.0 -2.0 0
kid2 20.0 0.0 -2.0 0
-- untyped
w0 0.0 0.0 0.0 0
w5 5.0 0.0 0.0 0
w10 10.0 0.0 0.0 0
w15 15.0 0.0 0.0 0
w20 20.0 0.0 0.0 0
reset 0.0 0.0 -2.0 0
noreset 5.0 0.0 -2.0 0
retype 10.0 0.0 -2.0 0
par 15.0 0.0 3.0 0
kid1 15.0 0.0 3.0 0
kid2 20.0 0.0 3.0 0
""";

    public const string S11Program = """
; a destination freed after a collision; a hidden destination is not hit; hidden entities keep records
Reg(SmallWall(0,0,0,10),"wall")
w2=SmallWall(10,0,0,10) : Reg(w2,"wall2")
d=Ball(20,0,0,11,1) : Reg(d,"ball")
Reg(Ball(10,0,-2,1,1),"toHid")
Reg(Ball(20,0,-4,1,1),"toBall")
Reg(Ball(0,0,-2,1,1),"hid")
Collisions 1,10,2,1
Collisions 1,11,1,1
TranslateEntity ents(4),0,0,1.5
TranslateEntity ents(5),0,0,3
TranslateEntity ents(6),0,0,1.5
U("first")
FreeEntity d : dead(3)=1
Show(ents(5))
Print "after free "+(EntityCollided(ents(5),11)=d)+" "+(CollisionEntity(ents(5),1)=d)
HideEntity w2 : HideEntity ents(6)
PositionEntity ents(4),10,0,-2
TranslateEntity ents(4),0,0,3
TranslateEntity ents(5),0,0,3
U("hidden")
""";

    public const string S11Printed = """
-- first
wall 0.0 0.0 0.0 1
  0.0 0.0 0.0 0.0 0.0 -1.0 0.666667 hid -1 0
wall2 10.0 0.0 0.0 1
  10.0 0.0 0.0 0.0 0.0 -1.0 0.666667 toHid -1 0
ball 20.0 0.0 0.0 1
  20.0 0.0 -1.0 0.0 0.0 -1.0 0.666667 toBall 0 65535
toHid 10.0 0.0 -1.001 1
  10.0 0.0 0.0 0.0 0.0 -1.0 0.666667 wall2 1 0
toBall 20.0 0.0 -2.001 1
  20.0 0.0 -1.0 0.0 0.0 -1.0 0.666667 ball 0 65535
hid 0.0 0.0 -1.001 1
  0.0 0.0 0.0 0.0 0.0 -1.0 0.666667 wall 1 0
toBall 20.0 0.0 -2.001 1
  20.0 0.0 -1.0 0.0 0.0 -1.0 0.666667 ball 0 65535
after free 0 1
-- hidden
wall 0.0 0.0 0.0 0
wall2 10.0 0.0 0.0 1
  10.0 0.0 0.0 0.0 0.0 -1.0 0.666667 toHid -1 0
toHid 10.0 0.0 1.0 0
toBall 20.0 0.0 0.999 0
hid 0.0 0.0 -1.001 1
  0.0 0.0 0.0 0.0 0.0 -1.0 0.666667 wall 1 0
""";

    public const string S12Program = """
; the hit limit: a sphere driven into a narrowing wedge, into a three-wall corner, across a floor's shared edge
Function Plane(nx#,nz#,ox#,oz#,t)
	; a vertical wall through (ox,0,oz) facing (nx,0,nz): two big triangles
	m=CreateMesh() : s=CreateSurface(m)
	tx#=-nz : tz#=nx
	Tri(s,ox-tx*20,-20,oz-tz*20, ox-tx*20,20,oz-tz*20, ox+tx*20,20,oz+tz*20)
	Tri(s,ox-tx*20,-20,oz-tz*20, ox+tx*20,20,oz+tz*20, ox+tx*20,-20,oz+tz*20)
	EntityType m,t
	Return m
End Function
; wedge apex at (0,0,0) opening to -z, half angle about 11 degrees
Reg(Plane(-0.98,-0.2,0,0,10),"wL")
Reg(Plane(0.98,-0.2,0,0,10),"wR")
Reg(Ball(0,0,-8,1,1),"wedge")
Reg(Ball(0.05,0.1,-8,1,1),"wedge2")
; three-wall corner at x=30: floor y=0 (faces +y), wall z=0 (faces -z), wall x=33 (faces -x)
f=CreateMesh() : s=CreateSurface(f) : Tri(s,20,0,-20, 20,0,20, 40,0,20) : Tri(s,20,0,-20, 40,0,20, 40,0,-20) : EntityType f,11 : Reg(f,"floor")
Reg(Plane(0,-1,30,0,11),"wZ")
Reg(Plane(-1,0,33,0,11),"wX")
Reg(Ball(30,1.5,-3,2,1),"corner")
Collisions 1,10,2,2
Collisions 2,11,2,2
Collisions 3,11,2,3
Reg(Ball(25,1.2,-5,3,1),"diag")
For st=1 To 4
	TranslateEntity ents(3),0,0,3
	TranslateEntity ents(4),0,0,3
	TranslateEntity ents(8),1,-1,1.2
	TranslateEntity ents(9),0.3,-0.4,2.5
	U("step "+st)
Next
""";

    public const string S12Printed = """
-- step 1
wL 0.0 0.0 0.0 2
  0.979804 0.0 -4.80104 -0.979804 0.0 -0.19996 0.999666 wedge -1 1
  1.0298 0.1 -5.04604 -0.979804 0.0 -0.19996 0.918 wedge2 -1 1
wR 0.0 0.0 0.0 1
  -0.980315 0.0 -4.80354 0.979804 0.0 -0.19996 0.434151 wedge -1 0
wedge -3.04164e-007 0.0 -5.006 2
  0.979804 0.0 -4.80104 -0.979804 0.0 -0.19996 0.999666 wL 1 1
  -0.980315 0.0 -4.80354 0.979804 0.0 -0.19996 0.434151 wR 1 0
wedge2 8.23192e-004 0.1 -5.01004 1
  1.0298 0.1 -5.04604 -0.979804 0.0 -0.19996 0.918 wL 1 1
floor 0.0 0.0 0.0 2
  30.5 0.0 -2.4 0.0 1.0 0.0 0.5 corner -1 1
  25.15 0.0 -3.75 0.0 1.0 0.0 0.5 diag -1 0
wZ 0.0 0.0 0.0 0
wX 0.0 0.0 0.0 0
corner 31.0 1.001 -1.8 1
  30.5 0.0 -2.4 0.0 1.0 0.0 0.5 floor 1 1
diag 25.3 1.001 -2.5 1
  25.15 0.0 -3.75 0.0 1.0 0.0 0.5 floor 1 0
-- step 2
wL 0.0 0.0 0.0 2
  0.980314 0.0 -4.80354 -0.979804 0.0 -0.19996 8.68152e-004 wedge -1 1
  0.980627 0.1 -4.80507 -0.979804 0.0 -0.19996 0.00166708 wedge2 -1 1
wR 0.0 0.0 0.0 2
  -0.979804 0.0 -4.80104 0.979804 0.0 -0.19996 0.00166708 wedge -1 0
  -0.980315 0.1 -4.80354 0.979804 0.0 -0.19996 0.00226922 wedge2 -1 0
wedge -3.04164e-007 0.0 -5.006 2
  -0.979804 0.0 -4.80104 0.979804 0.0 -0.19996 0.00166708 wR 1 0
  0.980314 0.0 -4.80354 -0.979804 0.0 -0.19996 8.68152e-004 wL 1 1
wedge2 -3.07104e-007 0.1 -5.006 2
  0.980627 0.1 -4.80507 -0.979804 0.0 -0.19996 0.00166708 wL 1 1
  -0.980315 0.1 -4.80354 0.979804 0.0 -0.19996 0.00226922 wR 1 0
floor 0.0 0.0 0.0 2
  31.001 0.0 -1.7988 0.0 1.0 0.0 0.00100005 corner -1 1
  25.3007 0.0 -2.49375 0.0 1.0 0.0 0.00250012 diag -1 0
wZ 0.0 0.0 0.0 2
  31.6667 1.001 5.96046e-008 0.0 0.0 -1.0 0.666667 corner -1 1
  25.48 1.001 0.0 0.0 0.0 -1.0 0.6 diag -1 0
wX 0.0 0.0 0.0 1
  33.0 1.001 -1.001 -1.0 0.0 0.0 1.0 corner -1 1
corner 31.999 1.001 -1.001 3
  31.001 0.0 -1.7988 0.0 1.0 0.0 0.00100005 floor 1 1
  31.6667 1.001 5.96046e-008 0.0 0.0 -1.0 0.666667 wZ 1 1
  33.0 1.001 -1.001 -1.0 0.0 0.0 1.0 wX 1 1
diag 25.6 1.001 -1.001 2
  25.3007 0.0 -2.49375 0.0 1.0 0.0 0.00250012 floor 1 0
  25.48 1.001 0.0 0.0 0.0 -1.0 0.6 wZ 1 0
-- step 3
wL 0.0 0.0 0.0 2
  0.980314 0.0 -4.80354 -0.979804 0.0 -0.19996 8.68152e-004 wedge -1 1
  0.980314 0.1 -4.80354 -0.979804 0.0 -0.19996 8.68359e-004 wedge2 -1 1
wR 0.0 0.0 0.0 2
  -0.979804 0.0 -4.80104 0.979804 0.0 -0.19996 0.00166688 wedge -1 0
  -0.979804 0.1 -4.80104 0.979804 0.0 -0.19996 0.00166688 wedge2 -1 0
wedge -3.04164e-007 0.0 -5.006 2
  -0.979804 0.0 -4.80104 0.979804 0.0 -0.19996 0.00166688 wR 1 0
  0.980314 0.0 -4.80354 -0.979804 0.0 -0.19996 8.68152e-004 wL 1 1
wedge2 -1.85437e-007 0.1 -5.006 2
  -0.979804 0.1 -4.80104 0.979804 0.0 -0.19996 0.00166688 wR 1 0
  0.980314 0.1 -4.80354 -0.979804 0.0 -0.19996 8.68359e-004 wL 1 1
floor 0.0 0.0 0.0 2
  31.999 0.0 -1.001 0.0 1.0 0.0 0.00100005 corner -1 1
  25.6007 0.0 -1.001 0.0 1.0 0.0 0.00250012 diag -1 0
wZ 0.0 0.0 0.0 2
  31.9998 1.00017 0.0 0.0 0.0 -1.0 8.33273e-004 corner -1 1
  25.6001 1.00084 0.0 0.0 0.0 -1.0 4.00019e-004 diag -1 0
wX 0.0 0.0 0.0 1
  33.0 1.0 -1.001 -1.0 0.0 0.0 9.99451e-004 corner -1 1
corner 31.999 1.001 -1.001 3
  31.9998 1.00017 0.0 0.0 0.0 -1.0 8.33273e-004 wZ 1 1
  33.0 1.0 -1.001 -1.0 0.0 0.0 9.99451e-004 wX 1 1
  31.999 0.0 -1.001 0.0 1.0 0.0 0.00100005 floor 1 1
diag 25.9 1.001 -1.001 2
  25.6001 1.00084 0.0 0.0 0.0 -1.0 4.00019e-004 wZ 1 0
  25.6007 0.0 -1.001 0.0 1.0 0.0 0.00250012 floor 1 0
-- step 4
wL 0.0 0.0 0.0 2
  0.980314 0.0 -4.80354 -0.979804 0.0 -0.19996 8.68152e-004 wedge -1 1
  0.980314 0.1 -4.80354 -0.979804 0.0 -0.19996 8.68152e-004 wedge2 -1 1
wR 0.0 0.0 0.0 2
  -0.979804 0.0 -4.80104 0.979804 0.0 -0.19996 0.00166688 wedge -1 0
  -0.979804 0.1 -4.80104 0.979804 0.0 -0.19996 0.00166688 wedge2 -1 0
wedge -3.04164e-007 0.0 -5.006 2
  -0.979804 0.0 -4.80104 0.979804 0.0 -0.19996 0.00166688 wR 1 0
  0.980314 0.0 -4.80354 -0.979804 0.0 -0.19996 8.68152e-004 wL 1 1
wedge2 -1.85437e-007 0.1 -5.006 2
  -0.979804 0.1 -4.80104 0.979804 0.0 -0.19996 0.00166688 wR 1 0
  0.980314 0.1 -4.80354 -0.979804 0.0 -0.19996 8.68152e-004 wL 1 1
floor 0.0 0.0 0.0 2
  31.999 0.0 -1.001 0.0 1.0 0.0 0.00100005 corner -1 1
  25.9007 0.0 -1.001 0.0 1.0 0.0 0.00250012 diag -1 0
wZ 0.0 0.0 0.0 2
  31.9998 1.00017 0.0 0.0 0.0 -1.0 8.33273e-004 corner -1 1
  25.9001 1.00084 0.0 0.0 0.0 -1.0 4.00019e-004 diag -1 0
wX 0.0 0.0 0.0 1
  33.0 1.0 -1.001 -1.0 0.0 0.0 9.99451e-004 corner -1 1
corner 31.999 1.001 -1.001 3
  31.9998 1.00017 0.0 0.0 0.0 -1.0 8.33273e-004 wZ 1 1
  33.0 1.0 -1.001 -1.0 0.0 0.0 9.99451e-004 wX 1 1
  31.999 0.0 -1.001 0.0 1.0 0.0 0.00100005 floor 1 1
diag 26.2 1.001 -1.001 2
  25.9001 1.00084 0.0 0.0 0.0 -1.0 4.00019e-004 wZ 1 0
  25.9007 0.0 -1.001 0.0 1.0 0.0 0.00250012 floor 1 0
""";

    public const string S13Program = """
; the hit limit: sliding inside a faceted ball (many hits in one update), and nearly parallel walls (squished)
b=CreateSphere(32) : FlipMesh b : ScaleMesh b,5,5,5 : EntityType b,10 : Reg(b,"bowl")
Reg(Ball(0,0,-4.4,1,0.5),"slider")
Reg(Ball(0,0,-4.4,1,0.5),"slider2")
Collisions 1,10,2,2
TranslateEntity ents(2),6,0,0.3
TranslateEntity ents(3),2,0,0
U("slide")
Function Plane(nx#,nz#,ox#,oz#,t)
	m=CreateMesh() : s=CreateSurface(m)
	tx#=-nz : tz#=nx
	Tri(s,ox-tx*20,-20,oz-tz*20, ox-tx*20,20,oz-tz*20, ox+tx*20,20,oz+tz*20)
	Tri(s,ox-tx*20,-20,oz-tz*20, ox+tx*20,20,oz+tz*20, ox+tx*20,-20,oz+tz*20)
	PositionEntity m,100,0,0
	EntityType m,t
	Return m
End Function
a#=0.0004
Reg(Plane(-Sin(a*57.29578),-Cos(a*57.29578),0,0,11),"pL")
Reg(Plane(Sin(a*57.29578),-Cos(a*57.29578),0,0,11),"pR")
Reg(Ball(100.3,0,-6,2,1),"sq1")
Reg(Ball(99.6,0,-6,2,1),"sq2")
Reg(Ball(100,0,-6,2,1),"sq3")
Collisions 2,11,2,2
For st=1 To 3
	TranslateEntity ents(6),-0.5,0,3
	TranslateEntity ents(7),0.5,0,3
	TranslateEntity ents(8),0,0,3
	U("squish "+st)
Next
""";

    public const string S13Printed = """
-- slide
bowl 0.0 0.0 0.0 12
  1.27951 -0.0245041 -4.82652 -0.242689 0.0490081 0.968866 0.193027 slider -1 2052
  1.48225 0.0261125 -4.77231 -0.336485 -0.0490081 0.940413 0.0348581 slider -1 1927
  1.9443 0.028222 -4.60326 -0.427042 -0.0490084 0.902903 0.0988794 slider -1 1929
  2.38613 0.0282058 -4.39052 -0.513485 -0.0490088 0.856698 0.109617 slider -1 1931
  2.80505 0.0260613 -4.13558 -0.594983 -0.0490085 0.802242 ~0.123369 slider -1 1933
  3.19486 ~-0.0272041 -3.8425 -0.670752 0.0490086 0.740061 ~0.140124 slider -1 2062
  3.55786 -0.0292738 ~-3.50876 -0.74006 0.0490088 0.670752 ~0.165083 slider -1 2064
  3.88464 ~-0.0292124 -3.14315 -0.802243 0.0490085 0.594983 ~0.196648 slider -1 2066
  4.17411 -0.0270229 -2.74731 -0.856698 0.0490088 0.513485 ~0.244626 slider -1 2068
  1.04833 -0.0245041 -4.88443 -0.242689 0.0490081 0.968866 0.463491 slider2 -1 2052
  1.4791 0.0294076 -4.77327 -0.336485 -0.0490081 0.940413 0.382757 slider2 -1 1927
  1.94421 0.0326797 -4.60306 -0.427042 -0.0490084 0.902903 ~0.700097 slider2 -1 1929
slider 0.0 0.0 -4.4 9
  1.27951 -0.0245041 -4.82652 -0.242689 0.0490081 0.968866 0.193027 bowl 1 2052
  1.48225 0.0261125 -4.77231 -0.336485 -0.0490081 0.940413 0.0348581 bowl 1 1927
  1.9443 0.028222 -4.60326 -0.427042 -0.0490084 0.902903 0.0988794 bowl 1 1929
  2.38613 0.0282058 -4.39052 -0.513485 -0.0490088 0.856698 0.109617 bowl 1 1931
  2.80505 0.0260613 -4.13558 -0.594983 -0.0490085 0.802242 ~0.123369 bowl 1 1933
  3.19486 ~-0.0272041 -3.8425 -0.670752 0.0490086 0.740061 ~0.140124 bowl 1 2062
  3.55786 -0.0292738 ~-3.50876 -0.74006 0.0490088 0.670752 ~0.165083 bowl 1 2064
  3.88464 ~-0.0292124 -3.14315 -0.802243 0.0490085 0.594983 ~0.196648 bowl 1 2066
  4.17411 -0.0270229 -2.74731 -0.856698 0.0490088 0.513485 ~0.244626 bowl 1 2068
slider2 1.90612 ~0.00864307 -4.0675 3
  1.04833 -0.0245041 -4.88443 -0.242689 0.0490081 0.968866 0.463491 bowl 1 2052
  1.4791 0.0294076 -4.77327 -0.336485 -0.0490081 0.940413 0.382757 bowl 1 1927
  1.94421 0.0326797 -4.60306 -0.427042 -0.0490084 0.902903 ~0.700097 bowl 1 1929
-- squish 1
bowl 0.0 0.0 0.0 0
slider 0.0 0.0 -4.4 0
slider2 1.90612 ~0.00864307 -4.0675 0
pL 100.0 0.0 0.0 0
pR 100.0 0.0 0.0 0
sq1 99.8 0.0 -3.0 0
sq2 100.1 0.0 -3.0 0
sq3 100.0 0.0 -3.0 0
-- squish 2
bowl 0.0 0.0 0.0 0
slider 0.0 0.0 -4.4 0
slider2 1.90612 ~0.00864307 -4.0675 0
pL 100.0 0.0 0.0 1
  100.434 0.0 -1.7339e-004 -4.e-004 0.0 -1.0 0.666609 sq2 -1 1
pR 100.0 0.0 0.0 2
  99.4663 0.0 -2.13325e-004 4.e-004 0.0 -1.0 0.666596 sq1 -1 0
  99.9996 0.0 -1.78814e-007 4.e-004 0.0 -1.0 0.666667 sq3 -1 0
sq1 99.3004 0.0 -1.00128 1
  99.4663 0.0 -2.13325e-004 4.e-004 0.0 -1.0 0.666596 pR 1 0
sq2 100.6 0.0 -1.00124 1
  100.434 0.0 -1.7339e-004 -4.e-004 0.0 -1.0 0.666609 pL 1 1
sq3 100.0 0.0 -1.001 1
  99.9996 0.0 -1.78814e-007 4.e-004 0.0 -1.0 0.666667 pR 1 0
-- squish 3
bowl 0.0 0.0 0.0 0
slider 0.0 0.0 -4.4 0
slider2 1.90612 ~0.00864307 -4.0675 0
pL 100.0 0.0 0.0 2
  100.6 0.0 -2.40028e-004 -4.e-004 0.0 -1.0 3.33267e-004 sq2 -1 1
  100.001 0.0 -2.98023e-007 -4.e-004 0.0 -1.0 3.3323e-004 sq3 -1 1
pR 100.0 0.0 0.0 1
  99.2998 0.0 -2.80082e-004 4.e-004 0.0 -1.0 3.33247e-004 sq1 -1 0
sq1 98.8016 0.0 -1.00148 1
  99.2998 0.0 -2.80082e-004 4.e-004 0.0 -1.0 3.33247e-004 pR 1 0
sq2 101.098 0.0 -1.00144 1
  100.6 0.0 -2.40028e-004 -4.e-004 0.0 -1.0 3.33267e-004 pL 1 1
sq3 99.9992 0.0 -1.001 1
  100.001 0.0 -2.98023e-007 -4.e-004 0.0 -1.0 3.3323e-004 pL 1 1
""";

    public const string T1Program = """
; ties: a sphere straight down at a triangle vertex, along a box diagonal at a corner, at a box edge
m=CreateMesh() : s=CreateSurface(m) : Tri(s,0,0,0, 0,0,2, 2,0,0) : EntityType m,10 : Reg(m,"tri")
Reg(Boxy(10,0,0,11),"box")
Reg(Ball(-0.3,2,-0.3,1,0.5),"vtx")
Reg(Ball(-0.5,1,0.6,1,0.5),"edgeV")
Reg(Ball(12.5,2.5,2.5,1,0.5),"bcorner")
Reg(Ball(12,2,0.3,1,0.5),"bedge")
Collisions 1,10,2,1
Collisions 1,11,3,1
TranslateEntity ents(3),0,-3,0
TranslateEntity ents(4),0,-3,0
TranslateEntity ents(5),-2,-2,-2
TranslateEntity ents(6),-2,-2,0
U("hit")
""";

    public const string T1Printed = """
-- hit
tri 0.0 0.0 0.0 1
  ~2.08616e-007 ~-1.78814e-007 ~2.08616e-007 -0.6 ~0.529149 -0.6 0.578475 vtx -1 0
box 10.0 0.0 0.0 2
  11.0 1.0 1.0 0.57735 0.57735 0.57735 0.605662 bcorner 0 65535
  11.0 1.0 0.3 0.707107 0.707107 0.0 0.323223 bedge 0 65535
vtx -0.3 ~0.266464 -0.3 1
  ~2.08616e-007 ~-1.78814e-007 ~2.08616e-007 -0.6 ~0.529149 -0.6 0.578475 tri 1 0
edgeV -0.5 -2.0 0.6 0
bcorner 11.2893 1.28925 1.28925 1
  11.0 1.0 1.0 0.57735 0.57735 0.57735 0.605662 box 0 65535
bedge 11.3543 1.35426 0.3 1
  11.0 1.0 0.3 0.707107 0.707107 0.0 0.323223 box 0 65535
""";

    public const string S14Program = """
; s14: box method with response 3; a polygon hit found first, then a nearer sphere / box hit in the same pass
b1=Boxy(0,0,0,12) : Reg(b1,"b1")
b2=Boxy(10,0,0,12) : RotateEntity b2,0,30,0 : Reg(b2,"b2")
r1=Ball(-3,0,0.5,1,0.5) : Reg(r1,"r1")
r2=Ball(10,3,-1,1,0.5) : Reg(r2,"r2")
r3=Ball(7,0,-1,1,0.5) : Reg(r3,"r3")
Collisions 1,12,3,3
TranslateEntity r1,3,0,1
TranslateEntity r2,1,-2,0.5
TranslateEntity r3,3,0,2
U("box slide xz")
TranslateEntity r2,1,-1,1
U("box slide xz again")
; polygon first (rule 1), nearer sphere (rule 2) and nearer box (rule 3) found after it
w=Wall(100,0,5,11) : Reg(w,"w")
s=Ball(100,0,3,13,1) : Reg(s,"s")
w2=Wall(200,0,5,11) : Reg(w2,"w2")
bx=Boxy(200,0,3,12) : Reg(bx,"bx")
q=Ball(100,0,0,2,0.5) : Reg(q,"q")
q2=Ball(200,0,0,2,0.5) : Reg(q2,"q2")
Collisions 2,11,2,1
Collisions 2,13,1,1
Collisions 2,12,3,1
TranslateEntity q,0,0,6
TranslateEntity q2,0,0,6
U("polygon then nearer sphere/box")
""";

    public const string S14Printed = """
-- box slide xz
b1 0.0 0.0 0.0 1
  -1.0 0.0 1.0 -1.0 0.0 0.0 0.5 r1 0 65535
b2 10.0 0.0 0.0 2
  10.75 1.0 -0.625 0.0 1.0 0.0 0.75 r2 0 65535
  8.76546 0.0 0.138295 -0.866025 0.0 -0.5 0.444147 r3 0 65535
r1 -1.501 0.0 1.5 1
  -1.0 0.0 1.0 -1.0 0.0 0.0 0.5 b1 0 65535
r2 11.0 1.501 -0.5 1
  10.75 1.0 -0.625 0.0 1.0 0.0 0.75 b2 0 65535
r3 8.26708 0.0 -5.00083e-004 1
  8.76546 0.0 0.138295 -0.866025 0.0 -0.5 0.444147 b2 0 65535
-- box slide xz again
b1 0.0 0.0 0.0 0
b2 10.0 0.0 0.0 1
  11.001 1.0 -0.499 0.0 1.0 0.0 0.00100005 r2 0 65535
r1 -1.501 0.0 1.5 0
r2 12.0 1.501 0.5 1
  11.001 1.0 -0.499 0.0 1.0 0.0 0.00100005 b2 0 65535
r3 8.26708 0.0 -5.00083e-004 0
-- polygon then nearer sphere/box
b1 0.0 0.0 0.0 0
b2 10.0 0.0 0.0 0
r1 -1.501 0.0 1.5 0
r2 12.0 1.501 0.5 0
r3 8.26708 0.0 -5.00083e-004 0
w 100.0 0.0 5.0 0
s 100.0 0.0 3.0 1
  100.0 0.0 2.0 0.0 0.0 -1.0 0.25 q -1 0
w2 200.0 0.0 5.0 0
bx 200.0 0.0 3.0 1
  200.0 0.0 2.0 0.0 0.0 -1.0 0.25 q2 -1 0
q 100.0 0.0 1.499 1
  100.0 0.0 2.0 0.0 0.0 -1.0 0.25 s -1 0
q2 200.0 0.0 1.499 1
  200.0 0.0 2.0 0.0 0.0 -1.0 0.25 bx -1 0
""";

    public const string S15Program = """
; s15: squeezed between a floor and a ceiling (the "squished" branch), and a wider gap for contrast
Function Floor(x#,y#,t)
	m=CreateMesh() : s=CreateSurface(m)
	Tri(s,-20,0,-20, -20,0,40, 40,0,-20)
	PositionEntity m,x,y,0 : EntityType m,t
	Return m
End Function
Function Ceiling(x#,y#,t)
	m=CreateMesh() : s=CreateSurface(m)
	Tri(s,-20,0,-20, 40,0,-20, -20,0,40)
	PositionEntity m,x,y,0 : EntityType m,t
	Return m
End Function
f1=Floor(0,0,11) : Reg(f1,"f1") : c1=Ceiling(0,2.0005,11) : Reg(c1,"c1")
f2=Floor(100,0,11) : Reg(f2,"f2") : c2=Ceiling(100,2.01,11) : Reg(c2,"c2")
a=Ball(0,0.9995,0,1,1) : Reg(a,"a")
b=Ball(100,0.9995,0,1,1) : Reg(b,"b")
Collisions 1,11,2,2
TranslateEntity a,1,-0.1,0
TranslateEntity b,1,-0.1,0
U("squeeze")
""";

    public const string S15Printed = """
-- squeeze
f1 0.0 0.0 0.0 1
  -0.00500023 0.0 0.0 0.0 1.0 0.0 -0.00500023 a -1 0
c1 0.0 2.0005 0.0 1
  0.666627 2.0005 0.0 0.0 -1.0 0.0 0.666627 a -1 0
f2 100.0 0.0 0.0 1
  99.995 0.0 0.0 0.0 1.0 0.0 -0.00500023 b -1 0
c2 100.0 2.01 0.0 0
a 0.0 0.9995 0.0 2
  -0.00500023 0.0 0.0 0.0 1.0 0.0 -0.00500023 f1 1 0
  0.666627 2.0005 0.0 0.0 -1.0 0.0 0.666627 c1 1 0
b 101.0 1.001 0.0 1
  99.995 0.0 0.0 0.0 1.0 0.0 -0.00500023 f2 1 0
""";
}
