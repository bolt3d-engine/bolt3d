Draws the current picture of a playing movie onto the current drawing buffer.

Bolt does not have this command. A program that calls it stops at that line with the error "Command 'DrawMovie' is not implemented yet", and the editor marks the call.

## Parameters

- `movie`: the handle of a movie.
- `x`: the left edge in pixels.
- `y`: the top edge in pixels.
- `w`: the width in pixels; -1 uses the movie's own width.
- `h`: the height in pixels; -1 uses the movie's own height.
