; The tour: a timed flight through the island's seven stops, and the camera effects that follow the camera
; wherever it is. Included by main.bb after world.bb.
;
;   MakeTour               lays the tour out (after MakeIsland: the keys stand on the island's own places)
;   MakeEffects cam,still  makes the camera effects and attaches them (still: the wobble does not move)
;   TourAt cam,t#          puts the camera where the tour has it at t seconds (0 to tourEnd#), with its zoom
;   TourEffects focus#     once a frame after UpdateIsland: sets every camera effect from where UpdateIsland found
;                          the camera (islandInto#, islandWet#); focus is the depth of field's part, 0 to 1
;                          (tourFocus# on the tour, 0 in free flight)
;
; The tour is a list of keys: a time, where the camera is, what it looks at, its zoom, and how much the depth of
; field is on. Between keys the camera moves on a curve that keeps its speed through every key (a cubic through the
; keys in time), except at keys marked as a rest, where it comes to a stop and starts again gently. What a key
; looks at is turned into the camera's yaw and pitch at that key (AimKeys), and it is those two angles that are
; carried from key to key by the same cubic: the camera turns evenly from one key's view to the next, whatever lies
; between. (Carrying the looked-at point instead whips the camera round whenever that point passes close by it.) The seven stops
; are rests, each held for a few seconds: stopTime#(n) is a moment in the middle of stop n's rest.
;
; The timeline (seconds):
;    0 -  3   1 Cave      the hall: pool, gold with the emblem, torches, drops; at the sides of the picture the
;                         abandoned pirate home (home.bb): a chest and crates, a torn flag and a rag of sail; at the
;                         right edge, beside the rag, a bat hanging upside down on the wall (story.bb)
;    3 -  4.6             to 2 m behind the bottle on the barrel, turning to the bat and zooming in on it
;    4.6 - 6.8            the bat drops off and flies across the pool; the camera turns back to the bottle, which
;                         the bat strikes at 6.5 s (BAT_HITS), crossing it from right to left: shards, the cup and
;                         the rum fly
;    6.8 - 9.8            in to 0.8 m behind where the bottle stood while the shards and the cup come to rest on the
;                         barrel and the floor (physics) and the rum's stain spreads
;    9.8 - 11 2 Bottle    the hall past the broken bottle's foot, the depth of field on
;   11 - 25               turning round to the passage (5.5 s), through the bend where the light changes hands,
;                         and along the passage, looking at the bat flying a few rings ahead
;   25 - 27   3 Exit      the mouth ahead, glow and a too-bright day outside; the bat flies out through it
;   27 - 36.5             out into the day: coming out of the mouth (30.3 s, tourOutAt#) the camera is blinded, the picture
;                         white for most of a second and then clearing (blinding#, story.bb); the eye adapts: glow
;                         and brightness ease off; down the brook (the bat ahead) to a stop under a palm leaning over
;                         it; ahead on the right, deer in a clearing (one walking across, two grazing: life.bb)
;   36.5 - 38.5           looking up, standing still
;   38.5 - 41 4 Forest    up through the palm's fronds into the midday sun: god rays
;   41 - 43               looking down again, standing still: the deer again
;   43 - 56               the bat leads on; at 45.4 s it knocks a coconut out of a palm on the sand west of the
;                         brook's mouth, which falls and rolls (physics), and flies away out to sea; along the brook
;                         (flowing downstream; river stones on its banks, crabs crawling between the larger
;                         ones; at its mouth it runs out among stones and tufts of grass into the sea) to the wide beach with
;                         its parasols, crabs and lobsters on the sand either side of the brook's mouth and gulls
;                         circling over it, and out over the shallows (a school of fish round the wreck)
;   56 - 59   5 Shallows  the wreck through the water
;   59 - 68               down through the surface, looking ahead (the water line rises up the picture; fog, tint
;                         and wobble come in just under it) to the sea bed, the disco's beams ahead
;   68 - 80   6 Disco     the disco on the sea bed (disco.bb): the floor flashing on the beat, the mirror ball and its
;                         beams, the shark and the crabs dancing, the two schools of fish going round it; the camera
;                         rests, goes slowly round the floor from the south to the south-east (68 - 80, about 4
;                         degrees a second), and rests again. The music started as the camera came down to the surface
;   80 - 95               up towards the window of sky and through the surface, then backing out to sea with the
;                         island in view
;   95 - 99   7 Surface   the whole island and its mirror image, the volcano on its top with a wisp of steam
;                         rising from the crater; the program ends at 99
;
; Effects are not keyed to the clock but follow the camera, so they are right in free flight too (the blinding too: it
; starts whenever the camera comes out of the mouth, and runs its course on the story's time): in the cave a
; warm, glowing picture; in the passage a strong glow and a brighter picture (the eye still used to the dark), which
; ease off over the first metres outside; outside god rays from the sun and edge smoothing; under the sea a
; blue-green tint and a wobble, which fade in with the fog over the first centimetres under the
; surface (islandWet#).

Const KEYS=40
Const FOREST_ASIDE#=12      ; the forest stop looks this many degrees to one side of the sun
Const FOREST_UP#=31         ; and this far up
Const DISCO_CIRCLE#=7.5     ; the disco stop goes round the floor this far from its middle

Dim keyTime#(KEYS) : Dim keyRest(KEYS) : Dim keyZoom#(KEYS) : Dim keyFocus#(KEYS)
Dim keyAt#(KEYS,2)          ; where the camera is: x, y, z
Dim keyLook#(KEYS,2)        ; what it looks at
Dim keyYaw#(KEYS) : Dim keyPitch#(KEYS)   ; the camera's angles at the key, the yaw not wrapped (AimKeys)
Dim keyEven(KEYS)           ; the key's yaw is not its own: it lies evenly, by time, between its neighbours' yaws
Dim stopTime#(7)
Global keyCount
Global tourEnd#
Global tourFocus#           ; set by TourAt: how much the depth of field is on
Global tourLook             ; a pivot the camera is pointed at
Global tourOutAt#           ; when the tour's camera comes out of the cave's mouth (TourComesOut): the blinding
Global fxRays, fxGlow, fxFocus, fxFilter, fxWobble, fxSmooth
Global blindQuad            ; a white sprite just in front of the camera: the blinding at the cave's mouth

; one more key
Function TourKey(t#,x#,y#,z#,lx#,ly#,lz#,zoom#,focus#,rest)
	keyTime(keyCount)=t : keyRest(keyCount)=rest : keyZoom(keyCount)=zoom : keyFocus(keyCount)=focus
	keyAt(keyCount,0)=x : keyAt(keyCount,1)=y : keyAt(keyCount,2)=z
	keyLook(keyCount,0)=lx : keyLook(keyCount,1)=ly : keyLook(keyCount,2)=lz
	keyCount=keyCount+1
End Function

; the last key takes only its pitch from what it looks at: its yaw is shared out evenly between the keys before and
; after (for a long turn spread over several keys)
Function TourTurnEvenly()
	keyEven(keyCount-1)=True
End Function

; a rest: the last key again, later
Function TourRest(t#)
	Local k=keyCount-1
	keyRest(k)=True
	TourKey t,keyAt(k,0),keyAt(k,1),keyAt(k,2),keyLook(k,0),keyLook(k,1),keyLook(k,2),keyZoom(k),keyFocus(k),True
End Function

; a key in the cave: on its axis at ring r, eye height, looking at the axis `ahead` rings further out
Function TourCaveKey(t#,r#,ahead#,rest)
	Local x#,z#
	CaveAxis r
	x=wallX : z=wallZ
	CaveAxis r-ahead
	TourKey t,x,CAVE_FLOOR+1.6,z,wallX,CAVE_FLOOR+1.2,wallZ,1,0,rest
End Function

; a key in the cave: on its axis at ring r, eye height, looking at where the bat is at time t (story.bb)
Function TourBatKey(t#,r#)
	CaveAxis r
	BatAt t
	TourKey t,wallX,CAVE_FLOOR+1.6,wallZ,batX,batY,batZ,1,0,False
End Function

; a key over the brook's point i, `up` above the water, looking at the brook `ahead` points on (and `side` beside it)
Function TourBrookKey(t#,i,up#,ahead,side#,rest)
	Local j=i+ahead
	If j>brookCount-1 Then j=brookCount-1
	TourKey t,brookX(i)+0.8,brookY(i)+up,brookZ(i),brookX(j)+side,brookY(j)+0.3,brookZ(j),1,0,rest
End Function

Function MakeTour()
	Local x#,y#,z#,dx#,dy#,dz#,l#,i
	tourLook=CreatePivot()
	keyCount=0

	; 1 the cave: from the pool's east shore, the gold across the water
	TourKey 0,-4.2,CAVE_FLOOR+1.55,22.4,goldX+0.5,CAVE_FLOOR+0.9,goldZ,1.2,0,True
	TourRest 3 : stopTime(1)=2

	; 2 the bottle: a little way behind it, on the line from the gold through the bottle. On the way there the camera
	; turns to the bat hanging on the north wall (story.bb) and zooms in on it; as it drops off and comes across the
	; pool the camera turns back to the bottle, which the bat strikes (BAT_HITS); the shards come to rest.
	x=barrelX+0.05 : y=bottleY+0.24 : z=barrelZ-0.05
	dx=goldX+1.0-x : dy=CAVE_FLOOR+0.7-y : dz=goldZ-z
	l=Sqr(dx*dx+dy*dy+dz*dz)
	; (watching the strike from 2.2 m back, so the bat crossing the bottle is a quarter of the picture, then moving in
	; to 0.8 m while the shards settle)
	BatAt 0
	TourKey BAT_FLIES,x-dx/l*2.2,y-dy/l*2.2+0.08,z-dz/l*2.2,batX,batY,batZ,4.5,0,True
	TourKey 6.8,x-dx/l*2.2,y-dy/l*2.2+0.08,z-dz/l*2.2,goldX+1.0,CAVE_FLOOR+0.7,goldZ,1.5,0.6,True
	TourKey 9.8,x-dx/l*0.8,y-dy/l*0.8+0.02,z-dz/l*0.8,goldX+1.0,CAVE_FLOOR+0.7,goldZ,1.5,1,True
	TourRest 11 : stopTime(2)=10.5

	; round the end of the pool into the passage and along it, looking at the bat flying ahead
	TourBatKey 16.5,33
	TourBatKey 18,30
	TourBatKey 20,24
	TourBatKey 22.5,18
	; 3 the exit
	CaveAxis 12 : x=wallX : z=wallZ
	CaveAxis 1
	TourKey 25,x,CAVE_FLOOR+1.6,z,wallX,CAVE_FLOOR+1.1,wallZ,1,0,True
	TourRest 27 : stopTime(3)=26

	; out through the mouth and down the brook
	TourCaveKey 30.5,5,6,False
	TourBrookKey 34,brookOutside+5,2.0,12,0,False
	; 4 the forest: the camera stops over the brook, under the palm that leans over it there (SunPalm, world.bb), and
	; looks up into the sun through its fronds; then down again before it goes on. Only turning, not moving, while it
	; looks up: the crown stays between it and the sun, which comes into the picture and leaves it behind the fronds
	; (moving under the crown while looking up would let the whole sun in at once).
	i=brookOutside+FOREST_STOP
	x=brookX(i)+0.8 : y=brookY(i)+2.2 : z=brookZ(i)
	TourKey 36.5,x,y,z,x+Sin(SUN_YAW+FOREST_ASIDE)*24,y-24*Tan(6),z-Cos(SUN_YAW+FOREST_ASIDE)*24,1,0,True
	TourKey 38.5,x,y,z,x+Sin(SUN_YAW+FOREST_ASIDE)*24,y+24*Tan(FOREST_UP),z-Cos(SUN_YAW+FOREST_ASIDE)*24,1,0,True
	TourRest 41 : stopTime(4)=39.5
	TourKey 43,x,y,z,x+Sin(SUN_YAW+FOREST_ASIDE)*24,y-24*Tan(6),z-Cos(SUN_YAW+FOREST_ASIDE)*24,1,0,True

	; along the brook to the beach, and out over the shallows
	TourBrookKey 46,brookCount-10,2.3,9,0,False
	TourKey 51,brookX(brookCount-1)+1,2.6,brookZ(brookCount-1)-1,boatX,-0.5,boatZ,1,0,False
	; 5 the shallows: the wreck from its open side
	TourKey 56,boatX-3.6,3.1,boatZ+4.4,boatX+0.2,-1.0,boatZ-0.2,1.15,0,True
	TourRest 59 : stopTime(5)=57.5

	; down through the surface to the sea bed, looking 16 m ahead and a little down
	x=diveX+1.5 : z=diveZ-5
	dx=x-(boatX+x)/2 : dz=z-((boatZ+z)/2+3)
	l=Sqr(dx*dx+dz*dz)
	; (the wreck is looked at from the north-west, the sea bed towards the north: the turn between them, some 150
	; degrees, is spread over these nine seconds)
	TourKey 62,(boatX+x)/2,0.9,(boatZ+z)/2+3,(boatX+x)/2+dx/l*16,-3.5,(boatZ+z)/2+3+dz/l*16,1,0,False
	TourTurnEvenly
	TourKey 64.5,x+0.5,-1.2,z+2.5,diveX-1,-4,diveZ+4,1,0,False
	TourTurnEvenly
	; 6 the disco: the camera comes to rest looking at the floor from the south, a little above the ball's height, then
	; goes slowly round it to the south-east, always looking at the floor, and rests again
	For i=0 To 4
		l=-80+i*12.5
		TourKey 68+i*3,discoX+Cos(l)*DISCO_CIRCLE,discoY+2.4,discoZ+Sin(l)*DISCO_CIRCLE,discoX,discoY+0.9,discoZ,1,0,(i=0 Or i=4)
	Next
	stopTime(6)=74

	; up towards the window of sky and through the surface, then backwards out to sea, the island in view
	TourKey 83,discoX+8.5,-0.6,discoZ-14,x+1,5,z+8,1,0,False
	TourKey 85.5,x+5,2.2,z-22,x-10,6,z+40,1,0,False
	TourKey 90,62,6.5,-165,25,8,-40,1.25,0,False
	; 7 the surface
	TourKey 95,60,6,-215,-5,12,10,1.5,0,True
	TourRest 99 : stopTime(7)=97
	tourEnd=99
	AimKeys
	tourOutAt=TourComesOut()
End Function

; every key's yaw and pitch, from where it is and what it looks at; each yaw is the one nearest to the yaw of the
; key before (350 after 340 is 350, not -10), so the camera never turns the long way round
Function AimKeys()
	Local k,eye=CreatePivot()
	For k=0 To keyCount-1
		PositionEntity eye,keyAt(k,0),keyAt(k,1),keyAt(k,2)
		PositionEntity tourLook,keyLook(k,0),keyLook(k,1),keyLook(k,2)
		PointEntity eye,tourLook
		keyPitch(k)=EntityPitch(eye)
		keyYaw(k)=EntityYaw(eye)
		If k>0
			While keyYaw(k)-keyYaw(k-1)>180 : keyYaw(k)=keyYaw(k)-360 : Wend
			While keyYaw(k)-keyYaw(k-1)<-180 : keyYaw(k)=keyYaw(k)+360 : Wend
		EndIf
	Next
	FreeEntity eye
	; the keys that share out a turn: evenly by time between the keys of their own before and after
	Local a,b
	For k=1 To keyCount-2
		If keyEven(k)
			a=k-1
			b=k+1
			While keyEven(b) : b=b+1 : Wend
			While keyYaw(b)-keyYaw(a)>180 : keyYaw(b)=keyYaw(b)-360 : Wend
			While keyYaw(b)-keyYaw(a)<-180 : keyYaw(b)=keyYaw(b)+360 : Wend
			keyYaw(k)=keyYaw(a)+(keyYaw(b)-keyYaw(a))*(keyTime(k)-keyTime(a))/(keyTime(b)-keyTime(a))
		EndIf
	Next
End Function

; the camera effects, attached in the order they work in; TourEffects sets them
Function MakeEffects(cam,still)
	fxRays=CreateGodRays() : GodRaysLight fxRays,sun : GodRaysLength fxRays,0.8
	fxGlow=CreateGlow()
	fxFocus=CreateDepthOfField() : DepthOfFieldFocus fxFocus,0.8 : DepthOfFieldRange fxFocus,0.5
	fxFilter=CreateColorFilter()
	fxWobble=CreateWobble()
	If still Then WobbleSpeed fxWobble,0
	fxSmooth=CreateEdgeSmoothing()
	AddCameraEffect cam,fxRays
	AddCameraEffect cam,fxGlow
	AddCameraEffect cam,fxFocus
	AddCameraEffect cam,fxFilter
	AddCameraEffect cam,fxWobble
	AddCameraEffect cam,fxSmooth
	blindQuad=CreateSprite(cam)
	PositionEntity blindQuad,0,0,0.2
	EntityFX blindQuad,1+8
	EntityOrder blindQuad,-1
	EntityCastShadows blindQuad,0
	HideEntity blindQuad
End Function

; a value of key k's: which = 0..2 where the camera is, 3 yaw, 4 pitch, 6 zoom, 7 depth of field
Function KeyValue#(k,which)
	If which<3 Then Return keyAt(k,which)
	If which=3 Then Return keyYaw(k)
	If which=4 Then Return keyPitch(k)
	If which=6 Then Return keyZoom(k)
	Return keyFocus(k)
End Function

; how fast a value changes at key k: 0 at a rest, else the slope from the key before to the key after
Function KeySlope#(k,which)
	If keyRest(k) Or k=0 Or k=keyCount-1 Then Return 0
	Return (KeyValue(k+1,which)-KeyValue(k-1,which))/(keyTime(k+1)-keyTime(k-1))
End Function

; a value at time t between keys k and k+1 (a cubic with the two keys' values and slopes)
Function Between#(k,which,t#)
	Local span#=keyTime(k+1)-keyTime(k)
	Local u#=(t-keyTime(k))/span
	Local a#=KeyValue(k,which), b#=KeyValue(k+1,which)
	Return (2*u*u*u-3*u*u+1)*a+(u*u*u-2*u*u+u)*span*KeySlope(k,which)+(-2*u*u*u+3*u*u)*b+(u*u*u-u*u)*span*KeySlope(k+1,which)
End Function

; the moment the tour's camera comes out past BLIND_INTO (story.bb) in the cave's mouth, to a hundredth of a second:
; where the story's time jumps over it (a picture of a later moment), the blinding starts from there
Function TourComesOut#()
	Local k=0,n,t#,into#,was#=INTO_HALL
	For n=2000 To 4000
		t=n/100.0
		While k<keyCount-2 And t>keyTime(k+1) : k=k+1 : Wend
		into=CaveInto(Between(k,0,t),Between(k,1,t),Between(k,2,t))
		If was>=BLIND_INTO And into<BLIND_INTO Then Return t
		was=into
	Next
	Return 0
End Function

Function TourAt(cam,t#)
	Local k=0
	t=Clamp(t,0,tourEnd)
	While k<keyCount-2 And t>keyTime(k+1) : k=k+1 : Wend
	PositionEntity cam,Between(k,0,t),Between(k,1,t),Between(k,2,t)
	RotateEntity cam,Between(k,4,t),Between(k,3,t),0
	SetIslandZoom cam,Between(k,6,t)
	tourFocus=Clamp(Between(k,7,t),0,1)
End Function

; every camera effect, from where the camera is (see the top of this file)
Function TourEffects(focus#)
	Local cave#=SmoothStep(0,6,islandInto)        ; 0 outside .. 1 from 6 rings into the passage
	Local hall#=SmoothStep(18,27,islandInto)      ; 0 in the passage .. 1 in the hall
	Local wet#=islandWet
	Local dry#=1-wet
	Local level#

	; god rays: outside, above the water
	level=0.5*(1-cave)*dry
	EffectEnable fxRays,level>0
	GodRaysStrength fxRays,level

	; glow: soft outside, strong in the passage (the day ahead blooms), warm in the hall; none under water. Coming
	; out of the cave's mouth the day blinds (blinding#, story.bb): the glow at its strongest and the picture white
	; for a moment, then both ease back
	EffectEnable fxGlow,dry>0 Or blinding>0
	GlowThreshold fxGlow,Lerp(Lerp(Lerp(0.85,0.6,cave),0.7,hall),0,blinding)
	GlowStrength fxGlow,Lerp(Lerp(Lerp(0.4,1.0,cave),0.9,hall)*dry,3,blinding)
	GlowRadius fxGlow,Lerp(Lerp(Lerp(10,20,cave),14,hall),32,blinding)
	If blinding>0
		ShowEntity blindQuad
		EntityAlpha blindQuad,blinding
	Else
		HideEntity blindQuad
	EndIf

	; depth of field: only where the tour asks for it
	EffectEnable fxFocus,focus>0
	DepthOfFieldRadius fxFocus,5*focus

	; colour: brighter in the passage, warm in the hall, blue-green under water
	EffectEnable fxFilter,(cave>0 Or wet>0)
	ColorFilterBrightness fxFilter,1+0.2*cave*(1-hall)+0.05*hall+0.05*wet
	ColorFilterContrast fxFilter,1+0.08*hall+0.05*wet
	ColorFilterTint fxFilter,Lerp(Lerp(255,255,hall),170,wet),Lerp(Lerp(255,242,hall),230,wet),Lerp(Lerp(255,225,hall),245,wet)

	; wobble: under water
	EffectEnable fxWobble,wet>0
	WobbleStrength fxWobble,0.006*wet

	; edge smoothing: always (switching it where anything is in view would show)
	EffectEnable fxSmooth,True
End Function
