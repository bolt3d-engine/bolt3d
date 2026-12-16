; globals.bb - constants and the state every part of the game shares.

Const GAME_TITLE$ = "Fuse Alley"
Const GAME_VERSION$ = "1.0"
; The name machines look for on the network: only games of this name are found or joined.
Const NET_GAME$ = "Fuse Alley 1"

; The states of the main loop.
Const ST_LOGO = 1
Const ST_LOADING = 2
Const ST_MENU = 3
Const ST_SETTINGS = 4
Const ST_CREDITS = 5
Const ST_HELP = 6
Const ST_JOIN = 7
Const ST_LOBBY = 8
Const ST_PLAY = 9
Const ST_QUIT = 10

; Keys (scancodes).
Const KEY_ESC = 1
Const KEY_ENTER = 28
Const KEY_SPACE = 57
Const KEY_LCTRL = 29
Const KEY_UP = 200
Const KEY_DOWN = 208
Const KEY_LEFT = 203
Const KEY_RIGHT = 205
Const KEY_W = 17
Const KEY_A = 30
Const KEY_S = 31
Const KEY_D = 32

; The screen: the maze is 15 x 13 tiles of 32 pixels under a bar of scores.
Const SCREEN_W = 640
Const SCREEN_H = 480
Const MAZE_W = 15
Const MAZE_H = 13
Const TILE = 32
Const MAZE_X = 80
Const MAZE_Y = 52

Global State, StateFrame, Frame

; The self-test (CommandLine "autotest ..."): what it does and how it went.
Global AutoTest, AutoMode$, AutoAddress$, AutoPlayers, AutoBots, AutoFailed
Global AutoTestDone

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

; The word after a word of the command line ("rounds 2" gives "2"), or "" when it is not there.
Function ArgAfter$(words$, word$)
	at = Instr(" " + words + " ", " " + word + " ")
	If at = 0 Then Return ""
	rest$ = Trim(Mid(words, at + Len(word)))
	sp = Instr(rest, " ")
	If sp > 0 Then rest = Left(rest, sp - 1)
	Return rest
End Function

Function HasWord(words$, word$)
	Return Instr(" " + words + " ", " " + word + " ") > 0
End Function

; Frames (60 a second) as m:ss.
Function ClockText$(frames)
	s = (frames + 59) / 60
	If s < 0 Then s = 0
	Return (s / 60) + ":" + Right("0" + (s Mod 60), 2)
End Function

Function Larger(a, b)
	If a > b Then Return a
	Return b
End Function

Function Smaller(a, b)
	If a < b Then Return a
	Return b
End Function
