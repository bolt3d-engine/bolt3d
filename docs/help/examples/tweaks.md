# Tuning a throw

A ball is thrown at a hoop. How hard and at what angle it is thrown, how strong gravity is and how much the ball bounces are tweaks: numbers with names that can be changed without editing the code. Run it with `--tweak throw/power=13` and the throw is harder; put `throw/power = 13` in a file `tweaks.cfg` beside the program and it stays so. Watched values (the ball's place and the score) go into the report of `bolt run --json`.

Started with `-- autotest` on its command line, it throws once by itself, prints whether it scored and ends with exit code 0 for a basket and 3 for a miss. A few runs with `--fixed-time` then compare values exactly: power 12 scores, 11 and 13 miss. The cookbook page [Tuning with tweaks](../cookbook/tuning.md) explains the way of working. These commands are Bolt's own, so the program does not run on real Blitz3D. It needs no files of its own.

## Keys

- Space: throw.
- Esc: quit.

## Commands to read about

- [Tweak](command:Tweak): a number that can be changed without editing the code.
- [TweakInt](command:TweakInt) and [TweakOn](command:TweakOn): the same for whole numbers and switches.
- [Watch](command:Watch): a value shown by name.
- [ExitCode](command:ExitCode): the exit code a test mode ends with.
- [CommandLine](command:CommandLine): the words after `--`, here `autotest`.
