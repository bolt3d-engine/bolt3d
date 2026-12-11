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
