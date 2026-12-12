; text - a Bolt example program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: fonts and text. LoadFont and SetFont choose how Text looks, StringWidth and StringHeight measure it (a framed
; line and a centred line prove the numbers), and a column of the string commands works on a sentence you can change:
; Len, Left, Right, Mid, Instr, Upper, Lower, Trim, Replace, Chr, Asc, LSet, RSet, Hex and Bin.
; Keys: Left and Right choose a sentence; Up and Down change the size of the big font; Esc quits. No files needed.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/text/main.bb

Graphics 800, 600, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt text example"

Const KEY_ESC = 1, KEY_UP = 200, KEY_LEFT = 203, KEY_RIGHT = 205, KEY_DOWN = 208

; A normal font for the lists, and a bold one for the headings. A family that is not installed gives a stand-in.
small = LoadFont("Arial", 14)
bold = LoadFont("Arial", 16, True)
size = 40
big = LoadFont("Arial", size, True)

; The sentences to work on. Dim starts counting at 0, so three sentences are 0, 1 and 2.
Dim sentences$(2)
sentences(0) = "  Bolt draws text with fonts  "
sentences(1) = "the quick brown fox jumps over the lazy dog"
sentences(2) = "Hello, hello, hello!"
choice = 0

; Draws a line of text and a frame around it, using the size StringWidth and StringHeight measured.
Function Framed(x, y, s$)
	w = StringWidth(s)
	h = StringHeight(s)
	Color 70, 70, 110
	Rect x - 3, y - 3, w + 6, h + 6, False
	Color 255, 255, 255
	Text x, y, s
End Function

While Not KeyHit(KEY_ESC)
	If KeyHit(KEY_LEFT) Then choice = (choice + 2) Mod 3
	If KeyHit(KEY_RIGHT) Then choice = (choice + 1) Mod 3
	If KeyHit(KEY_UP) Or KeyHit(KEY_DOWN)
		; Changing the size means loading the font again; free the old one first.
		If KeyDown(KEY_UP) Then size = size + 4 Else size = size - 4
		If size < 16 Then size = 16
		If size > 56 Then size = 56
		FreeFont big
		big = LoadFont("Arial", size, True)
	EndIf
	s$ = sentences(choice)

	Cls
	SetFont bold
	Color 255, 220, 100
	Text 20, 12, "Fonts, measuring and the string commands"
	SetFont small
	Color 200, 200, 200
	Text 20, 36, "Left / Right: another sentence   Up / Down: size of the big font (" + size + ")   Esc: quit"

	; Fonts: the big font, measured, and centred in a band with the Text command's centring options.
	SetFont big
	bigHeight = FontHeight() : bigWidth = FontWidth()      ; measured while the big font is the chosen one
	centred$ = "Centred on x = 400"
	centredWidth = StringWidth(centred)
	Framed 20, 70, "Big " + size
	Color 90, 90, 140
	Line 400, 70, 400, 70 + bigHeight * 2 + 10
	Color 255, 255, 255
	Text 400, 70 + bigHeight + 10, centred, True, False
	SetFont small
	Color 160, 200, 255
	Text 20, 70 + bigHeight * 2 + 30, "Big font: " + bigWidth + " wide at most, " + bigHeight + " high. The centred line is " + centredWidth + " wide."

	; The string commands, each with what it gave for the chosen sentence.
	y = 250
	Color 255, 220, 100
	SetFont bold
	Text 20, y, "The sentence is:" : y = y + 22
	SetFont small
	Color 255, 255, 255
	Framed 20, y, s : y = y + 28

	Color 200, 255, 200
	Text 20, y, "Len: " + Len(s) : y = y + 18
	Text 20, y, "Left(s, 6): [" + Left(s, 6) + "]   Right(s, 6): [" + Right(s, 6) + "]" : y = y + 18
	Text 20, y, "Mid(s, 5, 7): [" + Mid(s, 5, 7) + "]" : y = y + 18
	Text 20, y, "Instr(s, 'o'): " + Instr(s, "o") + "   Instr(s, 'o', 10): " + Instr(s, "o", 10) : y = y + 18
	Text 20, y, "Upper: " + Upper(s) : y = y + 18
	Text 20, y, "Lower: " + Lower(s) : y = y + 18
	Text 20, y, "Trim: [" + Trim(s) + "]" : y = y + 18
	Text 20, y, "Replace(s, 'o', '0'): " + Replace(s, "o", "0") : y = y + 18
	Text 20, y, "LSet(Trim(s), 24): [" + LSet(Trim(s), 24) + "]" : y = y + 18
	Text 20, y, "RSet(Trim(s), 24): [" + RSet(Trim(s), 24) + "]" : y = y + 18

	; Characters and numbers.
	Color 255, 200, 160
	y = 250
	Text 480, y, "Asc('A'): " + Asc("A") + "   Chr(66): " + Chr(66) : y = y + 18
	Text 480, y, "Hex(255): " + Hex(255) + "   Bin(10): " + Right(Bin(10), 8) : y = y + 18
	Text 480, y, "Str(3.5): " + Str(3.5) + "   Int('42'): " + Int("42") : y = y + 18
	Text 480, y, "First letter, one step on: " + Chr(Asc(Left(Trim(s), 1)) + 1) : y = y + 18
	Text 480, y, "Float('2.5') * 2: " + (Float("2.5") * 2) : y = y + 18
	Text 480, y, "CurrentDate: " + CurrentDate() : y = y + 18
	Text 480, y, "CurrentTime: " + CurrentTime() : y = y + 18

	Flip
Wend
End
