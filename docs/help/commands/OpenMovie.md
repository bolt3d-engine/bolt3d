Opens an MPEG-1 movie file and starts it playing, picture and sound, so that `DrawMovie` can show it.

## Parameters

- `file$`: the movie file's name, with its folder if it is not in the current one. A file name without a folder is looked up in the folder of the program's `.bb` file.

## Returns

The movie's handle, or 0 when the file is missing, is not a movie Bolt can play, or 64 movies are open already.

## Things to know

- Bolt plays MPEG-1 movies only: MPEG-1 video with MP2 sound, the usual `.mpg` files. Any other file, an `.avi` among them, gives 0. FFmpeg converts a movie: `ffmpeg -i in.avi -c:v mpeg1video -q:v 4 -c:a mp2 -f mpeg out.mpg`.
- In debug mode a file that exists but does not play also writes "OpenMovie cannot play this .avi file in Bolt (MPEG-1 .mpg only)" to the debug log, with the file's own extension, once for each extension.
- The movie's clock starts here, not at the first `DrawMovie`: a pause between the two skips the frames that fell due in it.
- The sound starts at once and plays to its own end, even after the last frame, unless `CloseMovie` stops it. Its volume cannot be changed. `bolt run --mute` silences it.
- A picture is 16 to 2048 pixels a side and no larger than the graphics card's largest texture; any other movie gives 0.
- `Graphics`, `Graphics3D` and `EndGraphics` close every open movie, so open movies after setting the mode.
- In Blitz3D a movie plays in whatever format the computer's DirectShow decodes; Bolt plays only MPEG-1, the same on every system.

## See also

- `DrawMovie`
- `CloseMovie`
- `MoviePlaying`
- `MovieWidth`
- `MovieHeight`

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
