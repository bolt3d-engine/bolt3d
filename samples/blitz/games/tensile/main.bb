; TENSILE - a first-person physics puzzle demo for Bolt3D.
; A game by Sviatoslav Kolesnyk. Code under the repository's licence; media credited in CREDITS.md.
;
; Run from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/games/tensile/main.bb
; Words after "--" (any order): debug, nosave, quick, autotest, shots, level N, mute is a bolt option (--mute).

Include "src/globals.bb"
Include "src/save.bb"
Include "src/textures.bb"
Include "src/audio.bb"
Include "src/ui.bb"
Include "src/world.bb"
Include "src/player.bb"
Include "src/levels.bb"
Include "src/autopilot.bb"
Include "src/screens.bb"
Include "src/game.bb"

ReadCommandLine()
LoadSettings()
If gAutoTest Then gWinSize = 0
gW = WindowW(gWinSize) : gH = WindowH(gWinSize)
AppTitle GAME_TITLE
Graphics3D gW, gH, 32, 2
SetBuffer BackBuffer()
ApplyLook()
If gAutoTest Then SeedRnd 1 Else SeedRnd MilliSecs()

LoadFonts()
LoadAudio()
IntroScreens()

; the title splash while the rest loads
DrawSplash(0.1, "Building textures")
MakeTextures()
DrawSplash(0.4, "Setting up the lab")
ReadTweaks()
gCam = CreateCamera()
CameraRange gCam, 0.05, 300
CameraClsColor gCam, 20, 22, 26
LightingMode 1
AmbientLight 80, 82, 90
gSun = CreateLight(1)
RotateEntity gSun, 62, 35, 0
LightColor gSun, 100, 98, 92
LightShadows gSun, 1
LightShadowSoftness gSun, 1.5
LightShadowDistance gSun, 40
gSmooth = CreateEdgeSmoothing()
gGlow = CreateGlow()
GlowThreshold gGlow, 0.97
GlowStrength gGlow, 0.35
GlowRadius gGlow, 6
AddCameraEffect gCam, gGlow
AddCameraEffect gCam, gSmooth
MakeHud()
MakeDevice()
ApplyFov()
LoadCredits()
DrawSplash(0.7, "Placing crates")
BuildMenuScene()
DrawSplash(1.0, "Ready")
Local t0 = MilliSecs()
While MilliSecs() - t0 < 900 And gQuick = 0
	DrawSplash(1.0, "Ready")
	If gShots Then SaveShot("01_splash")
	If GetKey() Or MouseHit(1) Then Exit
Wend

Global gFails$ = ""
If Instr(" " + Lower(CommandLine()) + " ", " beauty ") Then BeautyShots() : End
; the main loop of the program: menu, chambers, ending
Repeat
	Local choice
	If gStartLevel > 0
		gLevel = gStartLevel : gStartLevel = 0 : choice = 1
	Else
		HideEntity gDevice
		choice = MainMenu()
	EndIf
	If choice = 5 Then Exit
	If choice = 1
		ShowEntity gDevice
		Local result = RESULT_RESTART
		While result <> RESULT_MENU
			result = RunLevel(gLevel)
			If gAutoFail <> "" Then gFails = gFails + gAutoFail + "; " : gAutoFail = "" : result = RESULT_DONE
			If result = RESULT_DONE
				If gLevel = LEVEL_COUNT
					HideEntity gDevice
					ClearLevel()
					EndingScreen()
					gMenuScene = 0
					result = RESULT_MENU
				Else
					gLevel = gLevel + 1
				EndIf
			EndIf
		Wend
		HideEntity gDevice
		ClearLevel()
		gMenuScene = 0
	EndIf
	If gAutoTest Then Exit
Forever

SaveSettings()
If gAutoTest
	If gFails <> "" Then RuntimeError "Autotest failed: " + gFails
	DebugLog "autotest: all chambers finished"
EndIf
End

Function ReadCommandLine()
	Local c$ = " " + Lower(CommandLine()) + " "
	If Instr(c, " debug ") Then gDebug = 1
	If Instr(c, " nosave ") Then gNoSave = 1
	If Instr(c, " quick ") Then gQuick = 1
	If Instr(c, " autotest ") Then gAutoTest = 1 : gNoSave = 1 : gQuick = 1
	If Instr(c, " shots ") Then gShots = 1
	Local p = Instr(c, " level ")
	If p Then gStartLevel = Int(Mid(c, p + 7, 1)) : If gStartLevel < 1 Or gStartLevel > LEVEL_COUNT Then gStartLevel = 0
End Function
