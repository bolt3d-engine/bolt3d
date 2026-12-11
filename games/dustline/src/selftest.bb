; selftest.bb - the checks: "-- selftest" runs them all, prints one line each and a total, then ends.

Global CheckPass = 0, CheckFail = 0

Function Check(name$, ok, detail$ = "")
	If ok
		Print "ok " + name$
		CheckPass = CheckPass + 1
	Else
		Print "FAIL " + name$ + ": " + detail$
		CheckFail = CheckFail + 1
	EndIf
End Function

Function SelfTest()
	TestKit()
	TestMap()
	Print "selftest: " + CheckPass + " passed, " + CheckFail + " failed"
	End
End Function

Function TestKit()
	Local m = LoadKit("terrain")
	Local s = GetSurface(m, 1)
	Local minX# = 1000, maxX# = -1000, minZ# = 1000, maxZ# = -1000
	Local i, sf, x#, z#
	For sf = 1 To CountSurfaces(m)
		s = GetSurface(m, sf)
		For i = 0 To CountVertices(s) - 1
			x = VertexX(s, i) : z = VertexZ(s, i)
			If x < minX Then minX = x
			If x > maxX Then maxX = x
			If z < minZ Then minZ = z
			If z > maxZ Then maxZ = z
		Next
	Next
	Local fit = Abs(minX + 0.5) < 0.001 And Abs(maxX - 0.5) < 0.001 And Abs(minZ + 0.5) < 0.001 And Abs(maxZ - 0.5) < 0.001
	Check "kit recentred", fit, "x " + minX + ".." + maxX + ", z " + minZ + ".." + maxZ
	Check "kit cached", LoadKit("terrain") = LoadKit("terrain")
End Function

Function TestMap()
	Local sd, x, z, a, n, rk, cr, ice, ore, cry, ok1, ok2, ok3, ok4, d#
	GenerateMap 7 : a = MapChecksum() : GenerateMap 7
	Check "map repeatable", MapChecksum() = a
	GenerateMap 8
	Check "map seeds differ", MapChecksum() <> a
	GenerateMap 7
	ok1 = (PadX = 15 And PadZ = 15)
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			If TileDistance(x, z, 16, 16) <= 3 And (Tile(x, z) <> T_GROUND Or Deposit(x, z) <> 0) Then ok1 = 0
		Next
	Next
	Check "pad centred and clear", ok1
	ok1 = 1 : ok2 = 1 : ok3 = 1 : ok4 = 1
	Local worst$ = ""
	For sd = 1 To 20
		GenerateMap sd
		rk = 0 : cr = 0 : ice = 0 : ore = 0 : cry = 0
		For x = 0 To MAP_N - 1
			For z = 0 To MAP_N - 1
				If Tile(x, z) = T_ROCK Then rk = rk + 1
				If Tile(x, z) = T_CRATER Then cr = cr + 1
				d = TileDistance(x, z, 16, 16)
				Select Deposit(x, z)
					Case RES_ICE : If d <= 10 Then ice = ice + 1
					Case RES_ORE : ore = ore + 1
					Case RES_CRYSTAL
						cry = cry + 1
						If d < 12 Then ok3 = 0
				End Select
			Next
		Next
		n = MAP_N * MAP_N
		If rk * 100 < n * 12 Or rk * 100 > n * 18 Or cr * 100 < n * 12 Or cr * 100 > n * 18 Then ok1 = 0 : worst = worst + " s" + sd + ":" + rk + "/" + cr
		If ice < 6 Or ore < 4 Or cry < 2 Then ok2 = 0 : worst = worst + " s" + sd + " dep " + ice + "," + ore + "," + cry
		If Not DepositsReachable() Then ok4 = 0 : worst = worst + " s" + sd + " unreachable"
	Next
	Check "obstacle share", ok1, worst
	Check "deposits placed", ok2 And ok3, worst
	Check "deposits reachable", ok4, worst
End Function

Dim TSeen(MAP_N - 1, MAP_N - 1), TQx(MAP_N * MAP_N), TQz(MAP_N * MAP_N)

; True when every deposit tile has a 4-neighbour reachable from the pad over passable tiles.
Function DepositsReachable()
	Local x, z, h = 0, t = 0, k, nx, nz
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			TSeen(x, z) = 0
		Next
	Next
	TQx(0) = PadX : TQz(0) = PadZ : TSeen(PadX, PadZ) = 1 : t = 1
	While h < t
		x = TQx(h) : z = TQz(h) : h = h + 1
		For k = 0 To 3
			nx = x + (k = 0) - (k = 1) : nz = z + (k = 2) - (k = 3)
			If nx >= 0 And nz >= 0 And nx < MAP_N And nz < MAP_N
				If TSeen(nx, nz) = 0 And Passable(nx, nz)
					TSeen(nx, nz) = 1 : TQx(t) = nx : TQz(t) = nz : t = t + 1
				EndIf
			EndIf
		Next
	Wend
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			If Deposit(x, z) <> 0
				nx = 0
				If x > 0 Then nx = nx Or TSeen(x - 1, z)
				If x < MAP_N - 1 Then nx = nx Or TSeen(x + 1, z)
				If z > 0 Then nx = nx Or TSeen(x, z - 1)
				If z < MAP_N - 1 Then nx = nx Or TSeen(x, z + 1)
				If nx = 0 Then Return 0
			EndIf
		Next
	Next
	Return 1
End Function
