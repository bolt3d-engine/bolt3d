Closes a file opened with `ReadFile`, `WriteFile` or `OpenFile` and gives its handle back to the system.

## Parameters

- `file_stream`: the handle that `ReadFile`, `WriteFile` or `OpenFile` returned.

## Things to know

- Close each file when the program has finished with it. Until then `DeleteFile` will not delete it.
- After the call the handle is no longer valid. Using it again stops the program with `File does not exist`.
- A handle of 0, which is what a failed open gives, is ignored without an error. In Blitz3D's debug mode it stops the program with `File does not exist`.
- Closing the same handle twice stops the program with `File does not exist`.

## See also

- `ReadFile`
- `WriteFile`
- `OpenFile`
- `DeleteFile`

## Example

```bb
Graphics 640,480,0,2
path$ = SystemProperty$("tempdir") + "bolt_demo.txt"

file = WriteFile(path$)
If file = 0 Then RuntimeError "Cannot write the file."
WriteLine file,"first line"
WriteLine file,"second line"
CloseFile file

file = ReadFile(path$)
While Not Eof(file)
	Print ReadLine(file)
Wend
Print "File size: " + FileSize(path$) + " bytes"
CloseFile file

DeleteFile path$
Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```

This example has no Run button because it writes a file.
