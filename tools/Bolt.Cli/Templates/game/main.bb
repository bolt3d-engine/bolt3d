; {{TITLE}} - started from Bolt's game template (bolt new game).
;
; Collect every coin before the time runs out. Arrow keys or WASD move, Esc pauses and goes back.
;
; Run it:       bolt run main.bb
; Check it:     bolt check main.bb
; Test it:      bolt run main.bb --headless --mute --fixed-time --frames 1500 --shot 1,200,900 -- autotest
;               (the autotest plays by itself, prints what happens and ends with exit code 0 when it wins;
;               README.md has more)
;
; One state machine runs the game: each frame calls the update of the current state, then Flip. The menus are Bolt's
; GUI (theme.txt is their look), the settings and the best time are preferences (.prefs), and the numbers worth tuning
; are tweaks (bolt check main.bb --tweaks lists them).

Include "src/globals.bb"
Include "src/settings.bb"
Include "src/world.bb"
Include "src/screens.bb"

ReadCommandLine()
OpenDisplay()
GoTo_State(ST_LOGO)
If AutoTest Then GoTo_State(ST_LOADING)

Repeat
	Frame = Frame + 1
	StateFrame = StateFrame + 1
	Select State
		Case ST_LOGO : UpdateLogo()
		Case ST_LOADING : UpdateLoading()
		Case ST_MENU : UpdateMenu()
		Case ST_SETTINGS : UpdateSettings()
		Case ST_CREDITS : UpdateCredits()
		Case ST_PLAY : UpdatePlay()
		Case ST_PAUSE : UpdatePause()
		Case ST_WON, ST_LOST : UpdateResult()
	End Select
	Flip
Until State = ST_QUIT

If AutoTest
	; The autotest reports through the exit code: 0 won, 3 lost or never finished.
	If Not AutoTestWon Then ExitCode 3
EndIf
End

Function ReadCommandLine()
	c$ = Lower(CommandLine())
	AutoTest = (Instr(" " + c + " ", " autotest ") > 0)
End Function
