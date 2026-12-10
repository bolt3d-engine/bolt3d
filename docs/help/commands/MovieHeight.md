Gives the height in pixels of an open movie's picture, as stored in the file.

## Parameters

- `movie`: the handle `OpenMovie` returned.

## Returns

The picture's height in pixels, 16 to 2048. It stays the same after the movie has ended.

## Things to know

- It is the movie's own size, whatever size `DrawMovie` stretches the picture to. `DrawMovie` uses it when its `h` is left out.
- The height is read from the file as it is; a movie meant to be shown with tall or wide pixels still gives its stored height, so choose the shown size yourself.
- A number that is not an open movie, a closed one included, stops the program with "Movie does not exist". In Blitz3D a bad handle is not checked and crashes the program.

## See also

- `MovieWidth`
- `OpenMovie`
- `DrawMovie`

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
