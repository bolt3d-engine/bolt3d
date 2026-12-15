Changes one setting of the GUI's look, such as the colour of buttons or the size of the text.

## Parameters

- `key$`: the setting, written `control.property` (`"button.color"`), `control.class.property` (`"button.danger.color"`) or `property` alone for every control (`"font"`).
- `value$`: its new value, as a theme file writes it: a colour as `"#3a7bd5"`, a number as `"8"`, a font as `"gui-semibold 18"`.

## Things to know

- It changes the current theme until the next `GuiTheme`, which starts the look again. So call `GuiTheme` first, then `GuiStyle`. Doing both in every frame is cheap: the same `GuiStyle` calls after the same `GuiTheme` keep the theme as it is.
- Controls: `button`, `checkbox`, `slider`, `textfield`, `label`, `panel`, `progress`, `spinner`, `scroll`, `image`, `row`, `column`, `grid`. Properties: the colours `color`, `text-color`, `hover-color`, `pressed-color`, `border-color`, `focus-color`, `fill-color` (the accent) and `ground-color`; the sizes `radius`, `border`, `padding` and `spacing`; `font`, `image` and `sound`. Global keys: `scale` and `font`. The [menus and settings guide](../guides/menus-and-settings.md) explains them. The built-in values of every key are listed in Bolt's engine documentation, `docs/engine.md`, under "Themes".
- The built-in themes repeat their accent colour in several keys, so a new accent sets them all together. The guide shows which.
- A class is any word: `GuiStyle "button.big.font", "gui-semibold 24"` styles the buttons given `"big"` as their `class$`.
- Font, image and sound files are found in the program's folder (where `LoadImage` looks) when the theme is a built-in one, and in the theme file's folder when it is a file.
- A theme kept in the program's `Data` is set with `GuiStyle` in a loop, as the guide shows.
- It works before `Graphics`.
- A key or a value that is not right stops the program and says why: `Theme key "button.colour": unknown property "colour"`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiTheme`
- `GuiButton`
- `GuiLabel`
- `GuiPanel`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
GuiTheme "dark"
GuiStyle "button.radius", "12"
GuiStyle "button.big.font", "gui-semibold 24"
GuiStyle "label.title.text-color", "#f0c060"
While Not KeyHit(1)
	Cls
	GuiBegin
	GuiPanel "styled", 0, 0, 300, 220, "center"
		GuiLabel "Styled", "title"
		GuiButton("Round")
		GuiButton("Big", "big")
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
