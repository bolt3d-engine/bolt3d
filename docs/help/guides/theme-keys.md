# Theme keys

Every setting a theme can make, for `GuiTheme` files and `GuiStyle`. [Tutorial 8](../tutorials/08-your-own-theme.md) makes a theme step by step, and [Menus and settings](menus-and-settings.md) shows the patterns around it.

## How a key is found

A key names a control, a class and a property, or fewer of them:

- `property`: for every control, such as `color` or `font`.
- `control.property`: for one kind of control, such as `button.color`.
- `control.class.property`: for controls of one class, such as `button.danger.color`. The class is the last argument of a control: `GuiButton("Quit", "danger")`. Any word can be a class.

To draw a button with the class `danger`, the GUI looks for `button.danger.color`, then `button.color`, then `color`, first in the theme and then in the built-in values. So a key the theme sets, even one with no dot, wins over every built-in value, and a key with a dot wins over one without.

A theme file sets keys in `key = value` lines; `;` starts a comment, and a key it does not set keeps the dark look's value. `GuiStyle key$, value$` sets one key from the program. `GuiTheme` starts the look again and drops what `GuiStyle` set.

## Controls

`button`, `checkbox`, `slider`, `textfield`, `label`, `panel`, `progress`, `spinner`, `scroll`, `image`, `row`, `column`, `grid`.

## Properties

| Property | Value | What it is |
|---|---|---|
| `color` | a colour | the control's box (a button's face, a slider's track, a panel's ground) |
| `text-color` | a colour | its text |
| `hover-color` | a colour | the box under the mouse |
| `pressed-color` | a colour | the box while it is pressed |
| `border-color` | a colour | the edge line |
| `focus-color` | a colour | the ring round the control the keys are on |
| `fill-color` | a colour | the accent: a slider's and a progress bar's fill, a ticked box, selected text |
| `ground-color` | a colour | what a scroll region draws behind its contents |
| `radius` | GUI units | how round the corners are |
| `border` | GUI units | how thick the edge line is |
| `padding` | GUI units | the room inside the control, round its text or contents |
| `spacing` | GUI units | the room between the controls inside a panel, row, column or grid |
| `font` | a name and a size | the text's font |
| `image` | a picture and a width in pixels | a picture drawn in place of the box, as a 9-slice |
| `sound` | a sound file | played when a button is pressed or a check box clicked |

Colours are `#rgb`, `#rrggbb` or `#rrggbbaa` (the last two hexadecimal digits the alpha: `00` clear, `ff` solid).

Two keys are global only: `scale` (0.25 to 4) makes the whole GUI larger or smaller, and `font` with no dot is every control's font.

## Fonts, pictures and sounds

- Font names: `gui` and `gui-semibold` are the GUI's own font, Inter, regular and semi-bold; `builtin` is Bolt's pixel font. The names match in any case (`GUI 16`). Any other name is a font file in the theme's folder, else a font installed on the computer, else the pixel font.
- `image`: `panel.png 16` cuts the picture into nine parts: the corners keep their size (16 pixels, times the scale), the edges stretch along their length and the middle both ways.
- A theme file finds fonts, pictures and sounds in its own folder. Named with `GuiStyle` on a built-in look, they are found in the program's folder.

## The built-in looks

`GuiTheme "dark"` (the default) and `GuiTheme "light"`. Their classes: buttons `primary` (the accent) and `danger` (brick red); labels `title` (larger) and `muted` (smaller, grey, for secondary text and section labels). Every text colour in them has a contrast of 4.5:1 or more on its ground. Each key they set, with its value:

| Key | Dark | Light |
|---|---|---|
| `color` | `#262b33` | `#ffffff` |
| `text-color` | `#e6e8eb` | `#1c1f24` |
| `hover-color` | `#2f3540` | `#eef0f3` |
| `pressed-color` | `#1d2128` | `#e2e5ea` |
| `border-color` | `#3a404b` | `#c9ced6` |
| `focus-color` | `#7fa7d6` | `#2f5f96` |
| `fill-color` | `#3f72ab` | `#2f5f96` |
| `ground-color` | `#00000000` | same |
| `radius` | `4` | same |
| `border` | `1` | same |
| `padding` | `10` | same |
| `spacing` | `8` | same |
| `font` | `gui 16` | same |
| `scale` | `1` | same |
| `panel.color` | `#16191ef0` | `#f4f5f7f5` |
| `panel.border-color` | `#2c313a` | `#c9ced6` |
| `panel.padding` | `24` | same |
| `panel.spacing` | `14` | same |
| `label.muted.text-color` | `#9aa3ad` | `#5a626d` |
| `label.muted.font` | `gui-semibold 13` | same |
| `label.title.font` | `gui-semibold 22` | same |
| `button.font` | `gui-semibold 15` | same |
| `button.primary.color` | `#3f72ab` | `#2f5f96` |
| `button.primary.hover-color` | `#3a699d` | `#2a5687` |
| `button.primary.pressed-color` | `#356090` | `#264d79` |
| `button.primary.text-color` | `#ffffff` | same |
| `button.danger.color` | `#a4433a` | `#a3392f` |
| `button.danger.hover-color` | `#973e35` | `#96342b` |
| `button.danger.pressed-color` | `#8a3831` | `#8a3028` |
| `button.danger.text-color` | `#f2e9e7` | `#ffffff` |
| `textfield.color` | `#0f1114` | `#ffffff` |
| `textfield.fill-color` | `#3f72ab80` | `#2f5f9640` |
| `slider.color` | `#2c313a` | `#d5d9df` |
| `progress.color` | `#2c313a` | `#d5d9df` |
| `spinner.color` | `#9aa3ad4d` | `#5a626d4d` |
| `spinner.text-color` | `#9aa3ad` | `#5a626d` |
| `scroll.color` | `#2c313a` | `#d5d9df` |
| `scroll.hover-color` | `#9aa3ad` | `#5a626d` |
| `scroll.ground-color` | `#0f1114` | `#ffffff` |
| `scroll.border-color` | `#2c313a` | `#c9ced6` |
| `scroll.padding` | `4` | same |
| `scroll.radius` | `2` | same |

## Changing the accent

The built-in looks repeat their accent in several keys, so set these together: `fill-color`, `focus-color`, `button.primary.color`, `button.primary.hover-color`, `button.primary.pressed-color`, and `textfield.fill-color` with an alpha, so selected text stays readable (as `#3f72ab80`). A theme that sets only `fill-color` gets the selection in it at half its alpha. A theme that changes `color` or `text-color` should also set `hover-color` and `pressed-color`, and the `button.primary.*` and `button.danger.*` keys.

## See also

- [GuiTheme](command:GuiTheme) and [GuiStyle](command:GuiStyle).
- [GUI](category:gui): every `Gui` command.
- [Tutorial 8: your own theme](../tutorials/08-your-own-theme.md).
