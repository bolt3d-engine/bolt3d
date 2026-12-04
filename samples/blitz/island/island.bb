; The island: Bolt's tour of a tropical island, written in Blitz BASIC with the commands Bolt adds to Blitz3D
; (render to texture, mirrors, water, normal and specular maps, shadows, camera effects, instances).
; Run it from this folder (bolt run does): the media are found by relative paths.
;
;   bolt run island.bb                  shows the seven stops in turn, 8 seconds each; keys 1 to 7 jump to
;                                       a stop, Esc ends
;   bolt run island.bb -- stops         draws each stop once with the clock standing still, then ends (the test)
;   bolt run island.bb -- sweep         40 still frames walking from the hall out through the cave's mouth (the test
;                                       checks that the light changes without a jump), then ends
;   bolt run island.bb -- bench         prints the average time of a frame at each stop, then ends
;   ... small                           in a 640 x 360 window instead of 1280 x 720
;
; world.bb builds the island (MakeIsland) and keeps it alive (UpdateIsland camera,time# once a frame before
; RenderWorld). UpdateIsland does by itself everything that follows from where the camera is: the cave's
; darkness, which lights cast shadows, fog and sky above and under water (islandUnder and islandCave# say
; where it found the camera), and the sea's mirror picture.
;
; Zoom: set it with SetIslandZoom camera,zoom# (world.bb), never with CameraZoom: the camera that draws the sea's
; mirror picture has to zoom with it.
;
; The stops. All that belongs to one stop is in GoToStop(n), nowhere else: where the camera stands, what it
; looks at, its zoom and range, and which camera effects are on with what settings. The effects are made once
; in MakeEffects and attached in this order: fxRays (god rays from the sun), fxGlow, fxFocus (depth of field),
; fxFilter (colour filter), fxWobble, fxSmooth (edge smoothing). GoToStop first switches all of them off.
;
;   1 Cave      the hall: dark pool, torches, the gold with the emblem      glow, warm filter
;   2 Bottle    the hall seen through the rum bottle on the barrel          depth of field on the bottle, glow
;   3 Exit      the passage, looking out at the day                         strong glow, brighter filter
;   4 Forest    over the brook among the palms, towards the sun             god rays, soft glow, edge smoothing
;   5 Shallows  the wreck under the clear water                             edge smoothing
;   6 Dive      on the sea bed: caustics, seaweed, bubbles                  blue-green filter, wobble
;   7 Surface   the whole island and its mirror image in the sea            soft glow, edge smoothing
;
; (Blitz has a Stop command, so the routine is GoToStop.)

Include "world.bb"

Global camera, lookAt
Global fxRays, fxGlow, fxFocus, fxFilter, fxWobble, fxSmooth

words$=Lower(CommandLine())
If Instr(words,"small") Then Graphics3D 640,360,0,2 Else Graphics3D 1280,720,0,2
SetBuffer BackBuffer()
AppTitle "Bolt: the island"

still=(Instr(words,"stops")>0 Or Instr(words,"sweep")>0)
sweep=(Instr(words,"sweep")>0)
MakeIsland still
camera=CreateCamera()
lookAt=CreatePivot()
MakeEffects still
Flip      ; building drew into textures (the water's cube maps): the first frame shown starts clean

If still And (Not sweep)
	; the test: one frame at each stop, at a fixed time of the island's clock; in the Delay the test takes its picture
	For n=1 To 7
		GoToStop n
		UpdateIsland camera,3.0+n
		RenderWorld
		Flip
		Delay 1
	Next
	End
EndIf

If Instr(words,"sweep")
	; the test: 40 frames along the cave's axis from the hall out through the mouth, the clock standing still
	GoToStop 0
	CameraRange camera,0.1,1300
	For n=0 To 39
		CaveAxis 46-n
		PositionEntity camera,wallX,CAVE_FLOOR+1.6,wallZ
		CaveAxis 46-n-5
		Look wallX,CAVE_FLOOR+1.3,wallZ
		UpdateIsland camera,5
		RenderWorld
		Flip
		Delay 1
	Next
	End
EndIf

If Instr(words,"bench")
	For n=1 To 7
		GoToStop n
		For frame=1 To 40
			UpdateIsland camera,MilliSecs()/1000.0 : RenderWorld : Flip False
		Next
		start=MilliSecs()
		For frame=1 To 300
			UpdateIsland camera,MilliSecs()/1000.0 : RenderWorld : Flip False
		Next
		Print "stop "+n+": "+((MilliSecs()-start)/300.0)+" ms a frame"
	Next
	End
EndIf

start=MilliSecs()
n=1 : since=start
GoToStop n
While Not KeyHit(1)
	For k=1 To 7
		If KeyHit(k+1) Then n=k : since=MilliSecs() : GoToStop n
	Next
	If MilliSecs()-since>8000 Then n=n Mod 7+1 : since=MilliSecs() : GoToStop n
	UpdateIsland camera,(MilliSecs()-start)/1000.0
	RenderWorld
	Flip
Wend
End

; the camera effects, all attached and switched off; still: the wobble does not move
Function MakeEffects(still)
	fxRays=CreateGodRays() : GodRaysLight fxRays,sun
	fxGlow=CreateGlow()
	fxFocus=CreateDepthOfField()
	fxFilter=CreateColorFilter()
	fxWobble=CreateWobble()
	If still Then WobbleSpeed fxWobble,0
	fxSmooth=CreateEdgeSmoothing()
	AddCameraEffect camera,fxRays
	AddCameraEffect camera,fxGlow
	AddCameraEffect camera,fxFocus
	AddCameraEffect camera,fxFilter
	AddCameraEffect camera,fxWobble
	AddCameraEffect camera,fxSmooth
End Function

Function Look(x#,y#,z#)
	PositionEntity lookAt,x,y,z
	PointEntity camera,lookAt
End Function

Function Glow(threshold#,strength#,radius#)
	EffectEnable fxGlow,1
	GlowThreshold fxGlow,threshold : GlowStrength fxGlow,strength : GlowRadius fxGlow,radius
End Function

Function Filter(red,green,blue,brightness#,contrast#,saturation#)
	EffectEnable fxFilter,1
	ColorFilterTint fxFilter,red,green,blue
	ColorFilterBrightness fxFilter,brightness : ColorFilterContrast fxFilter,contrast
	ColorFilterSaturation fxFilter,saturation
End Function

; puts the camera at stop n (1 to 7) with that stop's camera effects (any other n: only the effects off, zoom 1)
Function GoToStop(n)
	Local i,x#,y#,z#,dx#,dy#,dz#,l#
	EffectEnable fxRays,0 : EffectEnable fxGlow,0 : EffectEnable fxFocus,0
	EffectEnable fxFilter,0 : EffectEnable fxWobble,0 : EffectEnable fxSmooth,0
	SetIslandZoom camera,1
	CameraRange camera,0.3,1300
	Select n
	Case 1	; the cave
		CameraRange camera,0.1,500
		PositionEntity camera,-4.2,CAVE_FLOOR+1.55,22.4
		Look goldX+0.5,CAVE_FLOOR+0.9,goldZ
		SetIslandZoom camera,1.2
		Glow 0.7,0.9,14
		Filter 255,242,225,1.05,1.08,1.05
	Case 2	; the bottle: the camera a little way behind it, on the line from the gold through the bottle
		CameraRange camera,0.05,500
		x=barrelX+0.05 : y=bottleY+0.24 : z=barrelZ-0.05
		dx=goldX+1.0-x : dy=CAVE_FLOOR+0.7-y : dz=goldZ-z
		l=Sqr(dx*dx+dy*dy+dz*dz)
		PositionEntity camera,x-dx/l*0.8,y-dy/l*0.8+0.02,z-dz/l*0.8
		Look goldX+1.0,CAVE_FLOOR+0.7,goldZ
		SetIslandZoom camera,1.5
		EffectEnable fxFocus,1
		DepthOfFieldFocus fxFocus,0.8 : DepthOfFieldRange fxFocus,0.5 : DepthOfFieldRadius fxFocus,5
		Glow 0.7,0.9,14
	Case 3	; the exit
		CameraRange camera,0.1,1300
		PositionEntity camera,caveX(12),CAVE_FLOOR+1.6,caveZ(12)
		Look caveX(1),CAVE_FLOOR+1.1,caveZ(1)
		Glow 0.6,0.8,20
		Filter 255,250,240,1.2,1.0,1.0
	Case 4	; the forest: over the brook, looking downstream
		i=brookOutside+14
		PositionEntity camera,brookX(i)+0.8,brookY(i)+2.2,brookZ(i)
		Look brookX(i)-3,brookY(i)-2.5,brookZ(i)-24
		EffectEnable fxRays,1
		GodRaysStrength fxRays,0.3 : GodRaysLength fxRays,0.45
		Glow 0.8,0.5,10
		EffectEnable fxSmooth,1
	Case 5	; the shallows
		PositionEntity camera,boatX-3.6,3.3,boatZ+4.4
		Look boatX+0.2,-0.6,boatZ-0.2
		EffectEnable fxSmooth,1
	Case 6	; the dive
		CameraRange camera,0.1,1300
		PositionEntity camera,diveX+1.5,GroundY(diveX+1.5,diveZ-5)+1.5,diveZ-5
		Look diveX-1,GroundY(diveX-1,diveZ+5)+3.2,diveZ+5
		Filter 170,230,245,1.05,1.05,1.0
		EffectEnable fxWobble,1
		WobbleStrength fxWobble,0.006
	Case 7	; the surface
		PositionEntity camera,60,6,-215
		Look -5,12,10
		SetIslandZoom camera,1.5
		Glow 0.85,0.4,10
		EffectEnable fxSmooth,1
	End Select
End Function
