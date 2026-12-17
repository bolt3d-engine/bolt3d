# Tutorial 8: your own theme

Bolt's menus, buttons and sliders (the `Gui` commands) come in a dark look and a light one. This tutorial gives a small title menu a look of its own, Meadow: cream panels in a green frame, a green accent, round corners, bigger titles. The program hardly changes. The look lives in a theme file, a text file of `key = value` lines, and the menu picks up every change to it while it runs.

## Step 1: a menu in the built-in look

```bb
Repeat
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
```

Every frame draws the whole menu between `GuiBegin` and `GuiEnd`. Each control gives its answer at once: the text field gives the name, the slider the volume, the check box 1 or 0, and a button 1 in the frame it is pressed. The panel is 400 x 470 and sits in the middle of the window ("center").

Some controls have a word after them, a class: `"title"`, `"muted"`, `"primary"`, `"danger"` and `"hint"`. A class picks out controls for the look. The built-in looks know the first four. `"hint"` is new: until the theme gives it a look, it looks like any other label.

Run it as it is and you see the dark look. The [Menus and settings](../guides/menus-and-settings.md) guide builds menus like this one step by step.

## Step 2: a theme file

Make a folder `media/meadow` beside the program and a text file `theme.txt` in it, with one line for now:

```text
; Meadow: the look of Tutorial 8's menu. One key = value a line; ; starts a comment.
color = #e9dfc4
```

Then tell the program about it, at the top of the loop:

```bb
	GuiTheme "media/meadow/theme.txt"
```

The buttons turn cream. `GuiTheme` is called in every frame, which costs almost nothing: Bolt reads the file again only when it has changed on the disk. So keep the program running, change the theme file, save it, and the menu changes in the window. The rest of this tutorial is done that way.

A key the file does not set keeps the value it has in the dark look. Every key, with its value in both built-in looks, is on the page [Theme keys](../guides/theme-keys.md). Keeping the theme in a folder of its own, with the pictures it names, makes it easy to copy to another game.

## Step 3: the colours of every control

```text
color = #e9dfc4
text-color = #2b2a22
hover-color = #f3ebd5
pressed-color = #d9cca8
border-color = #b8a77e
```

A key with no dot is for every control. A colour is `#rrggbb` in hexadecimal, red, green and blue from `00` to `ff`, or `#rrggbbaa` with an alpha (`00` clear, `ff` solid). `hover-color` is a control under the mouse, `pressed-color` one being pressed.

Some controls set a colour of their own in the dark look, and those still look dark. A key with a dot is for one kind of control and wins over the key with no dot:

```text
textfield.color = #fffaf0
slider.color = #d9cca8
progress.color = #d9cca8
```

## Step 4: the accent

The accent is the colour that stands out: a slider's fill, a progress bar, a ticked box, the focus ring, the main button. The built-in looks repeat it in several keys, so set them together:

```text
fill-color = #3e8a4f
focus-color = #2f6b3c
button.primary.color = #3e8a4f
button.primary.hover-color = #4a9a5c
button.primary.pressed-color = #337342
button.primary.text-color = #ffffff
textfield.fill-color = #3e8a4f60
```

`button.primary.color` has three parts: the control, the class and the property. It is the colour of a button with the class `"primary"` only. `textfield.fill-color` is the colour behind selected text in a text field; its alpha `60` keeps the text readable on it.

## Step 5: shape and size

```text
radius = 10
border = 2
padding = 12
scale = 1.1
```

`radius` rounds the corners, `border` sets how thick the edge line is, and `padding` is the room between a control's edge and its text. `spacing`, not used here, is the room between controls. These sizes are in GUI units: `scale` makes the whole GUI larger or smaller, 1.1 here, a tenth larger than a GUI unit to a pixel.

## Step 6: fonts

```text
font = gui 16
button.font = gui-semibold 16
label.title.font = gui-semibold 30
label.title.text-color = #2f5d3a
```

A font is a name and a size. `gui` and `gui-semibold` are the GUI's own font, Inter, regular and a little bolder. `builtin` is Bolt's pixel font. Any other name is a font file in the theme's folder, such as `myfont.ttf 18`, or a font installed on the computer. The title is now 30 high and green.

## Step 7: classes

```text
label.muted.text-color = #6b6450
button.danger.color = #b5523b
button.danger.hover-color = #c4614a
button.danger.pressed-color = #9c4532
button.danger.text-color = #ffffff
label.hint.font = builtin 13
label.hint.text-color = #7a705a
```

The first five lines restyle the built-in classes `muted` (quieter text) and `danger` (a button that ends or deletes something). The last two give the class `hint` its look: the line at the bottom of the menu now shows in the pixel font. Any word can be a class, and a control can use the same class on every screen of a game.

## Step 8: a picture behind the panel

```text
panel.image = panel.png 32
panel.padding = 30
```

`panel.image` draws a picture in place of the panel's box: here a cream square with a green frame and round corners, 96 x 96 pixels, in the theme's folder. The number after its name is the width of its edges in pixels. The picture is cut into nine parts: the four corners keep their size, the edges stretch along their length, and the middle stretches both ways. This is a 9-slice, and it keeps the frame and the corners sharp however big the panel is. Any control can have an `image` the same way, such as `button.primary.image`.

`panel.padding = 30` keeps the controls inside the frame.

A theme can also give a control a sound, played when it is pressed: `button.sound = click.wav`, with the sound file in the theme's folder. This tutorial stays quiet.

## The whole program

```bb run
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
```

`GuiKeys 1` lets the keys move through the menu: Up and Down go from control to control, Enter presses, and Left and Right move the slider.

The finished program and its theme are in the examples pane: [08-your-own-theme.bb](example:tutorials/08-your-own-theme/main.bb). The theme file, `media/meadow/theme.txt`, holds every line of steps 2 to 8.

## Try next

- Make everything bigger with `scale = 1.4`, or smaller with `scale = 0.9`.
- Round the buttons fully: `button.radius = 22`.
- Give the menu a dark meadow instead: dark `color` and `panel` colours, light `text-color`. Check that the text stays easy to read.
- Set one key from the program, without the file: `GuiStyle "button.primary.color", "#2f5d9a"` after `GuiTheme`. A `GuiTheme` call starts the look again and drops what `GuiStyle` set, so call `GuiStyle` after it.
- Look at the theme files of the games, each a `theme.txt` beside its `main.bb`: [Cargo Hill](example:games/cargo-hill/main.bb) and [Fuse Alley](example:games/fuse-alley/main.bb) are two.
