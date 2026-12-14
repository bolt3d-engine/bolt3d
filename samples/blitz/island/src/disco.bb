; The disco on the sea bed, by the dive: a floor of 7 x 7 glowing tiles that change colour on the beat (as in the
; shark sample, samples/blitz/shark), a radio beside it that the music comes from, a mirror ball over it on a line
; from the surface, turning, with coloured beams of light that sweep the floor, the hammerhead shark dancing over the
; floor and five crabs dancing on it. Included by main.bb after world.bb and life.bb: MakeShallows (world.bb) calls
; DiscoPlace, MakeIsland calls MakeDisco and UpdateIsland calls UpdateDisco.
;
;   DiscoPlace()         where the disco is (discoX#, discoY#, discoZ#: the middle of the floor's top), from the dive
;                        spot; MakeShallows keeps its seaweed and stones off the floor, MakeLife sends the dive's two
;                        schools of fish round it
;   MakeDisco()          builds it
;   UpdateDisco t#       once a frame, t the island's time: everything dances on beat# = (t-discoStart)/0.4, 150 beats
;                        a minute like the music. discoStart# is 0 until main.bb starts the music (UpdateSounds), and
;                        stays 0 on the still clock, so the pictures of the tests do not depend on the sound.
;
; Cheap to draw: the floor is one mesh whose vertex colours change, the beams one mesh and their spots on the floor
; another, whose vertices are put where they are every frame; no lights (the beams are additive, full bright cones).
; The whole disco is hidden, and not moved, while the camera is far from it or looks away (Near, life.bb); the
; beams, which fog would not soften, fade out over the last 8 m before that (FadeBeams).
;
; The shark is the shark sample's ("Shark low poly", CC0, media/shark), its body bent by moving its vertices and its
; moves those of the sample, at half the size; the radio is Kenney's (furniture kit, CC0); the crabs are life.bb's
; (MakeCrab), posed in the model's Dance sequence (DanceCrab). The music is main.bb's.

Const DISCO_TILES=7          ; tiles along a side of the floor
Const DISCO_TILE#=0.9        ; metres from one tile's middle to the next
Const DISCO_HALF#=3.25       ; half the width of the floor's dark base
Const DISCO_BEAMS=10
Const DISCO_BEAM_SIDES=6
Const DISCO_BALL#=3.4        ; the ball's middle above the floor
Const DISCO_CRABS=5
Const SHARK_SIZE#=0.5        ; the shark is 7.6 long: 3.8 m

Global discoX#, discoY#, discoZ#
Global discoSlopeX#, discoSlopeZ#
Global discoStart#
Global discoRoot, discoFloor, discoBall, discoBeams, discoSpots, discoShark, discoRadio
Global discoSharkCount
Global discoFade#=1                      ; how bright the beams are drawn (FadeBeams)
Dim discoSharkV#(1023,2)     ; the shark's own vertices
Dim discoCrab(DISCO_CRABS-1)
Dim discoCrabX#(DISCO_CRABS-1), discoCrabZ#(DISCO_CRABS-1)
Dim beamR(DISCO_BEAMS-1), beamG(DISCO_BEAMS-1), beamB(DISCO_BEAMS-1)

; the disco's place: the middle of the floor 4.5 m north of the dive spot, ahead of where the tour stops on the sea bed,
; a little above the sand; the floor lies on the slope of the sea bed (discoSlopeX#, discoSlopeZ#: metres up a metre
; east and north), its base reaching down into the sand
Function DiscoPlace()
	discoX=diveX-1 : discoZ=diveZ+4.5
	discoSlopeX=(GroundY(discoX+2.5,discoZ)-GroundY(discoX-2.5,discoZ))/5
	discoSlopeZ=(GroundY(discoX,discoZ+2.5)-GroundY(discoX,discoZ-2.5))/5
	discoY=GroundY(discoX,discoZ)+0.12
End Function

; whether (x,z) is on the disco's floor, or within margin of it (MakeShallows keeps seaweed and stones off it)
Function OnDiscoFloor(x#,z#,margin#)
	Return Abs(x-discoX)<DISCO_HALF+margin And Abs(z-discoZ)<DISCO_HALF+margin
End Function

Function MakeDisco()
	Local i,j,k,s,v,x0#,x1#,z0#,z1#,h#
	discoRoot=CreatePivot()
	PositionEntity discoRoot,discoX,discoY,discoZ
	AlignToVector discoRoot,-discoSlopeX,1,-discoSlopeZ,2

	; ---- the floor: a dark base, and on it the tiles, one mesh with four vertices of its own to each tile
	Local base=CreateCube(discoRoot)
	ScaleEntity base,DISCO_HALF,0.35,DISCO_HALF
	PositionEntity base,0,-0.35,0
	EntityColor base,26,24,34
	EntityShininess base,0.6
	discoFloor=CreateMesh(discoRoot)
	s=CreateSurface(discoFloor)
	For k=0 To DISCO_TILES*DISCO_TILES-1
		x0=((k Mod DISCO_TILES)-3)*DISCO_TILE-DISCO_TILE*0.46 : x1=x0+DISCO_TILE*0.92
		z0=((k/DISCO_TILES)-3)*DISCO_TILE-DISCO_TILE*0.46 : z1=z0+DISCO_TILE*0.92
		v=AddVertex(s,x0,0.02,z1) : AddVertex s,x1,0.02,z1 : AddVertex s,x1,0.02,z0 : AddVertex s,x0,0.02,z0
		AddTriangle s,v,v+1,v+2 : AddTriangle s,v,v+2,v+3
	Next
	UpdateNormals discoFloor
	EntityFX discoFloor,1+2
	EntityCastShadows discoFloor,0

	; ---- the radio beside it, standing level on the sea bed, turned to the floor
	discoRadio=HomeModel("furniture-kit/radio.obj",0.25)
	ShowEntity discoRadio
	x0=discoX+DISCO_HALF+0.75 : z0=discoZ-1.6
	PositionEntity discoRadio,x0,GroundY(x0,z0)-0.02,z0
	RotateEntity discoRadio,0,-120,0
	EntityParent discoRadio,discoRoot

	; ---- the mirror ball: little squares of mirror, each a grey of its own, drawn into its texture; it hangs on a
	; line from the surface
	Local tex=CreateTexture(128,64)
	SetBuffer TextureBuffer(tex)
	ClsColor 20,20,24 : Cls
	For i=0 To 31
		For j=0 To 15
			h=120+135*Jitter(i*16+j+8100)
			Color h,h,h*0.95+12
			Rect i*4,j*4,3,3
		Next
	Next
	SetBuffer BackBuffer()
	ClsColor 0,0,0
	discoBall=CreateSphere(12,discoRoot)
	ScaleEntity discoBall,0.4,0.4,0.4
	PositionEntity discoBall,0,DISCO_BALL,0
	EntityTexture discoBall,tex
	EntityFX discoBall,1                   ; full bright: the mirrors sparkle in their own greys
	; (the line hangs straight down from the surface: placed in the world, then put under the disco where it is)
	TFormPoint 0,DISCO_BALL,0,discoRoot,0
	Local line=CreateCylinder(4,False)
	ScaleEntity line,0.012,(-0.05-TFormedY())/2,0.012
	PositionEntity line,TFormedX(),(TFormedY()-0.05)/2,TFormedZ()
	EntityColor line,40,40,40
	EntityParent line,discoRoot

	; ---- the beams, one mesh: a cone from the ball's middle to the floor for each, its colour fading along it
	; (additive: the dark end adds nothing); and the spots they make on the floor, one quad each
	For k=0 To DISCO_BEAMS-1
		Select k Mod 5
			Case 0 : beamR(k)=255 : beamG(k)=60 : beamB(k)=200
			Case 1 : beamR(k)=60 : beamG(k)=210 : beamB(k)=255
			Case 2 : beamR(k)=255 : beamG(k)=220 : beamB(k)=60
			Case 3 : beamR(k)=120 : beamG(k)=255 : beamB(k)=110
			Case 4 : beamR(k)=255 : beamG(k)=255 : beamB(k)=255
		End Select
	Next
	discoBeams=CreateMesh(discoRoot)
	s=CreateSurface(discoBeams)
	discoSpots=CreateMesh(discoRoot)
	Local spots=CreateSurface(discoSpots)
	For k=0 To DISCO_BEAMS-1
		v=AddVertex(s,0,DISCO_BALL,0)
		VertexColor s,v,beamR(k)*0.4,beamG(k)*0.4,beamB(k)*0.4
		For i=0 To DISCO_BEAM_SIDES-1
			AddVertex s,0,0,0
			VertexColor s,v+1+i,beamR(k)*0.12,beamG(k)*0.12,beamB(k)*0.12
			AddTriangle s,v,v+1+i,v+1+((i+1) Mod DISCO_BEAM_SIDES)
		Next
		v=AddVertex(spots,0,0,0,0,0) : AddVertex spots,0,0,0,1,0 : AddVertex spots,0,0,0,1,1 : AddVertex spots,0,0,0,0,1
		For i=0 To 3 : VertexColor spots,v+i,beamR(k),beamG(k),beamB(k) : Next
		AddTriangle spots,v,v+1,v+2 : AddTriangle spots,v,v+2,v+3
	Next
	EntityFX discoBeams,1+2+8+16           ; (no fog: fogged, an additive beam would add the fog's colour)
	EntityBlend discoBeams,3
	EntityFX discoSpots,1+2+8+16
	EntityBlend discoSpots,3
	EntityTexture discoSpots,glowTexture
	EntityCastShadows discoBeams,0
	EntityCastShadows discoSpots,0
	EntityOrder discoSpots,0

	; ---- the shark, its own vertices kept so that its body can be bent
	discoShark=LoadMesh("media/shark/shark.obj",discoRoot)
	If discoShark=0 Then RuntimeError "Missing model media/shark/shark.obj"
	s=GetSurface(discoShark,1)
	discoSharkCount=CountVertices(s)
	If discoSharkCount>1024 Then RuntimeError "shark.obj has more vertices than the disco keeps"
	For v=0 To discoSharkCount-1
		discoSharkV(v,0)=VertexX(s,v) : discoSharkV(v,1)=VertexY(s,v) : discoSharkV(v,2)=VertexZ(s,v)
	Next

	; ---- the crabs: round the shark, at the floor's corners and at its front, facing the way the tour looks from
	For k=0 To DISCO_CRABS-1
		discoCrab(k)=MakeCrab(discoRoot)
		ScaleEntity discoCrab(k),1.3,1.3,1.3    ; bigger than the island's other crabs: they are the show
		Select k
			Case 0 : discoCrabX(k)=-2.2 : discoCrabZ(k)=-1.9
			Case 1 : discoCrabX(k)=2.2 : discoCrabZ(k)=-1.9
			Case 2 : discoCrabX(k)=-2.4 : discoCrabZ(k)=1.8
			Case 3 : discoCrabX(k)=2.4 : discoCrabZ(k)=1.8
			Case 4 : discoCrabX(k)=0 : discoCrabZ(k)=-2.6
		End Select
	Next
	HideEntity discoRoot
End Function

; the beams and their spots at brightness fade (0..1): their vertex colours scaled (additive: darker is fainter)
Function FadeBeams(fade#)
	Local s=GetSurface(discoBeams,1), spots=GetSurface(discoSpots,1), k, i, v
	For k=0 To DISCO_BEAMS-1
		v=k*(DISCO_BEAM_SIDES+1)
		VertexColor s,v,beamR(k)*0.4*fade,beamG(k)*0.4*fade,beamB(k)*0.4*fade
		For i=1 To DISCO_BEAM_SIDES
			VertexColor s,v+i,beamR(k)*0.12*fade,beamG(k)*0.12*fade,beamB(k)*0.12*fade
		Next
		For i=0 To 3 : VertexColor spots,k*4+i,beamR(k)*fade,beamG(k)*fade,beamB(k)*fade : Next
	Next
	discoFade=fade
End Function

Function UpdateDisco(t#)
	If Not Shown(discoRoot,Near(discoX,discoZ,40)) Then Return
	; the beams are not fogged: from 32 m out they fade, gone at 40 m where the disco is hidden (no pop from the shallows)
	Local fade#=Limit((40-Sqr((discoX-islandCamX)^2+(discoZ-islandCamZ)^2))/8,0,1)
	If fade<>discoFade Then FadeBeams fade
	Local beat#=(t-discoStart)/0.4
	Local b=Floor(beat), f#=beat-b                ; which beat, and how far into it
	Local hop#=Sin(f*180)
	Local k,i,v,s,h#,lit#,a#,tilt#,dx#,dy#,dz#,ux#,uz#,wx#,wy#,wz#,reach#,hx#,hz#,c#,w#

	; ---- the floor: a pattern of three colours that moves with the beat, each flash fading
	s=GetSurface(discoFloor,1)
	lit=0.5+0.5*(1-f)
	For k=0 To DISCO_TILES*DISCO_TILES-1
		Select (k Mod DISCO_TILES+k/DISCO_TILES+b) Mod 3
			Case 0 : dx=255*lit : dy=40 : dz=160*lit
			Case 1 : dx=40 : dy=200*lit : dz=255*lit
			Default : dx=255*lit : dy=220*lit : dz=40
		End Select
		For i=0 To 3 : VertexColor s,k*4+i,dx,dy,dz : Next
	Next

	; ---- the ball turns, the beams turn with it and swing in and out; each beam ends on the floor, in its spot
	RotateEntity discoBall,0,beat*22.5,0
	s=GetSurface(discoBeams,1)
	Local spots=GetSurface(discoSpots,1)
	For k=0 To DISCO_BEAMS-1
		a=k*360.0/DISCO_BEAMS+beat*22.5
		tilt=24+(k Mod 3)*9+7*Sin(beat*45+k*70)
		dx=Sin(tilt)*Sin(a) : dy=-Cos(tilt) : dz=Sin(tilt)*Cos(a)
		reach=(DISCO_BALL-0.03)/Cos(tilt)
		hx=dx*reach : hz=dz*reach
		; across the beam: u level, w = d x u
		ux=Cos(a) : uz=-Sin(a)
		wx=dy*uz : wy=dz*ux-dx*uz : wz=-dy*ux
		v=k*(DISCO_BEAM_SIDES+1)
		For i=0 To DISCO_BEAM_SIDES-1
			c=Cos(i*360.0/DISCO_BEAM_SIDES)*0.22 : w=Sin(i*360.0/DISCO_BEAM_SIDES)*0.22
			VertexCoords s,v+1+i,hx+ux*c+wx*w,DISCO_BALL+dy*reach+wy*w,hz+uz*c+wz*w
		Next
		v=k*4
		VertexCoords spots,v,hx-0.4,0.04,hz+0.4 : VertexCoords spots,v+1,hx+0.4,0.04,hz+0.4
		VertexCoords spots,v+2,hx+0.4,0.04,hz-0.4 : VertexCoords spots,v+3,hx-0.4,0.04,hz-0.4
	Next

	; ---- the shark (the shark sample's dance): bobs up on every beat, sways left and right over two, rolls and nods
	; with them, spins round on each downbeat, squashes and stretches, and its body waves from the head to the tail
	Local yaw#=0
	If b Mod 4=0 Then yaw=360*(1-Cos(f*180))/2
	PositionEntity discoShark,Sin(beat*90)*1.2,1.3+hop*0.5,0.3
	RotateEntity discoShark,-hop*15,110+yaw+Sin(beat*90)*25,Sin(beat*180)*20
	ScaleEntity discoShark,SHARK_SIZE*(1+hop*0.1),SHARK_SIZE*(1-hop*0.1),SHARK_SIZE*(1+hop*0.1)
	s=GetSurface(discoShark,1)
	For v=0 To discoSharkCount-1
		w=(3.3-discoSharkV(v,2))/7.6
		VertexCoords s,v,discoSharkV(v,0)+Sin(discoSharkV(v,2)*60-beat*360)*0.7*w*w,discoSharkV(v,1),discoSharkV(v,2)
	Next

	; ---- the crabs: the model's dance, every other one hopping on the beat and turning from side to side
	For k=0 To DISCO_CRABS-1
		h=0
		If (b+k) Mod 2=0 Then h=hop*0.14
		PositionEntity discoCrab(k),discoCrabX(k),0.02+h,discoCrabZ(k)
		RotateEntity discoCrab(k),0,180+20*Sin(beat*90+k*90),0
		DanceCrab discoCrab(k),t-discoStart+k*0.1
	Next

	; ---- the radio throbs with the bass
	ScaleEntity discoRadio,1+0.05*(1-f),1+0.05*(1-f),1+0.05*(1-f)
End Function
