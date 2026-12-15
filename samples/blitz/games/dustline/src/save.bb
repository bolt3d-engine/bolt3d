; save.bb - the settings and the best result, kept as Bolt's preferences (the file .prefs beside the game; in an
; exported game, the player's save folder). Bolt reads and writes the file: the game only says what to keep.
; Keys: sound, music (0..1), window (0..4), shadows (0/1), best days (0 = never won). A missing or odd value gives
; the default; it never stops the game.

Const WINDOW_COUNT = 5
Global SoundVol# = 0.8, MusicVol# = 0.7     ; 0.0 .. 1.0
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

; Brings settings from an old or hand-edited preferences file into range: volumes between 0 and 1, an unknown window
; size back to 1280 x 720, shadows on or off.
Function CleanSettings()
	SoundVol = Clamp(SoundVol, 0, 1)
	MusicVol = Clamp(MusicVol, 0, 1)
	If WindowSize < 0 Or WindowSize >= WINDOW_COUNT Then WindowSize = 3
	ShadowsOn = (ShadowsOn <> 0)
	If BestDays < 0 Then BestDays = 0
End Function

; The settings and the best result as the last run left them, or the defaults.
Function LoadSettings()
	SoundVol = PrefFloat("sound", 0.8)
	MusicVol = PrefFloat("music", 0.7)
	WindowSize = PrefInt("window", 3)
	ShadowsOn = PrefInt("shadows", 1)
	BestDays = PrefInt("best days", 0)
	CleanSettings()
End Function

; Bolt writes the file on the next Flip, and only when a value changed.
Function SaveSettings()
	SetPref "sound", SoundVol
	SetPref "music", MusicVol
	SetPref "window", WindowSize
	SetPref "shadows", ShadowsOn
End Function

Function SaveBest()
	SetPref "best days", BestDays
End Function

; "80%" for 0.8.
Function PercentText$(v#)
	Return Int(v * 100) + "%"
End Function

; The next window size for the settings button: one larger, and round to the smallest after the largest.
Function NextWindowSize%(i)
	Return (i + 1) Mod WINDOW_COUNT
End Function

; A win on this day: 1 and the new best if it is the fastest so far, else 0.
Function NoteWin%(days)
	If BestDays = 0 Or days < BestDays Then BestDays = days : Return 1
	Return 0
End Function
