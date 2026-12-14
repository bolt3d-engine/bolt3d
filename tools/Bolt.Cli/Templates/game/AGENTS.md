# {{TITLE}}: notes for coding agents

A Blitz BASIC game for Bolt3D. Read `README.md` first ("Layout" and "Checking it").

- Look commands up with `bolt help <Command>` (`bolt help topics` lists the rest); `bolt help agents` is Bolt's full
  guide. The skill in `.claude/skills/bolt3d/` has the same loop.
- After every change: `bolt check main.bb`, then the autotest
  (`bolt run main.bb --headless --mute --fixed-time --frames 3000 --timeout 60 -- autotest`, exit code 0), then shots
  of each screen you touched (`--shot`), which you open and look at.
- Keep one state machine in `main.bb`; add a state with its own `Update...` function in `src/screens.bb`.
- Media goes in `media/<work>/` with `LICENSE.txt` and `AUTHOR.txt`, and in `CREDITS.md` and the credits screen.
