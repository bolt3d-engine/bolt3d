Chooses the look of the GUI: one of the two built-in themes, or a theme file of your own.

## Parameters

- `name$`: `"dark"` (the default) or `"light"`, in any case, for a built-in theme. Any other name is a theme file, found as `LoadImage` finds a file, such as `"theme.txt"`.

## Things to know

- A theme file holds one `key = value` line per setting, such as `button.color = #3a7bd5`; `;` starts a comment. Keys it does not set keep the dark theme's values. The keys are the ones `GuiStyle` takes; the [menus and settings guide](../guides/menus-and-settings.md) shows a whole file, [Theme keys](../guides/theme-keys.md) lists every key, and [Tutorial 8](../tutorials/08-your-own-theme.md) makes a theme step by step.
- Fonts, images and sounds named in a theme file are found in the file's folder. Named with `GuiStyle` on a built-in theme, they are found in the program's folder, where `LoadImage` looks: the folder at the `GuiTheme` call, or at the first Gui command when there is none. A `ChangeDir` after that does not change where they are found; call `GuiTheme` again.
- `GuiTheme` starts the look again: it drops what `GuiStyle` set before. Call `GuiStyle` after it.
- Calling it in every frame costs little. A file is read again only when it has changed on the disk, and the same theme set again with no `GuiStyle` since is kept as it is.
- It works before `Graphics`. `bolt export` packs a theme file in the program's folder with the game, as it packs pictures.
- A file that is not there stops the program with `Theme file "<name>" not found`, and one that cannot be read with `Theme file "<name>" could not be read`. A bad line stops it naming the file and the line: `theme.txt(3): ...`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiStyle`
- `GuiBegin`
- `GuiLabel`
- `SetPref`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
light = 0
While Not KeyHit(1)
	If light Then GuiTheme "light" Else GuiTheme "dark"
	ClsColor 90, 110, 130 : Cls
	GuiBegin
	GuiPanel "look", 0, 0, 280, 200, "center"
		GuiLabel "Look", "title"
		light = GuiCheckBox("Light theme", light)
		GuiButton("Play", "primary")
		GuiButton("Quit", "danger")
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
