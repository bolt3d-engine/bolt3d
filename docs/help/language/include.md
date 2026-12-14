# Include

`Include "file.bb"` puts another file into your program at that line, as if you had typed its lines there. Use it to keep a big program in several files, or to share functions between programs.

```bb
Include "helpers.bb"

Print Double(21)
```

If `helpers.bb` holds `Function Double(n)` ... `End Function`, the program above prints 42.

## How the file is found

- The name is looked for first in the folder of the main program, then in the folder of the file that holds the `Include`. So a file in a sub-folder can include its neighbours by name.
- Either `\` or `/` may separate folders, on every system, and capitals in the name do not matter.
- A file that cannot be found is a compile error, `Unable to open include file 'helpers.bb'`, at the line of the `Include`.

## What an Include does

- A file that is included twice, by the main program or by other files, is put in only the first time. A second `Include` of it does nothing. This also stops two files that include each other from going round forever.
- Files are read as Latin-1 text, the usual form of `.bb` files.
- The included lines follow the same rules as the main program. If the file has a `Function` or a `Type`, it is written at its top level. A `Global` in it is a global of the whole program.
- A compile error in an included file is reported in that file, at its own line.

The sample [island](example:island/main.bb) is built from seven files: `main.bb` includes six from `src/`, such as `Include "src/world.bb"` and `Include "src/tour.bb"`.

## See also

- [Functions](functions.md)
- [Variables and constants](variables.md)
