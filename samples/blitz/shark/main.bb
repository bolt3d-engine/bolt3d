; shark - a hammerhead shark dances on a disco floor to the music's beat. Esc ends.
; Model: "Shark low poly" by Phelippeau Rudy (STKudy85), posted by DezrasDragons, CC0,
; https://opengameart.org/content/shark-low-poly (converted to OBJ; see CREDITS.md).
; Music: "dance music 1" by dogchicken, CC-BY 3.0,
; https://opengameart.org/content/dance-music-1 (unchanged, renamed dance.mp3).
; Needs Bolt3D: real Blitz3D cannot load .obj files.

Graphics3D 800,600,0,2
SetBuffer BackBuffer()

cam = CreateCamera()
PositionEntity cam,0,5,-10 : TurnEntity cam,16,0,0
CameraClsColor cam,10,10,30
AmbientLight 70,70,90
sun = CreateLight() : TurnEntity sun,45,30,0
spot1 = CreateLight(2) : PositionEntity spot1,-6,6,-3
spot2 = CreateLight(2) : PositionEntity spot2,6,6,-3

; A 7 x 7 floor of glowing tiles that change colour on every beat
Dim tile(48)
For i = 0 To 48
	tile(i) = CreateCube() : ScaleEntity tile(i),0.95,0.1,0.95 : EntityFX tile(i),1
	PositionEntity tile(i),(i Mod 7)*2-6,-0.1,(i/7)*2-6
Next

shark = LoadMesh("media/shark/shark.obj")
If shark = 0 Then RuntimeError "shark.obj did not load"
; Keep the model's own shape, so its body can be bent by moving the vertices
surf = GetSurface(shark,1)
n = CountVertices(surf)
Dim ox#(n) : Dim oy#(n) : Dim oz#(n)
For v = 0 To n-1
	ox(v) = VertexX(surf,v) : oy(v) = VertexY(surf,v) : oz(v) = VertexZ(surf,v)
Next

music = PlayMusic("media/dance-music-1/dance.mp3")              ; 150 beats a minute, 64 seconds
start = MilliSecs()
While Not KeyHit(1)
	If Not ChannelPlaying(music) Then music = PlayMusic("media/dance-music-1/dance.mp3") : start = MilliSecs()
	beat# = (MilliSecs()-start)/400.0          ; one beat is 400 ms
	b = Floor(beat) : f# = beat-b               ; which beat, and how far into it

	; Bob up on every beat, sway left and right over two, roll and nod with them
	hop# = Sin(f*180)
	PositionEntity shark,Sin(beat*90)*2.5,2.7+hop*1.2,0
	yaw# = 0
	If b Mod 4 = 0 Then yaw = 360*(1-Cos(f*180))/2   ; a full spin on each downbeat
	RotateEntity shark,-hop*15,110+yaw+Sin(beat*90)*25,Sin(beat*180)*20   ; head turned to the left
	ScaleEntity shark,1+hop*0.1,1-hop*0.1,1+hop*0.1   ; squash and stretch

	; Wave the body: the head (+z) stays, the tail (-z) swings
	For v = 0 To n-1
		w# = (3.3-oz(v))/7.6
		VertexCoords surf,v,ox(v)+Sin(oz(v)*60-beat*360)*0.7*w*w,oy(v),oz(v)
	Next

	; Light the floor in a pattern that moves with the beat, the spots pulse
	For i = 0 To 48
		k = (i Mod 7 + i/7 + b) Mod 3
		lit# = 0.5+0.5*(1-f)
		If k = 0 Then EntityColor tile(i),255*lit,40,160*lit
		If k = 1 Then EntityColor tile(i),40,200*lit,255*lit
		If k = 2 Then EntityColor tile(i),255*lit,220*lit,40
	Next
	LightColor spot1,255*(1-f),60,200*(1-f)
	LightColor spot2,60,200*(1-f),255*(1-f)

	RenderWorld
	Color 255,255,255 : Text 10,10,"Beat " + (b+1) + "   Esc ends"
	Flip
Wend
End
