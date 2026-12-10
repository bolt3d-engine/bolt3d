Stops a movie, its sound included, and frees the memory and the file it held.

## Parameters

- `movie`: the handle `OpenMovie` returned.

## Things to know

- Close every movie you open once it is no longer needed. A movie that has ended still holds its memory and file, and its sound plays on to its own end unless it is closed.
- After it the handle is gone: `DrawMovie`, `MovieWidth`, `MovieHeight` and `MoviePlaying` with it stop the program with "Movie does not exist".
- A number that is not an open movie, 0 or a movie closed already, is ignored.
- `Graphics`, `Graphics3D` and `EndGraphics` close every open movie, and so does the end of the program.

## See also

- `OpenMovie`
- `DrawMovie`
- `MoviePlaying`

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
