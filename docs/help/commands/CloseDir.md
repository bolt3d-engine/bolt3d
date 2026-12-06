Closes a folder opened with `ReadDir` and gives its handle back to the system.

## Parameters

- `dir`: the handle that `ReadDir` returned.

## Things to know

- A handle that is 0, unknown or already closed is ignored without an error.
- After the call `NextFile` with that handle stops the program with `Directory does not exist`.
- Closing the folder does not change the folder itself.

## See also

- `ReadDir`
- `NextFile`
- `CloseFile`

## Example

```bb run
Graphics 640,480,0,2
folder = ReadDir(SystemProperty$("tempdir"))
If folder = 0 Then RuntimeError "Cannot read the folder."
Print "First name: " + NextFile(folder)
Print "Second name: " + NextFile(folder)
CloseDir folder
CloseDir folder
Print "Closed twice without an error."

Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```
