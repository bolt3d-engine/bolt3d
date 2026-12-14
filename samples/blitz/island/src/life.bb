; The island's animals: crabs on the sand, between the brook's stones and on the sea bed, lobsters on the beach,
; schools of fish round the disco by the dive, gulls circling over the beach and deer in a clearing by the brook.
; Included by main.bb after world.bb, whose MakeIsland calls MakeLife and whose UpdateIsland calls UpdateLife.
;
;   MakeLife             makes them all (after the beach and the brook's stones: it stands animals on them)
;   UpdateLife t#        once a frame, t the island's time: where every animal is and how it moves follows from t
;                        alone, never from the frame before, so the still clock stands them still and a test's clock
;                        sees the same picture at the same time
;   MakeCrab(parent)     one crab (the animated model of media/crab), under parent (0: none): a pivot at its feet that
;                        faces where the crab looks (+Z), the model under it. AnimateCrab crab,t#,walking# poses it
;                        at time t: walking 1 scuttles (the Walk sequence), 0 stands (Idle). The model's other
;                        sequences, for anyone who wants them: 0 Bite_Front, 1 Bite_InPlace, 2 Dance, 3 Death,
;                        4 HitRecieve, 6 Jump, 7 No, 9 Yes (60 frames a second; SetAnimTime GetChild(crab,1),...);
;                        DanceCrab crab,t# poses it in Dance (2)
;   DeerPlace()          where the deer's clearing is (deerX#, deerZ#): MakeForest keeps its extra bushes out of it
;
; The models: the crab, the deer and the stag are animated (Quaternius, CC0), posed with SetAnimTime on the island's
; time, never with Animate. The lobster (jeremy, CC-BY) and the gull (Poly by Google, CC-BY) are still models: the
; lobster's tail and the gull's wings are bent by moving their vertices, each animal with its own copy of the mesh.
; Animals far from the camera are hidden and not moved (Near, Shown).
; The fish are made here: a body of six points and a tail fin, all the fish of a school in one mesh whose vertices are
; put in place every frame (the school swims along a loop, each fish beside and behind the one before, its tail
; beating). No Rnd here: the numbers that place the animals come from Jitter (world.bb), so that the seaweed and the
; waves, which take theirs from Rnd, stay as they were.
;
; Where they are seen on the tour: the deer from the forest stop's views just before and after it looks up into the
; sun (36 - 38 and 41 - 44 s, tour.bb), the crabs crawling between the brook's stones before and after it, the beach's
; crabs, lobsters and gulls from 45 s to the shallows, the fish and the sea bed's crabs at the disco (6; the crabs
; dancing on its floor are disco.bb's, posed with DanceCrab).

Const SAND_CRABS=5          ; crabs scuttling about the beach
Const SEA_CRABS=4           ; on the sea bed by the dive
Const LOBSTERS=3            ; walking slowly near the beach's crabs
Const SCHOOLS=3, SCHOOL_FISH=16
Const FISH_VERTS=8          ; vertices of one fish (MakeSchool)
Const GULLS=5
Const DEER=3                ; the first walks to and fro, the others graze
Const CRAB_SCALE#=0.28      ; the model is 2.5 across its claws: 0.7 m, a big land crab that reads as one from afar
Const LOBSTER_SCALE#=0.032  ; the model is 16 long (antennae and all): 0.5 m
Const GULL_SCALE#=0.013     ; the model is 88 across its wings: 1.15 m
Const DEER_SCALE#=0.38      ; the deer is 4.4 long: 1.7 m; the stag a little more
Const DEER_WALK#=0.8        ; metres a second the deer's Walk sequence carries it at that scale (its feet stand still)
Const DEER_PATH#=5          ; how far the walking deer walks before it turns
Const LIFE_DEEP#=8          ; deeper into the cave than this (islandInto#) no animal is shown or moved

Dim sandCrab(SAND_CRABS-1) : Dim seaCrab(SEA_CRABS-1)
Const BROOK_CRABS=6         ; crawling between the brook's larger stones (BrookCrabRoute)
Const ROUTE=8               ; places on a brook crab's round
Dim brookCrab(BROOK_CRABS-1)
Dim routeX#(BROOK_CRABS-1,ROUTE-1), routeZ#(BROOK_CRABS-1,ROUTE-1)
Dim routeTop#(BROOK_CRABS-1,ROUTE-1)      ; the height of a stone's top there, or -1000: on the ground or the brook's bed
Dim routeRest#(BROOK_CRABS-1,ROUTE-1)     ; seconds it stays there
Dim routeLeg#(BROOK_CRABS-1,ROUTE-1)      ; seconds it takes from there to the next place
Dim routeTime#(BROOK_CRABS-1)             ; seconds for the whole round
Dim lobster(LOBSTERS-1) : Dim lobsterMesh(LOBSTERS-1)
Dim lobsterV#(2,1023,2)      ; the lobster model's own vertices: surface, vertex, x y z
Dim lobsterCount(2)         ; vertices in each of its three surfaces
Global lobsterTail#         ; where its tail begins (x: it faces -X), and its end
Global lobsterTailEnd#
Dim school(SCHOOLS-1)
Dim schoolC#(SCHOOLS-1,2)   ; the middle of each school's loop
Dim schoolR#(SCHOOLS-1,1)   ; its half widths along x and z
Dim schoolSpeed#(SCHOOLS-1) ; degrees of the loop a second (below 0: the other way round)
Dim fishV#(FISH_VERTS-1,2)  ; one fish, 1 long, its nose to +Z
Dim fishN#(FISH_VERTS-1,2)  ; and its normals
Dim gull(GULLS-1) : Dim gullMesh(GULLS-1)
Dim gullV#(1023,2)          ; the gull model's vertices
Global gullCount
Dim herd(DEER-1)
Global crabModel
Global deerX#, deerZ#       ; the middle of the deer's clearing (DeerPlace)
Global deerAX#, deerAZ#     ; across the forest stop's view there: the way the walking deer walks
Dim deerSpotX#(2), deerSpotZ#(2)          ; where the grazing deer (1, 2) stand
Dim homeX#(1) : Dim homeZ#(1)              ; the beach's crabs and lobsters wander round these: sand either side of
                                           ; the brook's mouth (BeachHomes)
Global wanderX#, wanderZ#, wanderHeading#, wanderWalking#   ; what Wander found

; ---------------------------------------------------------------- helpers

Function LifeModel(file$,animated)
	Local m
	If animated Then m=LoadAnimMesh("media/"+file) Else m=LoadMesh("media/"+file)
	If m=0 Then RuntimeError "Missing model media/"+file
	Return m
End Function

; the angle from a to b the short way round, in degrees
Function TurnBy#(a#,b#)
	Local d#=b-a
	While d>180 : d=d-360 : Wend
	While d<-180 : d=d+360 : Wend
	Return d
End Function

; the n-th place wanderer w goes to: round its home, no further than r, never twice in the same direction
Function WanderPoint(w,k,r#)
	Local a#=k*137.5+w*53+Jitter(w*31+k+7000)*40
	Local d#=r*(0.35+0.65*Jitter(w*17+k+7500))
	wanderX=Cos(a)*d : wanderZ=Sin(a)*d
End Function

; Where wanderer w is at time t: it goes from place to place round (hx,hz), within r, at speed, first turning on
; the spot for `turn` seconds, then walking straight, then resting until the leg (seconds) is over. Leaves wanderX,
; wanderZ, wanderHeading (the way it walks, as ATan2(dz,dx)) and wanderWalking (1 while turning or walking, else 0).
; Only t decides it: leg must be at least turn + 2r/speed.
Function Wander(w,t#,hx#,hz#,r#,speed#,turn#,leg#)
	Local tt#=t+Jitter(w+7900)*leg
	Local k=Floor(tt/leg)
	Local s#=tt-k*leg
	Local x0#,z0#,x1#,z1#,xp#,zp#,earlier#,heading#,walk#,f#
	WanderPoint w,k-1,r : xp=wanderX : zp=wanderZ
	WanderPoint w,k,r : x0=wanderX : z0=wanderZ
	WanderPoint w,k+1,r : x1=wanderX : z1=wanderZ
	earlier=ATan2(z0-zp,x0-xp)
	heading=ATan2(z1-z0,x1-x0)
	walk=Sqr((x1-x0)^2+(z1-z0)^2)/speed
	If s<turn
		wanderX=x0 : wanderZ=z0
		wanderHeading=earlier+TurnBy(earlier,heading)*Smooth(0,turn,s)
		wanderWalking=1
	ElseIf s<turn+walk
		f=(s-turn)/walk
		wanderX=Mix(x0,x1,f) : wanderZ=Mix(z0,z1,f)
		wanderHeading=heading
		wanderWalking=1
	Else
		wanderX=x1 : wanderZ=z1
		wanderHeading=heading
		wanderWalking=0
	EndIf
	wanderX=wanderX+hx : wanderZ=wanderZ+hz
End Function

; stands e on the ground at (x,z), facing yaw, tilted to the slope over its length (front to back)
Function OnGround(e,x#,z#,yaw#,length#)
	Local fx#=-Sin(yaw)*length/2, fz#=Cos(yaw)*length/2
	Local front#=GroundY(x+fx,z+fz), back#=GroundY(x-fx,z-fz)
	PositionEntity e,x,(front+back)/2,z
	RotateEntity e,ATan2(back-front,length),yaw,0
End Function

; ---------------------------------------------------------------- crabs

Function MakeCrab(parent)
	Local p=CreatePivot(parent)
	If crabModel=0
		crabModel=LifeModel("crab/crab.glb",True)
		HideEntity crabModel
	EndIf
	Local m=CopyEntity(crabModel,p)
	ShowEntity m
	ScaleEntity m,CRAB_SCALE,CRAB_SCALE,CRAB_SCALE
	Return p
End Function

; the crab's pose at time t: scuttling (walking 1) or standing (0)
Function AnimateCrab(crab,t#,walking#)
	Local m=GetChild(crab,1)
	If walking>0.5
		SetAnimTime m,t*60*1.6,8         ; Walk, a little quicker than the model's own: a scuttle
	Else
		SetAnimTime m,t*60,5             ; Idle
	EndIf
End Function

; the crab dancing (the model's Dance sequence) at time t
Function DanceCrab(crab,t#)
	SetAnimTime GetChild(crab,1),t*60,2
End Function

; The round of brook crab k: it sits on one of the larger stones by the brook (stoneX/Y/Z, world.bb), climbs down
; beside it, crawls into the brook and waits in the water, crawls out to the next stone along, climbs up and sits
; there, and comes back the same way by another spot in the water. Where the next stone is far (or there is none),
; it comes back to its own.
Function BrookCrabRoute(k)
	Local a=0, b, n, i, best, d#, far#, mx#, mz#, j
	If stoneCount=0 Then Return
	a=((k*2+1)*stoneCount)/(BROOK_CRABS*2)        ; spread evenly down the brook (the stones are listed from the cave)
	b=a+1
	If b>stoneCount-1 Then b=a
	If (stoneX(b)-stoneX(a))^2+(stoneZ(b)-stoneZ(a))^2>64 Then b=a
	For n=0 To 1                                   ; the brook's point nearest the middle of the way: the water
		mx=(stoneX(a)+stoneX(b))/2 : mz=(stoneZ(a)+stoneZ(b))/2
		far=1000000 : best=brookOutside
		For i=brookOutside To brookCount-1
			d=(brookX(i)-mx)^2+(brookZ(i)-mz)^2
			If d<far Then far=d : best=i
		Next
		j=n*4+2
		routeX(k,j)=brookX(best)+(Jitter(k*20+n+8600)-0.5)*0.8 : routeZ(k,j)=brookZ(best)+(Jitter(k*20+n+8700)-0.5)*0.8
		routeTop(k,j)=-1000 : routeRest(k,j)=1.5+Jitter(k*20+n+8800)*2
	Next
	; the stones' tops (0 and 4) and the ground beside each, 0.8 m from the stone's middle towards the water
	RoutePlace k,0,a,-1 : RoutePlace k,1,a,2
	RoutePlace k,3,b,2 : RoutePlace k,4,b,-1
	RoutePlace k,5,b,6 : RoutePlace k,7,a,6
	routeTime(k)=0
	For j=0 To ROUTE-1
		n=(j+1) Mod ROUTE
		d=Sqr((routeX(k,n)-routeX(k,j))^2+(routeZ(k,n)-routeZ(k,j))^2)
		routeLeg(k,j)=d/0.55
		If routeLeg(k,j)<0.9 Then routeLeg(k,j)=0.9  ; climbing up or down a stone takes a moment
		routeTime(k)=routeTime(k)+routeRest(k,j)+routeLeg(k,j)
	Next
End Function

; place j of crab k's round at stone s: its top (towards -1), or the ground beside it towards place `towards`
Function RoutePlace(k,j,s,towards)
	Local dx#, dz#, l#
	If towards<0
		routeX(k,j)=stoneX(s) : routeZ(k,j)=stoneZ(s) : routeTop(k,j)=stoneY(s)
		routeRest(k,j)=4+Jitter(k*20+j+8900)*5
	Else
		dx=routeX(k,towards)-stoneX(s) : dz=routeZ(k,towards)-stoneZ(s)
		l=Sqr(dx*dx+dz*dz)
		If l<0.01 Then dx=1 : dz=0 : l=1
		routeX(k,j)=stoneX(s)+dx/l*0.8 : routeZ(k,j)=stoneZ(s)+dz/l*0.8 : routeTop(k,j)=-1000
		routeRest(k,j)=0
	EndIf
End Function

; the height of place j of crab k's round
Function RouteY#(k,j)
	If routeTop(k,j)>-999 Then Return routeTop(k,j)
	Return GroundY(routeX(k,j),routeZ(k,j))
End Function

; brook crab k at time t: where it is on its round, facing sideways along its way, walking or resting
Function CrawlBrookCrab(k,t#)
	Local s#=(t+k*7.3) Mod routeTime(k), j, n, f#, x#, y#, z#, heading#, p
	For j=0 To ROUTE-1
		n=(j+1) Mod ROUTE
		If s<routeRest(k,j) Then Exit
		s=s-routeRest(k,j)
		If s<routeLeg(k,j) Then Exit
		s=s-routeLeg(k,j)
	Next
	If j>ROUTE-1 Then j=ROUTE-1 : n=0 : s=0
	p=(j+ROUTE-1) Mod ROUTE                       ; the place before: the way it came, while it rests
	If s<routeRest(k,j)
		x=routeX(k,j) : z=routeZ(k,j) : y=RouteY(k,j)
		heading=ATan2(routeZ(k,j)-routeZ(k,p),routeX(k,j)-routeX(k,p))
		PositionEntity brookCrab(k),x,y,z
		RotateEntity brookCrab(k),0,heading,0
		AnimateCrab brookCrab(k),t+k*0.61,0
	Else
		f=(s-routeRest(k,j))/routeLeg(k,j)
		x=Mix(routeX(k,j),routeX(k,n),f) : z=Mix(routeZ(k,j),routeZ(k,n),f)
		If routeTop(k,j)>-999 Or routeTop(k,n)>-999
			y=Mix(RouteY(k,j),RouteY(k,n),Smooth(0,1,f))    ; climbing up or down a stone
		Else
			y=GroundY(x,z)
		EndIf
		heading=ATan2(routeZ(k,n)-routeZ(k,j),routeX(k,n)-routeX(k,j))
		PositionEntity brookCrab(k),x,y,z
		RotateEntity brookCrab(k),0,heading,0
		AnimateCrab brookCrab(k),t+k*0.61,1
	EndIf
End Function

; ---------------------------------------------------------------- lobsters

Function MakeLobsters()
	Local model=LifeModel("lobster/lobster.glb",False)
	Local k,s,v,surf
	lobsterTail=1000 : lobsterTailEnd=-1000
	For s=0 To 2
		surf=GetSurface(model,s+1)
		lobsterCount(s)=CountVertices(surf)
		If lobsterCount(s)>1024 Then RuntimeError "The lobster has more vertices than this file expects"
		For v=0 To lobsterCount(s)-1
			lobsterV(s,v,0)=VertexX(surf,v) : lobsterV(s,v,1)=VertexY(surf,v) : lobsterV(s,v,2)=VertexZ(surf,v)
			If VertexX(surf,v)>lobsterTailEnd Then lobsterTailEnd=VertexX(surf,v)
		Next
	Next
	lobsterTail=lobsterTailEnd-7       ; the tail: the last 7 of its 16 units
	; a live lobster's darker shell (surface 2) and underside (3), not the cooked red and pink the model has
	Local shell=CreateBrush(150,62,40)
	BrushShininess shell,0.35
	PaintSurface GetSurface(model,2),shell
	BrushColor shell,185,120,96
	PaintSurface GetSurface(model,3),shell
	FreeBrush shell
	For k=0 To LOBSTERS-1
		lobster(k)=CreatePivot()
		If k=0 Then lobsterMesh(k)=model Else lobsterMesh(k)=CopyMesh(model)
		EntityParent lobsterMesh(k),lobster(k),False
		ScaleEntity lobsterMesh(k),LOBSTER_SCALE,LOBSTER_SCALE,LOBSTER_SCALE
		RotateEntity lobsterMesh(k),0,-90,0          ; its head (-X) to the pivot's +Z
	Next
End Function

; the tail of lobster k curled by angle degrees (down, under the body, for more than 0), the more the further back
Function BendLobster(k,angle#)
	Local s,v,surf,x#,y#,f#,a#
	For s=0 To 2
		surf=GetSurface(lobsterMesh(k),s+1)
		For v=0 To lobsterCount(s)-1
			x=lobsterV(s,v,0) : y=lobsterV(s,v,1)
			If x>lobsterTail
				f=(x-lobsterTail)/(lobsterTailEnd-lobsterTail)
				a=-angle*f
				x=x-lobsterTail : y=y-2
				VertexCoords surf,v,lobsterTail+x*Cos(a)-y*Sin(a),2+x*Sin(a)+y*Cos(a),lobsterV(s,v,2)
			EndIf
		Next
	Next
End Function

; ---------------------------------------------------------------- fish

Function MakeFishShape()
	Local k
	Restore FishShape
	For k=0 To FISH_VERTS-1
		Read fishV(k,0),fishV(k,1),fishV(k,2),fishN(k,0),fishN(k,1),fishN(k,2)
	Next
End Function

; one school: a mesh of SCHOOL_FISH fish, coloured back (r0,g0,b0), sides and belly
Function MakeSchool(s,r0,g0,b0,r1,g1,b1,r2,g2,b2)
	Local m=CreateMesh()
	Local surf=CreateSurface(m)
	Local j,k,v,r,g,b
	For j=0 To SCHOOL_FISH-1
		For k=0 To FISH_VERTS-1
			v=AddVertex(surf,0,0,0)
			r=r1 : g=g1 : b=b1
			If k=1 Or k>=6 Then r=r0 : g=g0 : b=b0
			If k=3 Then r=r2 : g=g2 : b=b2
			VertexColor surf,v,r,g,b
		Next
		v=j*FISH_VERTS
		; the nose to the ring round the body, the ring to the tail's root, and the fin
		AddTriangle surf,v,v+1,v+2 : AddTriangle surf,v,v+2,v+3 : AddTriangle surf,v,v+3,v+4 : AddTriangle surf,v,v+4,v+1
		AddTriangle surf,v+5,v+2,v+1 : AddTriangle surf,v+5,v+3,v+2 : AddTriangle surf,v+5,v+4,v+3 : AddTriangle surf,v+5,v+1,v+4
		AddTriangle surf,v+5,v+6,v+7
	Next
	EntityFX m,2+16
	EntityShininess m,0.5
	EntityCastShadows m,0
	school(s)=m
End Function

; puts the fish of school s where they are at time t
Function SwimSchool(s,t#)
	Local surf=GetSurface(school(s),1)
	Local j,k,v,a#,d#,x#,y#,z#,fx#,fz#,l#,size#,side#,up#,beat#,lx#,lz#,ground#
	d=2
	If schoolSpeed(s)<0 Then d=-2
	For j=0 To SCHOOL_FISH-1
		a=t*schoolSpeed(s)+s*120-j*4*Sgn(schoolSpeed(s))      ; each fish a little behind the one before
		x=schoolC(s,0)+Cos(a)*schoolR(s,0) : z=schoolC(s,2)+Sin(a)*schoolR(s,1)
		fx=Cos(a+d)*schoolR(s,0)+schoolC(s,0)-x : fz=Sin(a+d)*schoolR(s,1)+schoolC(s,2)-z
		l=Sqr(fx*fx+fz*fz) : fx=fx/l : fz=fz/l
		side=(Jitter(s*40+j+8000)-0.5)*1.4+0.12*Sin(t*40+j*77)
		up=(Jitter(s*40+j+8100)-0.5)*0.9+0.08*Sin(t*55+j*31)
		x=x+fz*side : z=z-fx*side
		y=schoolC(s,1)+up+0.3*Sin(a*2)
		ground=GroundY(x,z)+0.35
		If y<ground Then y=ground
		If y>-0.5 Then y=-0.5
		size=0.3*(0.85+Jitter(s*40+j+8200)*0.3)
		beat=t*900+Jitter(s*40+j+8300)*360                      ; the tail: two and a half beats a second
		For k=0 To FISH_VERTS-1
			lx=fishV(k,0) : lz=fishV(k,2)
			If lz<0.12 Then lx=lx+Sin(beat-lz*200)*0.11*((0.12-lz)/0.64)^2
			v=j*FISH_VERTS+k
			; local x is to the right (fz,-fx), y up, z forward (fx,fz)
			VertexCoords surf,v,x+(fz*lx+fx*lz)*size,y+fishV(k,1)*size,z+(-fx*lx+fz*lz)*size
			VertexNormal surf,v,fz*fishN(k,0)+fx*fishN(k,2),fishN(k,1),-fx*fishN(k,0)+fz*fishN(k,2)
		Next
	Next
End Function

; ---------------------------------------------------------------- gulls

Function MakeGulls()
	Local model=LifeModel("seagull/seagull.glb",False)
	Local surf=GetSurface(model,1), v, k
	gullCount=CountVertices(surf)
	If gullCount>1024 Then RuntimeError "The gull has more vertices than this file expects"
	For v=0 To gullCount-1
		gullV(v,0)=VertexX(surf,v) : gullV(v,1)=VertexY(surf,v) : gullV(v,2)=VertexZ(surf,v)
	Next
	For k=0 To GULLS-1
		gull(k)=CreatePivot()
		If k=0 Then gullMesh(k)=model Else gullMesh(k)=CopyMesh(model)
		EntityParent gullMesh(k),gull(k),False
		ScaleEntity gullMesh(k),GULL_SCALE,GULL_SCALE,GULL_SCALE
		RotateEntity gullMesh(k),0,-90,0              ; its beak (-X) to the pivot's +Z
	Next
End Function

; the wings of gull k turned about its shoulders by angle degrees (down for less than 0). The wings reach out along
; the model's z; the shoulders are 8 units out from the middle, 14 up.
Function FlapGull(k,angle#)
	Local surf=GetSurface(gullMesh(k),1)
	Local v,z#,y#,d#,a#,side#
	For v=0 To gullCount-1
		z=gullV(v,2)
		If Abs(z)>8
			side=Sgn(z) : d=Abs(z)-8 : y=gullV(v,1)-14
			a=angle*Smooth(8,20,Abs(z))                        ; the root of the wing bends less
			VertexCoords surf,v,gullV(v,0),14+y*Cos(a)+d*Sin(a),side*(8+d*Cos(a)-y*Sin(a))
		EndIf
	Next
End Function

; ---------------------------------------------------------------- deer

; the deer's clearing: the meadow on the brook's west bank that the forest stop looks across before it looks up into
; the sun and after (tour.bb), 15 m ahead of it and 6 m to the right; the walking deer walks across that view
Function DeerPlace()
	Local i=brookOutside+FOREST_STOP
	Local cx#=brookX(i)+0.8, cz#=brookZ(i)
	Local fx#=Sin(SUN_YAW+FOREST_ASIDE), fz#=-Cos(SUN_YAW+FOREST_ASIDE)      ; the way it looks, level
	deerX=cx+fx*9+fz*3.5 : deerZ=cz+fz*9-fx*3.5
	deerAX=fz : deerAZ=-fx
	; the doe a little to the left of the middle and nearer, the stag well to the right and further off
	deerSpotX(1)=deerX-deerAX*0.6-fx*1.8 : deerSpotZ(1)=deerZ-deerAZ*0.6-fz*1.8
	deerSpotX(2)=deerX+deerAX*5+fx*1.8 : deerSpotZ(2)=deerZ+deerAZ*5+fz*1.8
End Function

; whether (x,z) is within `margin` of the walking deer's path or of where the others graze
Function InClearing(x#,z#,margin#)
	Local k, along#=(x-deerX)*deerAX+(z-deerZ)*deerAZ
	Local across#=Abs((x-deerX)*deerAZ-(z-deerZ)*deerAX)
	If Abs(along)<DEER_PATH/2+1 And across<margin Then Return True
	For k=1 To 2
		If (x-deerSpotX(k))^2+(z-deerSpotZ(k))^2<(margin+0.8)^2 Then Return True
	Next
	Return False
End Function

; deer k's pose: sequence seq at time t (seconds into it)
Function PoseDeer(k,seq,t#)
	SetAnimTime GetChild(herd(k),1),t*60,seq
End Function

Function MakeDeer()
	Local k,m
	DeerPlace
	For k=0 To plantCount-1                   ; a clearing: no plant in the deer's way
		If InClearing(plantX(k),plantZ(k),1.0) Then HideEntity plantE(k)
	Next
	Local doe=LifeModel("deer/deer.glb",True)
	Local stag=LifeModel("stag/stag.glb",True)
	For k=0 To DEER-1
		herd(k)=CreatePivot()
		m=doe
		If k=1 Then m=CopyEntity(doe)
		If k=2 Then m=stag
		EntityParent m,herd(k),False
		ScaleEntity m,DEER_SCALE,DEER_SCALE,DEER_SCALE
	Next
End Function

; The walking deer (0): grazes at one end of its path, looks up, turns round, walks to the other end, and the same
; back: each half 6 s eating (the Eating sequence lowers the head and raises it again), 3 s standing (Idle), 2 s
; turning on the spot and the walk. The grazing deer (1, 2): eating and standing by turns.
Function UpdateDeer(t#)
	Local walk#=DEER_PATH/DEER_WALK
	Local half#=6+3+2+walk
	Local tt#=t+9, k, s#, from#, x#, z#, yaw#, along#, phase#
	Local leg=Floor(tt/half)
	s=tt-leg*half
	from=1-2*(leg Mod 2)                      ; which end it starts this half at: +1 or -1
	yaw=ATan2(-deerAX*from,deerAZ*from)       ; facing back along the path to the end it came from...
	along=from*DEER_PATH/2
	If s<6
		PoseDeer 0,3,s
	ElseIf s<9
		PoseDeer 0,6,s-6
	ElseIf s<11
		PoseDeer 0,12,s-9
		yaw=yaw+180*Smooth(9,11,s)            ; ...turning round to face the other
	Else
		PoseDeer 0,12,s-9
		yaw=yaw+180
		along=from*DEER_PATH/2-from*DEER_PATH*(s-11)/walk
	EndIf
	x=deerX+deerAX*along : z=deerZ+deerAZ*along
	OnGround herd(0),x,z,yaw,1.5
	; the grazing two either side of its path, the doe nearer the camera, the stag further off; each facing its own way
	For k=1 To 2
		phase=(t+k*4.5) Mod 10
		If phase<6 Then PoseDeer k,3,phase Else PoseDeer k,6,phase-6
		OnGround herd(k),deerSpotX(k),deerSpotZ(k),ATan2(-deerAX,deerAZ)+60+k*150,1.5
	Next
End Function

; the two places on the beach the crabs and lobsters keep to: sand either side of where the brook runs into the sea,
; which the camera looks down on as it follows the brook out (45 - 51 s, tour.bb). From the brook's point where the
; ground falls below 1 m, out across it to each side until the ground is sand 0.4 to 1.1 m above the sea, and 1.5 m on.
Function BeachHomes()
	Local i,side,mouth=brookCount-2,dx#,dz#,l#,along#,x#,z#
	For i=brookOutside To brookCount-2
		If GroundY(brookX(i),brookZ(i))<1.0 Then mouth=i : Exit
	Next
	dx=brookX(mouth+1)-brookX(mouth) : dz=brookZ(mouth+1)-brookZ(mouth)
	l=Sqr(dx*dx+dz*dz) : dx=dx/l : dz=dz/l
	For side=0 To 1
		For along=2 To 20 Step 0.25
			x=brookX(mouth)+dx*2+dz*along*(1-2*side) : z=brookZ(mouth)+dz*2-dx*along*(1-2*side)
			If GroundY(x,z)>0.4 And GroundY(x,z)<1.1 Then Exit
		Next
		homeX(side)=x+dz*1.5*(1-2*side) : homeZ(side)=z-dx*1.5*(1-2*side)
	Next
End Function

; ---------------------------------------------------------------- all of it

Function MakeLife()
	Local k
	MakeFishShape
	BeachHomes
	For k=0 To SAND_CRABS-1
		sandCrab(k)=MakeCrab(0)
	Next
	For k=0 To BROOK_CRABS-1
		brookCrab(k)=MakeCrab(0)
		BrookCrabRoute k
	Next
	For k=0 To SEA_CRABS-1
		seaCrab(k)=MakeCrab(0)
	Next
	MakeLobsters
	; the schools: two circling the disco on the sea bed (disco.bb), the other way round from each other, one round
	; the wreck
	MakeSchool 0,58,84,128, 176,190,204, 226,232,238
	MakeSchool 1,190,150,30, 226,200,80, 238,230,196
	MakeSchool 2,220,110,36, 248,168,76, 255,232,196
	schoolC(0,0)=discoX : schoolC(0,2)=discoZ : schoolC(0,1)=discoY+2.4
	schoolR(0,0)=4.6 : schoolR(0,1)=4.2 : schoolSpeed(0)=22
	schoolC(1,0)=discoX : schoolC(1,2)=discoZ : schoolC(1,1)=discoY+1.0
	schoolR(1,0)=5.6 : schoolR(1,1)=5.2 : schoolSpeed(1)=-18
	schoolC(2,0)=boatX-1.5 : schoolC(2,2)=boatZ+1.8 : schoolC(2,1)=-0.9
	schoolR(2,0)=2.2 : schoolR(2,1)=1.6 : schoolSpeed(2)=20
	MakeGulls
	MakeDeer
End Function

; whether (x,z) is within d metres of the camera (across the ground) and could be in its view: not deep in the
; cave, and closer than 8 m or less than 75 degrees to the side of where it looks (a wide margin round the picture)
Function Near(x#,z#,d#)
	If islandInto>LIFE_DEEP Then Return False
	Local dx#=x-islandCamX, dz#=z-islandCamZ
	Local far#=dx*dx+dz*dz, look#=Sqr(islandCamDX*islandCamDX+islandCamDZ*islandCamDZ)
	If far>d*d Then Return False
	If far<64 Or look<0.01 Then Return True
	Return dx*islandCamDX+dz*islandCamDZ>Cos(75)*Sqr(far)*look
End Function

; shows or hides e: animals far from the camera are hidden and not moved (they cost drawing, shadows and skinning
; even where they are a pixel); where they are follows from t alone, so they are right again the moment they show
Function Shown(e,show)
	If show Then ShowEntity e Else HideEntity e
	Return show
End Function

Function UpdateLife(t#)
	Local side,k,x#,z#,a#,r#,h#,flap#,beach,dive
	beach=Near((homeX(0)+homeX(1))/2,(homeZ(0)+homeZ(1))/2,40)
	dive=Near(diveX,diveZ,40)

	; ---- the beach's crabs: dashes sideways from place to place, a still moment between
	For k=0 To SAND_CRABS-1
		If Shown(sandCrab(k),beach)
			side=k/3                                      ; three on one side of the brook, two on the other
			Wander k,t,homeX(side),homeZ(side),2.2-side*0.6,0.9,0.4,7
			OnGround sandCrab(k),wanderX,wanderZ,wanderHeading,0.6    ; heading: the crab's side (its +X) leads
			AnimateCrab sandCrab(k),t+k*0.37,wanderWalking
		EndIf
	Next
	; ---- along the brook: from stone to stone, through the water
	For k=0 To BROOK_CRABS-1
		If Shown(brookCrab(k),Near(routeX(k,0),routeZ(k,0),45) And stoneCount>0) Then CrawlBrookCrab k,t
	Next
	; ---- on the sea bed: slower, beside the disco, between it and the tour's camera
	For k=0 To SEA_CRABS-1
		If Shown(seaCrab(k),dive)
			Wander k+20,t,discoX+3.5,discoZ-5.5,1.8,0.5,0.6,13      ; off the disco's floor, towards the tour's camera
			OnGround seaCrab(k),wanderX,wanderZ,wanderHeading,0.6
			AnimateCrab seaCrab(k),t+k*0.53,wanderWalking
		EndIf
	Next

	; ---- lobsters: slow, forwards, the tail flexing as they go
	For k=0 To LOBSTERS-1
		If Shown(lobster(k),beach)
			Wander k+40,t,homeX(0)+Cos(k*120)*1.6,homeZ(0)+Sin(k*120)*1.6,0.9,0.14,1.5,16    ; each round its own place
			OnGround lobster(k),wanderX,wanderZ,wanderHeading-90,0.4
			BendLobster k,6+8*Sin(t*70+k*120)*(0.4+0.6*wanderWalking)
		EndIf
	Next

	; ---- the fish: two schools round the disco, one round the wreck
	If Shown(school(0),dive) Then SwimSchool 0,t
	If Shown(school(1),dive) Then SwimSchool 1,t
	If Shown(school(2),Near(boatX,boatZ,45)) Then SwimSchool 2,t

	; ---- gulls: wide circles over the beach, banking into the turn; a few beats of the wings, then a glide. Seen
	; from all over the island: shown whenever the camera is outside
	For k=0 To GULLS-1
		If Shown(gull(k),islandInto<=LIFE_DEEP)
			r=7+k*1.6
			a=t*(360/(r*2*Pi/6))*(1-2*(k Mod 2))+k*77    ; 6 metres a second, every other one the other way
			x=(homeX(0)+homeX(1))/2+Cos(a)*r+(k-2)*1.5 : z=(homeZ(0)+homeZ(1))/2+Sin(a)*r-(k Mod 3)*2
			h=9+k*1.4+0.8*Sin(t*25+k*60)
			PositionEntity gull(k),x,h,z
			If k Mod 2 Then RotateEntity gull(k),0,a+180,-24 Else RotateEntity gull(k),0,a,24    ; along the circle, the inner wing down
			flap=Smooth(0.55,0.75,Abs(Sin(t*22+k*71)))      ; beating its wings or gliding
			FlapGull k,Mix(-24,30*Sin(t*1080+k*45)-20,flap) ; the model's wings are raised: level at -28
		EndIf
	Next

	; ---- the deer
	If Near(deerX,deerZ,90)
		For k=0 To DEER-1 : ShowEntity herd(k) : Next
		UpdateDeer t
	Else
		For k=0 To DEER-1 : HideEntity herd(k) : Next
	EndIf
End Function

; one fish, 1 long (the school scales it), nose to +Z: x y z of each vertex and its normal. 0 the nose, 1 - 4 the
; ring round the body (top, right, belly, left), 5 the tail's root, 6 and 7 the fin's tips
.FishShape
Data 0,0,0.5, 0,0,1
Data 0,0.15,0.12, 0,1,0
Data 0.07,0,0.12, 1,0,0
Data 0,-0.12,0.12, 0,-1,0
Data -0.07,0,0.12, -1,0,0
Data 0,0,-0.3, 0,0,-1
Data 0,0.17,-0.52, 1,0,0
Data 0,-0.17,-0.52, 1,0,0
