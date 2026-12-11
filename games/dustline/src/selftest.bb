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
