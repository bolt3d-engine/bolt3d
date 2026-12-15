# Exporting a game as an app

Exporting turns your program into an app that people can play without Bolt. They open it as they open any other app. [Tutorial 7](../tutorials/07-your-game-as-an-app.md) walks through it once with a small game; this page is the guide to come back to.

Apps are made on a Mac, for Macs, on Windows, for Windows, and on Linux, for Linux.

## How to export

In the editor, open the program and choose **File > Export…**. The window shows:

- **Program**: the program that is exported. If the open file is included by another, the program that includes it is exported.
- **Name** and **Version**: what the app is called, and its version, numbers with dots such as `1.0` or `2.1`.
- **Icon**: a PNG picture in the program's folder or below, best square and 512 by 512 pixels or more. Left empty, the app has Bolt's icon.
- **Native app** or **App with .NET inside**: the two kinds of app, below.
- **Files to pack**: how many files go into the app and how big they are. **Show…** lists them.

Press **Export**. What happens is shown in the output pane, and Stop ends it. When it is done, the editor says where the app is and offers to show it in Finder or Explorer. It is in the folder `export` beside your program: `export/macos-arm64/<Name>.app` on a Mac, the folder `export\windows-x64\<Name>` with `<Name>.exe` in it on Windows, and the folder `export/linux-x64/<Name>` on Linux, with the program (the name in lower-case letters, digits and `-`, such as `star-catch`) and a `.desktop` file that starts it.

From a terminal, `bolt export main.bb` does the same, and `bolt export main.bb --dotnet-inside` makes the other kind.

Your program must be saved in a folder of its own first. One of Bolt's own examples must be copied with **Save a copy to edit**, and the copy exported.

## The two kinds of app

| Kind | Size | What it needs to make |
| --- | --- | --- |
| Native app | smaller, starts fastest | Xcode's command line tools on a Mac; Visual Studio's C++ tools on Windows; a C compiler and zlib's development files on Linux |
| App with .NET inside | a little larger | nothing more |

Both play the same and need nothing installed on the player's computer. Native is the first choice. If the tools for it are missing, the window says so. On a Mac, install them with `xcode-select --install` in a terminal (the whole of Xcode is not needed). On Windows, install the free Build Tools for Visual Studio from Microsoft's download page and tick "Desktop development with C++" (Visual Studio itself with that workload does as well). On Linux, install `clang` and zlib's development package: `sudo apt install clang zlib1g-dev` on Debian and Ubuntu, `sudo dnf install clang zlib-devel` on Fedora (`gcc` does in place of `clang`). Or choose the app with .NET inside.

A native Linux app runs on the Linux version it was made on and on newer ones. Export the version you give to players on the oldest Linux you want it to run on.

## What to install

The first export needs tools that Bolt fetches for you: Microsoft's .NET SDK, about 250 MB, if the computer has none, and packages for the kind of app, 50 to 100 MB more. When they are missing, the export window's button reads **Download** and says what it will fetch. The tools go into Bolt's own folder, and the computer's own .NET is not changed. After that, exporting works without the internet.

From a terminal, `bolt export --get-tools` fetches them, or `bolt export --get-tools --dotnet-inside` for the other kind.

## What goes into the app

Everything in the program's folder and below, except:

- the `.bb` files: the program goes in compiled;
- files and folders whose names start with a dot;
- `export.json`, and the `export` folder;
- what `exclude` in `export.json` names.

Look at the list before you give the app away. The export warns about files that look like your own saves or settings, such as `save.dat`, `progress.dat` or `scores.txt`, and files that git ignores. Leave them out with `exclude`. Settings kept with `SetPref` are in `.prefs`, a hidden file that is never packed. Pictures and sounds that your program loads from outside its folder are not packed: keep everything the game needs beside it.

## The settings file

The first export writes `export.json` beside your program. The export window changes the name, version and icon in it; the rest you change in the file:

```json
{
  "program": "main.bb",
  "id": "star-catch-7f3a",
  "name": "Star Catch",
  "version": "1.0",
  "icon": "icon.png",
  "exclude": ["shots", "*.cfg"],
  "compat3d": true,
  "pixelLighting": false,
  "fullscreen": "program",
  "refresh": 60
}
```

- `id` names the folder where the game saves on the player's computer. **Do not change it after you have given the game to anyone**: the game would no longer find their saves.
- `exclude` lists files and folders to leave out, relative to the program, with `*` for any letters: `"shots"`, `"*.cfg"`.
- `fullscreen` is `program` (as the program asks), `always` or `never`.
- `compat3d`, `pixelLighting` and `refresh` do what `--no-compat-3d`, `--pixel-lighting` and `--refresh` do for `bolt run`.

## Saving files

A game that writes `WriteFile("save.dat")` keeps working when exported, but the file goes somewhere else. A game that keeps its settings with `SetPref` needs no change: `.prefs` goes to the save folder by itself (see [Menus and settings](menus-and-settings.md)). An app's own folder may not be written to, so an exported game has a save folder in the player's folder:

| System | Save folder |
| --- | --- |
| macOS | `~/Library/Application Support/<id>` |
| Windows | `%APPDATA%\<id>` |
| Linux | `~/.local/share/<id>` |

The game sees one folder. Reading looks in the save folder first, then at the files packed in the app; writing always goes to the save folder. So a game can ship a `defaults.cfg`, and the player's changes are written beside it in the save folder. The preferences (`SetPref`) always go to the save folder as `.prefs`; the file is never packed, so the game's defaults are the ones in its code. Deleting a file deletes only the saved copy.

You do not need to change your program for this. `bolt run` and the editor keep saving beside the program, as Blitz3D does.

## How an exported game runs

- As a finished game: no debugger, and the window closes when the program ends.
- If the game stops with an error, the window says "The game stopped" with the message and the line, until a key is pressed. The same is written to `last-error.txt` in the save folder, so a player can send it to you.
- Words after the app's name on a command line are the program's `CommandLine()`, so a test mode still works.

## Signing

### On a Mac

On a Mac, every app made by Bolt is signed "ad hoc". It opens without a question on the Mac that made it. On other Macs, an app downloaded from the internet or passed on is stopped the first time: the player opens **System Settings > Privacy & Security** and chooses **Open Anyway**. Tell your players so, next to the download.

To open with no warning anywhere, an app must be signed with an Apple Developer ID and notarised by Apple. That needs a paid Apple Developer membership. With the certificate in your keychain:

```
bolt export main.bb --sign "Developer ID Application: Your Name (TEAMID)"
ditto -c -k --keepParent "export/macos-arm64/Star Catch.app" "Star Catch.zip"
xcrun notarytool submit "Star Catch.zip" --keychain-profile "notary" --wait
xcrun stapler staple "export/macos-arm64/Star Catch.app"
```

The first line signs the app; the others send it to Apple, wait for the answer and attach it to the app. `notary` is a profile saved once with `xcrun notarytool store-credentials`. Zip the stapled app again to give it away.

### On Windows

Bolt does not sign Windows apps. To give one away, zip its folder: right-click it in Explorer and choose **Compress to ZIP file** (on Windows 10, **Send to > Compressed (zipped) folder**). The player unzips it and opens `<Name>.exe`; nothing needs to be installed.

A downloaded app that is not signed may be stopped by SmartScreen the first time: "Windows protected your PC". The player chooses **More info**, then **Run anyway**. Tell your players so, next to the download.

To open without that warning, sign `<Name>.exe` with a code signing certificate, bought from a certificate authority or through Microsoft's Trusted Signing. With the Windows SDK's `signtool` and a certificate in your certificate store:

```
signtool sign /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 /a "export\windows-x64\Star Catch\Star Catch.exe"
```

Sign after each export, before zipping: exporting again makes a new `.exe`. SmartScreen may still warn about a new certificate until enough people have run apps signed with it.

### On Linux

Linux apps are not signed. To give one away, pack its folder, for example with `tar -czf "Star Catch.tar.gz" -C export/linux-x64 "Star Catch"`. The player unpacks it and starts the program in the folder, or its `.desktop` file.

## Licences of media

Every picture, sound, model and font in the app is given away with it, so its licence must allow that. Use your own work, or works whose licence allows use and changes: CC0, CC-BY, OGA-BY and CC-BY-SA. Not NC (non-commercial) or ND (no derivatives) ones.

Credit the authors that a licence asks you to: a `CREDITS.md` beside the program is packed with the game, and a credits screen in the game is better still. Bolt's own licences, and those of the libraries in the app, are in `LICENSES.txt` inside it.

## When something goes wrong

The output pane, or the terminal, says what stopped the export:

- The program does not compile: the error and its line, as for Run.
- `export.json` has a wrong entry: the entry is named. Fix it or delete the file, and a new one is written.
- The tools are missing: download them as above.
- The program is in your home folder, or the folder holds more than 1 GB: move the program into a folder of its own.

## See also

- [Tutorial 7: your game as an app](../tutorials/07-your-game-as-an-app.md)
- [File](category:file): the commands that read and write files.
