; files - a Bolt example program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: files and folders. A high-score table is kept in memory, written to a file (WriteFile, WriteString, WriteInt,
; WriteLine, CloseFile), read back (ReadFile, ReadString, ReadInt, ReadLine, Eof) and listed with the folder's other
; files (ReadDir, NextFile, CloseDir, FileType, FileSize). The files go into a folder called Bolt3D inside the
; computer's temporary folder (SystemProperty("tempdir")), never next to the program. The D key deletes them.
; Keys: Space adds a score for a made-up player; S saves; L loads what was saved; C clears the table on the screen;
; D deletes the saved files; Esc quits.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/files/main.bb

Graphics 800, 600, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt files example"

Const KEY_ESC = 1, KEY_C = 46, KEY_D = 32, KEY_L = 38, KEY_S = 31, KEY_SPACE = 57
Const MAX_SCORES = 8

; One line of the table.
Type Score
	Field name$
	Field points
End Type

; The temporary folder, then our own folder inside it. A slash joins the names; it works on every system.
temp$ = SystemProperty("tempdir")
If Right(temp, 1) <> Chr(92) And Right(temp, 1) <> "/" Then temp = temp + "/"     ; Chr(92) is a backslash
folder$ = temp + "Bolt3D"
If FileType(folder) <> 2 Then CreateDir folder        ; FileType: 0 nothing, 1 a file, 2 a folder
dataFile$ = folder + "/scores.dat"
textFile$ = folder + "/scores.txt"

Dim names$(5)
names(0) = "Ada" : names(1) = "Bram" : names(2) = "Chen" : names(3) = "Dilnoza" : names(4) = "Eero" : names(5) = "Farah"

; Puts a score in the table so that the highest come first, and drops the ninth.
Function AddScore(n$, p)
	s.Score = New Score
	s\name = n : s\points = p
	; New puts the entry last. Move it in front of the first entry that has fewer points.
	For t.Score = Each Score
		If t <> s And t\points < p
			Insert s Before t
			Exit
		EndIf
	Next
	count = 0
	For t.Score = Each Score
		count = count + 1
		If count > MAX_SCORES Then Delete t
	Next
End Function

; Writes the table twice: as numbers and text in a binary file, and as plain lines you can open in an editor.
Function SaveScores(dataFile$, textFile$)
	f = WriteFile(dataFile)
	If f = 0 Then Return False
	count = 0
	For s.Score = Each Score : count = count + 1 : Next
	WriteInt f, count
	For s.Score = Each Score
		WriteString f, s\name
		WriteInt f, s\points
	Next
	CloseFile f

	f = WriteFile(textFile)
	If f = 0 Then Return False
	For s.Score = Each Score
		WriteLine f, s\name + ": " + s\points
	Next
	CloseFile f
	Return True
End Function

; Reads the binary file back into a fresh table.
Function LoadScores(dataFile$)
	f = ReadFile(dataFile)
	If f = 0 Then Return False
	Delete Each Score
	count = ReadInt(f)
	For i = 1 To count
		If Eof(f) Then Exit                    ; a file that stops early must not stop the program
		n$ = ReadString(f)
		p = ReadInt(f)
		AddScore n, p
	Next
	CloseFile f
	Return True
End Function

; Names the system the program runs on (IsWindows, IsMacOS and IsLinux are Bolt's own commands).
Function SystemName$()
	If IsWindows() Then Return "Windows"
	If IsMacOS() Then Return "macOS"
	If IsLinux() Then Return "Linux"
	Return "an unknown system"
End Function

; The first line of the text file, read back with ReadLine, to show that it is really there.
Function FirstTextLine$(textFile$)
	f = ReadFile(textFile)
	If f = 0 Then Return "(no text file)"
	If Eof(f) Then line$ = "(empty)" Else line$ = ReadLine(f)
	CloseFile f
	Return line
End Function

SeedRnd MilliSecs()
message$ = "Space adds a score, S saves the table, L loads it."
If FileType(dataFile) = 1
	If LoadScores(dataFile) Then message = "Loaded the table saved by an earlier run."
EndIf

While Not KeyHit(KEY_ESC)
	If KeyHit(KEY_SPACE)
		AddScore names(Rand(0, 5)), Rand(100, 9900)
		message = "A score was added to the table on the screen. It is not saved yet."
	EndIf
	If KeyHit(KEY_S)
		If SaveScores(dataFile, textFile) Then message = "Saved scores.dat and scores.txt." Else message = "The files could not be written."
	EndIf
	If KeyHit(KEY_L)
		If LoadScores(dataFile) Then message = "Loaded the table from scores.dat." Else message = "There is no scores.dat to load. Press S first."
	EndIf
	If KeyHit(KEY_C)
		Delete Each Score
		message = "The table on the screen is empty. The saved file is still there: press L."
	EndIf
	If KeyHit(KEY_D)
		DeleteFile dataFile : DeleteFile textFile
		message = "Both files were deleted."
	EndIf

	Cls
	Color 255, 255, 255
	Text 20, 15, "A high-score table and the files behind it"
	Text 20, 35, "Space: add a score   S: save   L: load   C: clear the screen   D: delete the files   Esc: quit"
	Color 255, 220, 100
	Text 20, 60, message
	Color 120, 120, 150
	Text 20, 78, "Folder: " + folder

	; The table in memory.
	Color 160, 200, 255
	Text 20, 100, "The table in memory"
	Color 255, 255, 255
	y = 125
	rank = 0
	For s.Score = Each Score
		rank = rank + 1
		Text 20, y, rank + "."
		Text 60, y, s\name
		Text 240, y, s\points, True, False
		y = y + 20
	Next
	If rank = 0 Then Text 20, y, "(empty)"

	; The folder: every file in it, with its type and size.
	Color 160, 200, 255
	Text 400, 100, "The folder Bolt3D in the temporary folder"
	Color 255, 255, 255
	y = 125
	d = ReadDir(folder)
	If d <> 0
		Repeat
			n$ = NextFile(d)
			If n = "" Then Exit
			If n <> "." And n <> ".."
				path$ = folder + "/" + n
				If FileType(path) = 2 Then kind$ = "folder" Else kind$ = FileSize(path) + " bytes"
				Text 400, y, n
				Text 560, y, kind
				y = y + 20
			EndIf
		Forever
		CloseDir d
	EndIf
	If y = 125 Then Text 400, y, "(nothing in it)" : y = y + 20

	Color 200, 255, 200
	Text 400, y + 20, "scores.txt, first line: " + FirstTextLine(textFile)
	Text 400, y + 40, "FileType of scores.dat: " + FileType(dataFile) + "  (0: none, 1: file)"
	Text 400, y + 60, "Running on " + SystemName()

	Flip
Wend
End
