; The abandoned pirate home in the cave's hall: a bed against the south wall with a torn sail nailed up over it, a
; table with stools (one knocked over) and the cups and bottles left on it, two chests (one standing open), crates,
; a broken flagpole whose top lies on the floor with its flag, a torn pirate flag over the crates and a rag of sail
; across the hall on the north wall. Included by main.bb after world.bb, whose MakeIsland calls MakeHome (after
; MakeCaveThings). Nothing here moves.
;
;   MakeHome             builds it all
;
; Where things are: round the hall's walls, out of the tour's line from the pool's east shore to the gold (stop 1)
; and from the barrel to the gold (stop 2), clear of the pool's stones, the standing stones and the torches. Most of
; it is along the south wall, lit by the torch on the pool's near shore; the open chest and the crates at its west
; end, by the torch at the gold, stand at the left of stop 1's picture with the torn flag above them, the rag of sail
; at its right. Kept clear for the bat and the bottle (story.bb): the barrel's top and the whole north-east of the
; hall, from the barrel to the north wall (rings 33 to 50 on the north side), for its roost and its flight.
;
; Places are given along the hall's wall: HomeFloor ring,side,out finds the floor `out` metres in from the foot of
; the wall at a ring of the cave's axis (a number with a fraction), side 1 the north wall, -1 the south; the cloths
; are laid on the rock itself (HangCloth), following its bumps.
;
; The models are Kenney's (CC0): pirate-kit-2 (chests, crates, bottles), survival-kit (the bedroll on its frame: the
; bed), furniture-kit (the table and stools, flat colours in the kit, made of old wood here; scaled from the kit's
; large units), cup; the broken flagpole is zisongbr's (pirate-props, CC0). Kenney's bright toy colours are greyed and
; darkened (Weathered, Darken) to sit among the rock. The sail and the torn flags are made here: a cloth of 17 x 13
; vertices on the rock, its picture drawn into a texture with rents, holes and a ragged edge cut out of it (alpha 0,
; a masked texture: the holes show the rock, and the torches' shadows fall through them). No Rnd: Jitter (world.bb)
; gives the numbers that tear the cloth. Everything casts and receives the torches' shadows (on by default).

Const CLOTH_U=16, CLOTH_V=12        ; squares of a cloth along the wall and down it

Global placeX#, placeZ#, placeYaw#  ; what HomeFloor found: the place, and the yaw that faces away from the wall
Global homeWood                     ; the old wood the furniture is made of (OldWood)

; the cave's wall as in CaveWall, at a ring with a fraction (between two rings the wall's mesh is straight)
Function HomeWall(r#,a#,inset#)
	Local i=Floor(r), f#=r-i
	CaveWall i,a,inset
	Local x0#=wallX, y0#=wallY, z0#=wallZ
	CaveWall i+1,a,inset
	wallX=Lerp(x0,wallX,f) : wallY=Lerp(y0,wallY,f) : wallZ=Lerp(z0,wallZ,f)
End Function

; the floor `out` metres from the foot of the wall at ring r (side 1 north, -1 south), into the hall; in placeX,
; placeZ, and in placeYaw the yaw that turns a model's +z away from the wall
Function HomeFloor(r#,side,out#)
	If side>0 Then HomeWall r,-17,1 Else HomeWall r,197,1
	Local ex#=wallX, ez#=wallZ
	CaveAxis r
	Local dx#=wallX-ex, dz#=wallZ-ez, l#=Sqr(dx*dx+dz*dz)
	placeX=ex+dx/l*out : placeZ=ez+dz/l*out
	placeYaw=ATan2(-dx,dz)
End Function

; a model of media/file, scaled, its middle over its origin and its foot on y = 0 (the furniture kit's models
; have their origin at a corner)
Function HomeModel(file$,scale#)
	Local m=LoadMesh("media/"+file)
	If m=0 Then RuntimeError "Missing model media/"+file
	ScaleMesh m,scale,scale,scale
	Local s,v,sf,lx#=1000000,ly#=1000000,lz#=1000000,hx#=-1000000,hz#=-1000000
	For s=1 To CountSurfaces(m)
		sf=GetSurface(m,s)
		For v=0 To CountVertices(sf)-1
			If VertexX(sf,v)<lx Then lx=VertexX(sf,v)
			If VertexX(sf,v)>hx Then hx=VertexX(sf,v)
			If VertexY(sf,v)<ly Then ly=VertexY(sf,v)
			If VertexZ(sf,v)<lz Then lz=VertexZ(sf,v)
			If VertexZ(sf,v)>hz Then hz=VertexZ(sf,v)
		Next
	Next
	PositionMesh m,-(lx+hx)/2,-ly,-(lz+hz)/2
	HideEntity m
	Return m
End Function

; an instance of model m on the floor at x, z, turned by yaw, raised by up
Function HomePut(m,x#,z#,yaw#,up#)
	Local e=CopyEntityInstance(m)
	ShowEntity e
	PositionEntity e,x,CaveFloorY(x,z)+up,z
	RotateEntity e,0,yaw,0
	Return e
End Function

; an instance of m on the floor at ring r, out metres from the wall on side, turned by turn from facing the hall
Function HomeAtWall(m,r#,side,out#,turn#)
	HomeFloor r,side,out
	Return HomePut(m,placeX,placeZ,placeYaw+turn,0)
End Function

; Kenney's picture of colours (colormap.png beside his models), aged for a cave: its colours half greyed and
; darkened, so the bright toy colours of the kits sit among the rock. One texture for each kit, made once.
Function Weathered(file$)
	Local t=LoadTexture("media/"+file,1)
	If t=0 Then RuntimeError "Missing texture media/"+file
	Local buffer=TextureBuffer(t), x, y, argb, r, g, b, grey
	LockBuffer buffer
	For y=0 To TextureHeight(t)-1
		For x=0 To TextureWidth(t)-1
			argb=ReadPixelFast(x,y,buffer)
			r=(argb Shr 16) And 255 : g=(argb Shr 8) And 255 : b=argb And 255
			grey=(r*3+g*6+b)/10
			r=(r+grey)*0.36 : g=(g+grey)*0.34 : b=(b+grey)*0.3
			WritePixelFast x,y,(argb And $FF000000) Or (r Shl 16) Or (g Shl 8) Or b,buffer
		Next
	Next
	UnlockBuffer buffer
	Return t
End Function

; every surface of e and of its children takes texture t in place of its own
Function Repaint(e,t)
	Local s,b,c
	If EntityClass(e)="Mesh"
		For s=1 To CountSurfaces(e)
			b=GetSurfaceBrush(GetSurface(e,s))
			BrushTexture b,t,0,0
			PaintSurface GetSurface(e,s),b
			FreeBrush b
		Next
	EndIf
	For c=1 To CountChildren(e)
		Repaint GetChild(e,c),t
	Next
End Function

; every surface of mesh m darkened to r, g, b (its own colours and pictures times these)
Function Darken(m,r,g,b)
	Local s,brush
	For s=1 To CountSurfaces(m)
		brush=GetSurfaceBrush(GetSurface(m,s))
		BrushColor brush,r,g,b
		PaintSurface GetSurface(m,s),brush
		FreeBrush brush
	Next
End Function

; the furniture kit's pieces are flat colours: they are made of old dark wood instead (its picture, laid on by the
; kit's own texture coordinates, which run in its large units)
Function OldWood(m)
	Local b=CreateBrush(84,76,70)
	BrushTexture b,homeWood,0,0
	BrushShininess b,0.15
	PaintMesh m,b
	FreeBrush b
End Function

; A cloth picture, 256 x 256: kind 0 a sail (grey-brown canvas in panels, stained and patched), 1 a pirate flag
; (faded black, a skull over crossed bones). Then torn: rents and holes, a ragged lower edge and frayed sides, cut
; out as alpha 0. n: its numbers.
Function ClothTexture(kind,n)
	Local t=CreateTexture(256,256,1+4+16+32)
	Local k,j,x#,y#,r,a#,d#,c
	SetBuffer TextureBuffer(t)
	If kind=0
		Color 100,93,79 : Rect 0,0,256,256
		; the weather: soft stains, a little darker or lighter
		For k=0 To 60
			c=(Jitter(n+k)-0.5)*18
			Color 100+c,93+c,79+c*0.8
			Oval Jitter(n+k*3+1)*256-30,Jitter(n+k*3+2)*256-30,20+Jitter(n+k*3+3)*60,16+Jitter(n+k*3+4)*50
		Next
		; the panels' seams, and a patch sewn on
		Color 88,80,66
		For x=0 To 255 Step 52 : Rect x,0,2,256 : Next
		Color 100,90,72 : Rect 150,86,46,40
		Color 78,71,58 : Rect 150,86,46,1 : Rect 150,125,46,1 : Rect 150,86,1,40 : Rect 195,86,1,40
	Else
		Color 30,28,30 : Rect 0,0,256,256
		For k=0 To 30
			c=Jitter(n+k)*14
			Color 30+c,28+c,30+c
			Oval Jitter(n+k*3+1)*256-30,Jitter(n+k*3+2)*256-30,20+Jitter(n+k*3+3)*60,16+Jitter(n+k*3+4)*50
		Next
		; crossed bones, under the skull: two bars with knobbed ends
		Color 168,162,146
		For k=-1 To 1 Step 2
			For d=-1 To 1 Step 0.01
				x=128+d*78*k : y=168+d*44
				Oval x-6,y-6,12,12
			Next
			For j=-1 To 1 Step 2
				x=128+j*78*k : y=168+j*44
				Oval x-14+j*k*4,y-4-12,14,14 : Oval x-14-j*k*6,y-4,14,14
			Next
		Next
		; the skull: head, jaw, eyes and nose, teeth
		Oval 86,54,84,78 : Rect 102,118,52,30
		Color 30,28,30
		Oval 98,82,24,26 : Oval 134,82,24,26
		Oval 122,110,12,14
		For x=110 To 146 Step 9 : Rect x,138,2,10 : Next
	EndIf
	; the tears, drawn in a colour no cloth has, which becomes alpha 0 below: rents (a line of small holes along a
	; wandering path) and a few holes
	Color 255,0,255
	For k=0 To 3
		x=30+Jitter(n+50+k)*196 : y=20+Jitter(n+60+k)*150
		If kind=1 And Abs(x-128)<70 Then x=x+110          ; never through the skull and bones
		If x>250 Then x=x-240
		a=Jitter(n+65+k)*360
		For j=0 To 14
			a=a+(Jitter(n+80+k*20+j)-0.5)*70
			x=x+Cos(a)*3 : y=y+Sin(a)*3
			r=3+Jitter(n+130+k*20+j)*5*(1-Abs(j-7)/8.0)
			Oval x-r,y-r,r*2,r*2+2
		Next
	Next
	For k=0 To 2
		x=20+Jitter(n+40+k)*216 : y=30+Jitter(n+45+k)*170
		If kind=1 And Abs(x-128)<70 Then x=x+110
		If x>250 Then x=x-240
		For j=0 To 5
			a=Jitter(n+200+k*7+j)*360 : d=Jitter(n+220+k*7+j)*6
			Oval x+Cos(a)*d-4,y+Sin(a)*d-4,4+Jitter(n+240+k*7+j)*8,4+Jitter(n+260+k*7+j)*8
		Next
	Next
	; a ragged lower edge with long tatters, frayed sides, and a long rent up from below
	For x=0 To 255 Step 5
		r=6+Jitter(n+300+x)*22
		If (Floor(x/40.0) Mod 2)=1 Then r=r+Jitter(n+400+x)*46
		Oval x-5,256-r,11,r+20
	Next
	For y=0 To 255 Step 6
		Oval -10,y,13+Jitter(n+500+y)*9,9 : Oval 253-Jitter(n+600+y)*9,y,16,9
	Next
	For y=256 To 140 Step -3
		Oval 70+(256-y)*0.2-3+Jitter(n+700+y)*4,y,6+(y-140)/30,6
	Next
	SetBuffer BackBuffer()
	Color 255,255,255
	; the cut colour to alpha 0
	Local buffer=TextureBuffer(t), argb, px, py
	LockBuffer buffer
	For py=0 To 255
		For px=0 To 255
			argb=ReadPixelFast(px,py,buffer)
			If (argb And $FFFFFF)=$FF00FF Then WritePixelFast px,py,0,buffer
		Next
	Next
	UnlockBuffer buffer
	Return t
End Function

; the point of the rock to lay a cloth on: ring r on side (1 north, -1 south), y metres above the floor, off metres
; out from the rock; in wallX, wallY, wallZ
Function OnRock(r#,side,y#,off#)
	Local ri=Floor(r)
	; the wall's angle at that height (CaveWall: 0 north, 180 south, 90 the roof), leaving out its bulge
	Local a#=ASin(Clamp(y/caveH(ri)-0.3,-0.95,0.95))
	If side<0 Then a=180-a
	HomeWall r,a,1-off/caveW(ri)
End Function

; A cloth nailed to the rock: from ring r0 to ring r1 on side (1 north, -1 south), its top yTop metres above the
; floor and hanging down to yBottom. Nailed at its two top corners and in the middle, it sags between the nails, and
; hangs in folds that open towards its foot, off the rock. Its picture is texture t.
Function HangCloth(r0#,r1#,side,yTop#,yBottom#,t,n)
	Local m=CreateMesh(), s=CreateSurface(m)
	Local i,j,u#,w#,r#,y#,off#,v
	For j=0 To CLOTH_V
		w=Float(j)/CLOTH_V
		For i=0 To CLOTH_U
			u=Float(i)/CLOTH_U
			; on the north wall the hall's view runs from the higher ring to the lower: the picture the right way round
			If side>0 Then r=Lerp(r1,r0,u) Else r=Lerp(r0,r1,u)
			; it sags between the nails at u = 0, 0.5, 1, less further down
			y=Lerp(yTop,yBottom,w)-0.22*Abs(Sin(u*360))*(1-w*0.6)
			off=0.07+(0.04+0.16*w)*(0.5+0.5*Sin(u*1080+n+Sin(u*500)*60))+0.05*w
			OnRock r,side,y,off
			v=AddVertex(s,wallX,wallY,wallZ,u,w)
		Next
	Next
	For j=0 To CLOTH_V-1
		For i=0 To CLOTH_U-1
			v=j*(CLOTH_U+1)+i
			AddTriangle s,v,v+1,v+CLOTH_U+2
			AddTriangle s,v,v+CLOTH_U+2,v+CLOTH_U+1
		Next
	Next
	UpdateNormals m
	EntityTexture m,t
	EntityShininess m,0
	EntityFX m,16
	Return m
End Function

Function MakeHome()
	Local e,k,top#
	Local kit=Weathered("pirate-kit-2/colormap.png")
	homeWood=Tex("wooden-floor/wood_floor.jpg")
	ScaleTexture homeWood,4,4

	; the bed: a bedroll on its wooden frame (0.6 long in the kit: 1.9 m), along the south wall
	Local frame=HomeModel("survival-kit/bedroll-frame.glb",3.1)
	Local roll=HomeModel("survival-kit/bedroll.glb",3.1)
	Local camp=Weathered("survival-kit/colormap.png")
	Repaint frame,camp : Repaint roll,camp
	HomeFloor 45.5,-1,0.75
	HomePut frame,placeX,placeZ,placeYaw+90,0
	HomePut roll,placeX,placeZ,placeYaw+90,0.3

	; the table, its stools (one knocked over) and what was left on it
	Local table=HomeModel("furniture-kit/table.obj",0.23)
	Local stool=HomeModel("furniture-kit/stoolBar.obj",0.15)
	OldWood table : OldWood stool
	HomeFloor 40.5,-1,1.6
	Local tx#=placeX, tz#=placeZ, ty#=placeYaw
	HomePut table,tx,tz,ty,0
	HomePut stool,tx+Sin(ty)*0.8+Cos(ty)*0.5,tz-Cos(ty)*0.8+Sin(ty)*0.5,30,0
	HomePut stool,tx-Sin(ty)*0.85-Cos(ty)*0.3,tz+Cos(ty)*0.85-Sin(ty)*0.3,75,0
	e=HomePut(stool,tx-Sin(ty)*1.2+Cos(ty)*0.9,tz+Cos(ty)*1.2+Sin(ty)*0.9,0,0.2)
	RotateEntity e,0,ty+40,90
	Local cup=HomeModel("cup/cup.glb",0.9)
	Darken cup,96,90,82
	Local bottle=HomeModel("pirate-kit-2/bottle.glb",0.33)
	Local large=HomeModel("pirate-kit-2/bottle-large.glb",0.33)
	Repaint bottle,kit : Repaint large,kit
	top=0.75
	HomePut cup,tx+Cos(ty)*0.35,tz+Sin(ty)*0.35,40,top
	HomePut cup,tx-Cos(ty)*0.5+Sin(ty)*0.2,tz-Sin(ty)*0.5-Cos(ty)*0.2,200,top
	HomePut bottle,tx-Cos(ty)*0.15,tz-Sin(ty)*0.15,0,top
	e=HomePut(large,tx+Cos(ty)*0.6-Sin(ty)*0.15,tz+Sin(ty)*0.6+Cos(ty)*0.15,ty+70,top+0.077)
	TurnEntity e,0,0,90

	; two chests: one open at the hall's west end, by the gold's torch, one shut at the foot of the bed
	Local chest=LoadAnimMesh("media/pirate-kit-2/chest.glb")
	If chest=0 Then RuntimeError "Missing model media/pirate-kit-2/chest.glb"
	Repaint chest,kit
	ScaleEntity chest,0.65,0.65,0.65
	Local shut=CopyEntity(chest)       ; copied before it is opened: the shut one keeps the file's own pose, lid down
	SetAnimTime chest,17,0
	HomeFloor 51,-1,0.9
	PositionEntity chest,placeX,CaveFloorY(placeX,placeZ),placeZ : RotateEntity chest,0,placeYaw+15,0
	HomeFloor 43.5,-1,0.7
	PositionEntity shut,placeX,CaveFloorY(placeX,placeZ),placeZ : RotateEntity shut,0,placeYaw-8,0

	; crates beyond the open chest, one on another, and a crate of bottles
	Local crate=HomeModel("pirate-kit-2/crate.glb",0.6)
	Local bottles=HomeModel("pirate-kit-2/crate-bottles.glb",0.6)
	Repaint crate,kit : Repaint bottles,kit
	HomeAtWall crate,53.2,-1,0.7,10
	e=HomeAtWall(crate,53.2,-1,0.7,-5) : TranslateEntity e,0,0.46,0
	HomeAtWall bottles,54.6,-1,0.6,25

	; the torn sail over the bed, a torn pirate flag over the crates, and a rag of sail across the hall on the north
	; wall (made here)
	HangCloth 43.6,48.0,-1,4.0,1.05,ClothTexture(0,9100),9100
	HangCloth 52.6,54.8,-1,4.3,2.5,ClothTexture(1,9200),9200
	HangCloth 52.6,54.9,1,4.5,2.1,ClothTexture(0,9300),9300

	; a broken flagpole (zisongbr's): the stump standing, the top with its flag fallen across the floor
	Local pole=LoadMesh("media/pirate-props/broken-flag.glb")
	If pole=0 Then RuntimeError "Missing model media/pirate-props/broken-flag.glb"
	Darken pole,140,128,110
	ScaleEntity pole,0.2,0.2,0.2
	HomeFloor 37.6,-1,0.6
	PositionEntity pole,placeX,CaveFloorY(placeX,placeZ),placeZ
	RotateEntity pole,0,placeYaw,0
End Function
