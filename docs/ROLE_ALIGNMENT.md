# Software Engineer (New Grad): project alignment

Reviewed 2026-12-29. Primary posting:
https://www.dreamgames.com/jobs/software-engineer-new-grad

| Posting signal | Evidence in this personal project | Verification |
| --- | --- | --- |
| C# and object-oriented programming | Encapsulated GameSession/LevelRules; immutable rules and copied snapshots | Headless build + 31 shared specifications (21 rules + 10 persistence) |
| Design, implement and test game features | Group detection, gravity, refill, quotas, moves, score, win/loss | Rules tested; Unity interaction pending |
| Flexible code as the product evolves | Engine-free model, ScriptableObject catalog, UI separated from rules; injected save codec | Structure supplied; editor workflow pending |
| User experience | Color + letter tiles, goals, hints, pause/retry, feedback, safe area | Implemented in source; Play Mode review pending |
| Well-structured code/code review | Clear folders, architecture/tradeoffs, deterministic replay, CI | Reviewable source and automated checks |
| Teamwork | Design handoff via level data and documented acceptance criteria | Solo personal project; not evidence of commercial team delivery |

The posting explicitly says prior game-development experience is not required.
Existing C#/.NET work, OOP and actual collaboration experience remain valuable.
This prototype adds concrete game-oriented evidence; it does not establish
professional Unity experience or guarantee recruitment success.

Interview topics: flood-fill complexity, row-boundary handling, deterministic
PRNG limitations, terminal-state precedence, UI/model separation, save validation,
and what the tests cannot prove about a Unity player build.
