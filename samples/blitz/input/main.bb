; input - a Bolt example program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: a live picture of the keyboard and the mouse. Every key you hold is lit on a little keyboard (KeyDown), the
; keys you pressed since the last frame are listed (KeyHit), the mouse shows its position, how far it moved
; (MouseXSpeed, MouseYSpeed), its three buttons (MouseDown), the clicks counted (MouseHit) and the wheel (MouseZ).
; Game pads do not work in Bolt yet, so this example does not read one.
; Keys: the keys drawn on the little keyboard light up when held; Space clears the counters; Esc quits. No files needed.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/input/main.bb

Graphics 800, 600, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt input example"

Const KEY_ESC = 1, KEY_SPACE = 57

; A key on the picture: where it sits, how big it is, and its scan code (the number KeyDown wants).
Type Key
	Field code, x, y, w, h
	Field name$
End Type

; Adds one row of keys. "codes" lists the scan codes, "names" the letters on the keys, both separated by commas.
Function AddRow(codes$, names$, x, y)
	While codes <> ""
		comma = Instr(codes, ",")
		k.Key = New Key
		If comma > 0
			k\code = Int(Left(codes, comma - 1))
			k\name = Left(names, Instr(names, ",") - 1)
			codes = Mid(codes, comma + 1)
			names = Mid(names, Instr(names, ",") + 1)
		Else
			k\code = Int(codes)
			k\name = names
			codes = ""
		EndIf
		k\x = x : k\y = y : k\w = 36 : k\h = 36
		x = x + 40
	Wend
End Function

; The scan codes are the ones of a PC keyboard: 2 is the 1 key, 16 is Q, 30 is A, 44 is Z.
AddRow "2,3,4,5,6,7,8,9,10,11", "1,2,3,4,5,6,7,8,9,0", 30, 90
AddRow "16,17,18,19,20,21,22,23,24,25", "Q,W,E,R,T,Y,U,I,O,P", 50, 130
AddRow "30,31,32,33,34,35,36,37,38", "A,S,D,F,G,H,J,K,L", 60, 170
AddRow "44,45,46,47,48,49,50", "Z,X,C,V,B,N,M", 80, 210

; The recent hits: a list of text lines, the newest first.
Dim recent$(7)
hits = 0
clicks = 0

While Not KeyHit(KEY_ESC)
	; Space clears the counters. KeyHit tells us it was pressed once since we last asked.
	If KeyHit(KEY_SPACE)
		hits = 0 : clicks = 0
		For i = 0 To 7 : recent(i) = "" : Next
	EndIf

	; Remember every key hit in this frame: ask each key of the picture.
	For k.Key = Each Key
		If KeyHit(k\code)
			For i = 7 To 1 Step -1 : recent(i) = recent(i - 1) : Next
			recent(0) = k\name + " (code " + k\code + ")"
			hits = hits + 1
		EndIf
	Next
	For b = 1 To 3
		If MouseHit(b) Then clicks = clicks + 1
	Next
	wheel = MouseZ()

	Cls
	Color 255, 255, 255
	Text 20, 15, "The keyboard and the mouse, live", False, False
	Text 20, 35, "Hold a key to light it. Move the mouse, press its buttons, turn the wheel."
	Text 20, 55, "Space: clear the counters   Esc: quit"

	; The little keyboard: a key held now is bright (KeyDown), the others are dark.
	For k.Key = Each Key
		If KeyDown(k\code) Then Color 255, 200, 40 Else Color 50, 50, 80
		Rect k\x, k\y, k\w, k\h, True
		Color 140, 140, 180
		Rect k\x, k\y, k\w, k\h, False
		If KeyDown(k\code) Then Color 0, 0, 0 Else Color 220, 220, 220
		Text k\x + k\w / 2, k\y + k\h / 2, k\name, True, True
	Next

	Color 255, 255, 255
	Text 20, 270, "Keys pressed (KeyHit), newest first: " + hits + " in all"
	For i = 0 To 7
		Text 40, 290 + i * 16, recent(i)
	Next

	; The mouse side: position, speed, the buttons and the wheel.
	mx = MouseX() : my = MouseY()
	Text 450, 270, "Mouse x " + mx + "  y " + my
	Text 450, 290, "Moved by " + MouseXSpeed() + ", " + MouseYSpeed() + " since the last frame"
	Text 450, 310, "Wheel position " + wheel
	Text 450, 330, "Clicks counted (MouseHit): " + clicks
	For b = 1 To 3
		If MouseDown(b) Then Color 255, 200, 40 Else Color 50, 50, 80
		Rect 450 + (b - 1) * 100, 360, 90, 50, True
		Color 140, 140, 180
		Rect 450 + (b - 1) * 100, 360, 90, 50, False
		If MouseDown(b) Then Color 0, 0, 0 Else Color 220, 220, 220
		Text 495 + (b - 1) * 100, 385, "Button " + b, True, True
	Next

	; A cross at the pointer, so you can see where the program thinks it is.
	Color 255, 80, 80
	Line mx - 8, my, mx + 8, my
	Line mx, my - 8, mx, my + 8
	Oval mx - 5, my - 5, 11, 11, False

	Flip
Wend
End
