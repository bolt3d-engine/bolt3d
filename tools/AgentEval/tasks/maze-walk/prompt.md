Make a first-person 3D maze for Bolt in Blitz BASIC: walls built from cubes on a grid read from Data lines, a floor,
a camera at eye height moved with the arrow keys (up and down walk, left and right turn) that cannot walk through
walls, and a glowing exit tile. Reaching the exit shows "You escaped" with the time taken. Esc quits.

Put the game in `main.bb` in the current folder.

Test mode: when the program's command line (`CommandLine()`) contains `autotest`, walk from the start to the exit along
a path the program works out itself (for example a breadth-first search over the grid), print `cell X,Z` each time the
camera enters a new grid cell, then `RESULT: pass` when it reaches the exit, and end. It must finish within 3000 frames.
