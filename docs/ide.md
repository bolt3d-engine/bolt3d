# Bolt3D

Bolt3D is the IDE: a window for writing, running and learning Blitz BASIC programs on Bolt. It has an editor with
completion, help beside the editor (no browser), examples and tutorials that open with a click, and a Run button. It is
built with Avalonia and lives in `tools/Bolt.Ide`.

Bolt3D and Bolt are the same project: Bolt3D is the name of the application, Bolt the short name the command and the
code use. Its icon is the letter B with a lightning bolt as its opening, amber on navy (`tools/Bolt.Ide/Assets`).

## Starting it

Installed (see [`install.md`](install.md)), Bolt3D opens like any other application, and `.bb` files have it under "Open
with". On macOS such a file opens in the window that is there.

From the source you need the .NET 10 SDK. In the repository root:

```
dotnet run --project tools/Bolt.Ide
```

Files named after `--` are opened at start:

```
dotnet run --project tools/Bolt.Ide -- samples/blitz/bounce/main.bb
```

The IDE never opens a web browser or any other program: not for help, not for a link, not for a licence. A link that
points outside the help library is shown as plain text with its address.

## The window

- **Project** (left, a tab beside Examples). The project's folder as a tree; see [The project's folder](#the-projects-folder).
- **Menus and toolbar.** File, Edit, View, Run and Help. The toolbar has New, Open, Save, Run, Stop, a Release switch
  and a Sound switch.
- **Examples** (left, a tab beside Project). A tree of Tutorials, Examples, Games and Demos. Click an entry to read its description. Double-click it,
  or press Enter, to open the program in a tab and its folder in the Project tab.
- **Editor** (middle). One tab per file, with a mark on a tab that has unsaved changes.
- **Help** (right). The help library, with a search box, Back and Forward buttons and a "follow the cursor" switch.
- **Output** (bottom). What the program prints, and how it ended.
- **Status line.** The caret position, the current message or the signature of the command being typed, then the
  mode (Debug or Release) and whether sound is on.

The panes can be dragged wider or narrower, and hidden and shown again from the View menu. View > Project and
View > Examples bring their tab to the front, or hide the left column when it is there already. The theme follows the
system's light or dark setting, unless View > Theme says otherwise (see [Theme and look](#theme-and-look)).

## Keys

| Key | What it does |
|---|---|
| F5 | Run the active tab |
| Shift+F5 | Stop the running program |
| F1 | Help on the word at the caret; the index when there is no word |
| Ctrl+Space | Offer completions here |
| Tab or Enter | Accept the selected completion (when the list is open) |
| Esc | Close the completion list; in the help pane, go back to the editor |
| Alt+Left, Alt+Right | Back and forward through the help pages (help pane) |
| Ctrl+N, Ctrl+O | New, open |
| Ctrl+Shift+O | Open a folder as the project |
| Ctrl+Shift+N | New script in the project |
| Enter | Open the selected script, or open and close the selected folder (project pane) |
| F2 | Rename the selected file or folder (project pane) |
| Delete | Move the selected file or folder to the Trash or Recycle Bin (project pane; on macOS also Cmd+Backspace) |
| Ctrl+S, Ctrl+Shift+S | Save, save as |
| Ctrl+W | Close the tab |
| Ctrl+Tab, Ctrl+Shift+Tab | Next tab, previous tab (Ctrl on macOS too) |
| Ctrl+F, Ctrl+H | Find, replace (on macOS: Cmd+F, Cmd+Option+F) |
| Ctrl+G | Go to line |
| Ctrl+plus, Ctrl+minus, Ctrl+wheel | Larger and smaller text |
| Ctrl+Z, Ctrl+Y, Ctrl+X, Ctrl+C, Ctrl+V, Ctrl+A | The usual editing keys (on macOS: Cmd+Z, Cmd+Shift+Z, Cmd+X, Cmd+C, Cmd+V, Cmd+A) |

**On macOS the shortcuts above take Cmd in place of Ctrl** (Cmd+N, Cmd+S, Cmd+wheel…), and Ctrl+letter does not trigger
them: there it moves the caret, as in other Mac applications. Three keys differ: Replace is Cmd+Option+F (Cmd+H hides
the application), Redo is Cmd+Shift+Z, and Ctrl+Tab and Ctrl+Space stay on Ctrl (Cmd+Tab switches applications and
Cmd+Space opens Spotlight). The menus and the toolbar's tips show the keys of the system they run on.

## The project's folder

A Blitz program loads its pictures, sounds and includes from its own folder, so a project is a folder: `main.bb`, and
things like `media/` and `src/` beside it. The Project tab on the left shows that folder.

**Which folder it shows.** File > Open Folder… chooses it. With no folder open, the first program you open or save brings
its own. The folder then stays, also when you open another program or start the IDE again, until you open another folder
or choose File > Close Folder.

A built-in example shows its own folder when you open it, with the program selected, so you can look at its media and
includes. Your own folder is not forgotten: it comes back when you choose File > Close Folder, open a program of your
own, or start the IDE again.

**The tree.** Folders come first, then files, by name. Hidden files are left out. Changes made outside the IDE show up by
themselves. Click a file to see at the foot of the pane what it is and how big; double-click a `.bb` file, or press Enter,
to open it. Other files do not open in the editor.

**New, rename, delete.** Right-click for the menu. New Script (also a button above the tree) asks for a name, adds `.bb`
if you leave it out, and opens the new file with a small starter program in it. New things go in the selected folder, the
folder of the selected file, or, with nothing selected, the project's own folder. When you rename a file or folder, the
open tabs follow it. The text inside your programs does not change: an `Include` or `LoadImage` of the old name is yours
to change. Delete asks first and then moves the file to the Trash (the Recycle Bin on Windows), where you can get it back.
Where there is no Trash (a USB stick or network drive on Windows; Linux without the `gio` command), the IDE says so and
deletes nothing.

**Adding pictures, sounds and models.** Drag files or whole folders from the Finder or Explorer onto a folder in the tree,
or below the rows for the project's own folder. They are copied; the originals stay where they are. For every file that is
there already the IDE asks whether to replace or skip it, before anything is copied; Cancel copies nothing. A file that is
open in a tab is not replaced.

**Using them.** Drag a file from the tree into the editor. Its path goes where you drop it, in quotes and with forward
slashes, as the program needs it: `LoadImage "media/ship.png"`. The path is from the folder of the main program, also when
you drop it in an included file in `src/`. Dropped between quotes, it comes without its own.

The built-in examples can be looked at in this pane but not changed. "Save a copy to edit" makes a project of one.

## Editing

- Files are read and written as Latin-1, the bytes 0 to 255 that the compiler reads, so what is saved is what compiles.
  A file that is not Latin-1 text opens read-only with a note. Typing or pasting a character that Latin-1 cannot hold
  is refused.
- Tabs stay tabs. Enter keeps the indentation of the line above.
- Closing a modified tab, or the window, asks first. A save that fails leaves the tab modified. A file is saved by
  writing a temporary file beside it and putting that in its place, so a save that fails half-way leaves the file as
  it was.
- Opening a file that is already open selects its tab. Save As onto a file that another tab has open
  is refused, with a message: that tab's text would be lost.
- A file named on the command line that does not exist is named in the status line. A recent file that no longer
  exists is taken off the list when it fails to open.
- A file that changes on disk while it is open is not noticed.
- Examples and demos open read-only, with a bar above the text: "This is a built-in example." and a button, "Save a copy
  to edit". It asks for a place and copies the example's whole folder there (`terrain/` with `main.bb`, `src/` and
  `media/`; `terrain-2/` when there is a `terrain` already), then shows that folder in the project pane with the copy
  open, ready to change and run. The examples run as they are. This holds however they are opened: from the examples
  pane, File > Open, a recent file, the command line or an error link. Nothing is saved inside the examples folder.
- Shortcuts do not fire with Alt held (except Cmd+Option+F on macOS), so AltGr (Ctrl+Alt on Windows) and Option+key
  (macOS) still type their characters.

## Completion

Completion opens after you type the first letter of a word, and on Ctrl+Space anywhere. It never opens inside a string
or a comment.

What it offers depends on where the caret is:

- Normally: keywords, commands, and the program's own names that are in scope (globals, functions, types, constants,
  and the parameters and locals of the function you are in).
- After `\`: the fields of the program's types.
- After `New`, `Each`, `First` or `Last`, and after `.` following a name: type names.
- After `Goto`, `Gosub` or `Restore`: labels.

Names that begin with what you typed come first, then names that contain it. A name the program declares hides the
command of the same name. Commands that Blitz3D has and Bolt does not yet implement come last, marked.

Accepting inserts the name in its declared case and nothing else: no brackets, no parameter placeholders. Typing a
space or any other punctuation with the list open never inserts the selection.

The commands come from the same table the compiler binds against, so what completion shows is what the compiler
accepts.

### Parameter hints

While the caret is inside the arguments of a command, or of a function of the program, a small window shows the
signature with the current parameter in bold. Both call shapes count: `Color 255,0,0` and `x = Rnd(1,6)`. Commas inside
brackets and strings do not move to the next parameter. Esc hides the hint until the next call. The status line shows
the same signature.

## Errors as you type

About half a second after you stop typing, the program is compiled in the background, without running it. If the
compiler stops with an error, the word it points at is underlined in red (the rest of the line when no word is
meant), with the text of the error as a tip and in the status line, and the line gets a mark in the margin. A command
that Blitz3D has and Bolt does not implement yet is underlined in a second colour. An error in an included file shows
in that file's tab when it is open, and always in the status line.

Only the first error is shown, because the compiler stops at the first.

**Which file is checked.** A file that another program includes is checked as part of that program, so
`island/src/world.bb` opened alone gets no false error. The main file is the tab's own file, unless another open tab
includes it, or else a `.bb` file in the same folder that includes it (the first by name), or else one in the folder
above: a program's `src` lies beside its `main.bb`. F5 still runs the active tab's own
file, as `bolt run` would.

## Running and stopping

F5 saves the active tab if it is modified, and every other modified tab of the same program (the compiler reads the
program's files from disk), then runs it. A save that is cancelled or fails runs nothing. A tab that was never saved is written to a scratch folder
(`Bolt/ide-scratch` in the system's temporary folder) and run from there, and stays untitled. An example runs from
where it is.

The program runs in a child process: the IDE's own executable in a run mode (`Bolt.Ide run <file> [options]`), which
does what `bolt run` does. So a program never runs inside the IDE, and the IDE stays usable while it runs. The
working directory is the program's folder. Standard input is closed, so a `Stop` statement continues instead of
waiting at the console debugger's prompt.

The toolbar's Release switch passes `--release`, and turning Sound off passes `--mute`. `--no-wait` is not passed: as
in Blitz3D, a program that reaches its end keeps its window until a key is pressed, so its last picture can be
read. The IDE shows it as running until then.

One program runs at a time. While one runs, Run is disabled and Stop is enabled. Stop (Shift+F5) ends the child process
and what it started, through the process handle the IDE holds. Closing the window stops a running program.

The Output pane is cleared at each run. It shows what the program prints (errors in red) and ends with one line saying
how the program ended: ended, compile error, runtime error or stopped. A line of the form `file(line,column): text` or
`file(line): text`, and the `at function (file(line))` lines of a runtime error, are links: the file opens, or its tab is
selected, with the caret on that line. The first error of a run is jumped to by itself.

## Exporting

File > Export… turns the program into an app for players who do not have Bolt, by running `bolt export` (see
`docs/bolt-cli.md`, "bolt export"): the IDE's own executable in an export mode (`Bolt.Ide export …`), as Run starts
programs. The IDE has no export code of its own. It works on macOS for now; on Windows and Linux the window says so.

Modified tabs of the program are saved first, as for Run, and a file that another includes exports the program that
includes it. A tab that was never saved, and one of Bolt's own examples, are refused with a message: save the program,
or press "Save a copy to edit" and export the copy. A wrong `export.json` is shown in the command's own words, and the
window does not open.

The window shows:

- **Program, Name, Version, Icon.** Name and version as in `export.json`, or what the first export would write. The
  icon is a PNG in the program's folder or below; empty is Bolt's icon. Export writes these three into `export.json`
  (making it if missing) and keeps everything else there, the id above all: changing it would lose players' saves.
- **Native app** or **App with .NET inside**. Native is chosen unless its linker (on macOS Xcode's command line tools)
  is missing; the window says whether it was found and how to get it.
- **Files to pack**: their number and size, Show… for the list, and the files that look like saves or that git ignores,
  with how to leave them out (`exclude` in `export.json`).

When the tools for the chosen kind are missing, the button reads Download and the window says what will be downloaded
and how much; it runs `bolt export --get-tools [--dotnet-inside]`, then the window opens again. The export's output
goes to the Output pane, which ends with how it ended; Stop (Shift+F5) ends it, and Run and Export never run at once.
When it is done, a message says where the app is and offers Show in Finder (Explorer, Files).

## Help

### What F1 shows

F1 shows the page for the word at the caret, and leaves the focus in the editor so typing goes on:

1. a command (Blitz3D's or Bolt's): its page, which has a link to its category;
2. a keyword: its language page (`If` and `Select` go to the conditions page, `For` and `While` to loops, and so on);
3. one of the program's own functions, types or other names: a small generated page with its declaration and a link to
   the file and line;
4. nothing known: a page saying there is no help for the word, with the search results for it.

With no word at the caret, F1 shows the index. The index ends with **Commands by category**: one link to the page of each
category.

**Follow the cursor** is a switch in the help pane's header, on by default and kept in the settings. While the caret is
in the arguments of a command, the pane shows that command's page, without taking the focus, and changes only when the
command changes. A page it showed takes the place of the one it showed before, but a page you opened (a tutorial, say)
stays in the history, so Back returns to it. It does nothing while the search box has text.

The **search box** filters command names, keywords and page titles as you type: titles that begin with the text first,
then titles that contain it. Enter opens the first hit; an empty box shows the index.

### Where a command's page comes from

Every command has a written page in `docs/help/commands/`, with these exceptions: the 19 commands of Audio, whose pages
wait for sound files in the examples (until then they get a generated page), and any command added later. A command
that has no file gets a generated page: its signature, its category, "Not implemented yet" where that is true, and a
link to its category.

A command is Bolt's own when Blitz3D's command table does not have its name, and Blitz3D's otherwise. There are 120 of
Bolt's own, among them `CollisionForce`, which lives in the Collision category, and `GetCameraZoom`, in Camera. A command that Bolt does not have is
marked "Not implemented yet" and has a short page (see
[A page for a command Bolt does not have](#a-page-for-a-command-bolt-does-not-have)). `Stop` is counted as
implemented, because the compiler builds it.

The categories are Blitz3D's groups plus Bolt's: the title of each is the name of the class that implements its
commands, with Physics 2D and Physics 3D as two titles of their own. `Not implemented` is the category of the commands
that Bolt does not have.

The signature above a command page is never written in the file: the viewer builds it from the compiler's command
table, in the manual's form, with `[ ]` round optional parameters and `#` and `$` for floats and strings. Above it, the
crumbs show Help and the command's category; both are links.

### A category's page

A category's page has the id `category:<slug>`, the slug being the title in lower case with spaces turned into hyphens
(`category:physics-2d`). The viewer generates it: the category's introduction, then a list of its commands, each a link
with the first sentence of its page. The index links every category, and so does the crumb line of every command page.
The page is found by search, by its title.

### The Markdown the viewer draws

Headings, paragraphs, bold, italic, inline code, fenced code blocks, bulleted and numbered lists, tables and links.
Anything else is shown as plain text. Code blocks use the editor's colours.

A fenced block marked `bb run` gets two buttons, Open in a new tab and Run. Run writes the code to
`help/help-example.bb` in the scratch folder and runs it from there. The `media` and `sprites` folders of
`docs/help` are copied beside that folder first (the files missing or older), so `../media/…` and `../sprites/…` mean
the same as from the page's own file. On the page of an example (`(help: …)` in `examples.md`), the example's own
`media` folder is copied beside the code, so a tutorial's page can end with the program itself. An error link into that
copy opens it read-only: the next Run overwrites it.

### Links

| Link | Goes to |
|---|---|
| `../commands/LightShadows.md` | A page, by its path relative to this page |
| `command:Name` | The page of a command, written or generated |
| `example:path/file.bb` | Opens that program from the examples folder in a tab |
| `file.bb` (a relative path ending in `.bb`) | The same, for the lists in `examples.md` |
| `http:`, `https:`, `mailto:`, `file:` | Never opened. Drawn as plain text with the address |

In backticks, a word that is a command's name becomes a link to it by itself. Do not use `page.md#anchor` links: they
do not resolve.

## Adding to the help

All the help is in `docs/help/`. The build copies it beside the application as `help/`, and copies `samples/blitz` as
`examples/`. Test projects check the pages, so a mistake in them fails `dotnet test tests/Bolt.Ide.Tests`.

Write in plain, short sentences and British spelling. Write your own text: nothing is copied from the Blitz3D product's
help, manual or samples.

### A help page

Add `docs/help/<folder>/<name>.md`. Its page id is the path without `.md` (for example `language/loops`). The page's
title is its first level-1 heading. Link to it from `index.md` or another page with a relative path. Every link in
every page must resolve, and a test checks that.

### A language page

A language page is a help page in `docs/help/language/`. To make F1 on a keyword open it, add the keyword to the
table `BuildKeywordPages` in `tools/Bolt.Ide.Core/Help/HelpLibrary.cs` (a page id and the lower-case words that go to
it), and link the page from `index.md`.

### A command page

Add `docs/help/commands/<Name>.md`, the command's name exactly as the catalog has it (the file name's case is
ignored). A test fails for a file whose name is not a command, and for a command of a finished category whose file is
missing. Write prose only. Do not write the heading or the signature. Write for a beginner: plain short sentences,
British spelling, your own words, and only what you traced to the code or ran. A good page to follow is
`docs/help/commands/Rect.md`. The sections, in order:

```
What the command does, in a sentence or two. The first sentence is shown beside the completion list.

## Parameters

- `light`: the light.

## Returns

## Things to know

- ...

## See also

- `LightShadowSize`

## Example

(A fenced block marked bb or bb run.)
```

- The sections come in that order, each only when it has something to say. No other heading is allowed.
- The first sentence stands alone, ends with a full stop, does not start with the command's name, and uses no `e.g.`,
  `i.e.` or `etc.`.
- `Parameters` names each parameter as the signature shows it, `#` and `$` included, in its order. `Returns` is present
  exactly when the command returns a value. `See also` is required: two to six names, each one code span alone in a
  bullet, each an existing command and not the page's own.
- Where `docs/blitz-differences.md` lists a difference for the command, one item of `Things to know` says so, starting
  "In Blitz3D".
- An implemented command needs an `Example`: a short complete program, usually under 30 lines, that stands alone. The tests compile
  every `bb` block as a whole program, as a file in `docs/help/commands`.
- A block marked `bb run` gets the Run button. A block marked `bb` does not. Use `bb` when the program writes or deletes
  files, starts another program, needs a model, shader or other file the examples do not have, or plays sound, and say
  why under the block. A `run` block uses no sound command (`Sound`, `Music`, `Channel`).
- An example loads media only from `docs/help/media` and `docs/help/sprites`, as `../media/stones.png` and
  `../sprites/ship.bmp`, or draws what it needs. Any other file name fails the tests unless the program creates the file.
- A window is at most 640 by 480 pixels. `Graphics3D` is allowed. A loop ends on Esc: `While Not KeyHit(1)`. `Not`
  applies to everything after it, as in Blitz3D, so `While Not KeyHit(1) And n < 40` never ends and `a And Not b` does
  not compile; leave a loop by `If n >= 40 Then Exit`.
- An example never calls a command that Bolt does not have.

#### A page for a command Bolt does not have

One or two sentences on what the command is for, then "Bolt does not have this command.", then "A program that calls it
stops at that line with the error "Command '<Name>' is not implemented yet", and the editor marks the call." Then, when
there is one, what to use instead, in `code` names. Only `Parameters` (when the signature has any) and `See also` may
follow. There is no `Returns`, no example and no `bb` block. The first-sentence rules above hold.

When Bolt gets the command, the page is rewritten as a full one: the tests require an example as soon as a command is
implemented.

#### Checking a category before it is finished

`PendingCategoryList` in `tests/Bolt.Ide.Tests/Core/HelpContentTests.cs` names the categories whose pages are not all
written; the strict rules (example, See also, compile, media, first sentence) are not applied to them. A category
leaves the list when its pages are done (at present only Audio is on it). To hold a category's pages to the strict rules
before that, set the environment variable `BOLT_HELP_CHECK` to its titles, separated by semicolons, and run the help
tests:

```
BOLT_HELP_CHECK="Audio" dotnet test tests/Bolt.Ide.Tests --filter "FullyQualifiedName~HelpContentTests"
```

### A category's introduction

Add `docs/help/categories/<slug>.md`, the slug as above. It is the text at the top of the category's page: one or two
short paragraphs on what the commands are for and how they go together. It has no heading, no list of commands (the
viewer adds the list) and no signature. These files are not pages of their own: they are not in the search and have no page id of their own; the
page that shows them is `category:<slug>`. Every category must have one, and a test
checks that. For a category of Bolt's own commands, say that real Blitz3D does not have them.

### An example, a game or a demo

Each has a folder of its own, so that the project pane shows its files and nothing else:

```
samples/blitz/<name>/              (games/<name>/ for a game, tutorials/<nn>-<name>/ for a tutorial)
  main.bb                          the program
  src/*.bb                         its other source files, if any
  media/<work>/                    one folder for each work: the files of one download together, whatever their kind
    <files>
    LICENSE.txt                    the licence
    AUTHOR.txt                     title, author, page, licence, what was changed, the files
```

Two examples that load the same file each have a copy. Then add a line to the right group of `docs/help/examples.md`:

```
- [Title](<name>/main.bb): One line about what it shows. (help: examples/<name>)
```

The groups are the level-2 headings `Tutorials`, `Examples`, `Games` and `Demos`, shown in that order; a group with no
entries is not shown. The path is relative to `samples/blitz`. Every listed program must exist and compile, and a test
checks both.

The `(help: ...)` ending is optional. An entry that has it shows that help page when it is selected. Give one to every
game and to every example that uses media from outside the project:

1. Write the page `docs/help/examples/<name>.md`: a level-1 title, what the program shows, `## Keys`,
   `## Commands to read about` (links such as `[Flip](command:Flip)`), and, when it uses third-party media,
   `## Media` with one item for each work: its title, author, licence and a link to its page, written as `[title](https://opengameart.org/...)`.
2. Credit the media. Write `LICENSE.txt` and `AUTHOR.txt` in the folder of each work, and put each file in
   `samples/blitz/CREDITS.md`: one table row with the file (a path relative to `samples/blitz`), the work, the author, the licence (CC0, CC-BY 3.0
   or 4.0, OGA-BY 3.0 or 4.0, CC-BY-SA 3.0 or 4.0), the work's page on `https://opengameart.org/` and whether the file
   was changed. A file made for the project goes in the list "Made for Bolt" instead. The program starts with a comment
   that names the author and the licence of what it loads. The island, the
   level, the shark and each game keep a `CREDITS.md` of their own.
3. Keep the media small (the credited files together stay under 15 MB), name the files in lower case, and write paths
   in the program with `/`, with no drive letter.

4. A program that writes files (the high-score table of a game, a saved bank) writes them into a folder called `Bolt3D` inside the
   system's temporary folder, `SystemProperty("tempdir")`, and makes the folder if it is missing. It never writes beside the program or
   in the examples folder, which is read-only. Its help page has a section `## What it leaves behind` that says which files it writes and
   what deletes them. (On Linux and macOS `SystemProperty("tempdir")` returns backslashes, a known fault; the programs add a
   `/` after it if it does not end with a separator, and use the result as it is.)

`tests/Bolt.Ide.Tests/Core/ExampleMediaTests.cs` checks all of this: every work has its folder with both files,
every media file is credited, every row is whole, and a program that loads a credited work has a page with a `## Media` section that names the author.

### A tutorial

1. Write the finished program as `samples/blitz/tutorials/<nn>-<name>/main.bb`, with the media it loads in
   `media/<work>/` beside it. The last `bb run` block of the page must be this program, word for word.
2. Write the page `docs/help/tutorials/<nn>-<name>.md`: a level-1 heading, a short introduction, then steps with a
   small block of code each (the seven existing pages show the shape).
3. List it under `## Tutorials` in `examples.md`, ending the line with `(help: tutorials/<nn>-<name>)`. The entry then
   shows the page when it is selected.
4. Link the page from `index.md`.

## Theme and look

**View > Theme** has three choices: System (follow the system's light or dark setting), Light and Dark. The choice
applies to the whole window at once (editors, panes, help pages) and is saved in `ide.json`.

One file, `help.css`, holds the colours and fonts of the window, and the colours, fonts and sizes of the help pages.
The window's own measures (bar heights, paddings, the toolbar's spacing) are not in it: they live in the window's styles,
`tools/Bolt.Ide/Look/Controls.axaml`. `help.css` lies in the `help` folder beside the application (`help/help.css`), in
the repository `docs/help/help.css`. Edit it and start the IDE again to see the change. A copy is also built into the
application and fills in anything the file leaves out.

`help.css` is a small subset of CSS, not all of it:

- **Names.** `:root { --name: value; }` holds the named colours, fonts and sizes of the light theme. Inside
  `@media (prefers-color-scheme: dark) { :root { ... } }` come the dark theme's values; a name not repeated there keeps
  its light value. The file defines them all.
- **Selectors.** One selector per rule, from `body h1 h2 h3 p a code pre li table th td .crumbs .mark .signature .run`.
  These are the elements of a help page.
- **Properties.** `color`, `background`, `border-color`, `border-radius`, `font-family`, `font-size`, `font-weight`,
  `line-height`, `letter-spacing`, `text-transform`, `padding`, `margin-top` and `gap` (on `body`, the space between
  blocks).
- **Values.** `#RGB` or `#RRGGBB`, sizes in `px`, plain numbers for `line-height` and `font-weight`, `uppercase` or `none`,
  font lists, `padding` with one, two or four values, and `var(--name)`.
- **Ranges.** `font-size` 6 to 96 px, `line-height` 0.8 to 4, `padding`, `margin-top` and `gap` 0 to 200 px,
  `border-radius` 0 to 999 px, `letter-spacing` -5 to 20 px, `font-weight` 100 to 900. A value outside its range is
  skipped like any other bad value.
- **Kinds.** Each name the file defines keeps its kind: a colour name (`--chrome`, `--text`…) takes a colour, a font
  name (`--font-text`, `--font-code`) a font list. `--chrome: red` is skipped (a colour name, not `#RRGGBB`).
- **Line height.** `line-height` becomes a height in pixels: the factor times the rule's own `font-size` (body's when
  the rule has none). Body's height applies to the whole page and every block inherits it, so a rule with its own
  `font-size` needs its own `line-height` too (as `h1` and `pre` have), or its lines keep body's spacing in pixels.
- **Lists.** `li`'s `margin-top` is the space between the items of a list; the first item sits at the page's `gap`
  under what comes before it, like a paragraph.

Anything else is skipped. If the file is missing, the IDE starts with the built-in values and says
`help.css: not found, built-in values used` in the status line; if it is there but cannot be read, it says
`help.css: cannot be read, built-in values used`. If it has lines the IDE cannot read (an unknown property, a bad
colour, a size out of range, a selector outside the list), it uses the values it can read, takes the rest from the
built-in copy and says `help.css: N problems, built-in values used where needed`. The IDE does not check the contrast of colours you
choose; the built-in ones keep a contrast of at least 4.5 to 1 between text and background in both themes.

## Settings

Settings are kept in `ide.json` in the `Bolt` folder of the system's application data folder (on Windows,
`%APPDATA%\Bolt\ide.json`). They are the window size, the pane sizes, which panes are hidden, the text size, the
Release and Sound switches, the theme, whether the help follows the cursor, the project's folder, which tab is in front on the left, and the ten most recent files. A missing or broken file
means the defaults. It is never an error.

## Building and testing

`tools/Bolt.Ide.Core` holds everything that needs no window (the command catalog, the source scanner, completion, the
compile check, the help library, the run launcher, the project's files, the settings). `tools/Bolt.Ide` holds the windows and panes.
`tests/Bolt.Ide.Tests` tests both; see [`testing.md`](testing.md).

Avalonia's build-time telemetry is switched off in the repository; see [`third-party.md`](third-party.md).
