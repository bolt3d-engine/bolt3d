; fx.bb - sun and night, glow, lamps and their halos, smoke, dust and rocket fire.

Global Sun = 0, SkyLight = 0, PadLight = 0, FlameLight = 0
Global Glow = 0, EdgeFx = 0
Global Daylight# = 1                    ; 1 = full day, 0 = night
Global PuffTex = 0, HaloTex = 0
Global FxFrame = 0                      ; frames drawn, for what moves even while the game waits

Const MAX_PUFFS = 140
Dim PfEnt(MAX_PUFFS), PfLife#(MAX_PUFFS), PfAge#(MAX_PUFFS), PfSize#(MAX_PUFFS), PfGrow#(MAX_PUFFS), PfAlpha#(MAX_PUFFS)
Dim PfX#(MAX_PUFFS), PfY#(MAX_PUFFS), PfZ#(MAX_PUFFS), PfVX#(MAX_PUFFS), PfVY#(MAX_PUFFS), PfVZ#(MAX_PUFFS)
Global PfNext = 0

; A soft round spot, white, its alpha falling off from the middle (power: how fast).
Function SpotTexture%(power#)
	Local t = CreateTexture(64, 64, 1 + 2), x, y, d#, a
	SetBuffer TextureBuffer(t)
	LockBuffer
	For x = 0 To 63
		For y = 0 To 63
			d = Sqr((x - 31.5) * (x - 31.5) + (y - 31.5) * (y - 31.5)) / 31.5
			a = 0
			If d < 1 Then a = 255 * ((1 - d) ^ power)
			WritePixelFast x, y, (a Shl 24) Or $FFFFFF
		Next
	Next
	UnlockBuffer
	SetBuffer BackBuffer()
	Return t
End Function

Function BuildFx()
	Local i
	AmbientLight 90, 88, 105
	Sun = InView(CreateLight(1))
	LightShadows Sun, 1
	LightShadowSize Sun, 2048
	LightShadowDistance Sun, 60
	SkyLight = InView(CreateLight(1))               ; a weak light from the other side, so that no face is flat dark
	RotateEntity SkyLight, 35, -30, 0
	PadLight = InView(CreateLight(2))
	PositionEntity PadLight, PadX + 0.5, 2.6, PadZ + 0.5
	LightRange PadLight, 2.2
	FlameLight = InView(CreateLight(2))
	LightRange FlameLight, 3
	LightColor FlameLight, 0, 0, 0
	PuffTex = SpotTexture(0.8) : HaloTex = SpotTexture(2.2)
	For i = 0 To MAX_PUFFS
		PfEnt(i) = CreateSprite(ViewRoot)
		EntityTexture PfEnt(i), PuffTex
		HideEntity PfEnt(i)
		PfLife(i) = 0
	Next
	Glow = CreateGlow()
	GlowThreshold Glow, 0.96
	GlowStrength Glow, 0.4
	GlowRadius Glow, 7
	AddCameraEffect Camera, Glow
	AntiAlias True
	CameraFogMode Camera, 1
	SyncDay
End Function

; Textures and effects are not entities: freed apart from the view's root.
Function FreeFx()
	If PuffTex <> 0 Then FreeTexture PuffTex : FreeTexture HaloTex
	If Glow <> 0 Then FreeEffect Glow
	PuffTex = 0 : HaloTex = 0 : Glow = 0 : Sun = 0 : SkyLight = 0 : PadLight = 0 : FlameLight = 0
	Local i
	For i = 0 To MAX_PUFFS : PfEnt(i) = 0 : PfLife(i) = 0 : Next
End Function

Function Smooth#(a#, b#, t#)
	t = (t - a) / (b - a)
	If t < 0 Then t = 0
	If t > 1 Then t = 1
	Return t * t * (3 - 2 * t)
End Function

Function Mix#(a#, b#, k#)
	Return a + (b - a) * k
End Function

; The sun by the time of day: up at dawn, across the sky, down after the rocket has left; then a blue night, light
; enough to play in.
Function SyncDay()
	Local t# = DayTick / Float(DAY_TICKS), k#, low#
	k = (0.45 + 0.55 * Smooth(0, 0.07, t)) * (1 - Smooth(0.76, 0.86, t)) + 0.45 * Smooth(0.95, 1.0, t)
	Daylight = k
	low = 1 - Smooth(0.02, 0.16, t) * (1 - Smooth(0.6, 0.8, t))      ; the sun stands low: longer shadows, warmer light
	RotateEntity Sun, Mix(50, Mix(54, 30, low), k), Mix(140, Mix(118, 228, t / 0.8), k), 0
	LightColor Sun, Mix(56, Mix(196, 206, low), k), Mix(70, Mix(184, 150, low), k), Mix(116, Mix(162, 108, low), k)
	LightColor SkyLight, Mix(18, 34, k), Mix(24, 40, k), Mix(44, 56, k)
	AmbientLight Mix(44, 78, k), Mix(48, 76, k), Mix(76, 90, k)
	LightColor PadLight, 84 * (1 - k), 68 * (1 - k), 46 * (1 - k)
	CameraFogColor Camera, Mix(16, HazeR * 0.62, k), Mix(18, HazeG * 0.62, k), Mix(36, HazeB * 0.62, k)
	CameraClsColor Camera, Mix(16, HazeR * 0.62, k), Mix(18, HazeG * 0.62, k), Mix(36, HazeB * 0.62, k)
	CameraFogRange Camera, CamDist + 8, CamDist + 34
	LightShadowDistance Sun, CamDist * 1.5 + 8
	LightShadows Sun, ShadowsOn
End Function

; ---- Lamps ----

; A small lamp that shines in the dark: a full-bright ball with a halo child (GetChild 1).
Function MakeLamp%(parent, x#, y#, z#, size#, r, g, b)
	Local e = CreateSphere(4, parent), h
	ScaleEntity e, size, size, size
	PositionEntity e, x, y, z
	EntityFX e, 1
	EntityCastShadows e, 0
	h = CreateSprite(e)
	EntityTexture h, HaloTex
	EntityBlend h, 3
	ScaleSprite h, size * 5, size * 5
	SetLamp e, r, g, b, 1
	Return e
End Function

Function SetLamp(e, r, g, b, shine#)
	EntityColor e, r, g, b
	Local h = GetChild(e, 1)
	EntityColor h, r, g, b
	EntityAlpha h, shine * (0.25 + 0.5 * (1 - Daylight))
End Function

; ---- Puffs: smoke, dust, sparks and fire ----

Function Puff(x#, y#, z#, vx#, vy#, vz#, size#, grow#, life#, r, g, b, alpha#, add = 0)
	Local i = PfNext
	PfNext = (PfNext + 1) Mod MAX_PUFFS
	PfX(i) = x : PfY(i) = y : PfZ(i) = z : PfVX(i) = vx : PfVY(i) = vy : PfVZ(i) = vz
	PfSize(i) = size : PfGrow(i) = grow : PfLife(i) = life : PfAge(i) = 0 : PfAlpha(i) = alpha
	EntityColor PfEnt(i), r, g, b
	If add Then EntityBlend PfEnt(i), 3 Else EntityBlend PfEnt(i), 1
	ShowEntity PfEnt(i)
	PlacePuff i
End Function

Function PlacePuff(i)
	Local k# = PfAge(i) / PfLife(i), s# = PfSize(i) + PfGrow(i) * k
	PositionEntity PfEnt(i), PfX(i), PfY(i), PfZ(i)
	ScaleSprite PfEnt(i), s, s
	EntityAlpha PfEnt(i), PfAlpha(i) * (1 - k) * Smooth(0, 0.12, k + 0.03)
End Function

; A number -1..1 that differs from frame to frame (the simulation's Rand is left alone).
Global WobbleSeed = 1
Function Wobble#()
	WobbleSeed = (WobbleSeed * 1103 + 12345) Mod 1000003
	Return (WobbleSeed Mod 2001) / 1000.0 - 1
End Function

Function StepPuffs(steps#)
	Local i
	For i = 0 To MAX_PUFFS - 1
		If PfLife(i) > 0
			PfAge(i) = PfAge(i) + steps
			If PfAge(i) >= PfLife(i)
				PfLife(i) = 0 : HideEntity PfEnt(i)
			Else
				PfX(i) = PfX(i) + PfVX(i) * steps : PfY(i) = PfY(i) + PfVY(i) * steps : PfZ(i) = PfZ(i) + PfVZ(i) * steps
				If PfY(i) < 0.03 Then PfY(i) = 0.03
				PlacePuff i
			EndIf
		EndIf
	Next
End Function

; Dust thrown up where something is built or taken away.
Function DustBurst(x#, z#, n)
	Local i, a#
	If ViewRoot = 0 Then Return
	For i = 1 To n
		a = i * 360.0 / n + Wobble() * 20
		Puff x + Cos(a) * 0.3, 0.1, z + Sin(a) * 0.3, Cos(a) * 0.012, 0.006, Sin(a) * 0.012, 0.12, 0.35, 45, GroundR * 1.1, GroundG * 1.1, GroundB * 1.1, 0.7
	Next
End Function
