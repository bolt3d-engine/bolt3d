Sets the exit code `bolt run`, and a game made with `bolt export`, ends with, so that an automated test can tell a script that its run failed.

## Parameters

- `code`: the exit code, from 0 to 255.

## Things to know

- It changes nothing while the program runs: the code is used when the program ends, by `End`, by running to its last line or by its window closing.
- The last call counts. A runtime error still ends with code 2, whatever was set.
- A code outside 0 to 255 stops the program with `ExitCode: the code must be from 0 to 255`.
- `bolt run` already uses 1, 2, 64, 69, 70, 124 and 130 for its own results, so a test that fails is clearest with a code from 3 to 63.
- Blitz3D does not have this command: a program that uses it does not run on real Blitz3D.

## See also

- `End`
- `CommandLine`

## Example

```bb run
failed = 0
If 2 + 2 <> 4 Then failed = failed + 1
If failed > 0 Then
	Print failed + " checks failed"
	ExitCode 3
Else
	Print "all checks passed"
EndIf
End
```
