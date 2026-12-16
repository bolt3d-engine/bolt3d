; globals.bb - TENSILE: constants, types and the globals every part shares.

Const GAME_TITLE$ = "TENSILE"
Const GAME_VERSION$ = "Demo 1.0"
Const LEVEL_COUNT = 3

; Keys (scan codes).
Const K_ESC = 1, K_ENTER = 28, K_SPACE = 57, K_W = 17, K_A = 30, K_S = 31, K_D = 32, K_E = 18, K_Q = 16
Const K_R = 19, K_C = 46, K_LCTRL = 29, K_LSHIFT = 42, K_UP = 200, K_DOWN = 208, K_LEFT = 203, K_RIGHT = 205
Const K_F1 = 59, K_F2 = 60, K_F3 = 61, K_F4 = 62, K_F5 = 63, K_F9 = 67, K_F12 = 88, K_TAB = 15, K_BACK = 14

; Physics (the gravity is a tweak: world/gravity in player.bb).
Const KILL_Y# = -8.0

; Accent colour: safety amber.
Const ACC_R = 255, ACC_G = 176, ACC_B = 20

; Prop kinds.
Const PROP_CRATE = 1, PROP_PLANK = 2, PROP_BLOCK = 3, PROP_BALL = 4, PROP_SLAB = 5

; ---- Display and settings (saved) ----
Global gW = 1280, gH = 720
Global gSens# = 0.5          ; 0.1 .. 1.0
Global gInvertY = 0
Global gMusicVol# = 0.6
Global gSfxVol# = 0.8
Global gFov# = 85            ; degrees across
Global gWinSize = 0          ; 0 = 1280x720, 1 = 1600x900, 2 = 1920x1080, 3 = 1024x576
Global gHints = 1
Global gUnlocked = 1         ; highest level the player may start
Global gCompleted = 0        ; 1 once the demo has been finished
Dim gBest#(LEVEL_COUNT)      ; best time per level, seconds (0 = none)

; ---- Run switches (command line) ----
Global gDebug = 0            ; "debug": F1-F3 jump to levels, F5 noclip-free skip, F9 autopilot
Global gNoSave = 0           ; "nosave": never write the save file
Global gAutoTest = 0         ; "autotest": boots, plays every level by autopilot, ends
Global gShots = 0            ; "shots": saves screenshots on the way (with autotest)
Global gQuick = 0            ; "quick": short intro screens
Global gStartLevel = 0       ; "level N": go straight to level N
Global gShotDir$ = "shots/"

; ---- Fonts ----
Global fTitle, fHuge, fBig, fMed, fSmall, fTiny

; ---- Fade ----
Global gBright# = 1.0         ; 2D text brightness (1 = full), follows the fade

; ---- Scene shared by menus and levels ----
Global gCam, gHudPivot, gFadeQuad, gDimQuad, gPanelQuad, gCrossQuad
Global gSun, gLevelRoot
Global gGlow, gFilter, gSmooth

; ---- Textures ----
Global texPanel, texFloor, texCrate, texGlass, texAnchor, texStripe, texDark, texPlank, texBlock, texExit, texWhite

; ---- Sounds ----
Global sClick, sHover, sStep, sJump, sLand, sRopeFire, sRopeAttach, sRopeRelease, sPulse, sCharge
Global sImpact, sBreak, sButton, sDoor, sComplete, sGrab, sDrop
Global chMusic, gMusicFile$, gMusicTarget#, gMusicLevel#
Global chCharge, sHum, chHum

; ---- Level state ----
Global gLevel = 0
Global gLevelTime#
Global gLevelName$
Global gSpawnX#, gSpawnY#, gSpawnZ#, gSpawnYaw#
Global gExitX#, gExitY#, gExitZ#, gExitR# = 1.2
Global gExitDoor = 0         ; door id that must be open before the exit counts (0 = none)
Global gLevelDone = 0
Global gHintText$, gHintTimer#
Global gDeaths = 0

; ---- Player ----
Global gPlayer, gYaw#, gPitch#, gOnGround, gAirTime#, gStepTimer#, gBob#, gLastVY#, gNoClip
Global gRopeMode, gRopeX#, gRopeY#, gRopeZ#, gRopeLen#, gRopeEnt, gRopeProp.Prop, gRopeVis, gRopeHook
Global gCarry.Prop, gCharge#, gPulseCool#, gPulseFlash#
Global gFireFlash#

; ---- Virtual input (from the keyboard and mouse, or from the autopilot) ----
Global inMoveX#, inMoveZ#, inJump, inJumpHeld, inFire, inPulseHeld, inGrab, inClimbUp, inClimbDown
Global inLookDX#, inLookDY#

; ---- Autopilot ----
Global gAuto = 0, gAutoStep = 0, gAutoWait#, gAutoCmd$, gAutoArgs$, gAutoFail$, gAutoTimer#
Global gAutoTX#, gAutoTY#, gAutoTZ#
Dim gAutoLine$(200)
Global gAutoCount = 0
Global gPendingShot$ = ""

Type Prop
	Field ent, kind, mass#
	Field sx#, sy#, sz#, syaw#        ; spawn
	Field w#, h#, d#
	Field lastVY#, sndCool#
End Type

Type Block                           ; a piece of a breakable wall (static until the wall breaks)
	Field ent, wall, broken, t#
End Type

Type BWall
	Field id, x#, y#, z#, broken
End Type

Type Button
	Field ent, ring, x#, y#, z#, door, pressed, wasPressed
End Type

Type Door
	Field id, ent, x#, y#, z#, h#, t#, open, need
End Type

Type Hint
	Field x#, y#, z#, r#, txt$, shown
End Type

Type Check
	Field x#, y#, z#, r#, yaw#, taken
End Type

Type Mover                           ; a static platform that slides between two points
	Field ent, x1#, y1#, z1#, x2#, y2#, z2#, t#, speed#
End Type

; Blitz BASIC has no Min and Max.
Function Min#(a#, b#)
	If a < b Then Return a
	Return b
End Function

Function Max#(a#, b#)
	If a > b Then Return a
	Return b
End Function

; ---- The clock of the screens and the chambers ----
; Real time, except in "autotest": there every Flip is exactly 1/60 s, so what the screens wait for and what the
; autopilot does is the same in every run, however fast or slow the machine is.
Global gTestFrames = 0

Function GameMs()
	If gAutoTest Then Return (gTestFrames * 50) / 3
	Return MilliSecs()
End Function

Function GameFlip()
	gTestFrames = gTestFrames + 1
	Flip
End Function
