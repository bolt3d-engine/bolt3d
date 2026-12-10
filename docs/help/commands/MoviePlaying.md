Tells whether a movie is still playing, that is, whether `DrawMovie` has not yet passed its last frame.

## Parameters

- `movie`: the handle `OpenMovie` returned.

## Returns

1 from `OpenMovie` until a `DrawMovie` call finds the movie past its last frame, and 0 from then on.

## Things to know

- It does not look at the clock. A movie that is never drawn stays playing, however long ago its last frame was due; only `DrawMovie` notices the end.
- `DrawMovie` returns 0 at the same moment this turns to 0, so a loop can test either one.
- The movie's sound can still be playing when this gives 0: it plays to its own end unless `CloseMovie` stops it.
- A number that is not an open movie, a closed one included, stops the program with "Movie does not exist". In Blitz3D a bad handle is not checked and crashes the program.

## See also

- `DrawMovie`
- `OpenMovie`
- `CloseMovie`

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
