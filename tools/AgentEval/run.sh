#!/usr/bin/env bash
# Runs ONE task of the agent eval set with a coding agent, then checks the result.
#
#   tools/AgentEval/run.sh <task> <empty work folder> [agent command...]
#
# The work folder gets the agent skill (.claude/skills/bolt3d) and the agents guide (AGENTS.md), as a project made with
# bolt new game would, then the agent runs there with the task's prompt. The default agent command is
#   claude -p --permission-mode acceptEdits --allowedTools "Bash(bolt:*),Read,Write,Edit"
# Any other command that reads the prompt from standard input works. The results go to <work folder>/eval.json.
# It runs one agent once: there is deliberately no loop over tasks here (see README.md).
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
[ $# -ge 2 ] || { echo "usage: $0 <task> <empty work folder> [agent command...]" >&2; exit 64; }
task="$here/tasks/$1"; work="$2"; shift 2
[ -f "$task/prompt.md" ] || { echo "no task $task" >&2; exit 64; }
if [ -e "$work" ] && [ -n "$(ls -A "$work" 2>/dev/null)" ]; then echo "$work is not empty" >&2; exit 64; fi
mkdir -p "$work/.claude/skills/bolt3d"
cp "$repo/skills/bolt3d/SKILL.md" "$work/.claude/skills/bolt3d/SKILL.md"
cp "$repo/AGENTS.md" "$work/AGENTS.md"
if [ $# -eq 0 ]; then
    set -- claude -p --permission-mode acceptEdits --allowedTools "Bash(bolt:*),Read,Write,Edit"
fi
prompt="$(cat "$task/prompt.md")

Check your work with bolt before you finish: AGENTS.md and the bolt3d skill say how."
start=$(date +%s)
(cd "$work" && "$@" <<< "$prompt") > "$work/agent.log" 2>&1 || echo "the agent ended with exit code $?" >&2
echo "agent time: $(( $(date +%s) - start )) s (its output is in $work/agent.log)"
python3 "$here/check.py" "$task" "$work" --out "$work/eval.json"
