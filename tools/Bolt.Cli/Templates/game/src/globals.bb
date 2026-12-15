; globals.bb - constants and the state every part of the game shares.

Const GAME_TITLE$ = "{{TITLE}}"
Const GAME_VERSION$ = "0.1"

; The states of the main loop.
Const ST_LOGO = 1
Const ST_LOADING = 2
Const ST_MENU = 3
Const ST_SETTINGS = 4
Const ST_CREDITS = 5
Const ST_PLAY = 6
Const ST_PAUSE = 7
Const ST_WON = 8
Const ST_LOST = 9
Const ST_QUIT = 10

; Keys (scancodes).
Const KEY_ESC = 1
Const KEY_ENTER = 28
Const KEY_SPACE = 57
Const KEY_UP = 200
Const KEY_DOWN = 208
Const KEY_LEFT = 203
Const KEY_RIGHT = 205
Const KEY_W = 17
Const KEY_A = 30
Const KEY_S = 31
Const KEY_D = 32

Global State, StateFrame, Frame
Global AutoTest, AutoTestWon

; The window sizes the settings offer (settings.bb keeps the choice in the preferences).
Const SIZE_COUNT = 3
Dim SizeW(SIZE_COUNT), SizeH(SIZE_COUNT)
SizeW(1) = 800 : SizeH(1) = 600
SizeW(2) = 1024 : SizeH(2) = 768
SizeW(3) = 1280 : SizeH(3) = 720

Function GoTo_State(s)
	State = s
	StateFrame = 0
	FlushKeys
End Function

; True once for a key pressed this frame.
Function Pressed(key)
	Return KeyHit(key) > 0
End Function

; Text centred on the screen at height y.
Function CentreText(y, t$)
	Text GraphicsWidth() / 2, y, t, True, False
End Function
