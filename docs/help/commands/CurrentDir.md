Returns the folder that file names without a folder are counted from.

## Returns

The full path of the current folder, ending with the system's folder separator: `\` on Windows and `/` on Linux and macOS. When the program is run from the editor or with `bolt run`, it starts as the folder the program file is in. For an editor tab that was never saved, that is the editor's scratch folder.

## Things to know

- Every command that takes a file name counts a name without a full path from this folder: `ReadFile "a.txt"` looks for `a.txt` here.
- `ChangeDir` changes it. The change belongs to the running program alone.
- Add a file name straight on to the result: `CurrentDir() + "a.txt"`.
- In Blitz3D the result always uses `\`. Bolt gives the system's own form, so a program on Linux or macOS should not search it for `\`.

## See also

- `ChangeDir`
- `ReadDir`
- `FileType`

## Example

```bb run
Graphics 640,480,0,2
Print "Current folder:"
Print CurrentDir$()

ChangeDir SystemProperty$("tempdir")
Print "After ChangeDir:"
Print CurrentDir$()

Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```
