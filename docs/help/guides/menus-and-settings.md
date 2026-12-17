# Menus and settings

Bolt has a GUI of its own for the screens around a game: a title menu, an options screen, a pause menu and a HUD. This guide builds each of them, keeps the options with Bolt's preferences, and changes the look. The example [gui](example:gui/main.bb) puts it all together over a small 3D game.

Real Blitz3D has none of the `Gui` commands, `SetPref` or `Pref$`, so a program that uses them does not run on real Blitz3D.

## A first menu

The GUI is drawn again in every frame. Between `GuiBegin` and `GuiEnd` the program says what is on the screen now: panels, and the controls in them. Each control answers at once. `GuiButton` gives 1 in the frame it is pressed, so it goes in an `If`.

```bb run
Graphics 800, 600, 0, 2
SetBuffer BackBuffer()
plays = 0
quit = False
While Not quit
	ClsColor 40, 60, 80 : Cls
	Text 10, 10, "Play pressed " + plays + " times"
	GuiBegin
	GuiPanel "title", 0, 0, 300, 250, "center"
		GuiLabel "My Game", "title"
		GuiLabel "A Bolt GUI", "muted"
		If GuiButton("Play", "primary") Then plays = plays + 1
		If GuiButton("Quit") Then quit = True
	GuiEndPanel
	GuiEnd
	If GuiBack() Then quit = True
	Flip
Wend
```

- `GuiPanel` puts a box on the screen. Here it is 300 by 250 in the middle (`"center"`). Its controls stack one under another. `GuiRow`, `GuiColumn`, `GuiGrid` and `GuiScroll` arrange them in other ways.
- Sizes are GUI units: pixels of a picture 720 pixels high. In a taller window the GUI grows with it; in a smaller one it keeps its size.
- The game draws first, then `GuiBegin` ... `GuiEnd`, then `Flip`. The GUI goes over what the game drew. A `Flip` before `GuiEnd` stops the program with `GuiBegin without GuiEnd`.
- Every block command has its end command. One missing stops the program and names it: `GuiPanel "title" is not closed`.
- The mouse, the keys and the gamepad all work. Up and Down (or Tab) move between the buttons, and Enter or Space presses. `GuiBack()` is 1 when the player presses Escape or the gamepad's second button.

## Screens

A game has several screens. Keep the one shown in a variable, and draw only that screen's panels in each frame.

A GUI that has just appeared takes no clicks, key presses or typing in its first frame. That is the first `GuiBegin` of the run, and the first after a frame without one. So the click or the key that opened a menu does not also press something in it. Keys and buttons held down, and the pointer's place, still count.

## An options screen saved with preferences

Each control takes the value to show and gives back the new one. `SetPref` keeps a value for the next run and `Pref$`, `PrefInt` and `PrefFloat` read it, so a control bound to a preference needs no other code. `SetPref` writes the file only when a value changed, so it costs nothing in a frame where the player changed nothing.

```bb run
Graphics 800, 600, 0, 2
SetBuffer BackBuffer()
Const TITLE = 0, OPTIONS = 1
Global mode = TITLE, quit = False
While Not quit
	ClsColor 40, 60, 80 : Cls
	GuiBegin
	Select mode
		Case TITLE : TitleScreen()
		Case OPTIONS : OptionsScreen()
	End Select
	GuiEnd
	Flip
Wend
End

Function TitleScreen()
	GuiPanel "title", 0, 0, 300, 250, "center"
		GuiLabel "Hello, " + Pref$("name", "Player"), "title"
		If GuiButton("Options", "primary") Then mode = OPTIONS
		If GuiButton("Quit") Then quit = True
	GuiEndPanel
	If GuiBack() Then quit = True
End Function

Function OptionsScreen()
	GuiPanel "options", 0, 0, 380, 320, "center"
		GuiLabel "Options", "title"
		SetPref "name", GuiTextField$("Name", Pref$("name", "Player"))
		SetPref "speed", GuiSlider#("Speed", PrefFloat("speed", 5), 1, 10)
		SetPref "hints", GuiCheckBox("Show hints", PrefInt("hints", 1))
		GuiRow
			If GuiButton("Back", "primary") Then mode = TITLE
			If GuiButton("Reset", "danger") Then DeletePref "speed" : DeletePref "hints"
		GuiEndRow
	GuiEndPanel
	If GuiBack() Then mode = TITLE
End Function
```

Run it twice: the second run shows the name and the settings from the first. The values are in the file `.prefs` beside the program; in a game made with `bolt export` they are in the game's save folder (see the [export guide](export.md)).

## Escape and text fields

A click on a text field gives it the keys. While it has them, Escape leaves the field instead of going back, and `GuiBack()` stays 0. A program that reads Escape itself with `KeyHit(1)` must do the same, or typing a name and pressing Escape ends the game. `GuiWantsKeys()` says whether the GUI used the keys in the last frame:

```bb run
Graphics 800, 600, 0, 2
SetBuffer BackBuffer()
name$ = ""
quit = False
While Not quit
	; Read Escape once a frame. While the field has the keys, it is the field's.
	If KeyHit(1) > 0 And GuiWantsKeys() = 0 Then quit = True
	Cls
	GuiBegin
	GuiPanel "name", 0, 0, 360, 160, "center"
		name = GuiTextField$("Your name", name)
		GuiLabel "Esc leaves the field, then quits.", "muted"
	GuiEndPanel
	GuiEnd
	Flip
Wend
```

`GuiWantsMouse()` does the same for the mouse. It is 1 while the pointer is over a panel or a control, so a click on a button is not also a shot in the game: `If MouseHit(1) And GuiWantsMouse() = 0 Then Shoot()`.

The GUI never takes input away from the game. `KeyHit`, `GetKey`, `MouseHit` and the rest give the same results with a GUI or without one. That is why the program asks `GuiWantsKeys()` and `GuiWantsMouse()`. Characters typed into a field reach `GetKey` too.

## A HUD over the game

A HUD shows the score and a pause button while the game runs. Two things make it fit:

- `GuiKeys 0` leaves the keys and the gamepad to the game. Without it, the arrows and Space would move through the HUD's buttons and press them. The mouse still works, and a text field the player clicked still takes typing. The menus set `GuiKeys 1` again.
- A click does not give a button the keyboard focus. So a pause button clicked once is not pressed again by the game's Space.

```bb run
Graphics 800, 600, 0, 2
SetBuffer BackBuffer()
x# = 400 : y# = 300 : dots = 0
paused = False : quit = False
While Not quit
	; Escape is the game's only when the GUI did not use it (GuiWantsKeys() answers for the last frame).
	esc = KeyHit(1) > 0 And GuiWantsKeys() = 0
	If Not paused
		x = x + 4 * (KeyDown(205) - KeyDown(203))
		y = y + 4 * (KeyDown(208) - KeyDown(200))
		If MouseHit(1) And GuiWantsMouse() = 0 Then dots = dots + 1
	EndIf
	Cls
	Oval x - 15, y - 15, 30, 30
	; The HUD leaves the keys to the game; the pause menu takes them.
	If paused Then GuiKeys 1 Else GuiKeys 0
	wasPaused = paused
	GuiBegin
	If paused
		GuiPanel "paused", 0, 0, 280, 220, "center"
			GuiLabel "Paused", "title"
			If GuiButton("Resume", "primary") Then paused = False
			If GuiButton("Quit") Then quit = True
		GuiEndPanel
		If GuiBack() Then paused = False
	Else
		GuiPanel "score", 10, 10, 200, 80
			GuiLabel "Clicks: " + dots
		GuiEndPanel
		GuiPanel "pause", 10, 10, 120, 70, "top-right"
			If GuiButton("Pause") Then paused = True
		GuiEndPanel
	EndIf
	GuiEnd
	; Escape pauses after the GUI's frame, so the pause menu does not take it as its own Back.
	If esc And wasPaused = 0 Then paused = True
	Flip
Wend
```

Labels, progress bars, images and spinners outside a panel let clicks through to the game. A panel takes the clicks over it.

## Keys, the gamepad and the mouse

- A panel shown for the first time gives its first control the focus, so a menu opens with its first choice ready: Enter alone takes it, and the first Down goes to the second. "For the first time" means not drawn in the last frame: a screen that comes back, a pause menu opened again, or a GUI shown again after a frame without `GuiBegin` all start on their first control. Only the first new panel with a control does it, and only with `GuiKeys 1`. The focus ring shows once a key is used, so a player who uses the mouse sees no change.
- Tab and Shift+Tab, Up and Down, or the gamepad's d-pad move the focus between controls. Left and Right move a slider. Enter, Space or the gamepad's first button press a button or tick a check box.
- Only the keys, the gamepad and a new panel give a button, check box or slider the focus; a click does not, and a click anywhere takes the focus away. A click on a text field gives it the focus and the keys. Enter or Escape give them back.
- `GuiFocused$()` says which control has the focus, by its id: its text after the panel's id, `"levels/Level 3"`. Show what the focused choice does (the level's blurb, the part's price) from it. `GuiFocus "levels/Level 3"` gives that control the focus when it is next drawn, so a level select can open on the last level played.
- `GuiBack()` is the gamepad's second button, or Escape when no text field has the keys. With `GuiKeys 0` it is always 0.
- `bolt run --input` drives the GUI as it drives the game: `key` lines move the focus and press, `type` lines type into the field that has the keys, and `mouse` lines click. So a script can walk through the menus in a test.

```text
# menu.txt: bolt run main.bb --input menu.txt
30   key down press        # the focus moves to the second control
40   key enter press       # and presses it
60   mouse 400,300 click   # a click in the program's pixels
80   type Ada              # types into the field that has the keys
```

## Themes

The GUI has two built-in looks, `GuiTheme "dark"` (the default) and `GuiTheme "light"`. `GuiStyle` changes one setting of the look, and a theme file changes many. `GuiTheme`, `GuiStyle` and `GuiKeys` work before `Graphics`.

A setting is a key and a value. The key is `control.property`, `control.class.property`, or a `property` for every control: `button.color`, `button.danger.color`, `font`. The class is the last argument of a control, such as `"primary"` in `GuiButton("Play", "primary")`. Any word can be a class.

- Controls: `button`, `checkbox`, `slider`, `textfield`, `label`, `panel`, `progress`, `spinner`, `scroll`, `image`, `row`, `column`, `grid`.
- Colours, written `#rgb`, `#rrggbb` or `#rrggbbaa`: `color`, `text-color`, `hover-color`, `pressed-color`, `border-color`, `focus-color`, `fill-color` (the accent: a slider's fill, a progress bar, a ticked box, selected text) and `ground-color`.
- Sizes in GUI units: `radius`, `border`, `padding`, `spacing`. The global `scale` makes the whole GUI larger or smaller.
- `font`: a name and a size, such as `gui 18`. `gui` and `gui-semibold` are the GUI's own font, Inter; `builtin` is Bolt's pixel font; any other name is a font file, or a font installed on the computer.
- `image`: a picture and a border in pixels, such as `panel.png 12`, drawn stretched around the border (a 9-slice).
- `sound`: a sound file, played when a button is pressed or a check box is clicked.

Every key with the value it has in both built-in themes is on the page [Theme keys](theme-keys.md), and [Tutorial 8](../tutorials/08-your-own-theme.md) makes a theme of its own step by step.

### Changing the accent

The built-in looks repeat their accent colour in several keys. To change it, set them all together, as the note "Changing the accent" in `docs/engine.md` says. A theme kept in the program's `Data` is set with `GuiStyle` in a loop. This is a pattern, not a command: the program reads the pairs itself.

```bb run
Graphics 800, 600, 0, 2
SetBuffer BackBuffer()
GuiTheme "dark"
Restore greenAccent
Repeat
	Read key$, value$
	If key$ = "" Then Exit
	GuiStyle key$, value$
Forever
level# = 0.6
While Not KeyHit(1)
	Cls
	GuiBegin
	GuiPanel "green", 0, 0, 340, 220, "center"
		GuiLabel "A green accent", "title"
		level = GuiSlider#("Level", level, 0, 1)
		GuiProgress level
		GuiButton("Play", "primary")
	GuiEndPanel
	GuiEnd
	Flip
Wend
End

.greenAccent
Data "fill-color", "#387d52", "focus-color", "#7fc49a"
Data "button.primary.color", "#387d52", "button.primary.hover-color", "#34734b"
Data "button.primary.pressed-color", "#2f6945", "textfield.fill-color", "#387d5280"
Data "", ""
```

`GuiTheme` starts the look again: it drops what `GuiStyle` set. So a program that switches between the dark and the light look calls `GuiStyle` again after each `GuiTheme`, as the example gui does.

### A theme file

A theme file holds one `key = value` line per setting, and `;` starts a comment. Keys it does not set keep the dark theme's values.

```text
; theme.txt, beside the program
font = gui 18
panel.color = #20242cf0
button.radius = 10
button.primary.color = #387d52
button.sound = click.wav
```

`GuiTheme "theme.txt"` finds the file as `LoadImage` finds a file, and `bolt export` packs it with the game. Fonts, pictures and sounds named in it are found in the file's folder; named with `GuiStyle` on a built-in theme, in the program's folder. A program may call `GuiTheme` in every frame: the file is read again only when it has changed on the disk, so it can be edited while the game runs.

Errors stop the program and say what is wrong: `Theme file "theme.txt" not found`, `Theme file "theme.txt" could not be read`, a bad line as `theme.txt(3): ...`, a bad key from `GuiStyle` as `Theme key "button.colour": unknown property "colour"`, and a sound that cannot be loaded, when its control is clicked, as `Theme sound "<path>" could not be loaded`.

## See also

- [GUI](category:gui): every `Gui` command, each with its page.
- [Preferences](category:preferences): `SetPref`, `Pref$` and the other commands that keep settings.
- [Exporting a game as an app](export.md): where the settings are kept in an exported game.
- The games [Nimbus Roll](example:games/nimbus-roll/main.bb), [Emberwall](example:games/emberwall/main.bb), [TENSILE](example:games/tensile/main.bb), [Cargo Hill](example:games/cargo-hill/main.bb), [Dustline](example:games/dustline/main.bb) and [Fuse Alley](example:games/fuse-alley/main.bb) (with a network lobby): whole menus, settings and pause screens with a theme file each, and `bolt new game`'s template.
