Make a small 3D physics toy for Bolt in Blitz BASIC: a tower of at least 12 crates (cubes) stacked on a floor, and a
heavy ball the player throws at it with the space bar from a camera that looks at the tower. Crates fall and tumble with
Bolt's physics. Show how many crates have fallen off their starting row on screen. R resets the tower, Esc quits.

Put the game in `main.bb` in the current folder.

Test mode: when the program's command line (`CommandLine()`) contains `autotest`, throw one ball at frame 60 with no
input, wait until the crates settle, print `fallen N` with the number of crates that moved more than one unit from
where they started, then print `RESULT: pass` if N is at least 3, and end. It must finish within 1200 frames.
