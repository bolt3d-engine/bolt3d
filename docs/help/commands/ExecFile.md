Stops the program with an error, because Bolt does not start other programs.

## Parameters

- `command$`: the program to start, with any arguments.

## Returns

Nothing comes back in Bolt, because the call stops the program.

## Things to know

- Bolt does not start other programs. The call stops with the error `ExecFile is not supported`. In Blitz3D it starts the program.
- A program that calls it still compiles, so the rest of a game can run until it reaches that line.

## See also

- `CommandLine`
- `RuntimeError`
- `End`

## Example

```bb
Print "Starting the helper..."
ExecFile "notepad.exe"
Print "This line is not reached in Bolt."
```

This example has no Run button because it would start another program, which Bolt does not allow.
