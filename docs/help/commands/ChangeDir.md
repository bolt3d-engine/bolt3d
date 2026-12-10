Makes another folder the current one, so that file names without a folder are counted from it.

## Parameters

- `dir$`: the folder to move to, as a full path or one counted from the current folder. `..` is the folder above.

## Things to know

- A folder that does not exist, or an empty name, changes nothing and gives no error. Test with `FileType` first, or read `CurrentDir` afterwards.
- The change belongs to the running program alone. It does not move the editor or any other program.
- A name with no folder, such as `a.txt`, is now looked for in the new folder, in every file command.

## See also

- `CurrentDir`
- `FileType`
- `ReadDir`
- `CreateDir`

## Example

```bb run
Graphics 640,480,0,2
start$ = CurrentDir$()

ChangeDir SystemProperty$("tempdir")
Print "Now in: " + CurrentDir$()

ChangeDir "no such folder"
Print "Still in: " + CurrentDir$()

ChangeDir start$
Print "Back in: " + CurrentDir$()

Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```
