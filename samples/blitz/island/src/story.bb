; The island's little story, and Bolt's 3D physics in it: a bat hangs upside down on the north wall of the cave's
; hall, drops off, flies across the pool straight into the rum bottle on the barrel and breaks it (glass shards and
; the cup beside it fly as physics bodies and come to rest on the barrel's top and the floor, the rum splashes and
; leaves a dark stain), then leads the camera down the passage, out of the mouth, down the brook and over the beach
; out to sea, knocking a coconut out of a palm on the way. At the cave's mouth the day blinds the camera for a
; moment (blinding#, which TourEffects turns into a white picture and a strong glow). Included by main.bb after
; world.bb, whose MakeIsland calls MakeStory and whose UpdateIsland calls UpdateStory.
;
;   MakeStory            makes the bat, the cup, the coconut and its palm, the hidden static bodies (the barrel's
;                        top, the floor round it, the sand under the palm) and sets gravity
;   UpdateStory t#       once a frame, after islandInto# is known; t is the story's time, storyTime# (below)
;   BatAt t#             where the bat is at story time t: batX#, batY#, batZ# (the tour's passage looks at it)
;   BreakBottle          the bottle breaks (UpdateStory calls it once, as the time passes BAT_HITS)
;
; Time: the story runs on storyTime#, which main.bb keeps. On the tour it is the tour's time; in free flight it runs
; on with the island's time (the bat flies on and does not wait); in the test modes it is the tour time being shown.
; If it goes back (a picture of an earlier moment), the story starts again from the beginning (ResetStory).
; Everything follows from that time alone: the bat's flight is a curve through keys in time (BAT_*), the rum's drops
; fly on their own curves, and physics is stepped in fixed steps of 1/60 s up to the time (StepStory), the bottle
; breaking at the step that reaches BAT_HITS. So the shards land in the same places at any frame rate on a fresh run
; (the tour and the tests start fresh; after a ResetStory one shard can differ by a few pixels). Physics is stepped
; only while something moves (from the break until SETTLE seconds later, and while the coconut falls); then the
; bodies are taken away and the pieces stay where they lie. No Rnd here: Jitter (world.bb) shapes and throws the shards.
;
; The bat is Quaternius's (CC0, media/bat): its sequence 3 (Flying) beats its wings, posed with SetAnimTime on the
; story's time; hanging on the wall it is that sequence's frame with the wings folded, turned upside down. The cup is
; Kenney's (CC0, media/cup).
;
; Timeline (story seconds; tour.bb's timeline says what the camera does meanwhile):
;    0 - 4.6   the bat hangs on the north wall of the hall, beside the rag of sail
;    4.6       BAT_FLIES: it drops off, turns over and flies across the pool towards the barrel
;    6.5       BAT_HITS: it strikes the bottle; shards, the cup and the rum fly; it goes on over the camera
;    6.5 - 11  the shards and the cup come to rest; the bat circles at the far end of the hall
;   11 - 27    it leads the camera into the passage and along it, a few rings ahead, and out of the mouth
;   30.3      the tour's camera comes out of the mouth (tourOutAt#, tour.bb): the blinding (BLIND_*)
;   27 - 46    on down the brook ahead of the camera, circling over the brook while the camera looks up at the sun
;   45.4       over the palm by the brook's mouth: the coconut falls (COCONUT_DROPS) and rolls down the sand
;   46 - 62    out over the shallows and away to sea, until it is gone (hidden from BAT_GONE)

Const BAT_FLIES#=4.6, BAT_HITS#=6.5
Const BAT_GONE#=62
Const BAT_SCALE#=0.12       ; the model is 4 high: 0.5 m, its wings 0.7 m across (a fruit bat)
Const BAT_KEYS=40
Const BAT_FOLDED#=12        ; the frame of sequence 3 with the wings folded (hanging)
Const BAT_BEAT#=1.6         ; how fast the wings beat: frames of sequence 3 a 60th of a second
Const SHARDS=20
Const SETTLE#=5             ; seconds after the break when the shards and the cup are left where they lie
Const COCONUT_DROPS#=45.4
Const COCONUT_ROLLS#=4      ; seconds it falls and rolls before it is left where it lies
Const BLIND_INTO#=0.5       ; the camera coming out past this CaveInto# starts the blinding
Const BLIND_RISE#=0.15, BLIND_HOLD#=0.25, BLIND_EASE#=1.0   ; seconds: to white, white, back to the picture

Global storyTime#           ; kept by main.bb (see the top of this file)
Global batX#, batY#, batZ#  ; set by BatAt
Global blinding#            ; set by UpdateStory: 0 .. 1, how white the picture is
Global bat, batAim          ; the bat's model; a pivot it is pointed at
Global storySteps           ; physics steps of 1/60 s taken since the story began
Global storyLast#=-1        ; the story time UpdateStory last saw
Global storyMoving          ; dynamic bodies in the world now
Global storyBroken, coconutFell
Global storyLastInto#, blindFrom#=-100
Global bottleE              ; the bottle (a pivot; its parts are bottleGlass)
Global stump, stain, cup, coconut, shardBrush, palm
Global cupX#, cupY#, cupZ#
Global coconutX#, coconutY#, coconutZ#
Dim batKeyT#(BAT_KEYS), batKeyX#(BAT_KEYS), batKeyY#(BAT_KEYS), batKeyZ#(BAT_KEYS)
Global batKeys
Dim shard(SHARDS-1)
Const DROPLETS=8
Dim droplet(DROPLETS-1)

; ---------------------------------------------------------------- the bat's flight

Function BatKey(t#,x#,y#,z#)
	batKeyT(batKeys)=t : batKeyX(batKeys)=x : batKeyY(batKeys)=y : batKeyZ(batKeys)=z
	batKeys=batKeys+1
End Function

; a key on the cave's axis at ring r, h above the floor
Function BatCaveKey(t#,r#,h#)
	CaveAxis r
	BatKey t,wallX,CAVE_FLOOR+h,wallZ
End Function

; a key over the brook's point i, h above its water
Function BatBrookKey(t#,i,h#)
	If i>brookCount-1 Then i=brookCount-1
	BatKey t,brookX(i),brookY(i)+h,brookZ(i)
End Function

; the keys of the bat's flight; the roost's place is the first
Function MakeBatKeys()
	Local i,x#,z#,dx#,dz#,l#
	batKeys=0
	; hanging on the north wall at ring 51.3, 4 m up, beside the rag of sail (home.bb), in the corner of stop 1's view
	CaveWall 51,30,0.93
	BatKey 0,wallX,wallY,wallZ
	BatKey BAT_FLIES,wallX,wallY,wallZ
	; it drops, turns over and swoops across the pool to the bottle, coming at the camera behind it
	BatKey BAT_FLIES+0.45,wallX+0.6,wallY-0.9,wallZ-1.0
	BatKey BAT_FLIES+1.2,Lerp(wallX,barrelX,0.55),CAVE_FLOOR+1.9,Lerp(wallZ,barrelZ,0.55)
	; the last metre across the camera's view from right to left (the camera looks along f, r is its right), through
	; the bottle, and out of the picture on the left
	Local fx#=-0.974, fz#=0.225, rx#=0.225, rz#=0.974
	x=barrelX+0.05 : z=barrelZ-0.05
	BatKey BAT_HITS-0.35,x+fx*1.2+rx*0.9,bottleY+0.5,z+fz*1.2+rz*0.9
	BatKey BAT_HITS,x,bottleY+0.25,z
	BatKey BAT_HITS+0.4,x-rx*1.3+fx*0.3,bottleY+0.6,z-rz*1.3+fz*0.3
	; round behind the camera to the east end of the hall
	BatKey BAT_HITS+1.6,barrelX+0.8,CAVE_FLOOR+2.6,barrelZ-2.4
	BatKey BAT_HITS+3.0,3.6,CAVE_FLOOR+3.2,19.8
	BatKey 11,1.6,CAVE_FLOOR+2.8,17.6
	BatKey 12.5,3.4,CAVE_FLOOR+2.4,18.2
	BatCaveKey 14.2,31,2.2
	; down the passage some five rings ahead of the camera (tour.bb's passage keys)
	BatCaveKey 16.5,27.5,2.1
	BatCaveKey 18,25,2.0
	BatCaveKey 20,19,2.0
	BatCaveKey 22.5,13,2.0
	BatCaveKey 24,9,2.0
	BatCaveKey 25,6,1.4
	BatCaveKey 26,2.5,1.5
	; out of the mouth, and down the brook ahead of the camera
	BatBrookKey 27.5,brookOutside+2,2.8
	BatBrookKey 29.5,brookOutside+6,3.0
	BatBrookKey 31.5,brookOutside+10,3.2
	BatBrookKey 34,brookOutside+16,3.4
	; circling over the brook a little below the forest stop while the camera looks up into the sun
	i=brookOutside+FOREST_STOP+6
	BatKey 36.5,brookX(i)+2,brookY(i)+4,brookZ(i)
	BatKey 38.5,brookX(i),brookY(i)+5,brookZ(i)+2
	BatKey 40.5,brookX(i)-2,brookY(i)+4,brookZ(i)
	BatKey 42.5,brookX(i),brookY(i)+4.5,brookZ(i)-2
	BatBrookKey 44,brookCount-12,3.5
	; past the palm by the brook's mouth (the coconut falls), then out over the shallows, away to sea
	BatKey COCONUT_DROPS,coconutX+0.3,coconutY+0.5,coconutZ+0.3
	x=brookX(brookCount-1) : z=brookZ(brookCount-1)
	BatKey 49,Lerp(x,boatX,0.45),3.5,Lerp(z,boatZ,0.45)
	BatKey 53,boatX,6,boatZ
	dx=boatX-x : dz=boatZ-z : l=Sqr(dx*dx+dz*dz)
	BatKey 57,boatX+dx/l*22,9,boatZ+dz/l*22
	BatKey BAT_GONE,boatX+dx/l*50,14,boatZ+dz/l*50
	BatKey BAT_GONE+10,boatX+dx/l*90,20,boatZ+dz/l*90
End Function

; a value of key k: 0 x, 1 y, 2 z
Function BatKeyValue#(k,which)
	If which=0 Then Return batKeyX(k)
	If which=1 Then Return batKeyY(k)
	Return batKeyZ(k)
End Function

; how fast it changes at key k: still at the first, the last, and at the roost before it flies
Function BatKeySlope#(k,which)
	If k=0 Or k=batKeys-1 Or batKeyT(k)<=BAT_FLIES Then Return 0
	Return (BatKeyValue(k+1,which)-BatKeyValue(k-1,which))/(batKeyT(k+1)-batKeyT(k-1))
End Function

; the bat's place at story time t, in batX, batY, batZ: a cubic through the keys (as the tour's camera moves)
Function BatAt(t#)
	Local k=0,which,span#,u#,a#,b#,v#
	t=Clamp(t,0,batKeyT(batKeys-1))
	While k<batKeys-2 And t>batKeyT(k+1) : k=k+1 : Wend
	span=batKeyT(k+1)-batKeyT(k)
	u=(t-batKeyT(k))/span
	For which=0 To 2
		a=BatKeyValue(k,which) : b=BatKeyValue(k+1,which)
		v=(2*u*u*u-3*u*u+1)*a+(u*u*u-2*u*u+u)*span*BatKeySlope(k,which)+(-2*u*u*u+3*u*u)*b+(u*u*u-u*u)*span*BatKeySlope(k+1,which)
		If which=0 Then batX=v
		If which=1 Then batY=v
		If which=2 Then batZ=v
	Next
End Function

; the bat at time t: where it is, which way it faces, its wings
Function PoseBat(t#)
	If t>=BAT_GONE Then HideEntity bat : Return
	ShowEntity bat
	If t<BAT_FLIES
		; hanging upside down, its back to the wall, facing into the hall
		BatAt 0
		PositionEntity bat,batX,batY,batZ
		CaveAxis 48
		PositionEntity batAim,wallX,batY,wallZ
		PointEntity bat,batAim
		RotateEntity bat,0,EntityYaw(bat),180
		SetAnimTime bat,BAT_FOLDED,3
		Return
	EndIf
	Local x#,y#,z#
	BatAt t+0.12
	x=batX : y=batY : z=batZ
	BatAt t
	PositionEntity bat,batX,batY,batZ
	PositionEntity batAim,x,y,z
	PointEntity bat,batAim
	; the model flies upright: leaned forward into its flight; turning over from hanging as it drops off
	Local turn#=SmoothStep(BAT_FLIES,BAT_FLIES+0.45,t)
	RotateEntity bat,EntityPitch(bat)*0.5+40*turn,EntityYaw(bat),180*(1-turn)
	SetAnimTime bat,((t-BAT_FLIES)*60*BAT_BEAT+BAT_FOLDED) Mod 75,3
End Function

; ---------------------------------------------------------------- making it

; the model's own colours are near black, which the torches cannot show: every mesh in it a dark brown-grey fur
; instead, a little cooler than the rock, lit as usual (it reads as a bat against the wall, the torchlight on its wings)
Function BatColour(e)
	Local k
	If EntityClass(e)="Mesh" Then Darken e,100,90,92 : EntityShininess e,0.25
	For k=1 To CountChildren(e) : BatColour GetChild(e,k) : Next
End Function

; a hidden static body: a box (or a cylinder) of the given half sizes, never drawn (alpha 0), for things to land on
Function HiddenGround(cylinder,x#,y#,z#,w#,h#,d#)
	Local e
	If cylinder Then e=CreateCylinder(16) Else e=CreateCube()
	ScaleEntity e,w,h,d
	PositionEntity e,x,y,z
	EntityAlpha e,0
	EntityCastShadows e,0
	EntityBody e,0
	EntityFriction e,0.8
	Return e
End Function

; the jagged foot of the bottle that stays on the barrel when it breaks: its outline up to 3 to 7 cm, open at the top
Function MakeStump()
	Local m=CreateMesh(bottleE), s=CreateSurface(m)
	Local k,a#,v,h#
	For k=0 To BOTTLE_SIDES
		a=k*360.0/BOTTLE_SIDES
		h=0.03+0.04*Jitter(k Mod BOTTLE_SIDES+77000)
		AddVertex s,Cos(a)*0.06,0,Sin(a)*0.06,Float(k)/BOTTLE_SIDES,0
		AddVertex s,Cos(a)*0.065,0.008,Sin(a)*0.065,Float(k)/BOTTLE_SIDES,0.02
		AddVertex s,Cos(a)*0.065,h,Sin(a)*0.065,Float(k)/BOTTLE_SIDES,h/0.478
	Next
	For k=0 To BOTTLE_SIDES-1
		v=k*3
		AddTriangle s,v,v+3,v+1 : AddTriangle s,v+1,v+3,v+4
		AddTriangle s,v+1,v+4,v+2 : AddTriangle s,v+2,v+4,v+5
	Next
	UpdateNormals m
	PaintEntity m,bottleBrush
	EntityFX m,1+16
	Return m
End Function

; a shard: a small flat triangle of glass (shardBrush), 3 mm thick (a body must have some size every way)
Function MakeShard(n)
	Local m=CreateMesh(), s=CreateSurface(m)
	Local k,a#,r#,side,v
	For side=0 To 1
		For k=0 To 2
			a=k*120+(Jitter(n*11+k+78000)-0.5)*70
			r=0.015+0.025*Jitter(n*11+k+78100)
			v=AddVertex(s,Cos(a)*r,(side-0.5)*0.003,Sin(a)*r,Cos(a)*0.5+0.5,Sin(a)*0.5+0.5)
		Next
	Next
	AddTriangle s,0,1,2 : AddTriangle s,3,5,4
	For k=0 To 2
		v=(k+1) Mod 3
		AddTriangle s,k,k+3,v : AddTriangle s,v,k+3,v+3
	Next
	UpdateNormals m
	PaintEntity m,shardBrush
	EntityCastShadows m,0
	Return m
End Function

; a flat round stain of rum on the barrel's top, darkest in its middle and ragged at its edge: a quad with a picture
; drawn here, multiplied into the wood (white outside the stain: no change there)
Function MakeStain()
	Local m=CreateMesh(bottleE), s=CreateSurface(m)
	Local tex=CreateTexture(64,64,1), x, y, d#, edge#, f#
	LockBuffer TextureBuffer(tex)
	For y=0 To 63
		For x=0 To 63
			d=Dist(x,y,31.5,31.5)/31.5
			edge=0.75+0.2*Sin(ATan2(y-31.5,x-31.5)*5)+0.08*Sin(ATan2(y-31.5,x-31.5)*11)
			f=Clamp((edge-d)/0.25,0,1)*0.92
			WritePixelFast x,y,$FF000000+(Int(255-f*200) Shl 16)+(Int(255-f*225) Shl 8)+Int(255-f*245),TextureBuffer(tex)
		Next
	Next
	UnlockBuffer TextureBuffer(tex)
	AddVertex s,-0.15,0,0.15,0,0 : AddVertex s,0.15,0,0.15,1,0
	AddVertex s,0.15,0,-0.15,1,1 : AddVertex s,-0.15,0,-0.15,0,1
	AddTriangle s,0,1,2 : AddTriangle s,0,2,3
	EntityTexture m,tex
	EntityFX m,1+16
	EntityBlend m,2
	EntityCastShadows m,0
	PositionEntity m,0.02,0.004,-0.01
	Return m
End Function

Function MakeStory()
	Local k
	WorldGravity 0,-9.8,0
	bottleE=GetParent(bottleGlass(0))

	; the static bodies the pieces land on: the barrel's top, the floor round it, the sand under the palm
	HiddenGround True,barrelX,CAVE_FLOOR+0.5175,barrelZ,0.43,0.5175,0.43
	HiddenGround False,barrelX,CAVE_FLOOR-0.25,barrelZ,2.2,0.25,2.2

	; the shards: pale green glass, half clear, that catches the torches' light (the bottle's own glass, which only
	; shows what is behind it, would be lost in pieces this small)
	shardBrush=CreateBrush(205,240,215)
	BrushAlpha shardBrush,0.65
	BrushShininess shardBrush,1
	BrushFX shardBrush,16
	stump=MakeStump()
	stain=MakeStain()
	For k=0 To DROPLETS-1
		droplet(k)=CreateSphere(5)
		ScaleEntity droplet(k),0.008,0.012,0.008
		EntityColor droplet(k),150,62,14
		EntityShininess droplet(k),1
		EntityCastShadows droplet(k),0
	Next

	; the cup, on the barrel at the bottle's left as the camera sees it at stop 2
	cup=HomeModel("cup/cup.glb",0.7)
	Darken cup,96,90,82
	ShowEntity cup
	cupX=barrelX-0.12 : cupY=bottleY : cupZ=barrelZ-0.25

	MakeCoconut

	bat=LoadAnimMesh("media/bat/bat.glb")
	If bat=0 Then RuntimeError "Missing model media/bat/bat.glb"
	ScaleEntity bat,BAT_SCALE,BAT_SCALE,BAT_SCALE
	BatColour bat
	batAim=CreatePivot()
	MakeBatKeys
	ResetStory
End Function

; a coconut in the crown of a palm on the sand west of the brook's mouth, in the camera's view as it comes down to
; the beach (45 - 47 s); the sand under it is a hidden static box laid along the ground's slope
Function MakeCoconut()
	Local k,x#,z#,lx#=25.5,lz#=-69.5,nx#,ny#,nz#,l#
	palm=CopyEntityInstance(islandPalm)
	ScaleEntity palm,1.25,1.25,1.25
	EntityCastShadows palm,0              ; (as the volcano's palms: far cheaper)
	RotateEntity palm,0,20,0              ; leaning east, towards the brook's mouth
	x=lx : z=lz
	For k=1 To 4        ; the foot moved until the crown is over the landing place
		PositionEntity palm,x,GroundY(x,z)-0.06,z
		TFormPoint 3.66,0,0.69,palm,0
		x=x+lx-TFormedX() : z=z+lz-TFormedZ()
	Next
	PositionEntity palm,x,GroundY(x,z)-0.06,z
	TFormPoint 3.4,4.45,0.69,palm,0
	coconutX=TFormedX() : coconutY=TFormedY() : coconutZ=TFormedZ()
	coconut=CreateSphere(10)
	ScaleEntity coconut,0.1,0.11,0.1
	EntityColor coconut,95,62,32
	EntityShininess coconut,0.2
	; the sand: a box 6 m across under the landing place, tilted as the ground there
	x=coconutX : z=coconutZ
	nx=GroundY(x-0.5,z)-GroundY(x+0.5,z) : nz=GroundY(x,z-0.5)-GroundY(x,z+0.5) : ny=1
	l=Sqr(nx*nx+ny*ny+nz*nz)
	Local sand=HiddenGround(False,x-nx/l*0.3,GroundY(x,z)-ny/l*0.3,z-nz/l*0.3,3,0.3,3)
	AlignToVector sand,nx,ny,nz,2
End Function

; the story from its beginning: the bottle whole, the cup on the barrel, the coconut in its palm, nothing moving
Function ResetStory()
	Local k
	For k=0 To SHARDS-1
		If shard(k) Then FreeEntity shard(k) : shard(k)=0
	Next
	For k=0 To 3 : ShowEntity bottleGlass(k) : Next
	HideEntity stump
	HideEntity stain
	For k=0 To DROPLETS-1 : HideEntity droplet(k) : Next
	FreeEntityBody cup
	PositionEntity cup,cupX,cupY,cupZ
	RotateEntity cup,0,-40,0
	FreeEntityBody coconut
	PositionEntity coconut,coconutX,coconutY,coconutZ
	RotateEntity coconut,0,0,0
	storySteps=0 : storyMoving=0
	storyBroken=False : coconutFell=False
	blindFrom=-100 : blinding=0
	storyLast=0 : storyLastInto=INTO_HALL       ; as at the story's start: the camera in the hall
End Function

; ---------------------------------------------------------------- the break

; The bat strikes the bottle: the glass, its glints, the rum and the cork go, the jagged foot stays; shards fly
; outwards and on along the bat's way, the cup is knocked over and off, and the rum splashes (UpdateStory moves the
; drops and lets the stain spread).
Function BreakBottle()
	Local k,a#,h#,r#,i,out#,x#,y#,z#
	For k=0 To 3 : HideEntity bottleGlass(k) : Next
	ShowEntity stump
	; which way the bat is going
	BatAt BAT_HITS+0.05
	x=batX : y=batY : z=batZ
	BatAt BAT_HITS-0.05
	Local dx#=(x-batX)/0.1, dz#=(z-batZ)/0.1, sp#=Sqr(dx*dx+dz*dz)
	dx=dx/sp : dz=dz/sp
	For k=0 To SHARDS-1
		shard(k)=MakeShard(k)
		a=Jitter(k+78500)*360
		h=0.07+0.38*Jitter(k+78600)
		i=1
		While i<BOTTLE_RINGS-2 And bottleH(i+1)<h : i=i+1 : Wend
		r=bottleR(i)
		PositionEntity shard(k),EntityX(bottleE)+Cos(a)*r,EntityY(bottleE)+h,EntityZ(bottleE)+Sin(a)*r
		RotateEntity shard(k),Jitter(k+78700)*360,Jitter(k+78800)*360,Jitter(k+78900)*360
		EntityBody shard(k),0.02
		EntityFriction shard(k),0.7
		EntityBounce shard(k),0.15
		out=0.2+0.5*Jitter(k+79100)
		EntityVelocity shard(k),Cos(a)*out+dx*0.45,0.3+0.8*Jitter(k+79200),Sin(a)*out+dz*0.45
		EntitySpin shard(k),(Jitter(k+79300)-0.5)*1400,(Jitter(k+79400)-0.5)*1400,(Jitter(k+79500)-0.5)*1400
	Next
	EntityBody cup,0.25,5
	EntityFriction cup,0.6
	EntityVelocity cup,dx*1.6,0.9,dz*1.6
	EntitySpin cup,300,120,-500
	storyMoving=SHARDS+1
	storyBroken=True
End Function

; the shards and the cup have come to rest: their bodies go, the pieces stay where they lie
Function SettleBottle()
	Local k
	For k=0 To SHARDS-1 : FreeEntityBody shard(k) : Next
	FreeEntityBody cup
	storyMoving=storyMoving-SHARDS-1
End Function

Function DropCoconut()
	EntityBody coconut,1.5,1
	EntityFriction coconut,0.9
	EntityBounce coconut,0.35
	EntityVelocity coconut,-0.3,0,0.2
	storyMoving=storyMoving+1
	coconutFell=True
End Function

; physics in steps of 1/60 s up to time t, with what happens at its moment (see the top of this file)
Function StepStory(t#)
	Local target=Floor(t*60+0.001), now#
	While storySteps<target
		storySteps=storySteps+1
		now=storySteps/60.0
		If (Not storyBroken) And now>=BAT_HITS Then BreakBottle
		If (Not coconutFell) And now>=COCONUT_DROPS Then DropCoconut
		If storyMoving>0 Then UpdateWorld 1
		If storyBroken And Abs(now-(BAT_HITS+SETTLE))<0.5/60 Then SettleBottle
		If coconutFell And Abs(now-(COCONUT_DROPS+COCONUT_ROLLS))<0.5/60 Then FreeEntityBody coconut : storyMoving=storyMoving-1
	Wend
End Function

; ---------------------------------------------------------------- every frame

; how long after the break rum drop k lands: on the barrel's top if it is still over it when it falls to that
; height, else on the floor
Function DropLands#(k)
	Local a#=k*45+Jitter(k+79600)*30, out#=0.4+0.8*Jitter(k+79700), vy#=0.6+0.9*Jitter(k+79800)
	Local y0#=EntityY(bottleE)+0.1, s#, x#, z#
	s=(vy+Sqr(vy*vy+19.6*(y0-bottleY)))/9.8
	x=EntityX(bottleE)+Cos(a)*out*s : z=EntityZ(bottleE)+Sin(a)*out*s
	If (x-barrelX)^2+(z-barrelZ)^2<0.43*0.43 Then Return s
	Return (vy+Sqr(vy*vy+19.6*(y0-CAVE_FLOOR)))/9.8
End Function

Function UpdateStory(t#)
	Local k,s#,a#,r#,x#,y#,z#,vy#,floorY#
	If t<storyLast-0.0001 Then ResetStory
	StepStory t
	PoseBat t

	; the rum: drops thrown from the bottle fly until they land on the barrel's top (or past it, on the floor) and
	; are gone from then on (DropLands); the stain spreads
	s=t-BAT_HITS
	For k=0 To DROPLETS-1
		If s>0 And s<DropLands(k)
			a=k*45+Jitter(k+79600)*30
			r=(0.4+0.8*Jitter(k+79700))*s
			vy=0.6+0.9*Jitter(k+79800)
			ShowEntity droplet(k)
			PositionEntity droplet(k),EntityX(bottleE)+Cos(a)*r,EntityY(bottleE)+0.1+vy*s-4.9*s*s,EntityZ(bottleE)+Sin(a)*r
		Else
			HideEntity droplet(k)
		EndIf
	Next
	If s>0
		ShowEntity stain
		a=SmoothStep(0,2.5,s)
		ScaleEntity stain,0.2+0.8*a,1,0.2+0.8*a
	EndIf

	; the blinding: when the camera comes out past BLIND_INTO, at the moment it crossed (between this frame and the
	; one before, by how far into the cave it was at each)
	If storyLastInto>=BLIND_INTO And islandInto<BLIND_INTO And t>storyLast
		blindFrom=storyLast+(t-storyLast)*(storyLastInto-BLIND_INTO)/(storyLastInto-islandInto)
		; a jump of the time over the tour's own moment (a picture of a later moment): from that moment
		If t-storyLast>0.15 And tourOutAt>=storyLast And tourOutAt<=t Then blindFrom=tourOutAt
	EndIf
	storyLastInto=islandInto
	s=t-blindFrom
	blinding=SmoothStep(0,BLIND_RISE,s)*(1-SmoothStep(BLIND_RISE+BLIND_HOLD,BLIND_RISE+BLIND_HOLD+BLIND_EASE,s))
	storyLast=t
End Function
