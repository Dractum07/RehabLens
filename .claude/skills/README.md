# Project skills

Copied from https://github.com/mattpocock/skills (MIT, see LICENSE-mattpocock-skills), commit fe3b143d813e0d9f0b22531e4e4c5f239745d643, on 2026-12-01.
Claude Code loads them automatically when it is opened in this project folder.

| Skill | Use it for |
| --- | --- |
| diagnosing-bugs | Reproducing a RehabLens bug with a failing check before changing code |
| tdd | Adding rep-counting or form rules test-first in Assets/Scripts/Tests/EditMode |
| codebase-design | Keeping Core free of MediaPipe and UI types when adding modules |
| two-axis-review | Reviewing a teammate's changes against the project rules and the request |
| domain-modeling | Agreeing on terms such as rep, hold, fault, form % and gate |
| handoff | Passing unfinished work to a teammate or a new session |

Changes from the originals: `code-review` is renamed to `two-axis-review` so it doesn't hide Claude Code's
built-in /code-review, and the `agents/` folders (settings for another tool) are removed.
two-axis-review compares git commits, so it needs the project committed first.
