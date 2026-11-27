namespace Bolt.Tests.Scene.Collision;

/// <summary>
/// The Blitz programs behind <see cref="PickingTests"/> and what real Blitz3D printed for them, confirmed on Blitz3D
/// 1.98 (tools/BlitzOracle, 2026-11-26). Each program is <see cref="Header"/> + its body (which ends with <c>End</c>).
/// <c>P(label, e)</c> prints the label, the name of the entity a pick returned, then <c>PickedX/Y/Z</c>,
/// <c>PickedNX/NY/NZ</c>, <c>PickedTime</c>, the name of <c>PickedEntity</c>, <c>PickedSurface</c> as
/// <c>name.index</c> of the registered mesh owning it (0 none) and <c>PickedTriangle</c>. Unregistered entities
/// print as <c>?</c>. A value written <c>~v</c> is a known x87 difference (see <see cref="PickingTests"/>).
/// </summary>
internal static class PickingOracle
{
    public const string Header = """
Graphics3D 320,240,0,2
Global nNames=0
Dim ents(60) : Dim names$(60)
Function Reg(e,n$)
	nNames=nNames+1 : ents(nNames)=e : names(nNames)=n
	Return e
End Function
Function Who$(e)
	If e=0 Then Return "0"
	For i=1 To nNames
		If ents(i)=e Then Return names(i)
	Next
	Return "?"
End Function
Function Surf$(s)
	If s=0 Then Return "0"
	For i=1 To nNames
		If EntityClass(ents(i))="Mesh" Then
			For k=1 To CountSurfaces(ents(i))
				If GetSurface(ents(i),k)=s Then Return names(i)+"."+k
			Next
		EndIf
	Next
	Return "?"
End Function
Function P(label$,e)
	Print label+" "+Who(e)+" "+PickedX()+" "+PickedY()+" "+PickedZ()+" "+PickedNX()+" "+PickedNY()+" "+PickedNZ()+" "+PickedTime()+" "+Who(PickedEntity())+" "+Surf(PickedSurface())+" "+PickedTriangle()
End Function
Function Tri(s,x0#,y0#,z0#,x1#,y1#,z1#,x2#,y2#,z2#)
	a=AddVertex(s,x0,y0,z0) : b=AddVertex(s,x1,y1,z1) : c=AddVertex(s,x2,y2,z2)
	AddTriangle s,a,b,c
End Function
; a one-sided square wall in the plane z=0 facing -z, 2*h wide
Function Wall(x#,y#,z#,h#)
	m=CreateMesh() : s=CreateSurface(m)
	Tri(s,-h,-h,0, -h,h,0, h,h,0) : Tri(s,-h,-h,0, h,h,0, h,-h,0)
	PositionEntity m,x,y,z
	Return m
End Function
Function Ball(x#,y#,z#,r#)
	b=CreatePivot() : PositionEntity b,x,y,z : EntityRadius b,r : EntityPickMode b,1
	Return b
End Function
""";

    public const string P1Program = """
; P1: each pick mode, misses, radius picks, starting inside, degenerate lines
P("start",0)
sp=Reg(Ball(0,0,10,2),"sp")
cu=Reg(CreateCube(),"cu") : PositionEntity cu,10,0,10 : EntityPickMode cu,2
bx=Reg(CreatePivot(),"bx") : PositionEntity bx,20,0,10 : EntityBox bx,-1,-2,-1,2,4,2 : EntityPickMode bx,3
no=Reg(CreateCube(),"no") : PositionEntity no,30,0,10
m4=Reg(CreateCube(),"m4") : PositionEntity m4,40,0,10 : EntityPickMode m4,4
pv=Reg(CreatePivot(),"pv") : PositionEntity pv,50,0,10 : EntityPickMode pv,2
P("sphere",LinePick(0,0,0,0,0,20))
P("sphere-off",LinePick(1,1,0,0,0,20))
P("cube",LinePick(10,0,0,0,0,20))
P("cube-off",LinePick(10.5,-0.25,0,0,0,20))
P("cube-side",LinePick(0,0.5,9.5,20,0,0))
P("box",LinePick(20,0,0,0,0,20))
P("box-top",LinePick(20.5,10,10,0,-20,0))
P("none",LinePick(30,0,0,0,0,20))
P("mode4",LinePick(40,0,0,0,0,20))
P("pivot2",LinePick(50,0,0,0,0,20))
P("miss",LinePick(100,0,0,0,0,20))
P("cube2",LinePick(10,0.5,0,0,0,20))
P("sphere-after-cube",LinePick(0,0,0,0,0,20))
P("box-after-cube",LinePick(20,0,0,0,0,20))
P("short",LinePick(0,0,0,0,0,7.9))
P("reach",LinePick(0,0,0,0,0,8.1))
P("rad-graze",LinePick(2.9,0,0,0,0,20,1))
P("rad-miss",LinePick(3.1,0,0,0,0,20,1))
P("rad-cube-face",LinePick(10,0,0,0,0,20,0.5))
P("rad-cube-edge",LinePick(11.5,0,0,0,0,20,0.6))
P("rad-cube-corner",LinePick(11.4,1.4,0,0,0,20,0.6))
P("rad-cube-cmiss",LinePick(11.5,1.5,0,0,0,20,0.6))
P("rad-box-edge",LinePick(21.5,0,0,0,0,20,0.6))
P("rad-box-corner",LinePick(21.4,2.4,0,0,0,20,0.6))
P("in-sphere",LinePick(0,0,10,0,0,20))
P("in-sphere-r",LinePick(0,0,10,0,0,20,0.5))
P("in-cube",LinePick(10,0,10,0,0,20))
P("in-cube-r",LinePick(10,0,10,0,0,20,0.5))
P("in-box",LinePick(20,0,10,0,0,20))
P("behind-cube",LinePick(10,0,20,0,0,-20))
P("zero",LinePick(0,0,5,0,0,0))
P("zero-r",LinePick(0,0,7.5,0,0,0,1))
nan#=Sqr(-1)
P("nan-o",LinePick(nan,0,0,0,0,20))
P("nan-d",LinePick(0,0,0,0,0,nan))
P("nan-r",LinePick(0,0,0,0,0,20,nan))
P("nan-cube",LinePick(10,nan,0,0,0,20))
P("nan-box",LinePick(20,0,0,nan,0,20))
P("neg-r",LinePick(2.9,0,0,0,0,20,-1))
P("neg-r2",LinePick(0,0,0,0,0,20,-1))
P("long",LinePick(0,0,-1000,0,0,2000))
EntityRadius sp,0 : P("sp-r0",LinePick(0,0,0,0,0,20))
P("sp-r0-r",LinePick(0,0,0,0,0,20,1))
End
""";

    public const string P1Printed = """
start 0 0.0 0.0 0.0 0.0 0.0 0.0 1.0 0 0 65535
sphere sp 0.0 0.0 8.0 0.0 0.0 -1.0 0.4 sp 0 65535
sphere-off sp 1.0 1.0 8.58579 0.5 0.5 -0.707107 0.429289 sp 0 65535
cube cu 10.0 0.0 9.0 0.0 0.0 -1.0 0.45 cu cu.1 0
cube-off cu 10.5 -0.25 9.0 0.0 0.0 -1.0 0.45 cu cu.1 0
cube-side cu 9.0 0.5 9.5 -1.0 0.0 0.0 0.45 cu cu.1 6
box bx 20.0 0.0 9.0 0.0 0.0 -1.0 0.45 bx cu.1 6
box-top bx 20.5 2.0 10.0 0.0 1.0 0.0 0.4 bx cu.1 6
none 0 20.5 2.0 10.0 0.0 1.0 0.0 1.0 0 cu.1 6
mode4 0 20.5 2.0 10.0 0.0 1.0 0.0 1.0 0 cu.1 6
pivot2 0 20.5 2.0 10.0 0.0 1.0 0.0 1.0 0 cu.1 6
miss 0 20.5 2.0 10.0 0.0 1.0 0.0 1.0 0 cu.1 6
cube2 cu 10.0 0.5 9.0 0.0 0.0 -1.0 0.45 cu cu.1 0
sphere-after-cube sp 0.0 0.0 8.0 0.0 0.0 -1.0 0.4 sp cu.1 0
box-after-cube bx 20.0 0.0 9.0 0.0 0.0 -1.0 0.45 bx cu.1 0
short 0 20.0 0.0 9.0 0.0 0.0 -1.0 1.0 0 cu.1 0
reach sp 0.0 0.0 8.0 0.0 0.0 -1.0 0.987654 sp cu.1 0
rad-graze sp 1.93333 0.0 9.48792 0.966667 0.0 -0.256038 0.461594 sp cu.1 0
rad-miss 0 1.93333 0.0 9.48792 0.966667 0.0 -0.256038 1.0 0 cu.1 0
rad-cube-face cu 10.0 0.0 9.0 0.0 0.0 -1.0 0.425 cu cu.1 1
rad-cube-edge cu 11.0 0.0 9.0 0.833334 0.0 -0.55277 0.433417 cu cu.1 0
rad-cube-corner cu 11.0 1.0 9.0 0.666666 0.666667 -0.333333 0.44 cu cu.1 0
rad-cube-cmiss 0 11.0 1.0 9.0 0.666666 0.666667 -0.333333 1.0 0 cu.1 0
rad-box-edge bx 21.0 0.0 9.0 0.833334 0.0 -0.55277 0.433417 bx cu.1 0
rad-box-corner bx 21.0 2.0 9.0 0.666666 0.666667 -0.333333 0.44 bx cu.1 0
in-sphere 0 21.0 2.0 9.0 0.666666 0.666667 -0.333333 1.0 0 cu.1 0
in-sphere-r 0 21.0 2.0 9.0 0.666666 0.666667 -0.333333 1.0 0 cu.1 0
in-cube 0 21.0 2.0 9.0 0.666666 0.666667 -0.333333 1.0 0 cu.1 0
in-cube-r 0 21.0 2.0 9.0 0.666666 0.666667 -0.333333 1.0 0 cu.1 0
in-box 0 21.0 2.0 9.0 0.666666 0.666667 -0.333333 1.0 0 cu.1 0
behind-cube cu 10.0 0.0 11.0 0.0 0.0 1.0 0.45 cu cu.1 5
zero 0 10.0 0.0 11.0 0.0 0.0 1.0 1.0 0 cu.1 5
zero-r 0 10.0 0.0 11.0 0.0 0.0 1.0 1.0 0 cu.1 5
nan-o 0 10.0 0.0 11.0 0.0 0.0 1.0 1.0 0 cu.1 5
nan-d 0 10.0 0.0 11.0 0.0 0.0 1.0 1.0 0 cu.1 5
nan-r 0 10.0 0.0 11.0 0.0 0.0 1.0 1.0 0 cu.1 5
nan-cube 0 10.0 0.0 11.0 0.0 0.0 1.0 1.0 0 cu.1 5
nan-box 0 10.0 0.0 11.0 0.0 0.0 1.0 1.0 0 cu.1 5
neg-r 0 10.0 0.0 11.0 0.0 0.0 1.0 1.0 0 cu.1 5
neg-r2 sp 0.0 0.0 8.0 0.0 0.0 -1.0 0.45 sp cu.1 5
long sp 0.0 0.0 8.00061 0.0 0.0 -1.0 0.504 sp cu.1 5
sp-r0 0 0.0 0.0 8.00061 0.0 0.0 -1.0 1.0 0 cu.1 5
sp-r0-r sp 0.0 0.0 10.0 0.0 0.0 -1.0 0.45 sp cu.1 5
""";

    public const string P2Program = """
; P2: nearest of several, equal-distance ties, hidden entities, tree order
far=Reg(Ball(0,0,30,1),"far") : near=Reg(Ball(0,0,10,1),"near") : mid=Reg(Ball(0,0,20,1),"mid")
P("nearest",LinePick(0,0,0,0,0,40))
P("nearest-back",LinePick(0,0,40,0,0,-40))
HideEntity near : P("near-hidden",LinePick(0,0,0,0,0,40))
ShowEntity near
; ties: two spheres at the same place
ta=Reg(Ball(10,0,10,1),"ta") : tb=Reg(Ball(10,0,10,1),"tb")
P("tie-ab",LinePick(10,0,0,0,0,40))
; tie between a cube face and a box face in the same plane
tc=Reg(CreateCube(),"tc") : PositionEntity tc,20,0,10 : EntityPickMode tc,2
tx=Reg(CreatePivot(),"tx") : PositionEntity tx,20,0,10 : EntityPickMode tx,3
P("tie-cube-box",LinePick(20,0,0,0,0,40))
ty=Reg(CreatePivot(),"ty") : PositionEntity ty,20,0,9 : EntityPickMode ty,1 : EntityRadius ty,0
P("tie-cube-box-r0",LinePick(20,0,0,0,0,40))
; tree order vs creation order: x created before y, then x put under y
x=Reg(Ball(30,0,10,1),"x") : y=Reg(Ball(30,0,10,1),"y")
P("tie-xy",LinePick(30,0,0,0,0,40))
EntityParent x,y
P("tie-x-under-y",LinePick(30,0,0,0,0,40))
EntityParent x,0
P("tie-x-root-again",LinePick(30,0,0,0,0,40))
; a hidden parent hides its child
hp=Reg(CreatePivot(),"hp") : hc=Reg(Ball(40,0,10,1),"hc") : EntityParent hc,hp
P("child",LinePick(40,0,0,0,0,40))
HideEntity hp : P("child-hidden-parent",LinePick(40,0,0,0,0,40))
ShowEntity hp : P("child-shown",LinePick(40,0,0,0,0,40))
; a camera, a light and a sprite-less pivot with pick modes
cam=Reg(CreateCamera(),"cam") : PositionEntity cam,50,0,10 : EntityPickMode cam,1 : EntityRadius cam,1
lt=Reg(CreateLight(),"lt") : PositionEntity lt,60,0,10 : EntityPickMode lt,3
P("camera",LinePick(50,0,0,0,0,40))
P("light",LinePick(60,0,0,0,0,40))
; copies keep the pick mode
cp=Reg(CopyEntity(tc),"cp") : PositionEntity cp,70,0,10
P("copy",LinePick(70,0,0,0,0,40))
; freed entity after a pick
fr=Ball(80,0,10,1)
P("before-free",LinePick(80,0,0,0,0,40))
FreeEntity fr
P("after-free-miss",LinePick(80,0,0,0,0,40))
End
""";

    public const string P2Printed = """
nearest near 0.0 0.0 9.0 0.0 0.0 -1.0 0.225 near 0 65535
nearest-back far 0.0 0.0 31.0 0.0 0.0 1.0 0.225 far 0 65535
near-hidden mid 0.0 0.0 19.0 0.0 0.0 -1.0 0.475 mid 0 65535
tie-ab tb 10.0 0.0 9.0 0.0 0.0 -1.0 0.225 tb 0 65535
tie-cube-box tx 20.0 0.0 9.0 0.0 0.0 -1.0 0.225 tx tc.1 1
tie-cube-box-r0 tx 20.0 0.0 9.0 0.0 0.0 -1.0 0.225 tx tc.1 1
tie-xy y 30.0 0.0 9.0 0.0 0.0 -1.0 0.225 y tc.1 1
tie-x-under-y x 30.0 0.0 9.0 0.0 0.0 -1.0 0.225 x tc.1 1
tie-x-root-again x 30.0 0.0 9.0 0.0 0.0 -1.0 0.225 x tc.1 1
child hc 40.0 0.0 9.0 0.0 0.0 -1.0 0.225 hc tc.1 1
child-hidden-parent 0 40.0 0.0 9.0 0.0 0.0 -1.0 1.0 0 tc.1 1
child-shown hc 40.0 0.0 9.0 0.0 0.0 -1.0 0.225 hc tc.1 1
camera cam 50.0 0.0 9.0 0.0 0.0 -1.0 0.225 cam tc.1 1
light lt 60.0 0.0 9.0 0.0 0.0 -1.0 0.225 lt tc.1 1
copy cp 70.0 0.0 9.0 0.0 0.0 -1.0 0.225 cp tc.1 1
before-free ? 80.0 0.0 9.0 0.0 0.0 -1.0 0.225 ? tc.1 1
after-free-miss 0 80.0 0.0 9.0 0.0 0.0 -1.0 1.0 0 tc.1 1
""";

    public const string P3Program = """
; P3: EntityPick from a rotated (and scaled) entity, picks through a scaled and rotated parent
tg=Reg(Ball(10,0,10,1),"tg")
src=Reg(CreatePivot(),"src") : RotateEntity src,0,-45,0
P("ep-reach",EntityPick(src,13.15))
P("ep-short",EntityPick(src,13.13))
P("ep-neg",EntityPick(src,-20))
P("ep-zero",EntityPick(src,0))
ScaleEntity src,2,2,2
P("ep-scaled",EntityPick(src,6.6))
ScaleEntity src,1,1,1 : RotateEntity src,-30,-45,0
P("ep-pitched",EntityPick(src,20))
RotateEntity src,0,135,0
P("ep-away",EntityPick(src,20))
TurnEntity src,0,180,0
P("ep-turned",EntityPick(src,20))
; a source with a pick mode of its own is picked too when the line starts outside it
EntityPickMode src,1 : EntityRadius src,0.5
P("ep-self",EntityPick(src,20))
EntityPickMode src,0
; parent scaled and rotated; children of each mode
par=Reg(CreatePivot(),"par") : PositionEntity par,0,0,100 : RotateEntity par,0,30,0 : ScaleEntity par,2,1,3
c1=Reg(CreateCube(par),"c1") : PositionEntity c1,0,0,5 : EntityPickMode c1,2
c2=Reg(CreatePivot(par),"c2") : PositionEntity c2,5,0,0 : EntityPickMode c2,1 : EntityRadius c2,1
c3=Reg(CreatePivot(par),"c3") : PositionEntity c3,-5,0,0 : EntityPickMode c3,3 : EntityBox c3,-1,-1,-1,2,2,2
Print "c1 "+EntityX(c1,1)+" "+EntityY(c1,1)+" "+EntityZ(c1,1)
Print "c2 "+EntityX(c2,1)+" "+EntityY(c2,1)+" "+EntityZ(c2,1)
Print "c3 "+EntityX(c3,1)+" "+EntityY(c3,1)+" "+EntityZ(c3,1)
P("par-c1",LinePick(EntityX(c1,1),0.3,EntityZ(c1,1)-20,0,0,40))
P("par-c1-x",LinePick(EntityX(c1,1)-20,0.3,EntityZ(c1,1)+0.5,40,0,0))
P("par-c2",LinePick(EntityX(c2,1),0.3,EntityZ(c2,1)-20,0,0,40))
P("par-c3",LinePick(EntityX(c3,1),0.3,EntityZ(c3,1)-20,0,0,40))
P("par-c3-x",LinePick(EntityX(c3,1)-20,0.3,EntityZ(c3,1)+0.2,40,0,0))
P("par-c3-r",LinePick(EntityX(c3,1)+1.6,0.3,EntityZ(c3,1)-20,0,0,40,0.5))
; EntityPick from a child of a rotated parent
ch=Reg(CreatePivot(par),"ch") : PositionEntity ch,0.1,0.05,-10 : RotateEntity ch,0,0,0
P("ep-child",EntityPick(ch,30))
End
""";

    public const string P3Printed = """
ep-reach tg 9.29289 0.0 9.29289 -0.707106 0.0 -0.707107 0.999401 tg 0 65535
ep-short 0 9.29289 0.0 9.29289 -0.707106 0.0 -0.707107 1.0 0 0 65535
ep-neg 0 9.29289 0.0 9.29289 -0.707106 0.0 -0.707107 1.0 0 0 65535
ep-zero 0 9.29289 0.0 9.29289 -0.707106 0.0 -0.707107 1.0 0 0 65535
ep-scaled tg 9.2929 0.0 9.2929 -0.707106 0.0 -0.707107 0.995617 tg 0 65535
ep-pitched 0 9.2929 0.0 9.2929 -0.707106 0.0 -0.707107 1.0 0 0 65535
ep-away 0 9.2929 0.0 9.2929 -0.707106 0.0 -0.707107 1.0 0 0 65535
ep-turned tg 9.2929 0.0 9.2929 -0.707107 0.0 -0.707107 0.657107 tg 0 65535
ep-self tg 9.2929 0.0 9.2929 -0.707107 0.0 -0.707107 0.657107 tg 0 65535
c1 -7.5 0.0 112.99
c2 8.66025 0.0 105.0
c3 -8.66025 0.0 95.0
par-c1 c3 -7.5 0.3 94.5152 0.5 0.0 -0.866025 0.0381199 c3 c1.1 1
par-c1-x c1 -10.0981 0.3 113.49 -0.866025 0.0 -0.5 0.435048 c1 c1.1 7
par-c2 c2 8.66025 0.3 104.046 0.0 0.3 -0.953939 0.476151 c2 c1.1 7
par-c3 c3 -8.66025 0.3 93.8453 0.5 0.0 -0.866025 0.471133 c3 c1.1 6
par-c3-x c3 -9.93042 0.3 95.2 -0.866025 0.0 -0.5 0.468246 c3 c1.1 6
par-c3-r c3 -7.31025 0.3 94.6247 0.5 0.0 -0.866025 0.479793 c3 c1.1 1
ep-child c1 -5.8268 0.05 110.492 0.5 0.0 -0.866025 0.466667 c1 c1.1 0
""";

    public const string P4Program = """
; P4: CameraPick: centre, corners, outside, viewport, zoom, range, orthographic
wl=Reg(Wall(0,0,10,1000),"wl") : EntityPickMode wl,2
cam=Reg(CreateCamera(),"cam")
P("centre",CameraPick(cam,160,120))
P("top-left",CameraPick(cam,0,0))
P("bottom-right",CameraPick(cam,320,240))
P("last-pixel",CameraPick(cam,319,239))
P("outside",CameraPick(cam,-100,50))
P("outside2",CameraPick(cam,500,300))
CameraViewport cam,40,30,200,100
P("vp-centre",CameraPick(cam,100,50))
P("vp-origin",CameraPick(cam,40,30))
P("vp-0",CameraPick(cam,0,0))
CameraZoom cam,2
P("zoom-centre",CameraPick(cam,100,50))
P("zoom-corner",CameraPick(cam,200,100))
CameraZoom cam,0.5
P("zoom-half",CameraPick(cam,0,0))
CameraZoom cam,1 : CameraRange cam,2,50
P("range",CameraPick(cam,20,10))
CameraRange cam,1,9
P("range-short",CameraPick(cam,100,50))
CameraRange cam,1,1000
PositionEntity cam,5,3,-2 : RotateEntity cam,10,20,0
P("moved",CameraPick(cam,150,20))
PositionEntity cam,0,0,0 : RotateEntity cam,0,0,0
CameraProjMode cam,2
P("ortho-centre",CameraPick(cam,100,50))
P("ortho-corner",CameraPick(cam,0,0))
CameraZoom cam,0.25
P("ortho-zoom",CameraPick(cam,200,100))
CameraRange cam,1,9
P("ortho-short",CameraPick(cam,100,50))
CameraRange cam,1,1000 : CameraZoom cam,1
CameraProjMode cam,0
P("proj0",CameraPick(cam,100,50))
CameraProjMode cam,1
ScaleEntity cam,2,2,2
P("scaled",CameraPick(cam,200,100))
ScaleEntity cam,1,1,1
CameraViewport cam,0,0,0,0
P("vp-empty",CameraPick(cam,0,0))
End
""";

    public const string P4Printed = """
centre wl 0.0 0.0 10.0 0.0 0.0 -1.0 0.01 wl wl.1 1
top-left wl -10.0 7.5 10.0 0.0 0.0 -1.0 0.01 wl wl.1 0
bottom-right wl 10.0 -7.5 10.0 0.0 0.0 -1.0 0.01 wl wl.1 1
last-pixel wl 9.9375 -7.4375 10.0 0.0 0.0 -1.0 0.01 wl wl.1 1
outside wl -16.25 4.375 10.0 0.0 0.0 -1.0 0.01 wl wl.1 0
outside2 wl 21.25 -11.25 10.0 0.0 0.0 -1.0 0.01 wl wl.1 1
vp-centre wl 0.0 0.0 10.0 0.0 0.0 -1.0 0.01 wl wl.1 1
vp-origin wl -6.0 2.0 10.0 0.0 0.0 -1.0 0.01 wl wl.1 0
vp-0 wl -10.0 5.0 10.0 0.0 0.0 -1.0 0.01 wl wl.1 0
zoom-centre wl 0.0 0.0 10.0 0.0 0.0 -1.0 0.01 wl wl.1 1
zoom-corner wl 5.0 -2.5 10.0 0.0 0.0 -1.0 0.01 wl wl.1 1
zoom-half wl -20.0 10.0 10.0 0.0 0.0 -1.0 0.01 wl wl.1 0
range wl -8.0 4.0 10.0 0.0 0.0 -1.0 0.2 wl wl.1 0
range-short 0 -8.0 4.0 10.0 0.0 0.0 -1.0 1.0 0 wl.1 0
moved wl 6.20699 4.27602 10.0 0.0 0.0 -1.0 0.0104769 wl wl.1 1
ortho-centre wl 0.0 0.0 10.0 0.0 0.0 -1.0 0.01 wl wl.1 1
ortho-corner wl -1.0 0.5 10.0 0.0 0.0 -1.0 0.01 wl wl.1 0
ortho-zoom wl 4.0 -2.0 10.0 0.0 0.0 -1.0 0.01 wl wl.1 1
ortho-short 0 4.0 -2.0 10.0 0.0 0.0 -1.0 1.0 0 wl.1 1
proj0 wl 0.0 0.0 10.0 0.0 0.0 -1.0 0.01 wl wl.1 1
scaled wl 10.0 -5.0 10.0 0.0 0.0 -1.0 0.005 wl wl.1 1
vp-empty 0 10.0 -5.0 10.0 0.0 0.0 -1.0 1.0 0 wl.1 1
""";

    public const string P5Program = """
; P5: EntityVisible
Function V(label$,a,b)
	Print label+" "+EntityVisible(a,b)+" "+EntityVisible(b,a)
End Function
a=Reg(CreatePivot(),"a") : b=Reg(CreatePivot(),"b") : PositionEntity b,0,0,20
V("nothing",a,b)
w=Reg(Wall(0,0,10,2),"w")
V("wall-unpickable",a,b)
EntityPickMode w,2 : V("wall-obscurer",a,b)
EntityPickMode w,2,0 : V("wall-not-obscurer",a,b)
P("pick-through-non-obscurer",LinePick(0,0,0,0,0,20))
EntityPickMode w,1 : EntityRadius w,1 : V("wall-sphere",a,b)
EntityPickMode w,3 : V("wall-box",a,b)
HideEntity w : V("wall-hidden",a,b)
ShowEntity w : EntityPickMode w,0
cu=Reg(CreateCube(),"cu") : PositionEntity cu,0,0,10 : EntityPickMode cu,2
V("cube",a,b)
V("self",a,a)
V("self-cube",cu,cu)
V("into-cube",a,cu)
EntityPickMode cu,2,0 : V("cube-non-obscurer",a,b)
EntityPickMode cu,0
; src and dest with pick modes of their own are skipped
EntityPickMode a,1 : EntityRadius a,5 : EntityPickMode b,1 : EntityRadius b,5
V("ends-pickable",a,b)
EntityPickMode a,0 : EntityPickMode b,0
; obscurers beyond the line's end, and around the end point
s1=Reg(Ball(0,0,30,1),"s1") : V("beyond",a,b)
PositionEntity s1,0,0,20.5 : V("around-dest",a,b)
PositionEntity s1,0,0,21.5 : V("just-beyond",a,b)
PositionEntity s1,0,0,-0.5 : V("around-src",a,b)
PositionEntity s1,0,0,100
; hidden ends
cu2=Reg(CreateCube(),"cu2") : PositionEntity cu2,0,0,10 : EntityPickMode cu2,2
HideEntity a : V("src-hidden-cube",a,b)
ShowEntity a
HideEntity b : V("dest-hidden-cube",a,b)
ShowEntity b
; a child obscurer under a scaled and rotated parent
FreeEntity cu2 : nNames=nNames-1
par=Reg(CreatePivot(),"par") : RotateEntity par,0,90,0 : ScaleEntity par,1,1,5
ob=Reg(CreateCube(par),"ob") : PositionEntity ob,0,0,0 : EntityPickMode ob,2
PositionEntity par,3,0,10 : V("scaled-parent",a,b)
PositionEntity par,6,0,10 : V("scaled-parent-off",a,b)
FreeEntity par : nNames=nNames-2
; EntityVisible leaves the Picked values alone
P("before",LinePick(0,0,0,0,0,200))
w2=Reg(Wall(0,0,5,2),"w2") : EntityPickMode w2,2
V("w2",a,b)
P("after",0)
nan#=Sqr(-1)
PositionEntity b,0,0,nan : V("nan-dest",a,b)
PositionEntity b,0,0,20
PositionEntity a,0,0,10 : V("same-place",a,b)
End
""";

    public const string P5Printed = """
nothing 1 1
wall-unpickable 1 1
wall-obscurer 0 1
wall-not-obscurer 1 1
pick-through-non-obscurer w 0.0 0.0 10.0 0.0 0.0 -1.0 0.5 w w.1 1
wall-sphere 0 0
wall-box 0 0
wall-hidden 1 1
cube 0 0
self 1 1
self-cube 1 1
into-cube 1 1
cube-non-obscurer 1 1
ends-pickable 1 1
beyond 1 1
around-dest 0 1
just-beyond 1 1
around-src 1 0
src-hidden-cube 0 0
dest-hidden-cube 0 0
scaled-parent 0 0
scaled-parent-off 1 1
before s1 0.0 0.0 99.0 0.0 0.0 -1.0 0.495 s1 w.1 1
w2 0 1
after 0 0.0 0.0 99.0 0.0 0.0 -1.0 0.495 s1 w.1 1
nan-dest 1 1
same-place 1 1
""";

}
