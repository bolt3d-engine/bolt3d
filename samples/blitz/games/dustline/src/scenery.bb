; scenery.bb - the land: one of four colour themes, the valley floor, mesas and cliffs built from the Space Kit's
; terrain pieces, craters, boulders, the canyon wall around the map, deposits and the small stones in between.
; Everything here is for the eye: it reads the map and never changes it, and it never calls Rand, so the map and
; the bots are the same with or without a view.

Const THEME_COUNT = 4
Const RING = 14                         ; tiles of canyon shown beyond each edge of the map
Dim RoadMask(MAP_N - 1, MAP_N - 1)      ; the sides a tile's road leaves by: 1 north, 2 east, 4 south, 8 west

; ---- Theme colours ----
Global ThemeId = 0
Global GroundR#, GroundG#, GroundB#     ; the valley floor and the tops
Global CliffR#, CliffG#, CliffB#        ; cliff faces and crater bowls
Global HazeR#, HazeG#, HazeB#           ; fog and the far distance by day

; The colour of the patches the ground runs into.
Global PatchR# = 0, PatchG# = 0, PatchB# = 0
Global ThemeWish = -1                   ; >= 0 = this theme whatever the map (the menu's colony, the pictures)

Function SetTheme(id)
	If ThemeWish >= 0 Then id = ThemeWish
	ThemeId = id
	Select id
		Case 0 : GroundR = 190 : GroundG = 118 : GroundB = 86 : CliffR = 158 : CliffG = 82 : CliffB = 58 : HazeR = 222 : HazeG = 158 : HazeB = 118      ; rust
		Case 1 : GroundR = 206 : GroundG = 170 : GroundB = 116 : CliffR = 160 : CliffG = 112 : CliffB = 74 : HazeR = 226 : HazeG = 200 : HazeB = 152   ; dune
		Case 2 : GroundR = 150 : GroundG = 152 : GroundB = 166 : CliffR = 98 : CliffG = 100 : CliffB = 122 : HazeR = 120 : HazeG = 130 : HazeB = 160   ; ash
		Case 3 : GroundR = 160 : GroundG = 116 : GroundB = 136 : CliffR = 108 : CliffG = 70 : CliffB = 104 : HazeR = 176 : HazeG = 136 : HazeB = 160   ; dusk
	End Select
	Select id
		Case 0 : PatchR = 206 : PatchG = 152 : PatchB = 104      ; pale sand over red soil
		Case 1 : PatchR = 178 : PatchG = 120 : PatchB = 84       ; clay under yellow sand
		Case 2 : PatchR = 112 : PatchG = 132 : PatchB = 150      ; blue slate in grey ash
		Case 3 : PatchR = 206 : PatchG = 152 : PatchB = 132      ; warm sand on violet rock
	End Select
End Function

; How much of the patch colour a place has, 0..1, with soft edges.
Function PatchAt#(x#, z#)
	Local k# = (Noise(x, z, 8, 5) * 0.75 + Noise(x, z, 2.7, 6) * 0.25 - 0.42) * 4
	If k < 0 Then k = 0
	If k > 1 Then k = 1
	Return k * 0.85
End Function

; A number 0..1 for a place, always the same.
Function Hash01#(x, z, k)
	Local h = (x * 374761 + z * 668265 + k * 982451 + x * z * 31) Mod 1000003
	If h < 0 Then h = -h
	h = (h * 1103 + 12345) Mod 1000003
	Return (h Mod 10007) / 10007.0
End Function

; Smooth noise 0..1 over the land, "size" tiles from hill to hill.
Function Noise#(x#, z#, size#, k)
	Local gx# = (x + 100) / size, gz# = (z + 100) / size
	Local ix = Floor(gx), iz = Floor(gz)
	Local fx# = gx - ix, fz# = gz - iz
	fx = fx * fx * (3 - 2 * fx) : fz = fz * fz * (3 - 2 * fz)
	Local a# = Hash01(ix, iz, k) * (1 - fx) + Hash01(ix + 1, iz, k) * fx
	Local b# = Hash01(ix, iz + 1, k) * (1 - fx) + Hash01(ix + 1, iz + 1, k) * fx
	Return a * (1 - fz) + b * fz
End Function

; ---- Rock clusters: every tile of one heap of rocks shares a height and a look ----

Const LOOK_MESA = 0, LOOK_BOULDERS = 1, LOOK_CRYSTALS = 2
Dim RockH#(MAP_N - 1, MAP_N - 1)        ; height of the mesa on a tile, 0 = none
Dim RockLook(MAP_N - 1, MAP_N - 1)
Dim RockSeen(MAP_N - 1, MAP_N - 1)
Dim RockQ(MAP_N * MAP_N)

Function FindClusters()
	Local x, z, n, h, i, k, nx, nz, cx, cz, look, height#
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1 : RockSeen(x, z) = 0 : RockH(x, z) = 0 : RockLook(x, z) = LOOK_MESA : Next
	Next
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			If Tile(x, z) = T_ROCK And RockSeen(x, z) = 0
				n = 1 : h = 0 : RockQ(0) = x * MAP_N + z : RockSeen(x, z) = 1
				While h < n
					cx = RockQ(h) / MAP_N : cz = RockQ(h) Mod MAP_N : h = h + 1
					For k = 0 To 3
						nx = cx + (k = 0) - (k = 1) : nz = cz + (k = 2) - (k = 3)
						If InMap(nx, nz) Then If Tile(nx, nz) = T_ROCK And RockSeen(nx, nz) = 0 Then RockSeen(nx, nz) = 1 : RockQ(n) = nx * MAP_N + nz : n = n + 1
					Next
				Wend
				; a small heap is boulders or crystals, a big one is a mesa
				height = 0.45 + 0.4 * Hash01(x, z, 11)
				look = LOOK_MESA
				If n <= 2
					look = LOOK_BOULDERS
					If Hash01(x, z, 12) < 0.3 Then look = LOOK_CRYSTALS
				EndIf
				For i = 0 To n - 1
					cx = RockQ(i) / MAP_N : cz = RockQ(i) Mod MAP_N
					RockLook(cx, cz) = look
					If look = LOOK_MESA Then RockH(cx, cz) = height
				Next
			EndIf
		Next
	Next
End Function

; The height someone walking over (x, z) stands at.
Function GroundAt#(x#, z#)
	Local tx = Floor(x + 0.5), tz = Floor(z + 0.5)
	If InMap(tx, tz) = 0 Then Return 0
	Local h# = RockH(tx, tz), d# = Abs(x - tx), dz# = Abs(z - tz)
	If h = 0 Then Return 0
	If dz > d Then d = dz
	; the slope runs over the outer part of the tile
	If d > 0.25 Then h = h * (0.5 - d) / 0.25
	Return h
End Function

; ---- The land mesh ----

Global LandMesh = 0, LandSurf = 0
Const MAX_PIECE_TRIS = 40
; triangles of the three kit cliff pieces, centred on their cell: piece 0 = cliff, 1 = outer corner, 2 = inner corner
Dim PieceTris(2)
Dim PieceV#(2, MAX_PIECE_TRIS, 8)
Global PiecesRead = 0

; Reads the kit's cliff pieces into arrays, leaving out the triangles that lie flat on the ground (the floor is there).
Function ReadPieces()
	Local p, s, t, k, m, surf, v, n, name$, ox#, oz#, flat
	If PiecesRead Then Return
	PiecesRead = 1
	For p = 0 To 2
		Select p
			Case 0 : name = "terrain_sideCliff" : ox = 0.5 : oz = 0
			Case 1 : name = "terrain_sideCorner" : ox = 0.5 : oz = 0.5
			Case 2 : name = "terrain_sideCornerInner" : ox = 0.5 : oz = 0.5
		End Select
		m = LoadKit(name) : n = 0
		For s = 1 To CountSurfaces(m)
			surf = GetSurface(m, s)
			For t = 0 To CountTriangles(surf) - 1
				flat = 1
				For k = 0 To 2
					v = TriangleVertex(surf, t, k)
					PieceV(p, n, k * 3) = VertexX(surf, v) + ox
					PieceV(p, n, k * 3 + 1) = VertexY(surf, v)
					PieceV(p, n, k * 3 + 2) = VertexZ(surf, v) + oz
					If VertexY(surf, v) > 0.01 Then flat = 0
				Next
				If flat = 0 And n < MAX_PIECE_TRIS Then n = n + 1
			Next
		Next
		PieceTris(p) = n
	Next
End Function

; One flat-shaded triangle of the land, with a little of the noise in its colour.
Function LandTri(x1#, y1#, z1#, x2#, y2#, z2#, x3#, y3#, z3#, r#, g#, b#)
	Local ux# = x2 - x1, uy# = y2 - y1, uz# = z2 - z1, vx# = x3 - x1, vy# = y3 - y1, vz# = z3 - z1
	Local nx# = uy * vz - uz * vy, ny# = uz * vx - ux * vz, nz# = ux * vy - uy * vx, l# = Sqr(nx * nx + ny * ny + nz * nz)
	If l < 0.000001 Then Return
	nx = nx / l : ny = ny / l : nz = nz / l
	Local a = AddVertex(LandSurf, x1, y1, z1), b2 = AddVertex(LandSurf, x2, y2, z2), c = AddVertex(LandSurf, x3, y3, z3)
	VertexNormal LandSurf, a, nx, ny, nz : VertexNormal LandSurf, b2, nx, ny, nz : VertexNormal LandSurf, c, nx, ny, nz
	VertexColor LandSurf, a, r, g, b : VertexColor LandSurf, b2, r, g, b : VertexColor LandSurf, c, r, g, b
	AddTriangle LandSurf, a, b2, c
End Function

; How light the ground is at a place: broad patches and a fine grain.
Function Shade#(x#, z#)
	Return 0.86 + 0.2 * Noise(x, z, 7, 1) + 0.1 * Noise(x, z, 2.3, 2) + 0.03 * Hash01(Floor(x * 2), Floor(z * 2), 3)
End Function

Function LandQuad(x0#, z0#, x1#, z1#, y#)
	Local a = FloorVertex(x0, z1, y, 1.06), b = FloorVertex(x1, z1, y, 1.06), c = FloorVertex(x1, z0, y, 1.06), d = FloorVertex(x0, z0, y, 1.06)
	AddTriangle LandSurf, a, b, c
	AddTriangle LandSurf, c, d, a
End Function

; A quad of the floor whose corners are coloured one by one, so that patches run into each other.
Function FloorQuad(x0#, z0#, x1#, z1#)
	Local a = FloorVertex(x0, z1), b = FloorVertex(x1, z1), c = FloorVertex(x1, z0), d = FloorVertex(x0, z0)
	AddTriangle LandSurf, a, b, c
	AddTriangle LandSurf, c, d, a
End Function

Function FloorVertex%(x#, z#, y# = 0, light# = 1)
	Local s# = Shade(x, z) * light, v = AddVertex(LandSurf, x, y, z), k# = 0
	If y = 0 Then k = PatchAt(x, z)          ; the tops of the mesas keep the rock's colour, as their edges do
	VertexNormal LandSurf, v, 0, 1, 0
	VertexColor LandSurf, v, (GroundR + (PatchR - GroundR) * k) * s, (GroundG + (PatchG - GroundG) * k) * s, (GroundB + (PatchB - GroundB) * k) * s
	Return v
End Function

; Kit piece p turned by "turns" quarters in the cell centred at (cx, cz), "size" wide and "high" tall, standing at y.
Function LandPiece(p, turns, cx#, cz#, size#, y#, high#)
	Local t, k, q, px#, pz#, w#, s#, v#[8], r#, g#, b#
	For t = 0 To PieceTris(p) - 1
		For k = 0 To 2
			px = PieceV(p, t, k * 3) : pz = PieceV(p, t, k * 3 + 2)
			For q = 1 To turns : w = px : px = -pz : pz = w : Next
			v[k * 3] = cx + px * size : v[k * 3 + 1] = y + PieceV(p, t, k * 3 + 1) * 2 * high : v[k * 3 + 2] = cz + pz * size
		Next
		s = Shade(cx, cz)
		If PieceV(p, t, 1) > 0.49 And PieceV(p, t, 4) > 0.49 And PieceV(p, t, 7) > 0.49
			r = GroundR * 1.06 : g = GroundG * 1.06 : b = GroundB * 1.06        ; a top
		Else
			r = CliffR * 1.1 : g = CliffG * 1.1 : b = CliffB * 1.1
		EndIf
		LandTri v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8], r * s, g * s, b * s
	Next
End Function

; The land in one cell whose corners are high or low. Corners go round: 0 (+x, +z), 1 (-x, +z), 2 (-x, -z), 3 (+x, -z).
Function LandCell(c0, c1, c2, c3, cx#, cz#, size#, y#, high#)
	Local n = c0 + c1 + c2 + c3, c[3], k
	If n = 0 Then Return
	If n = 4 Then LandQuad cx - size / 2, cz - size / 2, cx + size / 2, cz + size / 2, y + high : Return
	c[0] = c0 : c[1] = c1 : c[2] = c2 : c[3] = c3
	If n = 3
		For k = 0 To 3 : If c[k] = 0 Then LandPiece 2, (k + 2) Mod 4, cx, cz, size, y, high
		Next
	ElseIf n = 2 And c0 <> c2
		For k = 0 To 3 : If c[k] And c[(k + 1) Mod 4] Then LandPiece 0, k, cx, cz, size, y, high
		Next
	Else
		For k = 0 To 3 : If c[k] Then LandPiece 1, k, cx, cz, size, y, high
		Next
	EndIf
End Function

Function IsMesa%(x, z)
	If InMap(x, z) = 0 Then Return 0
	Return RockH(x, z) > 0
End Function

; Nodes lie every half tile: odd ones in the middle of a tile, even ones on the border between two. A node is high when
; every tile that touches it is mesa, so that the foot of a cliff never leaves the rock's own tiles.
Function MesaNode%(i, j)
	Local x1 = (i - 1) / 2, x2 = x1, z1 = (j - 1) / 2, z2 = z1
	If i Mod 2 = 0 Then x2 = i / 2 : x1 = x2 - 1
	If j Mod 2 = 0 Then z2 = j / 2 : z1 = z2 - 1
	Return IsMesa(x1, z1) And IsMesa(x2, z1) And IsMesa(x1, z2) And IsMesa(x2, z2)
End Function

; How far outside the map the tile corner (x, z) lies, 0 inside (corners run 0..MAP_N).
Function OutsideBy#(x, z)
	Local dx = 0, dz = 0
	If x < 0 Then dx = -x
	If x > MAP_N Then dx = x - MAP_N
	If z < 0 Then dz = -z
	If z > MAP_N Then dz = z - MAP_N
	Return Sqr(dx * dx + dz * dz)
End Function

; The canyon wall: its level (0 floor, 1, 2, 3) at the tile corner (x, z).
Function CanyonLevel%(x, z)
	Local d# = OutsideBy(x, z)
	If d < 1 Then Return 0
	d = d - 3.2 * Noise(x, z, 4.5, 5)
	If d > 8.5 Then Return 3
	If d > 4.2 Then Return 2
	If d > 0.4 Then Return 1
	Return 0
End Function

Dim CanyonNode(MAP_N + 2 * RING + 1, MAP_N + 2 * RING + 1)

Function BuildLand()
	Local x, z, i, j, t, h#
	ReadPieces()
	LandMesh = CreateMesh(ViewRoot)
	LandSurf = CreateSurface(LandMesh)
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			FloorQuad x - 0.5, z - 0.5, x, z : FloorQuad x, z - 0.5, x + 0.5, z
			FloorQuad x - 0.5, z, x, z + 0.5 : FloorQuad x, z, x + 0.5, z + 0.5
			If RockH(x, z) > 0
				h = RockH(x, z)
				For i = 2 * x To 2 * x + 1
					For j = 2 * z To 2 * z + 1
						LandCell MesaNode(i + 1, j + 1), MesaNode(i, j + 1), MesaNode(i, j), MesaNode(i + 1, j), i * 0.5 - 0.25, j * 0.5 - 0.25, 0.5, 0, h
					Next
				Next
			EndIf
		Next
	Next
	For x = 0 To MAP_N + 2 * RING
		For z = 0 To MAP_N + 2 * RING : CanyonNode(x, z) = CanyonLevel(x - RING, z - RING) : Next
	Next
	For x = 0 To MAP_N + 2 * RING - 1
		For z = 0 To MAP_N + 2 * RING - 1
			If x < RING Or z < RING Or x >= MAP_N + RING Or z >= MAP_N + RING
				i = CanyonNode(x, z) + CanyonNode(x + 1, z) + CanyonNode(x, z + 1) + CanyonNode(x + 1, z + 1)
				If i = 0 Or (CanyonNode(x, z) = 0 Or CanyonNode(x + 1, z) = 0 Or CanyonNode(x, z + 1) = 0 Or CanyonNode(x + 1, z + 1) = 0)
					FloorQuad x - RING - 0.5, z - RING - 0.5, x - RING + 0.5, z - RING + 0.5
				EndIf
				For t = 1 To 3
					; a level's top is drawn only where no higher level covers it whole
					If t = 3 Or CanyonNode(x, z) <= t Or CanyonNode(x + 1, z) <= t Or CanyonNode(x, z + 1) <= t Or CanyonNode(x + 1, z + 1) <= t
						LandCell CanyonNode(x + 1, z + 1) >= t, CanyonNode(x, z + 1) >= t, CanyonNode(x, z) >= t, CanyonNode(x + 1, z) >= t, x - RING, z - RING, 1, (t - 1) * 1.1, 1.1
					EndIf
				Next
			EndIf
		Next
	Next
	EntityFX LandMesh, 2
End Function

; ---- Rocks, craters and stones from the kit, painted in the theme's colours ----

; Paints the surfaces of a kit model: one letter each, D dark, M middle, L light, R a rut, H hidden, K as it is.
Function PaintKit(name$, code$)
	Local m = LoadKit(name), s, b, k#
	For s = 1 To CountSurfaces(m)
		If Mid(code, s, 1) <> "K"
			b = CreateBrush()
			Select Mid(code, s, 1)
				Case "D" : BrushColor b, CliffR, CliffG, CliffB
				Case "M" : BrushColor b, (GroundR + CliffR) / 2, (GroundG + CliffG) / 2, (GroundB + CliffB) / 2
				Case "R" : BrushColor b, GroundR * 0.4 + CliffR * 0.5, GroundG * 0.4 + CliffG * 0.5, GroundB * 0.4 + CliffB * 0.5
				Case "H" : BrushAlpha b, 0
				Case "L" : k = 1.06 : BrushColor b, GroundR * k, GroundG * k, GroundB * k
			End Select
			PaintSurface GetSurface(m, s), b
			FreeBrush b
		EndIf
	Next
End Function

Function PaintTheme()
	PaintKit "rock", "LM" : PaintKit "rock_largeA", "LM" : PaintKit "rock_largeB", "LM"
	PaintKit "rocks_smallA", "M" : PaintKit "rocks_smallB", "M"
	PaintKit "rock_crystals", "LKM" : PaintKit "rock_crystalsLargeA", "LKM" : PaintKit "rock_crystalsLargeB", "LKM"
	PaintKit "meteor", "M" : PaintKit "meteor_detailed", "M" : PaintKit "meteor_half", "M"
	PaintKit "crater", "DL" : PaintKit "craterLarge", "DL"
	; a road piece is only its ruts: the floor shows through the rest
	PaintKit "terrain_roadStraight", "RH" : PaintKit "terrain_roadCorner", "RH" : PaintKit "terrain_roadEnd", "RH"
	PaintKit "terrain_roadSplit", "RH" : PaintKit "terrain_roadCross", "RH"
End Function

; A kit model standing on the land at (x, z), turned and scaled.
Function Prop%(name$, x#, y#, z#, yaw#, sx#, sy#)
	Local e = KitInstance(name, ViewRoot)
	PositionEntity e, x, y, z
	RotateEntity e, 0, yaw, 0
	ScaleEntity e, sx, sy, sx
	Return e
End Function

Dim Pebble(MAP_N - 1, MAP_N - 1)        ; loose stones on a tile, taken away when something is built there

Function BuildProps()
	Local x, z, h#, yaw#, e, y#, name$, lv
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			h = Hash01(x, z, 21) : yaw = Hash01(x, z, 22) * 360 : Pebble(x, z) = 0
			If Tile(x, z) = T_ROCK
				y = RockH(x, z)
				Select RockLook(x, z)
					Case LOOK_BOULDERS
						If h < 0.35
							Prop "rock_largeA", x, 0, z, yaw, 1.05, 1 + h
						ElseIf h < 0.7
							Prop "rock_largeB", x, 0, z, yaw, 1.05, 0.8 + h
						ElseIf h < 0.85
							Prop "meteor_detailed", x, -0.05, z, yaw, 0.85, 0.85
						Else
							Prop "rock", x, 0, z, yaw, 1.2, 1.3
						EndIf
					Case LOOK_CRYSTALS
						If h < 0.5 Then Prop "rock_crystalsLargeA", x, 0, z, yaw, 1, 1.3 Else Prop "rock_crystalsLargeB", x, 0, z, yaw, 1, 1.2
					Default
						; on the flat top of a mesa
						If MesaNode(2 * x + 1, 2 * z + 1) And h < 0.5
							If h < 0.12
								Prop "rock", x, y, z, yaw, 0.55, 0.7
							ElseIf h < 0.25
								Prop "rocks_smallA", x, y, z, yaw, 0.6, 0.9
							ElseIf h < 0.31
								Prop "rock_crystals", x, y, z, yaw, 0.55, 0.7
							ElseIf h < 0.36
								Prop "meteor_half", x, y, z, yaw, 0.4, 0.4
							EndIf
						EndIf
				End Select
			ElseIf Tile(x, z) = T_CRATER
				If h < 0.45
					Prop "craterLarge", x, 0, z, yaw, 1.08, 0.9
				ElseIf h < 0.6
					Prop "craterLarge", x, 0, z, yaw, 1.08, 0.8
					Prop "meteor", x, -0.02, z, yaw, 0.3, 0.3
				ElseIf h < 0.8
					Prop "crater", x - 0.12, 0, z + 0.08, yaw, 1.35, 1.2
					Prop "crater", x + 0.28, 0, z - 0.3, yaw + 60, 0.6, 0.6
				Else
					Prop "crater", x + 0.1, 0, z + 0.1, yaw, 1.6, 1.3
					Prop "rocks_smallB", x - 0.2, 0, z - 0.25, yaw, 0.5, 0.6
				EndIf
			ElseIf Deposit(x, z) <> 0
				MakeDeposit x, z, Deposit(x, z)
			ElseIf PadDistance(x, z) > 2 And h < 0.16
				If h < 0.015
					Pebble(x, z) = Prop("bones", x + 0.15, 0, z - 0.1, yaw, 0.55, 0.55)
				ElseIf h < 0.09
					Pebble(x, z) = Prop("rocks_smallA", x + 0.1, 0, z + 0.1, yaw, 0.55, 0.6)
				Else
					Pebble(x, z) = Prop("rocks_smallB", x - 0.1, 0, z + 0.05, yaw, 0.6, 0.5)
				EndIf
			EndIf
		Next
	Next
	; the canyon: boulders and crystals on its steps
	For x = -RING + 1 To MAP_N + RING - 1
		For z = -RING + 1 To MAP_N + RING - 1
			If OutsideBy(x, z) > 0 And Hash01(x, z, 23) < 0.14
				lv = CanyonLevel(x, z)
				; only where the ground is level around
				If CanyonLevel(x - 1, z) = lv And CanyonLevel(x + 1, z) = lv And CanyonLevel(x, z - 1) = lv And CanyonLevel(x, z + 1) = lv
					h = Hash01(x, z, 24) : yaw = Hash01(x, z, 25) * 360 : y = lv * 1.1
					If h < 0.3
						name = "rock_largeA"
					ElseIf h < 0.55
						name = "rock_largeB"
					ElseIf h < 0.75
						name = "rock"
					ElseIf h < 0.83
						name = "meteor_half"
					ElseIf h < 0.92
						name = "rock_crystalsLargeB"
					Else
						name = "craterLarge"
					EndIf
					Prop name, x - 0.5, y, z - 0.5, yaw, 1 + 0.9 * Hash01(x, z, 26), 1 + 0.9 * Hash01(x, z, 27)
				EndIf
			EndIf
		Next
	Next
End Function

; Stones make way for what is built on their tile.
Function SyncPebbles()
	Local x, z
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			If Pebble(x, z) <> 0 Then If Occupant(x, z) <> 0 Or RoadMask(x, z) <> 0 Then FreeEntity Pebble(x, z) : Pebble(x, z) = 0
		Next
	Next
End Function

; ---- Deposits ----

Dim DepositEnt(MAP_N - 1, MAP_N - 1)

Function ResourceR%(res)
	If res = RES_ICE Then Return 150
	If res = RES_ORE Then Return 226
	Return 196
End Function
Function ResourceG%(res)
	If res = RES_ICE Then Return 222
	If res = RES_ORE Then Return 130
	Return 92
End Function
Function ResourceB%(res)
	If res = RES_ICE Then Return 255
	If res = RES_ORE Then Return 44
	Return 250
End Function

; Adds a shard (a five-sided spike, or a lump of ore) to the mesh of a cluster.
Dim ShardMesh(3)
Function Shard(res, cluster, x#, y#, z#, w#, h#, pitch#, yaw#, roll#)
	If ShardMesh(res) = 0
		If res = RES_ORE Then ShardMesh(res) = CreateSphere(3) Else ShardMesh(res) = CreateCone(5)
		UpdateFlat ShardMesh(res)
		HideEntity ShardMesh(res)
	EndIf
	Local m = CopyMesh(ShardMesh(res))
	ScaleMesh m, w, h, w
	RotateMesh m, pitch, yaw, roll
	PositionMesh m, x, y, z
	AddMesh m, cluster
	FreeEntity m
End Function

; Flat facets: every triangle gets vertices and a normal of its own.
Function UpdateFlat(m)
	Local s = GetSurface(m, 1), n = CountTriangles(s), t, k, v, i
	Local tmp = CreateBank(n * 36)
	For t = 0 To n - 1
		For k = 0 To 2
			v = TriangleVertex(s, t, k)
			PokeFloat tmp, t * 36 + k * 12, VertexX(s, v) : PokeFloat tmp, t * 36 + k * 12 + 4, VertexY(s, v) : PokeFloat tmp, t * 36 + k * 12 + 8, VertexZ(s, v)
		Next
	Next
	ClearSurface s
	Local p#[8], ux#, uy#, uz#, vx#, vy#, vz#, nx#, ny#, nz#, l#
	For t = 0 To n - 1
		For i = 0 To 8 : p[i] = PeekFloat(tmp, t * 36 + i * 4) : Next
		ux = p[3] - p[0] : uy = p[4] - p[1] : uz = p[5] - p[2] : vx = p[6] - p[0] : vy = p[7] - p[1] : vz = p[8] - p[2]
		nx = uy * vz - uz * vy : ny = uz * vx - ux * vz : nz = ux * vy - uy * vx : l = Sqr(nx * nx + ny * ny + nz * nz)
		If l > 0
			For k = 0 To 2
				v = AddVertex(s, p[k * 3], p[k * 3 + 1], p[k * 3 + 2]) : VertexNormal s, v, nx / l, ny / l, nz / l
			Next
			AddTriangle s, v - 2, v - 1, v
		EndIf
	Next
	FreeBank tmp
End Function

; The crystals of a deposit as one mesh: a spray of ice spikes, a heap of ore lumps, or a cluster of crystal shards.
; There are a few of each and the deposits share them, so that a field of them (and its shadow) draws quickly.
Const CLUSTER_KINDS = 4
Dim ClusterMesh(3, CLUSTER_KINDS)

Function Cluster%(res, kind)
	Local m, i, a#, r#, h#, n
	If ClusterMesh(res, kind) <> 0 Then Return ClusterMesh(res, kind)
	m = CreateMesh()
	; one more kind: the lumps that lie around the drill of an extractor
	If kind = CLUSTER_KINDS
		For i = 0 To 4 : Shard res, m, Cos(i * 72) * 0.16, 0, Sin(i * 72) * 0.16, 0.06, 0.07, i * 40, i * 72, 0
		Next
	EndIf
	Select res * (kind < CLUSTER_KINDS)
		Case RES_ICE
			n = 7
			For i = 0 To n - 1
				a = i * 360.0 / n + Hash01(kind, res, 40 + i) * 30 : r = 0.12 + 0.2 * Hash01(kind, res, 50 + i)
				If i = 0 Then r = 0
				h = 0.36 - r * 0.6 + 0.12 * Hash01(kind, res, 60 + i)
				Shard res, m, Cos(a) * r, h * 0.8, Sin(a) * r, 0.09 + 0.04 * Hash01(kind, res, 70 + i), h, Sin(a) * 22 * r / 0.3, a, -Cos(a) * 22 * r / 0.3
			Next
		Case RES_ORE
			For i = 0 To 8
				a = i * 137.5 : r = 0.06 + 0.036 * i
				Shard res, m, Cos(a) * r, 0.3 - 0.028 * i, Sin(a) * r, 0.07 + 0.035 * Hash01(kind, res, 60 + i), 0.08, 20 * i, a, 0
			Next
		Case RES_CRYSTAL
			For i = 0 To 5
				a = i * 72 + 20 * Hash01(kind, res, 40 + i) : r = 0.17
				If i = 0 Then r = 0
				h = 0.34 - r * 0.6 + 0.12 * Hash01(kind, res, 60 + i)
				Shard res, m, Cos(a) * r, h * 0.85, Sin(a) * r, 0.075, h, Sin(a) * 24 * r / 0.2, a, -Cos(a) * 24 * r / 0.2
			Next
	End Select
	EntityColor m, ResourceR(res), ResourceG(res), ResourceB(res)
	EntityShininess m, 0.4
	HideEntity m
	ClusterMesh(res, kind) = m
	Return m
End Function

Function MakeDeposit(x, z, res)
	Local root = InView(CreatePivot()), e
	PositionEntity root, x, 0, z
	RotateEntity root, 0, Hash01(x, z, 31) * 360, 0
	DepositEnt(x, z) = root
	e = CopyEntityInstance(Cluster(res, Int(Hash01(x, z, 32) * 997) Mod CLUSTER_KINDS), root)
	ShowEntity e
	If res = RES_ORE Then e = KitInstance("rock", root) : ScaleEntity e, 0.95, 0.75, 0.95
	If res = RES_CRYSTAL Then e = KitInstance("rocks_smallB", root) : ScaleEntity e, 0.9, 1.2, 0.9
End Function

; ---- The grid shown while a tool is in hand ----

Global GridMesh = 0

Function BuildGrid()
	Local i, s, v, w# = 0.014, n = MAP_N
	GridMesh = CreateMesh(ViewRoot)
	s = CreateSurface(GridMesh)
	For i = 0 To n
		v = AddVertex(s, i - 0.5 - w, 0, n - 0.5) : AddVertex s, i - 0.5 + w, 0, n - 0.5 : AddVertex s, i - 0.5 + w, 0, -0.5 : AddVertex s, i - 0.5 - w, 0, -0.5
		AddTriangle s, v, v + 1, v + 2 : AddTriangle s, v + 2, v + 3, v
		v = AddVertex(s, -0.5, 0, i - 0.5 + w) : AddVertex s, n - 0.5, 0, i - 0.5 + w : AddVertex s, n - 0.5, 0, i - 0.5 - w : AddVertex s, -0.5, 0, i - 0.5 - w
		AddTriangle s, v, v + 1, v + 2 : AddTriangle s, v + 2, v + 3, v
	Next
	EntityFX GridMesh, 1
	EntityColor GridMesh, 255, 255, 255
	EntityAlpha GridMesh, 0.2
	PositionEntity GridMesh, 0, 0.03, 0
	EntityCastShadows GridMesh, 0
	HideEntity GridMesh
End Function
