# Fonts and text

Two fonts and a big one whose size you change, text that is measured and framed, centred text, and a column of the string commands applied to a sentence you can switch: its length, pieces cut from it, searching, upper and lower case, trimming, replacing, padding, and numbers written as text.

Run it from its own folder (the examples pane does). It needs no files of its own.

## Keys

- Left and Right: choose another sentence.
- Up and Down: make the big font larger or smaller.
- Esc: quit.

## Commands to read about

- [LoadFont](command:LoadFont): makes a font of a family and size; a family that is not installed gives a stand-in.
- [SetFont](command:SetFont): chooses the font that Text uses.
- [StringWidth](command:StringWidth): how wide a line is in the current font.
- [StringHeight](command:StringHeight): how high a line is.
- [Text](command:Text): draws a line, left aligned or centred.
- [Mid](command:Mid): a piece from the middle of a string.
- [Instr](command:Instr): finds one string inside another.
- [Replace](command:Replace): changes every occurrence of a piece.
- [LSet](command:LSet): pads a string to a width.
- [Hex](command:Hex): a number written in base 16.
