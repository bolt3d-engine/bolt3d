Makes a new, empty folder.

## Parameters

- `dir$`: the name of the new folder, as a full path or one counted from the current folder.

## Things to know

- Only the last folder of the path is made. If the folder above it does not exist, nothing happens, so `CreateDir "a\b"` does nothing unless `a` is already there.
- A folder that already exists is left as it is.
- Nothing tells you when it fails: an empty name, a name with one of the characters `* ? " < > |`, or a place the program may not write is ignored. Check with `FileType`, which gives 2 for a folder.
- `DeleteDir` removes it again.
- In Blitz3D a name has to be written the Windows way. On Linux and macOS Bolt takes either `\` or `/` and finds a name whatever its case.

## See also

- `DeleteDir`
- `FileType`
- `ChangeDir`
- `ReadDir`

## Example

```bb
Graphics 640,480,0,2
dir$ = SystemProperty$("tempdir") + "bolt_folder"

CreateDir dir$
If FileType(dir$) = 2 Then Print "Made the folder." Else Print "Could not make it."

; Two levels at once do not work.
CreateDir dir$ + "\one\two"
Print "Two levels: " + FileType(dir$ + "\one\two")

DeleteDir dir$
Print "After DeleteDir: " + FileType(dir$)

Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```

This example has no Run button because it makes and deletes a folder.
