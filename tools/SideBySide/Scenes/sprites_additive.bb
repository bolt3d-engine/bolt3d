; Side-by-side scene (Milestone 3): the Blitz form of the "sprites-additive" baseline of Bolt's SpriteSmokeTests.
; Additive glows (a soft round texture, EntityBlend 3) in red, green and blue overlapping over a checkered wall; below
; them one rotated and stretched (RotateSprite, ScaleSprite) and one with its handle at its corner (HandleSprite).
Graphics3D 320,240,0,2
SetBuffer BackBuffer()

cam=CreateCamera()
CameraClsColor cam,10,10,10
PositionEntity cam,0,0,-6

checker=CreateTexture(32,32)
SetBuffer TextureBuffer(checker)
For y=0 To 31
	For x=0 To 31
		If ((x/8)+(y/8)) Mod 2=0 Then WritePixel x,y,$FF5A5A5A Else WritePixel x,y,$FF1E2846
	Next
Next

glow=CreateTexture(32,32)
SetBuffer TextureBuffer(glow)
For y=0 To 31
	For x=0 To 31
		d#=Sqr((x-15.5)*(x-15.5)+(y-15.5)*(y-15.5))/16
		f#=1-d : If f<0 Then f=0
		v=Floor(255*f)
		WritePixel x,y,$FF000000 Or (v*$10101)
	Next
Next
SetBuffer BackBuffer()

wall=CreateCube()
ScaleEntity wall,6,4,0.1
PositionEntity wall,0,0,3
EntityTexture wall,checker
EntityFX wall,1

For i=0 To 2
	s=CreateSprite()
	EntityTexture s,glow
	EntityBlend s,3
	If i=0 Then EntityColor s,255,60,60
	If i=1 Then EntityColor s,60,255,60
	If i=2 Then EntityColor s,60,60,255
	PositionEntity s,Cos(i*120)*0.8,Sin(i*120)*0.8,0
	ScaleSprite s,1.6,1.6
Next

stretched=CreateSprite()
EntityTexture stretched,glow
EntityBlend stretched,3
EntityColor stretched,255,200,80
PositionEntity stretched,-3,-1.5,0
ScaleSprite stretched,1.5,0.4
RotateSprite stretched,30

handled=CreateSprite()
EntityTexture handled,glow
EntityBlend handled,3
EntityColor handled,80,200,255
PositionEntity handled,3,-1.5,0
HandleSprite handled,1,1

RenderWorld
End
