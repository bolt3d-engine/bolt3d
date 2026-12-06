Stops the program with an error message that you choose.

## Parameters

- `message$`: the text of the error. Anything past 255 characters is cut off.

## Things to know

- The program stops as for any other runtime error: the message appears with the line of the `RuntimeError` call and where it was called from. Nothing after the call runs.
- Use it where the program finds something it cannot go on with, for example a missing file the program needs.
- To end the program quietly, use `End`.

## See also

- `End`
- `FileType`
- `OpenFile`

## Example

```bb
level$ = "level1.dat"
If FileType(level$) <> 1 Then RuntimeError "Cannot find " + level$
Print "Loading " + level$
```

This example has no Run button because it ends by stopping with an error.
