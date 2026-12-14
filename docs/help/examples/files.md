# Files and a high-score table

A table of the best eight scores kept in memory. It is written to a file in two forms (as numbers and text in one file, and as lines of plain text in another), read back, and listed with the other files of its folder, with each file's type and size. Space adds a score for a made-up player.

## What it leaves behind

The files go into a folder called `Bolt3D` inside the computer's temporary folder (the one `SystemProperty("tempdir")` gives), and the folder is made if it is missing. After S the folder holds `scores.dat` and `scores.txt`, about a hundred bytes each. The D key deletes both; the folder stays, empty. The empty Bolt3D folder is made when the program starts, even if nothing is saved. Nothing is written next to the program or in the examples folder.

Run it from its own folder (the examples pane does). It needs no files of its own.

## Keys

- Space: add a score.
- S: save the table. L: load what was saved.
- C: clear the table on the screen (the saved file stays).
- D: delete the saved files.
- Esc: quit.

## Commands to read about

- [SystemProperty](command:SystemProperty): gives the temporary folder.
- [CreateDir](command:CreateDir): makes the folder.
- [FileType](command:FileType): tells whether a name is a file, a folder or nothing.
- [WriteFile](command:WriteFile): opens a file to write; the Write commands put values in it.
- [WriteString](command:WriteString): a string with its length, read back with [ReadString](command:ReadString).
- [WriteInt](command:WriteInt): a whole number, read back with [ReadInt](command:ReadInt).
- [WriteLine](command:WriteLine): a line of text, read back with [ReadLine](command:ReadLine).
- [ReadFile](command:ReadFile): opens a file to read.
- [Eof](command:Eof): tells when a file has no more.
- [ReadDir](command:ReadDir): starts a list of a folder; [NextFile](command:NextFile) gives its names.
- [FileSize](command:FileSize): how many bytes a file has.
- [DeleteFile](command:DeleteFile): removes a file.
- [IsWindows](command:IsWindows): with [IsMacOS](command:IsMacOS) and [IsLinux](command:IsLinux), names the system the program runs on.
