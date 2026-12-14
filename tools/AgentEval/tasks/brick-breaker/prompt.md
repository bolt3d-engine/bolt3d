Make a brick-breaker game for Bolt in Blitz BASIC: a paddle at the bottom moved with the left and right arrow keys, a
ball that bounces off the walls, the paddle and the bricks, and three rows of bricks that disappear when hit. Show the
score and the lives on screen. Losing the ball three times ends the game with a "Game over" screen; clearing all bricks
shows "You win". Esc quits.

Put the game in `main.bb` in the current folder (more files under `src/` are fine).

Test mode: when the program's command line (`CommandLine()`) contains `autotest`, the paddle follows the ball by itself
with no input, and the program prints `score N` each time a brick breaks, then `RESULT: pass` and ends when every brick
is gone. It must finish within 6000 frames.
