Loads a font of a given family or file and size, and gives you a handle to choose it with `SetFont`.

## Parameters

- `fontname$`: the name of a font family, such as `"Arial"`, or a font file such as `"fonts/title.ttf"`. A name that has a full stop in it is read as a file, found as other file names are, from the program's folder.
- `height`: the height of a line of text in pixels. Leave it out for 12.
- `bold`: any value but 0 makes the font bold. Leave it out for a normal weight.
- `italic`: any value but 0 makes the font italic. Leave it out for upright letters.
- `underline`: any value but 0 underlines the text. Leave it out for none.

## Returns

A font handle to pass to `SetFont` and `FreeFont`. It is 0 only when no font at all could be made.

## Things to know

- Open a window with `Graphics` first. Loading a font does not choose it: call `SetFont` with the handle.
- A family that is not installed does not fail: you get a stand-in font of the size you asked for. A file that cannot be read does not fail either. A handle that is not 0 therefore does not prove that the file was found.
- The line height `FontHeight()` gives may be a little different from `height`, for example 28 for a size of 30.
- A `height` above 200 is treated as 200, and `FontHeight()` then gives about 198.
- A `height` of 0 or less is not a line height: it asks for letters of that size instead (0 means 20), which gives a line about 15 per cent taller, so `0` gives 23.
- Calling `Graphics` again frees every font that was loaded and goes back to the default font, so load fonts again after it.
- Free a font you no longer need with `FreeFont`.
- In Blitz3D, Windows hints the glyphs of TrueType fonts. Bolt draws them without hinting, so one letter may sit up to 2 or 3 pixels from where Blitz3D puts it.

## See also

- `SetFont`
- `FreeFont`
- `Text`
- `FontHeight`
- `StringWidth`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

big = LoadFont("Arial",48,True)
small = LoadFont("Courier New",14)

While Not KeyHit(1)
	Cls
	Color 255,255,255

	SetFont big
	Text 320,140,"A big heading",True,True

	SetFont small
	Text 320,220,"Small text, " + FontHeight() + " pixels high",True
	Text 10,460,"Esc: quit"
	Flip
Wend

FreeFont big
FreeFont small
End
```
