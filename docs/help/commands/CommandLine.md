Returns the words the program was started with on the command line.

## Returns

The words as one string, joined by single spaces. It is an empty string when there are none.

## Things to know

- With `bolt run game.bb -- level 2` the program reads `level 2`. Everything after the `--` counts.
- The string is not split. Use `Instr`, `Left` and `Mid` to pick the words apart.

## See also

- `Instr`
- `Mid`
- `GetEnv`
- `SystemProperty`

## Example

```bb run
args$ = CommandLine()
If args$ = "" Then
	Print "No command line words."
Else
	Print "Started with: " + args$
EndIf
```
