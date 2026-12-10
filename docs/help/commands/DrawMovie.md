Draws the frame of a movie that is due now onto the current drawing buffer, stretched to a rectangle.

## Parameters

- `movie`: the handle `OpenMovie` returned.
- `x`: the left edge in pixels. Leave it out for 0.
- `y`: the top edge in pixels. Leave it out for 0.
- `w`: the width in pixels. Leave it out, or give a value below 0, for the movie's own width; 0 draws nothing.
- `h`: the height in pixels. Leave it out, or give a value below 0, for the movie's own height; 0 draws nothing.

## Returns

1 while the movie plays (also when `w` or `h` is 0 and nothing was drawn), and 0 once the movie has passed its last frame. From then on it always returns 0 and draws nothing.

## Things to know

- The frame shown is chosen by the time since `OpenMovie`, not by how often you call it. It never waits for the next frame: called faster than the movie's rate it draws the same frame again, called slower it skips frames. After a pause of more than a second the picture may jump ahead.
- The picture replaces what is under it, with no mask colour. `Origin` and `Viewport` do not apply; the picture is only cut off at the edge of the buffer.
- It also handles the window's events as `Flip` does: drawing on the front buffer shows, and closing the window ends the program. On the back buffer the picture still shows only after `Flip`.
- Drawing the same movie twice in one frame, at two sizes, is fine.
- A number that is not an open movie, a closed one included, stops the program with "Movie does not exist". In Blitz3D a bad handle is not checked and crashes the program.

## See also

- `OpenMovie`
- `MoviePlaying`
- `CloseMovie`
- `MovieWidth`
- `MovieHeight`
- `Flip`

## Example

```bb
Graphics 640,480,0,2
SetBuffer BackBuffer()

movie = OpenMovie("../media/movie.mpg")
If movie = 0 Then RuntimeError "The movie could not be opened"
w = MovieWidth(movie)
h = MovieHeight(movie)

While Not KeyHit(1)
	Cls
	DrawMovie movie,20,60
	DrawMovie movie,220,60,w * 2,h * 2
	If MoviePlaying(movie) = 0 Then Exit
	Text 20,20,"The movie is " + w + " x " + h + " pixels. Esc: quit"
	Flip
Wend
CloseMovie movie
End
```

This example has no Run button because the movie plays a tone. Saved in a folder beside `samples/blitz/media`, it runs from the editor or with `bolt run` (add `--mute` for silence), and it ends by itself when the three-second clip is over.
