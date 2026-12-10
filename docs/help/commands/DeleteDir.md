Deletes a folder that has nothing in it.

## Parameters

- `dir$`: the name of the folder, as a full path or one counted from the current folder.

## Things to know

- A folder that still holds files or other folders is left alone. Delete its contents first with `DeleteFile` and `DeleteDir`.
- A folder that does not exist, an empty name, or a folder the program may not delete is ignored without an error. Check with `FileType`.
- The folder is removed for good. It does not go to the recycle bin.

## See also

- `CreateDir`
- `DeleteFile`
- `ReadDir`
- `FileType`

## Example

```bb
Graphics 640,480,0,2
dir$ = SystemProperty$("tempdir") + "bolt_delete_dir"
CreateDir dir$

file = WriteFile(dir$ + "\note.txt")
CloseFile file

DeleteDir dir$
Print "With a file inside: " + FileType(dir$)

DeleteFile dir$ + "\note.txt"
DeleteDir dir$
Print "When empty: " + FileType(dir$)

Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```

This example has no Run button because it deletes files and folders.
