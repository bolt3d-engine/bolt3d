; bumps - a Bolt sample (Apache 2.0 licence, like the rest of the repository).
;
; Shows: a normal map (TextureRole 1, one of Bolt's own commands; Blitz3D does not have it). Two boxes of the same
; cobblestones, lit by a lamp that circles in front of them. The left box has the colour texture only; the right one
; also has a normal map, so each stone catches the light on the side facing the lamp and is shaded on the other.
; Esc quits.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/bumps/main.bb

Graphics3D 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Bolt sample: bumps"

LightingMode 1                     ; light every surface per pixel, so the two boxes differ only by the normal map
AmbientLight 40, 40, 50
cam = CreateCamera()
PositionEntity cam, 0, 0, -5
CameraClsColor cam, 20, 20, 30

; The lamp: a point light with a small glowing ball on it, to show where it is.
lamp = CreateLight(2)
LightRange lamp, 4
bulb = CreateSphere(8, lamp)
ScaleEntity bulb, 0.08, 0.08, 0.08
EntityFX bulb, 1

; The colour texture, and the normal map made from the same stones (tools/ExampleMedia/make-media.ps1 draws both).
; TextureRole 1 makes the second texture bend the surface's normal per pixel instead of adding colour.
stones = LoadTexture("media/stones/stones.png")
normals = LoadTexture("media/stones/stones-normal.png")
TextureRole normals, 1

plain = CreateCube()
PositionEntity plain, -1.4, 0, 0
EntityTexture plain, stones

bumpy = CreateCube()
PositionEntity bumpy, 1.4, 0, 0
EntityTexture bumpy, stones, 0, 0  ; layer 0: the colour
EntityTexture bumpy, normals, 0, 1 ; layer 1: the normal map

While Not KeyHit(1)
	t# = MilliSecs() / 1000.0        ; seconds so far: everything moves by time, whatever the frame rate
	PositionEntity lamp, 3 * Sin(t * 120), 1.2 * Cos(t * 120), -1.8
	RotateEntity plain, 0, t * 18, 0
	RotateEntity bumpy, 0, -t * 18, 0

	RenderWorld
	Text 10, 10, "Left: colour only.  Right: the same with a normal map (TextureRole 1).  Esc: quit"
	Flip
Wend
End
