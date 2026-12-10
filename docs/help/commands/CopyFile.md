Copies a file to a new name or into another folder.

## Parameters

- `file$`: the file to copy, as a full path or one counted from the current folder.
- `to$`: the name of the copy. It is a file name, not just a folder, and the folder it is in must already exist.

## Things to know

- A copy already there is replaced without warning.
- Nothing tells you when it fails: a missing source, an empty name or a folder that is not there is ignored. Check with `FileType` or `FileSize`.
- The original stays where it is. Delete it with `DeleteFile` to move a file.
- In Blitz3D a name has to be written the Windows way. On Linux and macOS Bolt takes either `\` or `/` and finds a name whatever its case. A target name with one of the characters `* ? " < > |` is ignored.

## See also

- `DeleteFile`
- `FileType`
- `FileSize`
- `CreateDir`

## Example

```bb
Graphics 640,480,0,2
dir$ = SystemProperty$("tempdir")
original$ = dir$ + "bolt_original.txt"
copy$ = dir$ + "bolt_copy.txt"

file = WriteFile(original$)
WriteLine file,"some text"
CloseFile file

CopyFile original$,copy$
Print "Original: " + FileSize(original$) + " bytes"
Print "Copy: " + FileSize(copy$) + " bytes"

DeleteFile original$
DeleteFile copy$

Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```

This example has no Run button because it copies and deletes files.
