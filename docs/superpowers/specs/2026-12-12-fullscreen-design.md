# Fullscreen

**Status:** built on the branch `claude/cleanup-fullscreen` while the owner was away. The choices under "Decided without
the owner" have not been approved; each is small to change.

## Why

Blitz3D programs can ask for the whole screen; Bolt opened a window whatever they asked. Games need it, and it was the
first thing on the README's list of what does not work.

## What Blitz3D does

From its source (`bbruntime/bbgraphics.cpp`, `gxruntime/gxgraphics.h`):

| Mode | Blitz3D |
|---|---|
| 0 | a window in debug builds, fullscreen in release builds |
| 1 | fullscreen |
| 2, 6 | a window |
| 3, 7 | a window the user can scale |

Fullscreen there changes the monitor's resolution to the program's. Twelve programs of the bundled corpus pass a literal
1, the 3D samples among them (`samples/mak/start.bb`).

## What Bolt does

- **The screen keeps its resolution.** The program's picture is enlarged onto it as large as it fits with its shape kept,
  centred, with black at the sides, and nearest filtering (as on scaled desktops: no blur, rows and columns doubled
  unevenly when the scale is not whole). `GraphicsWidth`, drawing, pixels read back and screenshots stay the program's
  own size: only the last step, the display drawn to the window, changes.
- **The mouse** is mapped back through the same rectangle; over the black it reads the nearest edge. `MoveMouse` maps
  the other way.
- **Leaving it:** another `Graphics` call with another mode, `EndGraphics`, the end of the program or an error (the window
  closes before the message is printed), and a debugger pause, which goes back to a window so that the console can be
  reached and stays there.
- **Losing the focus** minimises the window on Windows and Linux (GLFW's rule for fullscreen windows). On macOS the window
  stays and goes back among the others. The program runs on.
- **macOS has a way of its own.** `glfwSetWindowMonitor` with the desktop's own mode must not change the mode, but on a
  MacBook set to "1710 x 1107" it switched the monitor to 1920 x 1200 without Retina: GLFW's list of modes lacks the
  scaled ones and it takes the nearest. So there the window loses its border, takes the screen's bounds, and is raised above
  the menu bar and the Dock while it has the focus (`MacScreen`).
- **The camera housing** of newer MacBooks would cover the top of a tall picture: the picture is fitted below it
  (`Window.VisibleArea`).
- **No monitor awake:** the program gets its window.

## Approaches

1. *Borderless at the desktop's resolution, the picture scaled by Bolt* (chosen): no mode switch, so nothing to restore
   after a crash, other windows keep their places, and every size works, also on a Retina screen that has no 640x480.
2. *A real mode switch, as Blitz3D:* closest to the original, but flat panels blur it, few modes exist on Macs, and a crash can
   leave the desktop at 640x480.
3. *macOS's own fullscreen spaces:* only on macOS, animated, and it does not end at once for the debugger.

## Decided without the owner

- **Mode 1 is fullscreen now; mode 0 stays a window.** 1 is an explicit request. Most programs leave the mode out, and they have
  always opened in a window here.
- **Alt+Enter** (Option+Return on a Mac) switches while a program runs; the program does not see that Enter. Without it a
  user could not get out of a fullscreen program that has no way to quit.
- **`bolt run --fullscreen`** makes every `Graphics` fullscreen; **`--windowed`** none, and turns Alt+Enter off.
- **Black bars and nearest filtering**, rather than stretching or smoothing.
- **The sample games keep their window**; a fullscreen line in their Settings is a possible next step.
- **The mode list** (`CountGfxModes`) stays fixed.

## Testing

The arithmetic and the choice of mode are tested without a window. The host is tested in a small window that stands in for
the screen (`WindowHost.ScreenForTests`), so no test covers the desktop; the one test that does runs only with
`BOLT_FULLSCREEN_TESTS=1`. Test programs run as with `--windowed`, because the bundled samples pass mode 1.
