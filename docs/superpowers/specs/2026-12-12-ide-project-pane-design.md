# Bolt3D: the project pane

Agreed on 2026-12-12. A side pane that shows the project's folder as a tree, where scripts are made and assets dropped.

**Why.** A Blitz program is a folder: `main.bb`, its includes and `media/`. Until now the IDE knew only single files, so
adding a script or a picture meant leaving it.

## Approaches

1. **Project and Examples as two tabs of the left column** (chosen). The editor keeps its width.
2. Project above Examples, with a splitter. Both visible, each with half the height.
3. A column of its own. Always visible, but the editor loses about 220 px.

## What it does

- **Which folder.** File > Open Folder… sets it. With no folder open, opening (or saving) a program sets it to the folder
  of the program's main file. It is remembered for the next start. Changing tabs, opening another program or a built-in
  example does not change it. File > Close Folder empties the pane, so that the next program opened sets it again.
- **Tree.** Folders first, then files, by name. Hidden files are not shown. A folder is read when it is opened. Changes on
  disk show within a moment: a watcher, gathered so that a burst of changes reads the tree once, and again when the
  window is activated.
- **Open.** Double-click or Enter opens a `.bb` file. For any file the foot of the pane says what it is, and its size.
- **New script, new folder, rename, delete.** In the context menu; the first two also as buttons. A new script gets a
  starter program and opens. A renamed file's open tab follows it. Delete always asks, then uses the system's Trash. With
  no Trash for that file it says so and deletes nothing.
- **Dropping files in.** Files and folders from Finder or Explorer are copied into the folder under the pointer. Each clash
  asks Replace, Skip or Cancel before anything is copied; Cancel copies nothing. A file open in a tab is not replaced.
- **Dragging out.** A file dragged into the editor inserts its path, quoted, with forward slashes, relative to the folder
  of the program's main file. Dropped inside a string, only the path.
- **Built-in examples** are never changed from the pane.

Keys: Cmd/Ctrl+Shift+O open folder, Cmd/Ctrl+Shift+N new script, F2 rename, Delete (Cmd+Backspace on macOS) delete, Enter
open. (Not Ctrl+Alt+N: Ctrl+Alt is AltGr on Windows, which `Shortcuts.IsCommand` leaves alone.)

**Not in it:** moving files by dragging them within the tree, opening files other than `.bb`, previews.

## Parts

`Bolt.Ide.Core/Project/` (no window, unit tests):

- `ProjectFolder`: lists a folder; what a file is; which names are allowed; the starter program.
- `AssetPath`: the path of an asset relative to a program, and the text to insert.
- `CopyPlan`: what a drop would copy, and the clashes; then the copying.
- `FolderWatcher`: one event for a burst of changes.
- `SystemTrash`: macOS `NSFileManager`, Windows the recycle bin, Linux `gio trash`.

`Bolt.Ide/Project/ProjectPane`: the pane. `DocumentSet` gains what renames and deletes mean for open tabs; `IDialogs`
gains the folder, name, confirmation and replace questions.
