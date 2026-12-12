; movie - a Bolt sample (Apache 2.0 licence, like the rest of the repository).
;
; Shows: OpenMovie, DrawMovie, MovieWidth, MovieHeight and CloseMovie. The clip (three seconds of FFmpeg's test
; picture with a quiet tone) is drawn twice each frame: at its own size and stretched to 320x240. The program ends when
; the clip ends, or at Esc. Bolt plays MPEG-1 .mpg files; the clip is made by tools/MovieClips/make-clips.sh.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/movie/main.bb

Graphics 640,480,0,2
SetBuffer BackBuffer()
AppTitle "Bolt sample: movie"

movie = OpenMovie("media/movie/movie.mpg")
If movie = 0
	Print "The movie media/movie/movie.mpg could not be opened."
	Flip
	WaitKey
	End
EndIf

While Not KeyHit(1)
	Cls
	If DrawMovie(movie, 20, 20) = 0 Then Exit
	DrawMovie movie, 200, 20, 320, 240
	Text 20, 300, "Movie size: " + MovieWidth(movie) + " x " + MovieHeight(movie)
	Text 20, 320, "Esc ends the program."
	Flip
Wend

CloseMovie movie
End
