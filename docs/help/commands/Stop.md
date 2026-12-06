Pauses the program at this line in debug mode, so you can look at its variables before it goes on.

## Things to know

- It works only in debug mode, the default for `bolt run`. There the program stops at the `Stop` line and the console debugger waits for you at its prompt. In release mode (`--release`), `Stop` does nothing.
- A program run from Bolt3D's Run button has no console to type into, so it goes straight on past `Stop`.
- `Stop` is not `End`: the program carries on after the pause.

## See also

- `End`
- `DebugLog`
- `RuntimeError`

## Example

```bb
For i = 1 To 3
	Print "Round " + i
	If i = 2 Then Stop
Next
Print "Done"
```

There is no Run button because, run from Bolt3D, the program does not pause; run it with `bolt run` in debug mode to see the pause.
