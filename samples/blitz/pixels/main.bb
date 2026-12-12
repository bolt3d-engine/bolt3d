; pixels - a Bolt example program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: single pixels. A picture of 320 x 240 pixels is filled one pixel at a time (LockBuffer, WritePixelFast,
; UnlockBuffer) with a moving pattern, and shown with DrawBlock. ReadPixelFast turns it into its negative or blurs it,
; WritePixel paints on it with the mouse, and a magnifier made with ReadPixel shows the pixels under the pointer.
; Keys: 1, 2, 3 choose the pattern; Space freezes or starts it; I inverts; B blurs; the left mouse button paints
; (the picture is frozen while you change it, or the pattern would paint over you); Esc quits. No files needed.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/pixels/main.bb

Graphics 800, 600, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt pixels example"

Const KEY_ESC = 1, KEY_1 = 2, KEY_2 = 3, KEY_3 = 4, KEY_I = 23, KEY_B = 48, KEY_SPACE = 57
Const W = 320, H = 240           ; the size of the picture
Const PICX = 20, PICY = 110       ; where the picture is drawn on the screen

; The picture is an image: we draw into its own buffer, then draw the image on the screen.
canvas = CreateImage(W, H)
buf = ImageBuffer(canvas)

; A table of 256 values of a wave, so the loops do not have to call Sin for every pixel. Values go from 1 to 255.
Dim wave(255)
For i = 0 To 255
	wave(i) = 128 + Int(127 * Sin(i * 360.0 / 256.0))
Next

; Fills the whole picture with a pattern. "t" is the time, so the pattern moves.
Function Fill(buf, pattern, t)
	LockBuffer buf                ; the fast commands want the buffer locked
	For y = 0 To H - 1
		For x = 0 To W - 1
			Select pattern
				Case 1            ; plasma: three waves added together
					v = (wave((x * 2 + t) And 255) + wave((y * 3 - t) And 255) + wave((x + y + t * 2) And 255)) / 3
					r = wave((v + t) And 255)
					g = wave((v * 2) And 255)
					b = 255 - v
				Case 2            ; Xor of x and y: a pattern of squares
					v = ((x + t) Xor (y + t)) And 255
					r = v : g = wave(v) : b = 255 - v
				Default           ; rings around the centre
					dx = x - W / 2 : dy = y - H / 2
					v = (Int(Sqr(dx * dx + dy * dy)) * 4 - t * 3) And 255
					r = wave(v) : g = wave((v + 85) And 255) : b = wave((v + 170) And 255)
			End Select
			WritePixelFast x, y, (r Shl 16) Or (g Shl 8) Or b, buf
		Next
	Next
	UnlockBuffer buf
End Function

; Turns every pixel into its opposite colour: read it, subtract it from white, write it back.
Function Invert(buf)
	LockBuffer buf
	For y = 0 To H - 1
		For x = 0 To W - 1
			p = ReadPixelFast(x, y, buf) And $FFFFFF    ; the top byte is not a colour, so it is cut off
			WritePixelFast x, y, $FFFFFF - p, buf
		Next
	Next
	UnlockBuffer buf
End Function

; Blurs the picture: each pixel becomes the average of itself and the pixel right of it and the one below it.
Function Blur(buf)
	LockBuffer buf
	For y = 0 To H - 2
		For x = 0 To W - 2
			a = ReadPixelFast(x, y, buf)
			b = ReadPixelFast(x + 1, y, buf)
			c = ReadPixelFast(x, y + 1, buf)
			r = (((a Shr 16) And 255) + ((b Shr 16) And 255) + ((c Shr 16) And 255)) / 3
			g = (((a Shr 8) And 255) + ((b Shr 8) And 255) + ((c Shr 8) And 255)) / 3
			bl = ((a And 255) + (b And 255) + (c And 255)) / 3
			WritePixelFast x, y, (r Shl 16) Or (g Shl 8) Or bl, buf
		Next
	Next
	UnlockBuffer buf
End Function

pattern = 1
running = True
t = 0
fillMs = 0

While Not KeyHit(KEY_ESC)
	If KeyHit(KEY_1) Then pattern = 1 : running = True
	If KeyHit(KEY_2) Then pattern = 2 : running = True
	If KeyHit(KEY_3) Then pattern = 3 : running = True
	If KeyHit(KEY_SPACE) Then running = Not running
	If KeyHit(KEY_I) Then Invert buf : running = False
	If KeyHit(KEY_B) Then Blur buf : running = False

	; Paint with the left button: a white 5 x 5 block with the slower WritePixel, which also takes the picture's buffer.
	If MouseDown(1)
		px = MouseX() - PICX : py = MouseY() - PICY
		If px >= 2 And py >= 2 And px < W - 2 And py < H - 2
			For j = -2 To 2
				For i = -2 To 2
					WritePixel px + i, py + j, $FFFFFF, buf
				Next
			Next
			running = False
		EndIf
	EndIf

	If running
		start = MilliSecs()
		Fill buf, pattern, t
		fillMs = MilliSecs() - start
		t = t + 2
	EndIf

	Cls
	Color 255, 255, 255
	Text 20, 15, "Reading and writing pixels"
	Text 20, 35, "1, 2, 3: pattern   Space: freeze / go   I: invert   B: blur   Mouse button: paint   Esc: quit"
	Text 20, 60, "Pattern " + pattern + ", " + (W * H) + " pixels written in " + fillMs + " ms"
	If running Then Text 20, 80, "Running" Else Text 20, 80, "Frozen: I, B and the mouse change the picture you see"

	DrawBlock canvas, PICX, PICY
	Color 120, 120, 160
	Rect PICX - 1, PICY - 1, W + 2, H + 2, False

	; The magnifier: ReadPixel on the screen for the 16 x 16 pixels around the pointer, each drawn as a 12-pixel square.
	mx = MouseX() : my = MouseY()
	Color 255, 255, 255
	Text 520, 85, "Under the pointer (" + mx + ", " + my + "), magnified:"
	For j = 0 To 15
		For i = 0 To 15
			sx = mx + i - 8 : sy = my + j - 8
			If sx >= 0 And sy >= 0 And sx < 800 And sy < 600
				p = ReadPixel(sx, sy)
				Color (p Shr 16) And 255, (p Shr 8) And 255, p And 255
			Else
				Color 0, 0, 0
			EndIf
			Rect 520 + i * 12, 110 + j * 12, 11, 11, True
		Next
	Next
	; The middle one is the pixel the pointer is on.
	Color 255, 255, 255
	Rect 520 + 8 * 12 - 1, 110 + 8 * 12 - 1, 13, 13, False
	p = ReadPixel(mx, my) And $FFFFFF
	Text 520, 320, "Red " + ((p Shr 16) And 255) + "  Green " + ((p Shr 8) And 255) + "  Blue " + (p And 255)
	Text 520, 340, "As a number: $" + Right(Hex(p), 6)

	Flip
Wend
End
