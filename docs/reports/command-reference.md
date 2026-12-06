# Command reference

## Faults found

- `SystemProperty$("tempdir")` replaces `/` with `\` (`src/Bolt.Blitz/Runtime/Commands/SystemCommands.cs:104`), so on Linux and macOS it returns `	mp\` rather than `/tmp/`.
