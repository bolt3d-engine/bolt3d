; lake - a Bolt sample (Apache 2.0 licence, like the rest of the repository).
;
; Shows: water put together from Bolt's own commands (Blitz3D does not have them). The water surface has four texture
; layers: what is under the water (SceneTexture), the reflection (a mirrored camera drawn with RenderCamera) that is
; faint face-on and strong at a glancing angle (TextureFresnel), and the same ripple picture loaded twice, once as a
; normal map (TextureRole 1, which bends the fresnel) and once to bend both pictures (TextureRole 3). Scrolling the
; ripples moves the waves. The water is full bright (EntityFX 1): the picture behind it is already lit. Esc quits.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/lake/main.bb

Graphics3D 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Bolt sample: lake"

AmbientLight 90, 90, 100
sun = CreateLight() : RotateEntity sun, 40, -30, 0
cam = CreateCamera() : CameraClsColor cam, 150, 190, 230

; The lake bed, and posts standing in the water.
bed = CreatePlane() : PositionEntity bed, 0, -2, 0
sand = LoadTexture("media/sand/sand.png") : ScaleTexture sand, 3, 3 : EntityTexture bed, sand
For i = 0 To 5
	post = CreateCylinder(12)
	ScaleEntity post, 0.25, 2, 0.25
	PositionEntity post, 4 * Sin(i * 60), 0, 4 * Cos(i * 60)
	EntityColor post, 200, 80 + i * 25, 60
Next

; The water: a quad 2000 units across at height 0, facing up. Its UVs repeat the ripples 500 times across it.
water = CreateMesh()
s = CreateSurface(water)
AddVertex s, -1000, 0, 1000, 0, 0 : AddVertex s, 1000, 0, 1000, 500, 0
AddVertex s, 1000, 0, -1000, 500, 500 : AddVertex s, -1000, 0, -1000, 0, 500
AddTriangle s, 0, 1, 2 : AddTriangle s, 0, 2, 3
UpdateNormals water
EntityColor water, 170, 210, 220   ; a blue-green tint
EntityFX water, 1                  ; full bright: lighting it would darken the lit picture behind it a second time

; Layer 0: the picture behind the surface. Layer 1: the reflection, by a hidden camera mirrored in the water.
under = SceneTexture()
TextureCoords under, 2             ; placed by screen position: each point shows what is behind it
eye = CreateCamera() : HideEntity eye
CameraViewport eye, 0, 0, 800, 600
CameraClsColor eye, 150, 190, 230
Const MARGIN# = 0.94               ; eye sees a little more than cam (zoom 1 * MARGIN): the ripples bend the look-up
CameraZoom eye, MARGIN             ; outwards, and at the screen's edges it must still find reflection there
CameraClipPlane eye, water         ; the reflection shows only what is above the water
mirrored = CreateTexture(800, 600, 1 + 16 + 32)   ; 1 colour, 16 clamp U, 32 clamp V
; 1024 x 1024 in the default compatibility mode: take the middle MARGIN of the 800 x 600 part drawn (what cam sees)
ScaleTexture mirrored, TextureWidth(mirrored) / (800.0 * MARGIN), TextureHeight(mirrored) / (600.0 * MARGIN)
PositionTexture mirrored, (MARGIN - 1) * 400.0 / TextureWidth(mirrored), (MARGIN - 1) * 300.0 / TextureHeight(mirrored)
TextureCoords mirrored, 2
TextureBlend mirrored, 1           ; the reflection covers the layer under it...
TextureFresnel mirrored, 0.15, 4   ; ...at 15% seen from straight above, fully at a glancing angle

; Layers 2 and 3: the ripples. A role belongs to a texture, so the picture is loaded twice.
waves = LoadTexture("media/ripples/ripples-normal.png")
TextureRole waves, 1               ; a normal map: bends the light and the fresnel
bend = LoadTexture("media/ripples/ripples-normal.png")
TextureRole bend, 3                ; a distortion: shifts the screen-placed layers 0 and 1
TextureDistortion bend, 0.015
EntityTexture water, under, 0, 0 : EntityTexture water, mirrored, 0, 1
EntityTexture water, waves, 0, 2 : EntityTexture water, bend, 0, 3

While Not KeyHit(1)
	t# = MilliSecs() / 1000.0        ; seconds so far: everything moves by time, whatever the frame rate
	PositionEntity cam, 9 * Sin(t * 18), 2.5, -9 * Cos(t * 18)   ; circle the lake
	PointEntity cam, bed
	PositionTexture waves, t * 0.18, t * 0.12                       ; the waves drift
	PositionTexture bend, -t * 0.12, t * 0.18

	MirrorEntity eye, cam, water
	RenderCamera eye, mirrored
	RenderWorld
	Text 10, 10, "Water: SceneTexture, a RenderCamera reflection, fresnel and moving ripples.  Esc: quit"
	Flip
Wend
End
