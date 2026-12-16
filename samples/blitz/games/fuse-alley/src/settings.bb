; settings.bb - the settings, kept with Bolt's preferences (the file .prefs beside main.bb), and the window.
;
; A missing or odd value gives the default, so nothing here can crash on an old file. The self-tests never write them.

Const THEME_FILE$ = "theme.txt"

Function PlayerName$()
	n$ = Trim(Pref("name"))
	If n = "" Then n = "Player"
	Return Left(n, 16)
End Function

Function SetPlayerName(n$)
	If AutoTest Then Return
	SetPref "name", Left(Trim(n), 16)
End Function

Function MusicLevel#()
	If AutoTest Then Return 0
	Return Clamp(PrefFloat("music", 0.6), 0, 1)
End Function

Function SoundLevel#()
	If AutoTest Then Return 0
	Return Clamp(PrefFloat("sound", 0.8), 0, 1)
End Function

Function Fullscreen()
	If AutoTest Then Return False
	Return (PrefInt("fullscreen", 0) <> 0)
End Function

; The address typed last on the join screen.
Function LastAddress$()
	Return Left(Pref("address"), 64)
End Function

; Opens the window (or the whole screen) the settings ask for.
Function OpenDisplay()
	mode = 2
	If Fullscreen() Then mode = 1
	Graphics SCREEN_W, SCREEN_H, 0, mode
	SetBuffer BackBuffer()
	AppTitle GAME_TITLE
	GuiTheme THEME_FILE
End Function
