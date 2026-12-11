; DUSTLINE - a small colony-economy game for Bolt3D.
; Run from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run games/dustline/main.bb
; Words after "--": selftest, autotest [quick], shots, seed N.

Include "src/globals.bb"
Include "src/models.bb"
Include "src/map.bb"
Include "src/path.bb"
Include "src/network.bb"
Include "src/trains.bb"
Include "src/build.bb"
Include "src/economy.bb"
Include "src/selftest.bb"

Function ReadCommandLine()
	Local words$ = Lower(CommandLine())
	Local i = 1, w$
	While i <= CountWords(words)
		w = NthWord(words, i)
		Select w
			Case "selftest" : SelfTestMode = 1
			Case "autotest" : AutoTest = 1
			Case "quick" : AutoQuick = 1
			Case "shots" : ShotMode = 1
			Case "seed" : i = i + 1 : Seed = Int(NthWord(words, i))
		End Select
		i = i + 1
	Wend
End Function

Function CountWords(s$)
	Local n = 0, i, inWord = 0
	For i = 1 To Len(s)
		If Mid(s, i, 1) = " "
			inWord = 0
		ElseIf inWord = 0
			inWord = 1 : n = n + 1
		EndIf
	Next
	Return n
End Function

Function NthWord$(s$, n)
	Local k = 0, i, inWord = 0, w$ = ""
	For i = 1 To Len(s)
		If Mid(s, i, 1) = " "
			inWord = 0
		Else
			If inWord = 0 Then inWord = 1 : k = k + 1
			If k = n Then w = w + Mid(s, i, 1)
		EndIf
	Next
	Return w
End Function

ReadCommandLine()
AppTitle "Dustline"
Graphics3D 1280, 720, 0, 2
SetBuffer BackBuffer()
SeedRnd Seed

If SelfTestMode Then SelfTest()
