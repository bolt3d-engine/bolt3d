; save.bb - settings and the best result, kept in two small text files in the game's folder.
; settings.cfg: sound=0.8, music=0.7, window=3, shadows=1, one per line. best.sav: days=24 (0 = never won).
; A missing or damaged file gives the defaults; it never stops the game. The file name is passed in so
; the checks use their own files.

Const WINDOW_COUNT = 5
Global SoundVol# = 0.8, MusicVol# = 0.7     ; 0.0 .. 1.0 in steps of 0.1 (Task 11's sounds use them)
Global WindowSize = 3                       ; index 0..4 into the list below, so 3 = 1280 x 720
Global ShadowsOn = 1                        ; 0 = no shadows, for slower computers
Global BestDays = 0                         ; fewest days to win, 0 = not won yet

; The window sizes, in this order: 0 = 640x480, 1 = 800x600, 2 = 1024x768, 3 = 1280x720, 4 = 1920x1080.
Function WindowW%(i)
	Select i
		Case 0 : Return 640
		Case 1 : Return 800
		Case 2 : Return 1024
		Case 4 : Return 1920
	End Select
	Return 1280
End Function

Function WindowH%(i)
	Select i
		Case 0 : Return 480
		Case 1 : Return 600
		Case 2 : Return 768
		Case 4 : Return 1080
	End Select
	Return 720
End Function

Function DefaultSettings()
	SoundVol = 0.8 : MusicVol = 0.7 : WindowSize = 3 : ShadowsOn = 1
End Function

; 1 if s is a plain number: digits with at most one dot, at least one digit.
Function IsNumberText%(s$)
	Local i, c, dots = 0, digits = 0
	For i = 1 To Len(s)
		c = Asc(Mid(s, i, 1))
		If c = 46
			dots = dots + 1
		ElseIf c >= 48 And c <= 57
			digits = digits + 1
		Else
			Return 0
		EndIf
	Next
	Return dots <= 1 And digits > 0
End Function

; Text such as "-5" or "x": 0 when it is not a number. Used for the whole-number settings.
Function IsWholeText%(s$)
	Local i, c
	If Len(s) = 0 Then Return 0
	For i = 1 To Len(s)
		c = Asc(Mid(s, i, 1))
		If c < 48 Or c > 57 Then Return 0
	Next
	Return 1
End Function

; A volume rounded to a tenth (Int rounds), kept between 0 and 1.
Function RoundVolume#(v#)
	If v < 0 Then v = 0
	If v > 1 Then v = 1
	Return Int(v * 10) / 10.0
End Function

; 0.7 -> "0.7" (always one decimal, whatever the float holds).
Function VolumeText$(v#)
	Local t = Int(RoundVolume(v) * 10)
	Return (t / 10) + "." + (t Mod 10)
End Function

; Starts from the defaults and reads what the file has. Unknown or damaged lines are ignored.
Function LoadSettingsFrom(file$)
	DefaultSettings()
	If FileType(file) <> 1 Then Return
	Local f = ReadFile(file)
	If f = 0 Then Return
	Local ln$, eq, k$, v$
	While Not Eof(f)
		ln = Trim(ReadLine(f))
		eq = Instr(ln, "=")
		If eq > 1
			k = Lower(Trim(Left(ln, eq - 1))) : v = Trim(Mid(ln, eq + 1))
			Select k
				Case "sound" : If IsNumberText(v) Then SoundVol = RoundVolume(Float(v))
				Case "music" : If IsNumberText(v) Then MusicVol = RoundVolume(Float(v))
				Case "shadows" : If v = "0" Or v = "1" Then ShadowsOn = Int(v)
				Case "window"
					If IsWholeText(v) And Len(v) < 4
						If Int(v) < WINDOW_COUNT Then WindowSize = Int(v)
					EndIf
			End Select
		EndIf
	Wend
	CloseFile f
End Function

Function SaveSettingsTo(file$)
	Local f = WriteFile(file)
	If f = 0 Then Return
	WriteLine f, "sound=" + VolumeText(SoundVol)
	WriteLine f, "music=" + VolumeText(MusicVol)
	WriteLine f, "window=" + WindowSize
	WriteLine f, "shadows=" + ShadowsOn
	CloseFile f
End Function

Function LoadBestFrom(file$)
	BestDays = 0
	If FileType(file) <> 1 Then Return
	Local f = ReadFile(file)
	If f = 0 Then Return
	Local ln$, eq, v$
	While Not Eof(f)
		ln = Trim(ReadLine(f))
		eq = Instr(ln, "=")
		If eq > 1
			v = Trim(Mid(ln, eq + 1))
			If Lower(Trim(Left(ln, eq - 1))) = "days" And IsWholeText(v) And Len(v) < 6 Then BestDays = Int(v)
		EndIf
	Wend
	CloseFile f
End Function

Function SaveBestTo(file$)
	Local f = WriteFile(file)
	If f = 0 Then Return
	WriteLine f, "days=" + BestDays
	CloseFile f
End Function

; The files the game itself uses.
Function LoadSettings() : LoadSettingsFrom "settings.cfg" : End Function
Function SaveSettings() : SaveSettingsTo "settings.cfg" : End Function
Function LoadBest() : LoadBestFrom "best.sav" : End Function
Function SaveBest() : SaveBestTo "best.sav" : End Function

; A win on this day: 1 and the new best if it is the fastest so far, else 0.
Function NoteWin%(days)
	If BestDays = 0 Or days < BestDays Then BestDays = days : Return 1
	Return 0
End Function
