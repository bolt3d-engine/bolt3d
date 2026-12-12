; gfx.bb - textures and meshes the game makes itself, the sky, clouds and particles.

Global TexStone, TexStone2, TexWood, TexRock, TexWall, TexIce, TexGlow, TexCloud, TexMetal, TexGrass
Dim grain#(128)
Dim cbx#(9), cby#(9), cbr#(9)
Global TexCloudSea
Global TexBallNormal, TexBallLight, TexBallHeavy, TexDoor1, TexDoor2, TexCrumble, TexPad, TexArrow

Function Argb(a, r, g, b)
	Return (Clamp(a, 0, 255) Shl 24) Or (Clamp(r, 0, 255) Shl 16) Or (Clamp(g, 0, 255) Shl 8) Or Clamp(b, 0, 255)
End Function

; A loaded texture from media (its folder and file) when there is one, else 0.
Function LoadTexIf(name$, flags = 9)
	f$ = "media/" + name
	If FileType(f) = 1 Then Return LoadTexture(f, flags)
	Return 0
End Function

; Square stone tiles with a seam and a soft bevel.
Function MakeTileTexture(r, g, b, noise, seam)
	tex = CreateTexture(128, 128, 9)
	buf = TextureBuffer(tex)
	LockBuffer buf
	For y = 0 To 127
		For x = 0 To 127
			n = Rand(-noise, noise)
			sh = 0
			If x < seam Or y < seam Then sh = 26
			If x > 127 - seam Or y > 127 - seam Then sh = -34
			; a second, finer grid of four stones
			If (x Mod 64 = 0 Or y Mod 64 = 0) And seam > 0 Then sh = sh - 14
			WritePixelFast x, y, Argb(255, r + n + sh, g + n + sh, b + n + sh), buf
		Next
	Next
	UnlockBuffer buf
	Return tex
End Function

Function MakeWoodTexture()
	tex = CreateTexture(128, 128, 9)
	buf = TextureBuffer(tex)
	LockBuffer buf
	For x = 0 To 127 : grain(x) = Rnd(-1, 1) : Next
	For y = 0 To 127
		plank = y / 32
		For x = 0 To 127
			g# = Sin((x * 3 + plank * 40) + y * 9 + grain((x + plank * 17) Mod 128) * 25) * 10
			n = Rand(-6, 6) + g
			sh = 0
			If y Mod 32 < 2 Then sh = -50
			If (x + plank * 50) Mod 128 < 2 Then sh = -40
			WritePixelFast x, y, Argb(255, 168 + n + sh, 116 + n + sh, 70 + n / 2 + sh), buf
		Next
	Next
	UnlockBuffer buf
	Return tex
End Function

Function MakeRockTexture(r, g, b)
	tex = CreateTexture(128, 128, 9)
	buf = TextureBuffer(tex)
	LockBuffer buf
	For y = 0 To 127
		strata# = Sin(y * 11.25 + Sin(y * 3) * 40) * 14
		For x = 0 To 127
			n = Rand(-14, 14) + strata + Sin(x * 8.4 + y * 2) * 6
			WritePixelFast x, y, Argb(255, r + n, g + n, b + n), buf
		Next
	Next
	UnlockBuffer buf
	Return tex
End Function

Function MakeBrickTexture(r, g, b)
	tex = CreateTexture(128, 128, 9)
	buf = TextureBuffer(tex)
	LockBuffer buf
	For y = 0 To 127
		row = y / 32
		For x = 0 To 127
			n = Rand(-10, 10)
			sh = 0
			xo = (x + (row Mod 2) * 32) Mod 64
			If y Mod 32 < 3 Or xo < 3 Then sh = -55
			If y Mod 32 = 3 Or xo = 3 Then sh = 20
			WritePixelFast x, y, Argb(255, r + n + sh, g + n + sh, b + n + sh), buf
		Next
	Next
	UnlockBuffer buf
	Return tex
End Function

; A ball: segments around it in two colours, and a band, so that rolling shows.
Function MakeBallTexture(r1, g1, b1, r2, g2, b2, segments)
	tex = CreateTexture(128, 64, 1)
	buf = TextureBuffer(tex)
	LockBuffer buf
	For y = 0 To 63
		For x = 0 To 127
			s = (x * segments / 128) Mod 2
			If s = 0
				r = r1 : g = g1 : b = b1
			Else
				r = r2 : g = g2 : b = b2
			EndIf
			If y > 29 And y < 34 Then r = 250 : g = 250 : b = 250
			If y < 4 Or y > 59 Then r = r2 : g = g2 : b = b2
			n = Rand(-4, 4)
			WritePixelFast x, y, Argb(255, r + n, g + n, b + n), buf
		Next
	Next
	UnlockBuffer buf
	Return tex
End Function

; Soft round spot, white, transparent at the edge (alpha texture).
Function MakeGlowTexture()
	tex = CreateTexture(64, 64, 3)
	buf = TextureBuffer(tex)
	LockBuffer buf
	For y = 0 To 63
		For x = 0 To 63
			d# = Sqr((x - 31.5) ^ 2 + (y - 31.5) ^ 2) / 32.0
			a# = 1.0 - d : If a < 0 Then a = 0
			WritePixelFast x, y, Argb(Int(255 * a * a), 255, 255, 255), buf
		Next
	Next
	UnlockBuffer buf
	Return tex
End Function

; A puffy cloud: several soft blobs.
Function MakeCloudTexture()
	tex = CreateTexture(128, 128, 3)
	buf = TextureBuffer(tex)
	For i = 0 To 8
		cbx(i) = Rnd(34, 94) : cby(i) = Rnd(48, 80) : cbr(i) = Rnd(18, 32)
	Next
	cbx(0) = 64 : cby(0) = 60 : cbr(0) = 36
	LockBuffer buf
	For y = 0 To 127
		For x = 0 To 127
			a# = 0
			For i = 0 To 8
				d# = Sqr((x - cbx(i)) ^ 2 + (y - cby(i)) ^ 2) / cbr(i)
				If d < 1 Then a = a + (1 - d) * (1 - d) * 1.6
			Next
			If a > 1 Then a = 1
			sh = Int((y - 40) * 0.5)
			WritePixelFast x, y, Argb(Int(235 * a), 255 - sh, 255 - sh, 255 - sh / 2), buf
		Next
	Next
	UnlockBuffer buf
	Return tex
End Function

; A metal plate with rivets.
Function MakeMetalTexture(r, g, b)
	tex = CreateTexture(64, 64, 9)
	buf = TextureBuffer(tex)
	LockBuffer buf
	For y = 0 To 63
		For x = 0 To 63
			n = Rand(-5, 5) + (x Mod 8) - 4
			sh = 0
			If x < 2 Or y < 2 Then sh = 30
			If x > 61 Or y > 61 Then sh = -40
			If (Abs(x - 8) < 3 Or Abs(x - 55) < 3) And (Abs(y - 8) < 3 Or Abs(y - 55) < 3) Then sh = 45
			WritePixelFast x, y, Argb(255, r + n + sh, g + n + sh, b + n + sh), buf
		Next
	Next
	UnlockBuffer buf
	Return tex
End Function

; A round pad with a ring (teleporters, switches, changers): white, tinted by the entity colour.
Function MakePadTexture()
	tex = CreateTexture(64, 64, 1)
	buf = TextureBuffer(tex)
	LockBuffer buf
	For y = 0 To 63
		For x = 0 To 63
			d# = Sqr((x - 31.5) ^ 2 + (y - 31.5) ^ 2)
			v = 150
			If d < 28 Then v = 210
			If d > 22 And d < 27 Then v = 255
			If d < 10 Then v = 255
			If d > 30 Then v = 120
			WritePixelFast x, y, Argb(255, v, v, v), buf
		Next
	Next
	UnlockBuffer buf
	Return tex
End Function

; An arrow pointing to +v (fans).
Function MakeArrowTexture()
	tex = CreateTexture(64, 64, 3)
	buf = TextureBuffer(tex)
	LockBuffer buf
	For y = 0 To 63
		For x = 0 To 63
			a = 0
			; head: triangle at the top, shaft below
			If y < 30 And Abs(x - 32) < (30 - y) * 0.9 And y > 4 Then a = 230
			If y >= 30 And y < 60 And Abs(x - 32) < 8 Then a = 230
			WritePixelFast x, y, Argb(a, 255, 255, 255), buf
		Next
	Next
	UnlockBuffer buf
	Return tex
End Function

Function MakeTextures()
	TexStone = LoadTexIf("marble-and-ice/stone.png")
	If Not TexStone Then TexStone = MakeTileTexture(222, 214, 196, 7, 3)
	TexStone2 = MakeTileTexture(200, 215, 230, 6, 3)
	TexWood = LoadTexIf("wooden-planks/wood.png")
	If Not TexWood Then TexWood = MakeWoodTexture()
	TexRock = MakeRockTexture(128, 104, 86)
	TexWall = MakeBrickTexture(176, 160, 150)
	TexIce = LoadTexIf("marble-and-ice/ice.png")
	If Not TexIce Then TexIce = MakeTileTexture(170, 220, 250, 10, 2)
	TexMetal = MakeMetalTexture(150, 158, 170)
	TexGrass = MakeRockTexture(96, 160, 80)
	TexCrumble = MakeTileTexture(200, 150, 110, 18, 4)
	TexDoor1 = MakeMetalTexture(230, 140, 50)
	TexDoor2 = MakeMetalTexture(150, 90, 210)
	TexBallNormal = MakeBallTexture(40, 120, 235, 245, 245, 250, 8)
	TexBallLight = MakeBallTexture(255, 220, 60, 255, 250, 225, 6)
	TexBallHeavy = MakeBallTexture(70, 72, 80, 120, 122, 130, 4)
	TexGlow = MakeGlowTexture()
	TexCloud = MakeCloudTexture()
	TexCloudSea = MakeCloudTexture()
	TexPad = MakePadTexture()
	TexArrow = MakeArrowTexture()
End Function

; ---------------------------------------------------------------------------------------------------------------
; Meshes

; A quad, corners given clockwise as seen from its front side; u and v repeat by us and vs.
Function Quad(s, ax#, ay#, az#, bx#, by#, bz#, cx#, cy#, cz#, dx#, dy#, dz#, us# = 1, vs# = 1)
	v = AddVertex(s, ax, ay, az, 0, vs)
	AddVertex s, bx, by, bz, 0, 0
	AddVertex s, cx, cy, cz, us, 0
	AddVertex s, dx, dy, dz, us, vs
	AddTriangle s, v, v + 1, v + 2
	AddTriangle s, v, v + 2, v + 3
	Return v
End Function

; A gem: an eight-sided double pyramid.
Function MakeGemMesh(parent = 0)
	m = CreateMesh(parent)
	s = CreateSurface(m)
	n = 6
	For i = 0 To n - 1
		a1# = i * 360.0 / n : a2# = (i + 1) * 360.0 / n
		x1# = Cos(a1) * 0.32 : z1# = Sin(a1) * 0.32
		x2# = Cos(a2) * 0.32 : z2# = Sin(a2) * 0.32
		v = AddVertex(s, 0, 0.42, 0) : AddVertex s, x2, 0, z2 : AddVertex s, x1, 0, z1
		AddTriangle s, v, v + 1, v + 2
		v = AddVertex(s, 0, -0.42, 0) : AddVertex s, x1, 0, z1 : AddVertex s, x2, 0, z2
		AddTriangle s, v, v + 1, v + 2
	Next
	UpdateNormals m
	Return m
End Function

; A ring standing upright in the XY plane.
Function MakeRingMesh(radius#, thick#, parent = 0)
	m = CreateMesh(parent)
	s = CreateSurface(m)
	seg = 32 : side = 8
	For i = 0 To seg
		a# = i * 360.0 / seg
		For j = 0 To side
			b# = j * 360.0 / side
			rr# = radius + Cos(b) * thick
			AddVertex s, Cos(a) * rr, Sin(a) * rr, Sin(b) * thick, Float(i) / seg, Float(j) / side
		Next
	Next
	For i = 0 To seg - 1
		For j = 0 To side - 1
			v0 = i * (side + 1) + j
			v1 = v0 + side + 1
			AddTriangle s, v0, v0 + 1, v1 + 1
			AddTriangle s, v0, v1 + 1, v1
		Next
	Next
	UpdateNormals m
	Return m
End Function

; ---------------------------------------------------------------------------------------------------------------
; Sky

Global SkyDome = 0, CloudSea = 0
Dim SkyTop(3, 3), SkyMid(3, 3), SkyLow(3, 3)

Function InitSkyColours()
	; 0 morning, 1 noon, 2 sunset, 3 twilight
	SetSky3(0, 110, 165, 240, 175, 215, 250, 250, 236, 220)
	SetSky3(1, 60, 130, 235, 140, 195, 250, 225, 240, 255)
	SetSky3(2, 70, 90, 170, 245, 160, 120, 255, 215, 150)
	SetSky3(3, 20, 26, 70, 90, 80, 150, 210, 140, 150)
End Function

Function SetSky3(n, r1, g1, b1, r2, g2, b2, r3, g3, b3)
	SkyTop(n, 0) = r1 : SkyTop(n, 1) = g1 : SkyTop(n, 2) = b1
	SkyMid(n, 0) = r2 : SkyMid(n, 1) = g2 : SkyMid(n, 2) = b2
	SkyLow(n, 0) = r3 : SkyLow(n, 1) = g3 : SkyLow(n, 2) = b3
End Function

; A dome around the camera with a vertical gradient. Fog uses the horizon colour.
Function MakeSky(n, cam)
	SkyDome = CreateSphere(24)
	FlipMesh SkyDome
	ScaleEntity SkyDome, 500, 500, 500
	EntityFX SkyDome, 1 + 2 + 8
	EntityOrder SkyDome, 1
	s = GetSurface(SkyDome, 1)
	For i = 0 To CountVertices(s) - 1
		y# = VertexY(s, i)
		If y > 0
			t# = y ^ 0.6
			r = SkyMid(n, 0) + (SkyTop(n, 0) - SkyMid(n, 0)) * t
			g = SkyMid(n, 1) + (SkyTop(n, 1) - SkyMid(n, 1)) * t
			b = SkyMid(n, 2) + (SkyTop(n, 2) - SkyMid(n, 2)) * t
		Else
			t# = (-y) ^ 0.5
			r = SkyMid(n, 0) + (SkyLow(n, 0) - SkyMid(n, 0)) * t
			g = SkyMid(n, 1) + (SkyLow(n, 1) - SkyMid(n, 1)) * t
			b = SkyMid(n, 2) + (SkyLow(n, 2) - SkyMid(n, 2)) * t
		EndIf
		VertexColor s, i, r, g, b
	Next
	CameraClsColor cam, SkyMid(n, 0), SkyMid(n, 1), SkyMid(n, 2)
	CameraFogMode cam, 1
	CameraFogColor cam, SkyMid(n, 0), SkyMid(n, 1), SkyMid(n, 2)
	CameraFogRange cam, 70, 260
	CameraRange cam, 0.1, 600
	Return SkyDome
End Function

; A sea of clouds far below, and puffs drifting around.
Type Cloud
	Field ent, speed#
End Type

Function MakeClouds(cx#, cy#, cz#, spread#, count, n)
	CloudSea = CreatePlane(4)
	EntityTexture CloudSea, TexCloudSea
	ScaleEntity CloudSea, 70, 1, 70
	PositionEntity CloudSea, cx, cy - 40, cz
	EntityAlpha CloudSea, 0.7
	EntityColor CloudSea, (SkyLow(n, 0) + SkyMid(n, 0)) / 2, (SkyLow(n, 1) + SkyMid(n, 1)) / 2, (SkyLow(n, 2) + SkyMid(n, 2)) / 2
	EntityFX CloudSea, 1
	For i = 1 To count
		c.Cloud = New Cloud
		c\ent = CreateSprite()
		EntityTexture c\ent, TexCloud
		sz# = Rnd(6, 18)
		ScaleSprite c\ent, sz * 1.6, sz
		a# = Rnd(360) : d# = Rnd(spread * 0.4, spread * 1.6)
		PositionEntity c\ent, cx + Cos(a) * d, cy + Rnd(-30, 6), cz + Sin(a) * d
		EntityFX c\ent, 1
		EntityAlpha c\ent, Rnd(0.6, 0.95)
		tint = Rand(225, 255)
		EntityColor c\ent, tint, tint, Min(255, tint + 10)
		c\speed = Rnd(0.3, 1.2)
	Next
End Function

Function UpdateClouds()
	For c.Cloud = Each Cloud
		TranslateEntity c\ent, c\speed / 60.0, 0, 0
	Next
	If CloudSea Then PositionTexture TexCloudSea, FrameCount * 0.0003, FrameCount * 0.00015
End Function

Function FreeClouds()
	For c.Cloud = Each Cloud
		FreeEntity c\ent
		Delete c
	Next
	CloudSea = 0
End Function

Function Min(a, b)
	If a < b Then Return a
	Return b
End Function

; ---------------------------------------------------------------------------------------------------------------
; Particles: little glowing sprites that fly and fade.

Type Spark
	Field ent, vx#, vy#, vz#, life#, maxLife#, grav#
End Type

Function Burst(x#, y#, z#, count, r, g, b, speed#, size# = 0.25, grav# = 6)
	For i = 1 To count
		p.Spark = New Spark
		p\ent = CreateSprite()
		EntityTexture p\ent, TexGlow
		EntityFX p\ent, 1
		EntityBlend p\ent, 3
		EntityColor p\ent, r, g, b
		ScaleSprite p\ent, size, size
		PositionEntity p\ent, x, y, z
		a# = Rnd(360) : e# = Rnd(-30, 80)
		sp# = Rnd(speed * 0.4, speed)
		p\vx = Cos(a) * Cos(e) * sp : p\vy = Sin(e) * sp : p\vz = Sin(a) * Cos(e) * sp
		p\life = Rnd(0.5, 1.0) : p\maxLife = p\life
		p\grav = grav
	Next
End Function

Function UpdateSparks(dt#)
	For p.Spark = Each Spark
		p\life = p\life - dt
		If p\life <= 0
			FreeEntity p\ent
			Delete p
		Else
			p\vy = p\vy - p\grav * dt
			TranslateEntity p\ent, p\vx * dt, p\vy * dt, p\vz * dt
			EntityAlpha p\ent, p\life / p\maxLife
		EndIf
	Next
End Function

Function FreeSparks()
	For p.Spark = Each Spark
		FreeEntity p\ent
		Delete p
	Next
End Function
