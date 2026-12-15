; gui - a Bolt sample (Apache 2.0 licence, like the rest of the repository).
;
; Shows: Bolt's GUI and its preferences store (Blitz3D has neither). A title screen with the player's name, Play,
; Options and Quit; an options screen whose controls are bound to preferences, so that the settings are still there the
; next time the sample runs; and a small game, a cube collecting gems, with a HUD and a pause button. Every frame draws
; the GUI between GuiBegin and GuiEnd, after RenderWorld and before Flip. The menus move with the keys (GuiKeys 1); the
; HUD leaves the arrows to the game (GuiKeys 0). The settings are kept in the file .prefs next to the program.
; Keys: in the menus the arrows (or the mouse) choose and Enter presses; in the game the arrows move the cube.
; Esc pauses the game, goes back from a menu and quits from the title screen.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/gui/main.bb

Graphics3D 800, 600, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt sample: gui"

Const KEY_ESC = 1, KEY_UP = 200, KEY_LEFT = 203, KEY_RIGHT = 205, KEY_DOWN = 208
Const TITLE = 0, OPTIONS = 1, PLAYING = 2, PAUSED = 3
Const GEMS = 8

Global mode = TITLE         ; the screen shown
Global optionsFrom = TITLE  ; where the options screen goes back to
Global quit, restyle        ; restyle: the look changed, set it again after this frame's GUI
Global found, roundTime#    ; gems found this round, and the seconds it has taken

; The scene: a floor, the player's cube and the gems.
AmbientLight 80, 80, 90
sun = CreateLight() : RotateEntity sun, 50, -30, 0
cam = CreateCamera() : PositionEntity cam, 0, 10, -12 : RotateEntity cam, 40, 0, 0
CameraClsColor cam, 20, 24, 30
ground = CreatePlane() : EntityColor ground, 70, 120, 80
Global player = CreateCube()
ScaleEntity player, 0.5, 0.5, 0.5 : EntityColor player, 230, 180, 60
Dim gem(GEMS), taken(GEMS)
For i = 1 To GEMS
	gem(i) = CreateSphere(8)
	ScaleEntity gem(i), 0.3, 0.3, 0.3 : EntityColor gem(i), 90, 200, 255
Next

ApplyLook()
NewRound()
clock = MilliSecs()

Repeat
	now = MilliSecs() : dt# = (now - clock) / 1000.0 : clock = now
	If dt > 0.1 Then dt = 0.1

	; Escape is read once a frame. GuiWantsKeys() still answers for the last frame: 1 while a text field has the keys,
	; and then this Escape is the field's (it leaves the field), not the program's.
	hit = KeyHit(KEY_ESC)
	esc = hit > 0 And GuiWantsKeys() = 0

	If mode = PLAYING Then Play(dt)
	For i = 1 To GEMS : TurnEntity gem(i), 0, 90 * dt, 0 : Next
	RenderWorld

	; The HUD over the game leaves the keys to it; the menus move with them.
	If mode = PLAYING Then GuiKeys 0 Else GuiKeys 1
	shown = mode
	GuiBegin
	Select mode
		Case TITLE : TitleScreen()
		Case OPTIONS : OptionsScreen()
		Case PLAYING : Hud()
		Case PAUSED : PauseScreen()
	End Select
	GuiEnd

	; Escape acts after the GUI's frame, so the pause menu it opens does not take it as its own Back.
	If esc
		If shown = TITLE Then quit = True
		If shown = PLAYING Then mode = PAUSED
	EndIf
	If restyle Then ApplyLook() : restyle = False
	Flip
Until quit
End

; The title screen. The name field is bound to a preference: it shows the saved name, and SetPref keeps what is typed.
Function TitleScreen()
	GuiPanel "title", 0, 0, 320, 290, "center"
		GuiLabel "Gem Run", "title"
		GuiLabel "A Bolt GUI sample", "muted"
		SetPref "name", GuiTextField$("Name", Pref$("name", "Player"))
		If GuiButton("Play", "primary") Then NewRound() : mode = PLAYING
		If GuiButton("Options") Then optionsFrom = TITLE : mode = OPTIONS
		If GuiButton("Quit") Then quit = True
	GuiEndPanel
End Function

; The options. Each control shows the saved value and saves the new one: SetPref writes the file only when a value
; changed (on the next Flip), so binding a control like this every frame costs nothing.
Function OptionsScreen()
	GuiPanel "options", 0, 0, 360, 245, "center"
		GuiLabel "Options", "title"
		; This sample makes no sound; a game with sounds gives the volume to ChannelVolume.
		SetPref "volume", GuiSlider#("Volume (silent here)", PrefFloat("volume", 1), 0, 1)
		SetPref "speed", GuiSlider#("Speed", PrefFloat("speed", 6), 2, 12)
		light = GuiCheckBox("Light theme", PrefInt("light"))
		green = GuiCheckBox("Green accent", PrefInt("green"))
		If light <> PrefInt("light") Or green <> PrefInt("green")
			SetPref "light", light : SetPref "green", green
			restyle = True
		EndIf
		GuiRow
			back = GuiButton("Back", "primary")
			If GuiButton("Reset options", "danger") Then ResetOptions()
		GuiEndRow
	GuiEndPanel
	If back Or GuiBack() Then mode = optionsFrom
End Function

; The HUD over the game: click-through labels and a progress bar, and a button. GuiKeys 0 keeps the arrows the game's.
Function Hud()
	GuiPanel "score", 10, 10, 220, 160
		GuiLabel Pref$("name", "Player"), "title"
		GuiLabel "Gems: " + found + " of " + GEMS
		GuiProgress Float(found) / GEMS
		If PrefFloat("best") > 0 Then GuiLabel "Best: " + Seconds$(PrefFloat("best")), "muted"
	GuiEndPanel
	GuiPanel "pause", 10, 10, 100, 60, "top-right"
		If GuiButton("Pause") Then mode = PAUSED
	GuiEndPanel
End Function

; The pause menu. GuiBack() is Escape (or the pad's B) here: the menus take Escape through it.
Function PauseScreen()
	GuiPanel "paused", 0, 0, 280, 230, "center"
		GuiLabel "Paused", "title"
		GuiLabel "Time: " + Seconds$(roundTime), "muted"
		If GuiButton("Resume", "primary") Then mode = PLAYING
		If GuiButton("Options") Then optionsFrom = PAUSED : mode = OPTIONS
		If GuiButton("Title screen") Then mode = TITLE
	GuiEndPanel
	If GuiBack() Then mode = PLAYING
End Function

; The options back to their defaults: DeletePref removes each, and the controls show their defaults again. The name and
; the best time stay (ClearPrefs would remove every preference).
Function ResetOptions()
	DeletePref "volume" : DeletePref "speed" : DeletePref "light" : DeletePref "green"
	restyle = True
End Function

; The look: a built-in theme, and one accent on top of it. The built-in looks repeat their accent in several keys, so
; all of them are set together (docs/engine.md, "Changing the accent"). GuiTheme drops what GuiStyle set before. The
; focus ring must stand out from the panel: light green on the dark theme, dark green on the light one (as the
; built-in themes do with their blue), and the text field's selection is fainter on the light theme.
Function ApplyLook()
	If PrefInt("light") Then GuiTheme "light" Else GuiTheme "dark"
	If PrefInt("green")
		GuiStyle "fill-color", "#387d52"
		GuiStyle "button.primary.color", "#387d52"
		GuiStyle "button.primary.hover-color", "#34734b"
		GuiStyle "button.primary.pressed-color", "#2f6945"
		If PrefInt("light")
			GuiStyle "focus-color", "#2f6945"
			GuiStyle "textfield.fill-color", "#387d5240"
		Else
			GuiStyle "focus-color", "#7fc49a"
			GuiStyle "textfield.fill-color", "#387d5280"
		EndIf
	EndIf
End Function

; A round: the cube in the middle and the gems in a ring around it.
Function NewRound()
	PositionEntity player, 0, 0.5, 0
	For i = 1 To GEMS
		ShowEntity gem(i) : taken(i) = 0
		PositionEntity gem(i), 6 * Sin(i * 360 / GEMS), 0.5, 6 * Cos(i * 360 / GEMS)
	Next
	found = 0 : roundTime = 0
End Function

; The game: the arrows move the cube at the speed from the options; touching a gem takes it. The best time is a
; preference too.
Function Play(dt#)
	roundTime = roundTime + dt
	speed# = PrefFloat("speed", 6) * dt
	MoveEntity player, (KeyDown(KEY_RIGHT) - KeyDown(KEY_LEFT)) * speed, 0, (KeyDown(KEY_UP) - KeyDown(KEY_DOWN)) * speed
	x# = EntityX(player) : z# = EntityZ(player)
	If x < -9 Then x = -9
	If x > 9 Then x = 9
	If z < -9 Then z = -9
	If z > 9 Then z = 9
	PositionEntity player, x, 0.5, z
	For i = 1 To GEMS
		If taken(i) = 0 And EntityDistance(player, gem(i)) < 0.9
			taken(i) = 1 : HideEntity gem(i) : found = found + 1
		EndIf
	Next
	If found = GEMS
		If PrefFloat("best") = 0 Or roundTime < PrefFloat("best") Then SetPref "best", roundTime
		NewRound()
	EndIf
End Function

; Seconds with one decimal, as "12.3 s".
Function Seconds$(s#)
	tenths = Int(s * 10)
	Return (tenths / 10) + "." + (tenths Mod 10) + " s"
End Function
