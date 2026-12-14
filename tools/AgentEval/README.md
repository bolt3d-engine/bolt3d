# Agent eval set

A few short game tasks for a coding agent, and a script that checks what the agent made with Bolt's own CLI. It
measures whether an agent can build a working Bolt game and check it by itself, and shows which part breaks when it
cannot (compile errors, a crash at start, a blank screen, an autotest that never ends, keys that do nothing).

## The tasks

| Task | What it asks for | What the autotest must print |
|---|---|---|
| `brick-breaker` | 2D: paddle, ball, bricks, score and lives, win and game over | `score N`, `RESULT: pass` within 6000 frames |
| `crate-tower` | 3D physics: a tower of crates and a thrown ball | `fallen N`, `RESULT: pass` (N ≥ 3) within 1200 frames |
| `maze-walk` | 3D first person: a maze from Data lines, collisions, an exit | `cell X,Z` per cell, `RESULT: pass` within 3000 frames |
| `sky-shooter` | A complete 2D game: title, menu, settings saved, credits, pause, best score | `wave N`, `score N`, `RESULT: pass` within 2400 frames |

Each task folder has `prompt.md` (given to the agent word for word) and `task.json` (what `check.py` checks). Every
prompt asks for an `autotest` mode, so the game can be played without anyone at the keyboard.

## What check.py checks

```bash
python3 tools/AgentEval/check.py tools/AgentEval/tasks/brick-breaker path/to/game --out result.json
```

1. `bolt check` passes (warnings are counted, not failed), and no command it calls is missing from Bolt.
2. The source uses the commands the task asks for (for example `EntityBody` and `WorldGravity` for the physics task).
3. The game starts and runs 300 frames without a runtime error, and its shots at frames 60 and 300 are not blank.
4. `-- autotest` ends by itself, with exit code 0, before the task's frame limit, and prints the task's lines.
5. The keys the task names for quitting (Esc) end the program (`--input`).
6. For `sky-shooter`: `CREDITS.md`, and `LICENSE.txt` and `AUTHOR.txt` beside each work in `media/`.

Every run uses `--headless --mute --fixed-time --timeout`, so a check never takes the screen, repeats exactly, and
cannot hang. Shots go to a temporary folder whose path is printed. Exit code 0 means every check passed. The script
needs only Python 3 and `bolt` (on PATH, or the repository's build after `dotnet build`, or `--bolt <path>`).

## Running a task with an agent

```bash
tools/AgentEval/run.sh brick-breaker /tmp/eval/brick-breaker-1
```

`run.sh` makes the work folder as `bolt new game` would (the `bolt3d` skill in `.claude/skills/`, and `AGENTS.md`),
runs the agent there once with the prompt, then `check.py`, and writes `eval.json`. The default agent is Claude Code
in print mode, allowed to run `bolt` and edit files. To try another agent, pass its command after the folder; it gets
the prompt on standard input:

```bash
tools/AgentEval/run.sh maze-walk /tmp/eval/maze-1 my-agent --non-interactive
```

How to read the results:

- Run each task a few times per agent or setting: one run says little, since agents vary from run to run.
- Compare the number of checks passed, the agent time `run.sh` prints, and which check fails first. A failure at
  "compiles" or "starts" points at the docs or the error messages; at "autotest ends by itself" at the
  agent's testing loop.
- To see what a change to Bolt's agent tooling is worth, run the same tasks before and after it (for example with
  and without the skill, by deleting `.claude/skills` from the work folder before the agent starts).

Agent runs cost time and money, and each one opens windows (hidden) and writes files on this computer. There is no
script that runs every task in a loop on purpose: start runs yourself, a few at a time, and look at what they made.
