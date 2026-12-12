# Tutorial 1: a first window

In this tutorial you open a window, print some words in it and wait for a key. It is the smallest program that shows something.

Open a new tab in Bolt and type the steps in as you read, or jump to the end and open the finished program.

## Step 1: open the window

Every program that shows something starts by asking for a window:

```bb
Graphics 800,600,0,2
AppTitle "Tutorial 1: a first window"
```

`Graphics` takes the width and the height of the window in pixels, then the colour depth (0 lets Bolt choose) and the mode. Mode 2 is a window on your desktop. `AppTitle` sets the words in the window's title bar.

## Step 2: paint the background

```bb
ClsColor 0,0,40
Cls
```

`ClsColor` chooses the colour that `Cls` clears the window to. A colour is three numbers from 0 to 255: red, green and blue. 0,0,40 is a very dark blue.

## Step 3: print some lines

```bb
Color 255,200,0
Print "Hello from Bolt!"
Color 255,255,255
Print "This is my first window."
Print ""
```

`Color` chooses the colour that comes next. `Print` writes a line of text in the window and moves down to the next line. `Print ""` leaves an empty line.

## Step 4: let the program count

```bb
Print "Counting to five:"
For i = 1 To 5
	Print i
Next
Print ""

Print "2 + 3 = " + (2 + 3)
```

`For` repeats the lines up to `Next`, and `i` goes from 1 to 5. `Print` can write numbers as well as text. A plus sign between a piece of text and a number joins them into one line of text.

## Step 5: wait, then stop

```bb
Print ""
Print "Press any key to close the window."
WaitKey
End
```

`WaitKey` stops the program until you press a key. Without it the program would reach its end at once and the window would close before you could read anything. `End` finishes the program.

## The whole program

Press Run to see it, or open it in its own tab.

```bb run
; Tutorial 1: a first window. Written for this project (Apache 2.0 licence, like the rest of the repository).
; It opens a window, prints some lines and waits for a key.

Graphics 800,600,0,2
AppTitle "Tutorial 1: a first window"

ClsColor 0,0,40
Cls

Color 255,200,0
Print "Hello from Bolt!"
Color 255,255,255
Print "This is my first window."
Print ""

Print "Counting to five:"
For i = 1 To 5
	Print i
Next
Print ""

Print "2 + 3 = " + (2 + 3)
Print ""
Print "Press any key to close the window."
WaitKey
End
```

The finished program is also in the examples pane: [01-first-window.bb](example:tutorials/01-first-window/main.bb).

## Try next

- Change the three numbers in `ClsColor` and run it again.
- Make the loop count to ten, or count down with `For i = 5 To 1 Step -1`.
- Print your own name and the answer to a sum of your own.
- Go on to [Tutorial 2: drawing](02-drawing.md).
