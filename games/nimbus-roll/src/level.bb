; level.bb - reading a level file, building its floating labyrinth, and the moving parts.
; The file format is described in levels/FORMAT.md.

Const MAXC = 64, MAXR = 64
Dim MapT(MAXC + 1, MAXR + 1)      ; the cell's type character (Asc), 0 = empty
Dim MapH(MAXC + 1, MAXR + 1)      ; the cell's height in steps
Global MapW = 0, MapRows = 0

; Level settings
Global LvlName$ = "", LvlPar# = 60, LvlMusic$ = "level1", LvlSky = 0, LvlCamYaw# = 0, LvlLives = 3
Global LvlNumber = 0
Global LvlMinY# = 0, LvlMaxY# = 0, LvlCX# = 0, LvlCZ# = 0, LvlSpan# = 20
Global StartX#, StartY#, StartZ#
Global GemsTotal = 0

; Entities of the level
Global LevelRoot = 0, LevelMesh = 0, IceMesh = 0, LevelLight = 0
Global TemplateStalactite = 0

; Thing kinds
Const K_MOVER = 1, K_SPINNER = 2, K_SWEEPER = 3, K_PISTON = 4, K_FAN = 5, K_BUMPER = 6, K_GEM = 7, K_CHECK = 8
Const K_GOAL = 9, K_TELE = 10, K_EXIT = 11, K_SWITCH = 12, K_DOOR = 13, K_CHANGER = 14, K_CRUMBLE = 15, K_HINT = 16
Const K_START = 17

Type Thing
	Field kind
	Field ent, ent2, ent3
	Field x#, y#, z#            ; base position (world)
	Field dx#, dy#, dz#         ; mover: travel; fan: direction
	Field period#, phase#
	Field length#, speed#
	Field dir                   ; piston/fan direction, switch/door group, changer kind, teleport letter
	Field state, t#
	Field cx#, cy#, cz#         ; current position (moving things)
	Field ang#, dang#           ; current angle and change this step
	Field mx#, my#, mz#         ; move this step
	Field text$
	Field r#                    ; radius (hints, bumpers)
End Type

; Autopilot route
Type Waypoint
	Field x#, z#, jump, wait#, speed#, tol#
	Field align, ride                  ; a: wait for the moving part; m: the waypoint rides a mover
	Field mover.Thing
End Type

Function CellX#(c#)
	Return c * CELL
End Function

Function CellZ#(r#)
	Return -r * CELL
End Function

Function HeightOf#(h#)
	Return h * HSTEP
End Function

Function HeightChar(ch$)
	a = Asc(ch)
	If a >= 48 And a <= 57 Then Return a - 48
	If a >= 97 And a <= 122 Then Return a - 97 + 10
	Return 0
End Function

; ---------------------------------------------------------------------------------------------------------------
; Reading

; Reads the name and description of every level for the menus.
Function ReadLevelNames()
	For n = 1 To LEVEL_COUNT
		LevelName(n) = "Level " + n
		LevelBlurb(n) = ""
		f = ReadFile(LevelFile(n))
		If f
			While Not Eof(f)
				l$ = Trim(ReadLine(f))
				If Lower(Left(l, 5)) = "name " Then LevelName(n) = Trim(Mid(l, 6))
				If Lower(Left(l, 6)) = "intro " Then LevelBlurb(n) = Trim(Mid(l, 7))
				If Lower(l) = "map" Then Exit
			Wend
			CloseFile f
		EndIf
	Next
End Function

Function LevelFile$(n)
	If n = 99 Then Return "levels/testbed.txt"
	If n < 10 Then Return "levels/level0" + n + ".txt"
	Return "levels/level" + n + ".txt"
End Function

; A word of a line, counted from 1; "" past the end.
Function Word$(l$, n)
	i = 1 : count = 0 : ln = Len(l)
	While i <= ln
		While i <= ln And (Mid(l, i, 1) = " " Or Mid(l, i, 1) = Chr(9))
			i = i + 1
		Wend
		If i > ln Then Return ""
		j = i
		While j <= ln And Mid(l, j, 1) <> " " And Mid(l, j, 1) <> Chr(9)
			j = j + 1
		Wend
		count = count + 1
		If count = n Then Return Mid(l, i, j - i)
		i = j
	Wend
	Return ""
End Function

; Everything after the first n words.
Function RestAfter$(l$, n)
	i = 1 : count = 0 : ln = Len(l)
	While i <= ln And count < n
		While i <= ln And Mid(l, i, 1) = " "
			i = i + 1
		Wend
		While i <= ln And Mid(l, i, 1) <> " "
			i = i + 1
		Wend
		count = count + 1
	Wend
	Return Trim(Mid(l, i))
End Function

Function LoadLevelFile(n)
	LvlNumber = n
	LvlName = "Level " + n : LvlPar = 60 : LvlMusic = "level1" : LvlSky = 0 : LvlCamYaw = 0 : LvlLives = 3
	For c = 0 To MAXC + 1
		For r = 0 To MAXR + 1
			MapT(c, r) = 0 : MapH(c, r) = 0
		Next
	Next
	MapW = 0 : MapRows = 0
	f = ReadFile(LevelFile(n))
	If Not f Then RuntimeError "Cannot read " + LevelFile(n)
	inMap = False
	While Not Eof(f)
		raw$ = ReadLine(f)
		l$ = Trim(raw)
		If inMap
			If Lower(l) = "end"
				inMap = False
			Else
				ParseMapRow(raw)
			EndIf
		Else
			If l <> "" And Left(l, 1) <> ";"
				ParseLevelLine(l)
				If Lower(l) = "map" Then inMap = True
			EndIf
		EndIf
	Wend
	CloseFile f
End Function

Function ParseMapRow(raw$)
	r = MapRows + 1
	If r > MAXR Then RuntimeError "Level map has too many rows"
	; a row may start with spaces in the file only if every row does: cells are 3 characters apart
	c = 0
	i = 1
	While i <= Len(raw)
		c = c + 1
		t$ = Mid(raw, i, 1)
		h$ = Mid(raw, i + 1, 1)
		If c > MAXC Then RuntimeError "Level map is too wide"
		If t <> "." And t <> " " And t <> ""
			MapT(c, r) = Asc(t)
			MapH(c, r) = HeightChar(h)
		EndIf
		If c > MapW Then MapW = c
		i = i + 3
	Wend
	MapRows = r
End Function

Function ParseLevelLine(l$)
	k$ = Lower(Word(l, 1))
	Select k
		Case "name" : LvlName = RestAfter(l, 1)
		Case "par" : LvlPar = Float(Word(l, 2))
		Case "music" : LvlMusic = Word(l, 2)
		Case "sky" : LvlSky = Int(Word(l, 2))
		Case "camera" : LvlCamYaw = Float(Word(l, 2))
		Case "lives" : LvlLives = Int(Word(l, 2))
		Case "mover"
			t.Thing = New Thing
			t\kind = K_MOVER
			t\x = CellX(Float(Word(l, 2))) : t\z = CellZ(Float(Word(l, 3))) : t\y = HeightOf(Float(Word(l, 4)))
			t\dx = Float(Word(l, 5)) * CELL : t\dz = -Float(Word(l, 6)) * CELL : t\dy = Float(Word(l, 7)) * HSTEP
			t\period = Float(Word(l, 8)) : t\phase = Float(Word(l, 9))
			t\length = Float(Word(l, 10)) : t\speed = Float(Word(l, 11))   ; size in cells (x, z)
			If t\length <= 0 Then t\length = 1
			If t\speed <= 0 Then t\speed = 1
			If t\period <= 0 Then t\period = 4
		Case "spinner", "sweeper"
			t.Thing = New Thing
			If k = "spinner" Then t\kind = K_SPINNER Else t\kind = K_SWEEPER
			t\x = CellX(Float(Word(l, 2))) : t\z = CellZ(Float(Word(l, 3))) : t\y = HeightOf(Float(Word(l, 4)))
			t\length = Float(Word(l, 5)) : t\speed = Float(Word(l, 6)) : t\ang = Float(Word(l, 7))
			If t\length <= 0 Then t\length = 3
		Case "piston"
			t.Thing = New Thing
			t\kind = K_PISTON
			t\x = CellX(Float(Word(l, 2))) : t\z = CellZ(Float(Word(l, 3))) : t\y = HeightOf(Float(Word(l, 4)))
			DirOf(t, Word(l, 5))
			t\period = Float(Word(l, 6)) : t\phase = Float(Word(l, 7))
			If t\period <= 0 Then t\period = 3
		Case "fan"
			t.Thing = New Thing
			t\kind = K_FAN
			t\x = CellX(Float(Word(l, 2))) : t\z = CellZ(Float(Word(l, 3))) : t\y = HeightOf(Float(Word(l, 4)))
			DirOf(t, Word(l, 5))
			t\length = Float(Word(l, 6)) * CELL : t\speed = Float(Word(l, 7))
			If t\length <= 0 Then t\length = 3 * CELL
			If t\speed <= 0 Then t\speed = 20
		Case "hint"
			t.Thing = New Thing
			t\kind = K_HINT
			t\x = CellX(Float(Word(l, 2))) : t\z = CellZ(Float(Word(l, 3))) : t\r = Float(Word(l, 4)) * CELL
			t\text = RestAfter(l, 4)
		Case "wp"
			w.Waypoint = New Waypoint
			w\x = CellX(Float(Word(l, 2))) : w\z = CellZ(Float(Word(l, 3)))
			w\speed = 7 : w\tol = 0.6
			For i = 4 To 8
				fl$ = Lower(Word(l, i))
				If fl = "j" Then w\jump = 1
				If Left(fl, 1) = "w" Then w\wait = Float(Mid(fl, 2))
				If Left(fl, 1) = "s" Then w\speed = Float(Mid(fl, 2))
				If Left(fl, 1) = "t" Then w\tol = Float(Mid(fl, 2))
				If fl = "a" Then w\align = 1
				If fl = "m" Then w\ride = 1
			Next
	End Select
End Function

; Direction words: n (north, -row, +z), s, e (+x), w, u (up).
Function DirOf(t.Thing, d$)
	t\dx = 0 : t\dy = 0 : t\dz = 0
	Select Lower(d)
		Case "n" : t\dz = 1
		Case "s" : t\dz = -1
		Case "e" : t\dx = 1
		Case "w" : t\dx = -1
		Case "u" : t\dy = 1
		Default : t\dz = 1
	End Select
End Function

; ---------------------------------------------------------------------------------------------------------------
; Building the static labyrinth

; Whether a cell is a full column of rock (floor, wall, ice, ramps and floor-like cells). Bridges and crumbling
; tiles are not: their neighbours show their sides.
Function IsColumn(c, r)
	If c < 1 Or r < 1 Or c > MapW Or r > MapRows Then Return False
	t = MapT(c, r)
	If t = 0 Then Return False
	ch$ = Chr(t)
	If ch = "=" Or ch = "|" Or ch = "+" Or ch = "x" Then Return False
	Return True
End Function

Function IsWall(c, r)
	If c < 1 Or r < 1 Or c > MapW Or r > MapRows Then Return False
	Return MapT(c, r) = Asc("#")
End Function

; Height of a corner of a cell's top: corner 0 = south-west, 1 = north-west, 2 = north-east, 3 = south-east.
Function CornerTop#(c, r, corner)
	h# = MapH(c, r) * HSTEP
	ch$ = Chr(MapT(c, r))
	If ch = "#" Then Return h + WALL_H
	rise# = 0 : north = (corner = 1 Or corner = 2) : east = (corner = 2 Or corner = 3)
	Select ch
		Case "n" : If north Then rise = HSTEP
		Case "s" : If Not north Then rise = HSTEP
		Case "e" : If east Then rise = HSTEP
		Case "w" : If Not east Then rise = HSTEP
		Case "^" : If north Then rise = HSTEP * 2
		Case "v" : If Not north Then rise = HSTEP * 2
		Case ">" : If east Then rise = HSTEP * 2
		Case "<" : If Not east Then rise = HSTEP * 2
	End Select
	Return h + rise
End Function

Function CellBottom#(c, r)
	Return MapH(c, r) * HSTEP - SLAB
End Function

Function BuildLevel()
	LevelRoot = CreatePivot()
	LevelMesh = CreateMesh(LevelRoot)
	sTop = CreateSurface(LevelMesh)       ; stone tops
	sSide = CreateSurface(LevelMesh)      ; rock sides and undersides
	sWall = CreateSurface(LevelMesh)      ; maze walls
	sBridge = CreateSurface(LevelMesh)    ; wooden bridges
	sTop2 = CreateSurface(LevelMesh)      ; ramps
	IceMesh = CreateMesh(LevelRoot)
	sIce = CreateSurface(IceMesh)
	sIceSide = CreateSurface(IceMesh)

	b = CreateBrush() : BrushTexture b, TexStone : BrushColor b, 225, 215, 200 : PaintSurface sTop, b : FreeBrush b
	b = CreateBrush() : BrushTexture b, TexRock : PaintSurface sSide, b : FreeBrush b
	b = CreateBrush() : BrushTexture b, TexWall : PaintSurface sWall, b : FreeBrush b
	b = CreateBrush() : BrushTexture b, TexWood : PaintSurface sBridge, b : FreeBrush b
	b = CreateBrush() : BrushTexture b, TexStone2 : BrushColor b, 215, 222, 232 : PaintSurface sTop2, b : FreeBrush b
	b = CreateBrush() : BrushTexture b, TexIce : BrushShininess b, 0.8 : PaintSurface sIce, b : FreeBrush b
	b = CreateBrush() : BrushTexture b, TexRock : PaintSurface sIceSide, b : FreeBrush b

	LvlMinY = 1000 : LvlMaxY = -1000
	minX# = 1000 : maxX# = -1000 : minZ# = 1000 : maxZ# = -1000
	For r = 1 To MapRows
		For c = 1 To MapW
			t = MapT(c, r)
			If t <> 0
				ch$ = Chr(t)
				x0# = c * CELL - CELL / 2 : x1# = x0 + CELL
				z1# = -r * CELL + CELL / 2 : z0# = z1 - CELL
				If x0 < minX Then minX = x0
				If x1 > maxX Then maxX = x1
				If z0 < minZ Then minZ = z0
				If z1 > maxZ Then maxZ = z1
				h# = MapH(c, r) * HSTEP
				If h - SLAB < LvlMinY Then LvlMinY = h - SLAB
				If h > LvlMaxY Then LvlMaxY = h
				If ch = "=" Or ch = "|" Or ch = "+"
					If ch = "=" Or ch = "+" Then Beam(sBridge, x0, z0 + CELL / 2 - 0.4, x1, z0 + CELL / 2 + 0.4, h, 0)
					If ch = "|" Or ch = "+" Then Beam(sBridge, x0 + CELL / 2 - 0.4, z0, x0 + CELL / 2 + 0.4, z1, h, 1)
				ElseIf ch <> "x"
					If ch = "i"
						top = sIce : side = sIceSide
					ElseIf ch = "#"
						top = sWall : side = sWall
					ElseIf Instr("nsew^v<>", ch) > 0
						top = sTop2 : side = sSide
					Else
						top = sTop : side = sSide
					EndIf
					BuildColumn(c, r, top, side, x0, x1, z0, z1)
				EndIf
				PlaceCellThing(c, r, ch, x0 + CELL / 2, h, z0 + CELL / 2)
			EndIf
		Next
	Next
	LvlCX = (minX + maxX) / 2 : LvlCZ = (minZ + maxZ) / 2
	LvlSpan = Sqr((maxX - minX) ^ 2 + (maxZ - minZ) ^ 2) / 2 + 10

	UpdateNormals LevelMesh
	UpdateNormals IceMesh
	EntityBody LevelMesh, 0
	EntityFriction LevelMesh, 0.9
	EntityPickMode LevelMesh, 2
	If CountVertices(sIce) > 0
		EntityBody IceMesh, 0
		EntityFriction IceMesh, 0.0
		EntityPickMode IceMesh, 2
	EndIf

	BuildThings()
	BuildStalactites()
	If AutoTest Then CheckRoute()
End Function

; Warns (debug log) about waypoints over empty cells that no moving part serves: a slip in a level file.
Function CheckRoute()
	n = 0
	For w.Waypoint = Each Waypoint
		n = n + 1
		c = Int(w\x / CELL) : r = Int(-w\z / CELL)
		empty = True
		If c >= 1 And r >= 1 And c <= MapW And r <= MapRows Then If MapT(c, r) <> 0 Then empty = False
		If empty And w\ride = 0
			served = False
			For t.Thing = Each Thing
				If t\kind = K_MOVER Or t\kind = K_SPINNER Then If (t\x - w\x) ^ 2 + (t\z - w\z) ^ 2 < 2.5 * 2.5 Then served = True
			Next
			If Not served Then DebugLog "level " + LvlNumber + ": waypoint " + n + " (" + c + "," + r + ") is over an empty cell"
		EndIf
	Next
End Function

; A column of rock under the cell's top, with sides where the neighbours do not cover it.
Function BuildColumn(c, r, top, side, x0#, x1#, z0#, z1#)
	hsw# = CornerTop(c, r, 0) : hnw# = CornerTop(c, r, 1) : hne# = CornerTop(c, r, 2) : hse# = CornerTop(c, r, 3)
	bot# = CellBottom(c, r)
	; top: clockwise from above: sw, nw, ne, se
	Quad(top, x0, hsw, z0, x0, hnw, z1, x1, hne, z1, x1, hse, z0)
	; underside, seen from below: sw, se, ne, nw
	Quad(side, x0, bot, z0, x1, bot, z0, x1, bot, z1, x0, bot, z1, 1, 0.6)
	; each side as seen from outside: a is its left edge, b its right; na/nb the neighbour's corners there
	SideFace(side, c - 1, r, x0, z1, x0, z0, hnw, hsw, bot, 2, 3)     ; west
	SideFace(side, c + 1, r, x1, z0, x1, z1, hse, hne, bot, 0, 1)     ; east
	SideFace(side, c, r - 1, x1, z1, x0, z1, hne, hnw, bot, 3, 0)     ; north
	SideFace(side, c, r + 1, x0, z0, x1, z0, hsw, hse, bot, 1, 2)     ; south
End Function

; One side of a column, from left edge (ax,az) to right edge (bx,bz) as seen from outside. ta/tb are this cell's
; top at those edges; na/nb name the neighbour's corners at the same points.
Function SideFace(s, nc, nr, ax#, az#, bx#, bz#, ta#, tb#, bot#, na, nb)
	If IsColumn(nc, nr)
		nta# = CornerTop(nc, nr, na) : ntb# = CornerTop(nc, nr, nb)
		nbot# = CellBottom(nc, nr)
		; the part above the neighbour's top
		If ta > nta + 0.001 Or tb > ntb + 0.001
			la# = nta : If la < bot Then la = bot
			lb# = ntb : If lb < bot Then lb = bot
			If la > ta Then la = ta
			If lb > tb Then lb = tb
			uvh# = (ta - la + tb - lb) / 2 / CELL
			Quad(s, ax, la, az, ax, ta, az, bx, tb, bz, bx, lb, bz, 1, uvh)
		EndIf
		; the part below the neighbour's bottom
		If bot < nbot - 0.001
			hi# = nbot : If hi > ta Then hi = ta
			Quad(s, ax, bot, az, ax, hi, az, bx, hi, bz, bx, bot, bz, 1, (hi - bot) / CELL)
		EndIf
	Else
		Quad(s, ax, bot, az, ax, ta, az, bx, tb, bz, bx, bot, bz, 1, ((ta + tb) / 2 - bot) / CELL)
	EndIf
End Function

; A narrow wooden beam with its top at h. along = 0: runs along x; 1: along z.
Function Beam(s, x0#, z0#, x1#, z1#, h#, along)
	bot# = h - 0.3
	If along = 0 Then us# = 1 : vs# = 0.4 Else us# = 0.4 : vs# = 1
	Quad(s, x0, h, z0, x0, h, z1, x1, h, z1, x1, h, z0, us, vs)
	Quad(s, x0, bot, z0, x1, bot, z0, x1, bot, z1, x0, bot, z1, us, vs)
	Quad(s, x0, bot, z0, x0, h, z0, x1, h, z0, x1, bot, z0, 1, 0.15)     ; south
	Quad(s, x1, bot, z1, x1, h, z1, x0, h, z1, x0, bot, z1, 1, 0.15)     ; north
	Quad(s, x0, bot, z1, x0, h, z1, x0, h, z0, x0, bot, z0, 1, 0.15)     ; west
	Quad(s, x1, bot, z0, x1, h, z0, x1, h, z1, x1, bot, z1, 1, 0.15)     ; east
	If bot - 0.4 < LvlMinY Then LvlMinY = bot - 0.4
End Function

; Rocks hanging under the island, for the floating look (no bodies).
Function BuildStalactites()
	TemplateStalactite = CreateCone(8, True, LevelRoot)
	EntityTexture TemplateStalactite, TexRock
	RotateEntity TemplateStalactite, 180, 0, 0
	HideEntity TemplateStalactite
	SeedRnd LvlNumber * 7919
	For r = 1 To MapRows
		For c = 1 To MapW
			If IsColumn(c, r)
				; more under cells at the island's edge
				edge = (Not IsColumn(c - 1, r)) + (Not IsColumn(c + 1, r)) + (Not IsColumn(c, r - 1)) + (Not IsColumn(c, r + 1))
				If Rnd(1) < 0.25 + edge * 0.12
					s = CopyEntity(TemplateStalactite, LevelRoot)
					len# = Rnd(1.5, 4.5) + edge * 0.6
					w# = Rnd(0.6, 1.0)
					ScaleEntity s, w, len, w
					PositionEntity s, c * CELL + Rnd(-0.3, 0.3), CellBottom(c, r) - len + 0.05, -r * CELL + Rnd(-0.3, 0.3)
					TurnEntity s, 0, Rnd(360), 0
					If CellBottom(c, r) - len * 2 < LvlMinY Then LvlMinY = CellBottom(c, r) - len * 2
				EndIf
			EndIf
		Next
	Next
	SeedRnd MilliSecs()
End Function

; ---------------------------------------------------------------------------------------------------------------
; Things placed by map cells

Function PlaceCellThing(c, r, ch$, x#, h#, z#)
	Select ch
		Case "S"
			StartX = x : StartY = h + BALL_R + 0.05 : StartZ = z
			t.Thing = New Thing : t\kind = K_START : t\x = x : t\y = h : t\z = z
		Case "G" : t.Thing = New Thing : t\kind = K_GOAL : t\x = x : t\y = h : t\z = z
		Case "C" : t.Thing = New Thing : t\kind = K_CHECK : t\x = x : t\y = h : t\z = z
		Case "*" : t.Thing = New Thing : t\kind = K_GEM : t\x = x : t\y = h + 0.65 : t\z = z : GemsTotal = GemsTotal + 1
		Case "o" : t.Thing = New Thing : t\kind = K_BUMPER : t\x = x : t\y = h : t\z = z : t\r = 0.55
		Case "x" : t.Thing = New Thing : t\kind = K_CRUMBLE : t\x = x : t\y = h : t\z = z
		Case "K", "J" : t.Thing = New Thing : t\kind = K_SWITCH : t\x = x : t\y = h : t\z = z : t\dir = 1 + (ch = "J")
		Case "D", "F" : t.Thing = New Thing : t\kind = K_DOOR : t\x = x : t\y = h : t\z = z : t\dir = 1 + (ch = "F")
		Case "L", "H", "M"
			t.Thing = New Thing : t\kind = K_CHANGER : t\x = x : t\y = h : t\z = z
			If ch = "L" Then t\dir = BALL_LIGHT
			If ch = "H" Then t\dir = BALL_HEAVY
			If ch = "M" Then t\dir = BALL_NORMAL
		Case "P", "Q", "U" : t.Thing = New Thing : t\kind = K_TELE : t\x = x : t\y = h : t\z = z : t\dir = Asc(Lower(ch))
		Case "p", "q", "u" : t.Thing = New Thing : t\kind = K_EXIT : t\x = x : t\y = h : t\z = z : t\dir = Asc(ch)
	End Select
End Function

Function BuildThings()
	For t.Thing = Each Thing
		Select t\kind
			Case K_START
				t\ent = CreateCylinder(24, True, LevelRoot)
				ScaleEntity t\ent, 0.85, 0.03, 0.85
				PositionEntity t\ent, t\x, t\y + 0.02, t\z
				EntityTexture t\ent, TexPad
				EntityColor t\ent, 120, 200, 255
			Case K_GOAL
				t\ent = MakeRingMesh(0.95, 0.13, LevelRoot)
				PositionEntity t\ent, t\x, t\y + 1.15, t\z
				EntityColor t\ent, 255, 215, 90
				EntityShininess t\ent, 1
				t\ent2 = CreateCylinder(24, False, LevelRoot)       ; a beam of light
				ScaleEntity t\ent2, 0.8, 6, 0.8
				PositionEntity t\ent2, t\x, t\y + 6, t\z
				EntityColor t\ent2, 255, 230, 140
				EntityAlpha t\ent2, 0.25
				EntityFX t\ent2, 1 + 16
				EntityBlend t\ent2, 3
				t\ent3 = CreateCylinder(24, True, LevelRoot)
				ScaleEntity t\ent3, 0.9, 0.04, 0.9
				PositionEntity t\ent3, t\x, t\y + 0.02, t\z
				EntityTexture t\ent3, TexPad
				EntityColor t\ent3, 255, 210, 80
			Case K_CHECK
				pole = CreateCylinder(8, True, LevelRoot)
				ScaleEntity pole, 0.05, 1.0, 0.05
				PositionEntity pole, t\x + 0.7, t\y + 1.0, t\z + 0.7
				EntityColor pole, 230, 230, 235
				t\ent = CreateCube(LevelRoot)                      ; the flag
				ScaleEntity t\ent, 0.3, 0.18, 0.02
				PositionEntity t\ent, t\x + 0.7 - 0.32, t\y + 1.75, t\z + 0.7
				EntityColor t\ent, 200, 60, 60
				t\ent2 = pole
				t\ent3 = CreateCylinder(24, True, LevelRoot)
				ScaleEntity t\ent3, 0.8, 0.03, 0.8
				PositionEntity t\ent3, t\x, t\y + 0.02, t\z
				EntityTexture t\ent3, TexPad
				EntityColor t\ent3, 200, 90, 90
			Case K_GEM
				t\ent = MakeGemMesh(LevelRoot)
				PositionEntity t\ent, t\x, t\y, t\z
				EntityColor t\ent, 90, 240, 200
				EntityShininess t\ent, 1
				EntityFX t\ent, 4
				t\ent2 = CreateSprite(t\ent)
				EntityTexture t\ent2, TexGlow
				ScaleSprite t\ent2, 0.7, 0.7
				EntityFX t\ent2, 1 : EntityBlend t\ent2, 3
				EntityColor t\ent2, 90, 255, 210
				EntityAlpha t\ent2, 0.5
			Case K_BUMPER
				t\ent = CreateCylinder(20, True, LevelRoot)
				ScaleEntity t\ent, t\r, 0.45, t\r
				PositionEntity t\ent, t\x, t\y + 0.45, t\z
				EntityColor t\ent, 240, 80, 150
				EntityShininess t\ent, 0.8
				EntityBody t\ent, 0
				t\ent2 = CreateCylinder(20, True, t\ent)
				ScaleEntity t\ent2, t\r * 1.15, 0.12, t\r * 1.15, True
				PositionEntity t\ent2, t\x, t\y + 0.92, t\z, True
				EntityColor t\ent2, 255, 230, 120
			Case K_CRUMBLE
				t\ent = CreateCube(LevelRoot)
				ScaleEntity t\ent, CELL / 2 - 0.02, 0.3, CELL / 2 - 0.02
				EntityTexture t\ent, TexCrumble
				EntityBody t\ent, 0
				EntityFriction t\ent, 0.9
				EntityPickMode t\ent, 2
			Case K_SWITCH
				t\ent = CreateCylinder(20, True, LevelRoot)
				ScaleEntity t\ent, 0.6, 0.08, 0.6
				PositionEntity t\ent, t\x, t\y + 0.08, t\z
				EntityTexture t\ent, TexPad
				If t\dir = 1 Then EntityColor t\ent, 255, 160, 60 Else EntityColor t\ent, 170, 110, 240
				t\ent2 = CreateCube(t\ent)
				ScaleEntity t\ent2, 0.25, 0.1, 0.25, True
				PositionEntity t\ent2, t\x, t\y + 0.2, t\z, True
				If t\dir = 1 Then EntityColor t\ent2, 255, 200, 80 Else EntityColor t\ent2, 120, 120, 135
			Case K_DOOR
				t\ent = CreateCube(LevelRoot)
				ScaleEntity t\ent, CELL / 2 - 0.05, WALL_H / 2, CELL / 2 - 0.05
				If t\dir = 1 Then EntityTexture t\ent, TexDoor1 Else EntityTexture t\ent, TexDoor2
				EntityBody t\ent, 0
				EntityPickMode t\ent, 2
			Case K_CHANGER
				t\ent = CreateCylinder(20, True, LevelRoot)
				ScaleEntity t\ent, 0.75, 0.04, 0.75
				PositionEntity t\ent, t\x, t\y + 0.03, t\z
				EntityTexture t\ent, TexPad
				t\ent2 = CreateSphere(12, LevelRoot)
				ScaleEntity t\ent2, 0.22, 0.22, 0.22
				PositionEntity t\ent2, t\x, t\y + 0.9, t\z
				EntityAlpha t\ent2, 0.8
				Select t\dir
					Case BALL_LIGHT : EntityColor t\ent, 255, 230, 90 : EntityTexture t\ent2, TexBallLight
					Case BALL_HEAVY : EntityColor t\ent, 110, 110, 125 : EntityTexture t\ent2, TexBallHeavy
					Default : EntityColor t\ent, 80, 150, 255 : EntityTexture t\ent2, TexBallNormal
				End Select
			Case K_TELE, K_EXIT
				t\ent = CreateCylinder(24, True, LevelRoot)
				ScaleEntity t\ent, 0.8, 0.04, 0.8
				PositionEntity t\ent, t\x, t\y + 0.03, t\z
				EntityTexture t\ent, TexPad
				TeleColour(t\ent, t\dir, t\kind = K_EXIT)
				If t\kind = K_TELE
					t\ent2 = MakeRingMesh(0.7, 0.06, LevelRoot)
					RotateEntity t\ent2, 90, 0, 0
					PositionEntity t\ent2, t\x, t\y + 0.4, t\z
					TeleColour(t\ent2, t\dir, False)
					EntityFX t\ent2, 1
					t\ent3 = CreateCylinder(20, False, LevelRoot)
					ScaleEntity t\ent3, 0.7, 0.9, 0.7
					PositionEntity t\ent3, t\x, t\y + 0.95, t\z
					TeleColour(t\ent3, t\dir, False)
					EntityAlpha t\ent3, 0.3 : EntityFX t\ent3, 1 + 16 : EntityBlend t\ent3, 3
				EndIf
			Case K_MOVER
				t\ent = CreateCube(LevelRoot)
				ScaleEntity t\ent, t\length * CELL / 2 - 0.02, 0.25, t\speed * CELL / 2 - 0.02
				EntityTexture t\ent, TexMetal
				EntityColor t\ent, 170, 210, 255
				t\cx = t\x : t\cy = t\y - 0.25 : t\cz = t\z
				PlaceMover(t, 0)
				EntityBody t\ent, 0
				EntityFriction t\ent, 0.9
				EntityPickMode t\ent, 2
			Case K_SPINNER
				t\ent = CreateCube(LevelRoot)
				ScaleEntity t\ent, 0.55, 0.2, t\length * CELL / 2
				EntityTexture t\ent, TexWood
				EntityColor t\ent, 255, 225, 200
				PositionEntity t\ent, t\x, t\y - 0.2, t\z
				RotateEntity t\ent, 0, t\ang, 0
				EntityBody t\ent, 0
				EntityFriction t\ent, 0.9
				t\ent2 = CreateCylinder(16, True, LevelRoot)
				ScaleEntity t\ent2, 0.7, 0.24, 0.7
				PositionEntity t\ent2, t\x, t\y - 0.2, t\z
				EntityTexture t\ent2, TexMetal
			Case K_SWEEPER
				t\ent = CreateCube(LevelRoot)
				ScaleEntity t\ent, 0.18, 0.3, t\length * CELL / 2
				EntityTexture t\ent, TexMetal
				EntityColor t\ent, 255, 120, 90
				PositionEntity t\ent, t\x, t\y + 0.55, t\z
				RotateEntity t\ent, 0, t\ang, 0
				EntityBody t\ent, 0
				t\ent2 = CreateCylinder(16, True, LevelRoot)
				ScaleEntity t\ent2, 0.3, 0.6, 0.3
				PositionEntity t\ent2, t\x, t\y + 0.6, t\z
				EntityTexture t\ent2, TexMetal
				EntityBody t\ent2, 0
			Case K_PISTON
				t\ent = CreateCube(LevelRoot)
				ScaleEntity t\ent, CELL / 2 - 0.1, 0.45, CELL / 2 - 0.1
				EntityTexture t\ent, TexMetal
				EntityColor t\ent, 255, 200, 120
				t\cx = t\x : t\cy = t\y + 0.45 : t\cz = t\z
				PositionEntity t\ent, t\cx, t\cy, t\cz
				EntityBody t\ent, 0
				EntityPickMode t\ent, 2
			Case K_FAN
				t\ent = CreateCylinder(20, True, LevelRoot)
				If t\dy > 0
					ScaleEntity t\ent, 0.9, 0.12, 0.9
					PositionEntity t\ent, t\x, t\y + 0.1, t\z
				Else
					ScaleEntity t\ent, 0.75, 0.12, 0.75
					RotateEntity t\ent, 90, ATan2(-t\dx, t\dz), 0
					PositionEntity t\ent, t\x - t\dx * 0.8, t\y + 0.8, t\z - t\dz * 0.8
				EndIf
				EntityTexture t\ent, TexMetal
				EntityColor t\ent, 150, 220, 255
				t\ent2 = CreatePivot(LevelRoot)                      ; streaks are children of this
				For i = 1 To 14
					sp = CreateSprite(t\ent2)
					EntityTexture sp, TexGlow
					ScaleSprite sp, 0.12, 0.12
					EntityFX sp, 1 : EntityBlend sp, 3
					EntityColor sp, 200, 240, 255
					EntityAlpha sp, 0.6
				Next
		End Select
	Next
	ResetThings(True)
End Function

Function TeleColour(e, letter, dimmed)
	Select Chr(letter)
		Case "p" : r = 80 : g = 200 : b = 255
		Case "q" : r = 120 : g = 255 : b = 120
		Default : r = 255 : g = 120 : b = 220
	End Select
	If dimmed Then r = r * 0.6 : g = g * 0.6 : b = b * 0.6
	EntityColor e, r, g, b
End Function

; Puts things back as at the start of the level (all = True) or after a fall (crumbling tiles only).
Function ResetThings(all)
	For t.Thing = Each Thing
		Select t\kind
			Case K_CRUMBLE
				t\state = 0 : t\t = 0
				ShowEntity t\ent
				PositionEntity t\ent, t\x, t\y - 0.3, t\z
				EntityColor t\ent, 255, 255, 255
			Case K_GEM
				If all Then t\state = 0 : ShowEntity t\ent
			Case K_CHECK
				If all Then t\state = 0
			Case K_SWITCH
				If all Then t\state = 0
			Case K_DOOR
				If all
					t\state = 0 : t\t = 0
					ShowEntity t\ent
					PositionEntity t\ent, t\x, t\y + WALL_H / 2, t\z
				EndIf
		End Select
	Next
End Function

Function FreeLevel()
	For t.Thing = Each Thing
		Delete t
	Next
	For w.Waypoint = Each Waypoint
		Delete w
	Next
	If LevelRoot Then FreeEntity LevelRoot
	LevelRoot = 0 : LevelMesh = 0 : IceMesh = 0
	FreeSparks()
	FreeClouds()
	If SkyDome Then FreeEntity SkyDome
	SkyDome = 0
	If CloudSea Then FreeEntity CloudSea
	CloudSea = 0
	GemsTotal = 0
End Function

; ---------------------------------------------------------------------------------------------------------------
; Moving things, each step

Global LevelTime# = 0      ; seconds of level time (moving parts follow it)

Function PlaceMover(t.Thing, time#)
	s# = 0.5 - 0.5 * Cos((time / t\period + t\phase) * 360)
	nx# = t\x + t\dx * s
	ny# = t\y - 0.25 + t\dy * s
	nz# = t\z + t\dz * s
	t\mx = nx - t\cx : t\my = ny - t\cy : t\mz = nz - t\cz
	t\cx = nx : t\cy = ny : t\cz = nz
	PositionEntity t\ent, nx, ny, nz
End Function

; Piston: rests, shoots out in a quarter of a second, holds, slides back.
Function PistonOut#(time#, period#, phase#)
	p# = (time / period + phase)
	p = p - Floor(p)
	If p < 0.4 Then Return 0
	If p < 0.47 Then Return (p - 0.4) / 0.07
	If p < 0.7 Then Return 1
	Return 1 - (p - 0.7) / 0.3
End Function

; Moves the moving parts to their places at the time; called before each physics step.
Function UpdateMovingThings(time#)
	For t.Thing = Each Thing
		Select t\kind
			Case K_MOVER
				PlaceMover(t, time)
			Case K_SPINNER, K_SWEEPER
				na# = t\ang + t\speed / 60.0
				t\dang = na - t\ang
				t\ang = na
				RotateEntity t\ent, 0, t\ang, 0
			Case K_PISTON
				o# = PistonOut(time, t\period, t\phase) * (CELL - 0.1)
				nx# = t\x + t\dx * o : nz# = t\z + t\dz * o
				t\mx = nx - t\cx : t\mz = nz - t\cz
				t\cx = nx : t\cz = nz
				PositionEntity t\ent, t\cx, t\cy, t\cz
		End Select
	Next
End Function

; The things that only look alive: gems turn, the goal shines, fans blow streaks.
Function AnimateThings(time#)
	For t.Thing = Each Thing
		Select t\kind
			Case K_GEM
				If t\state = 0
					RotateEntity t\ent, 0, time * 120, 0
					PositionEntity t\ent, t\x, t\y + Sin(time * 180 + t\x * 20) * 0.12, t\z
				EndIf
			Case K_GOAL
				RotateEntity t\ent, 0, time * 60, 0
				EntityAlpha t\ent2, 0.2 + Sin(time * 200) * 0.07
			Case K_CHECK
				If t\state = 1 Then EntityColor t\ent, 80, 230, 100 : EntityColor t\ent3, 90, 230, 110
				If t\state = 0 Then EntityColor t\ent, 200, 60, 60 : EntityColor t\ent3, 200, 90, 90
			Case K_TELE
				TurnEntity t\ent2, 0, 0, 3
				EntityAlpha t\ent3, 0.25 + Sin(time * 300 + t\x * 10) * 0.1
			Case K_CHANGER
				PositionEntity t\ent2, t\x, t\y + 0.9 + Sin(time * 150) * 0.1, t\z
				TurnEntity t\ent2, 1.5, 2, 0
			Case K_BUMPER
				If t\t > 0
					t\t = t\t - 1 / 60.0
					s# = 1 + t\t * 1.2
					ScaleEntity t\ent, t\r * s, 0.45, t\r * s
				EndIf
			Case K_FAN
				AnimateFan(t, time)
			Case K_SWITCH
				If t\state = 1 Then PositionEntity t\ent, t\x, t\y + 0.02, t\z
				If t\state = 0 Then PositionEntity t\ent, t\x, t\y + 0.08, t\z
		End Select
	Next
End Function

Function AnimateFan(t.Thing, time#)
	TurnEntity t\ent, 0, 12, 0
	n = CountChildren(t\ent2)
	For i = 1 To n
		sp = GetChild(t\ent2, i)
		f# = (time * t\speed / 30.0 + i * 0.37)
		f = f - Floor(f)
		side# = Sin(i * 97) * 0.7 : up# = (Cos(i * 61) + 1) * 0.6
		If t\dy > 0
			PositionEntity sp, t\x + side, t\y + 0.3 + f * t\length, t\z + Cos(i * 53) * 0.7
		Else
			PositionEntity sp, t\x + t\dx * (f * t\length - 0.8) + t\dz * side, t\y + 0.3 + up, t\z + t\dz * (f * t\length - 0.8) - t\dx * side
		EndIf
		EntityAlpha sp, Sin(f * 180) * 0.7
	Next
End Function
