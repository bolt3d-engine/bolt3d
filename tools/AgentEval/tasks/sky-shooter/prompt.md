Make a complete small 2D game for Bolt in Blitz BASIC: a vertical space shooter. The player's ship moves with the arrow
keys and fires with space; waves of enemies fly in and shoot back. It needs everything a finished game has: a title
screen, a main menu (Play, Settings, Credits, Quit) used with the keyboard, a settings screen (sound volume and
difficulty) saved to a file and read back safely at start, a credits screen, pause on Esc during play (Esc on the title screen or the main menu quits the game), a game over
screen with the score, and the best score saved. Use sounds if you can find freely licensed ones (CC0 or CC-BY),
crediting them in `CREDITS.md` and on the credits screen; drawing everything from code is fine too.

Put the game in `main.bb` in the current folder (more files under `src/` and `media/` are fine).

Test mode: when the program's command line (`CommandLine()`) contains `autotest`, skip the title and menu, play with
a simple bot (no input) for 1800 frames, printing `wave N` when a wave starts and `score N` when an enemy is destroyed,
then print `RESULT: pass` if the score is above 0, and end, without writing the settings or best-score file.
