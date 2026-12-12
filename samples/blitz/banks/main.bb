; banks - a Bolt example program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: a bank as a block of bytes. CreateBank makes one of 256 bytes, shown as a grid of 16 x 16 squares whose
; brightness is the byte in them. PokeByte, PokeShort, PokeInt and PokeFloat write numbers of different sizes at the
; chosen square, the Peek commands read them back (a number made of several bytes spreads over several squares), CopyBank
; copies a run of bytes, ResizeBank shortens and lengthens the bank, and WriteBytes and ReadBytes save and load it.
; The file bank.bin goes into the folder Bolt3D inside the computer's temporary folder (SystemProperty("tempdir")).
; Keys: arrows move the chosen square; 1 fills with a ramp; 2 with random bytes; 3 writes a byte, a short, an int and a
; float after the chosen square; C copies the first half over the second; R shortens the bank to 128 bytes and lengthens it
; again; S saves; L loads; 0 clears; D deletes the file; Esc quits.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/banks/main.bb

Graphics 800, 600, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt banks example"

Const KEY_ESC = 1, KEY_1 = 2, KEY_2 = 3, KEY_3 = 4, KEY_0 = 11, KEY_C = 46, KEY_D = 32, KEY_L = 38, KEY_R = 19, KEY_S = 31
Const KEY_UP = 200, KEY_LEFT = 203, KEY_RIGHT = 205, KEY_DOWN = 208
Const CELL = 28, GRID_X = 20, GRID_Y = 90      ; each square is 28 pixels wide

bank = CreateBank(256)
cursor = 0                                      ; the offset of the chosen byte
message$ = "Press 1, 2 or 3 to put something in the bank."

; The folder for the file, made if it is not there yet.
temp$ = SystemProperty("tempdir")
If Right(temp, 1) <> Chr(92) And Right(temp, 1) <> "/" Then temp = temp + "/"     ; Chr(92) is a backslash
folder$ = temp + "Bolt3D"
If FileType(folder) <> 2 Then CreateDir folder
path$ = folder + "/bank.bin"

; Writes the whole bank to a file, and reads a file back into the bank.
Function SaveBank(bank, path$)
	f = WriteFile(path)
	If f = 0 Then Return False
	WriteBytes bank, f, 0, BankSize(bank)
	CloseFile f
	Return True
End Function

Function LoadBank(bank, path$)
	f = ReadFile(path)
	If f = 0 Then Return 0
	n = ReadBytes(bank, f, 0, BankSize(bank))     ; how many bytes there were, at most the size of the bank
	CloseFile f
	Return n
End Function

While Not KeyHit(KEY_ESC)
	size = BankSize(bank)
	If KeyHit(KEY_RIGHT) Then cursor = cursor + 1
	If KeyHit(KEY_LEFT) Then cursor = cursor - 1
	If KeyHit(KEY_DOWN) Then cursor = cursor + 16
	If KeyHit(KEY_UP) Then cursor = cursor - 16
	If cursor < 0 Then cursor = 0
	If cursor > 255 Then cursor = 255
	If cursor >= size Then cursor = size - 1

	If KeyHit(KEY_1)
		For i = 0 To size - 1 : PokeByte bank, i, i : Next
		message = "A ramp: byte number i holds i."
	EndIf
	If KeyHit(KEY_2)
		For i = 0 To size - 1 : PokeByte bank, i, Rand(0, 255) : Next
		message = "Random bytes."
	EndIf
	If KeyHit(KEY_0)
		For i = 0 To size - 1 : PokeByte bank, i, 0 : Next
		message = "Cleared: every byte is 0."
	EndIf
	If KeyHit(KEY_3)
		If cursor + 11 < size
			PokeByte bank, cursor, 200                   ; 1 byte
			PokeShort bank, cursor + 1, 1000             ; 2 bytes
			PokeInt bank, cursor + 3, 123456789          ; 4 bytes
			PokeFloat bank, cursor + 7, 3.14159          ; 4 bytes
			message = "Wrote a byte, a short (2 bytes), an int (4) and a float (4): 11 squares from the chosen one."
		Else
			message = "Not enough room after the chosen square: move it to the left."
		EndIf
	EndIf
	If KeyHit(KEY_C) And size >= 256
		CopyBank bank, 0, bank, 128, 128
		message = "CopyBank: bytes 0 to 127 were copied to 128 to 255."
	EndIf
	If KeyHit(KEY_R)
		If size = 256 Then ResizeBank bank, 128 Else ResizeBank bank, 256
		message = "ResizeBank: the bank has " + BankSize(bank) + " bytes now. Lengthening adds zeros; the old bytes stay."
	EndIf
	If KeyHit(KEY_S)
		If SaveBank(bank, path) Then message = "Saved " + BankSize(bank) + " bytes to bank.bin." Else message = "Could not write bank.bin."
	EndIf
	If KeyHit(KEY_L)
		If FileType(path) = 1
			message = "Loaded " + LoadBank(bank, path) + " bytes from bank.bin."
		Else
			message = "There is no bank.bin yet. Press S to save one."
		EndIf
	EndIf
	If KeyHit(KEY_D)
		DeleteFile path
		message = "bank.bin was deleted."
	EndIf

	Cls
	Color 255, 255, 255
	Text 20, 15, "A bank: " + BankSize(bank) + " bytes of memory you fill yourself"
	Text 20, 32, "Arrows: choose   1: ramp   2: random   3: write numbers   C: copy   R: resize   0: clear"
	Text 20, 47, "Keys S, L and D: save to bank.bin, load it, delete it   Esc: quit"
	Color 255, 220, 100
	Text 20, 66, message

	; The grid: one square for each byte, brighter for a bigger byte. Squares past the end of the bank are left empty.
	For i = 0 To 255
		x = GRID_X + (i Mod 16) * CELL
		y = GRID_Y + (i / 16) * CELL
		If i < size
			v = PeekByte(bank, i)
			Color v / 2, v, v / 2 + 90 - v / 4
			Rect x, y, CELL - 2, CELL - 2, True
			If v > 128 Then Color 0, 0, 0 Else Color 255, 255, 255
			Text x + CELL / 2 - 1, y + CELL / 2 - 1, Right(Hex(v), 2), True, True
		Else
			Color 40, 40, 50
			Rect x, y, CELL - 2, CELL - 2, False
		EndIf
	Next
	Color 255, 255, 0
	Rect GRID_X + (cursor Mod 16) * CELL - 1, GRID_Y + (cursor / 16) * CELL - 1, CELL, CELL, False

	; What the Peek commands read at the chosen square.
	x = 490 : y = 90
	Color 160, 200, 255
	Text x, y, "At offset " + cursor + ":" : y = y + 24
	Color 255, 255, 255
	Text x, y, "PeekByte:  " + PeekByte(bank, cursor) : y = y + 20
	If cursor + 1 < size Then Text x, y, "PeekShort: " + PeekShort(bank, cursor) : y = y + 20
	If cursor + 3 < size
		Text x, y, "PeekInt:   " + PeekInt(bank, cursor) : y = y + 20
		Text x, y, "PeekFloat: " + PeekFloat(bank, cursor) : y = y + 20
	EndIf
	y = y + 10
	Color 200, 200, 200
	Text x, y, "The numbers use several squares:" : y = y + 20
	Text x, y, "a short 2, an int or a float 4." : y = y + 20
	Text x, y, "The first byte of a number is its" : y = y + 20
	Text x, y, "smallest part (little end first)." : y = y + 20
	Text x, y, "bank.bin: " + FileType(path) + " (0: not saved, 1: saved)"

	Flip
Wend
FreeBank bank
End
