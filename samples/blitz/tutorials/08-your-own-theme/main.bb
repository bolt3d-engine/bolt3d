; Tutorial 8: your own theme. Written for this project (Apache 2.0 licence, like the rest of the repository).
; A small title menu in a look of its own: its colours, sizes, fonts and the panel's picture all come from the theme
; file media/meadow/theme.txt. Change that file while the program runs, save it, and the menu changes. Esc quits.

Graphics 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Tutorial 8: your own theme"
GuiKeys 1

name$ = "Robin"
volume# = 0.7
hard = 0
message$ = "Pick a button."

Repeat
	; The file is read again only when it has changed, so this costs nothing in most frames.
	GuiTheme "media/meadow/theme.txt"

	ClsColor 120,170,110
	Cls

	GuiBegin
	GuiPanel "menu", 0, 0, 400, 470, "center"
		GuiLabel "Meadow Run", "title"
		GuiLabel "A menu in a look of its own", "muted"
		name = GuiTextField("Name", name)
		volume = GuiSlider("Volume", volume, 0, 1)
		GuiProgress volume
		hard = GuiCheckBox("Hard mode", hard)
		If GuiButton("Play", "primary") Then message = "Off you go, " + name + "!"
		If GuiButton("Options") Then message = "No options yet."
		quit = GuiButton("Quit", "danger")
		GuiLabel message, "hint"
	GuiEndPanel
	GuiEnd

	Flip
Until quit Or KeyHit(1)
End
