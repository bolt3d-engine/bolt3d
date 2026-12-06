Deletes a file from the disk so that it is gone for good.

## Parameters

- `file$`: the name of the file, as a full path or one counted from the current folder.

## Things to know

- The file is removed for good. It does not go to the recycle bin.
- A file that does not exist, an empty name, or a file the program may not delete is ignored without an error. Check with `FileType`.
- A file that this program still has open is not deleted, and neither is a read-only file. Close it with `CloseFile` first.
- It deletes files only. `DeleteDir` removes a folder.

## See also

- `CloseFile`
- `DeleteDir`
- `CopyFile`
- `FileType`

## Example

```bb
Graphics 640,480,0,2
path$ = SystemProperty$("tempdir") + "bolt_delete.txt"

file = WriteFile(path$)
WriteLine file,"temporary"
Print "Open file, deleting: "
DeleteFile path$
Print FileType(path$)

CloseFile file
DeleteFile path$
Print "Closed, deleting: " + FileType(path$)

Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```

This example has no Run button because it deletes a file.
