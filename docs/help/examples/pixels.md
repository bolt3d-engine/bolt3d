# Reading and writing pixels

A picture of 320 by 240 pixels is filled one pixel at a time with a moving pattern, then turned into its negative or blurred by reading its pixels back, and painted on with the mouse. Beside it a magnifier shows the pixels under the pointer, read from the screen.

Run it from its own folder (the examples pane does). It needs no files of its own.

## Keys

- 1, 2, 3: choose the pattern.
- Space: freeze the picture, or start it again.
- I: invert the colours. B: blur.
- Left mouse button: paint white. The picture freezes while you change it.
- Esc: quit.

## Commands to read about

- [LockBuffer](command:LockBuffer): prepare a buffer for the fast pixel commands; unlock it with [UnlockBuffer](command:UnlockBuffer).
- [WritePixelFast](command:WritePixelFast): set a pixel; quick, and without the origin and viewport.
- [ReadPixelFast](command:ReadPixelFast): read a pixel the same way.
- [WritePixel](command:WritePixel): the slower pair, used for the paint.
- [ReadPixel](command:ReadPixel): read a pixel of the screen, for the magnifier.
- [CreateImage](command:CreateImage): the picture that is drawn into.
- [ImageBuffer](command:ImageBuffer): the buffer of an image.
- [DrawBlock](command:DrawBlock): draw the image on the screen.
