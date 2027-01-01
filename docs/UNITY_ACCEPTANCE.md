# Unity acceptance checklist

Status on 2026-12-29: **not executed**. Unity Editor is unavailable in the authoring
workspace. Headless C# tests are separate and must not be reported as Play Mode tests.

- [ ] Import in a supported Unity 6.3 LTS patch; record exact editor version.
- [ ] Confirm zero compile errors and no missing scene/assembly references.
- [ ] Open the game scene and press Play at 720x1280 and 1080x1920.
- [ ] Verify every tile is readable and clickable; test pointer and touch.
- [ ] Singletons cost no move; valid groups collect and spend exactly one move.
- [ ] Rapid taps during clear/hint animations cannot spend additional moves.
- [ ] All goals complete on the last move produces a win, not a loss.
- [ ] Pause blocks board input; resume and retry remain responsive.
- [ ] Undo restores moves, goals and score, including from win/loss dialogs.
- [ ] Retapping after undo produces the same refill; rapid taps cannot double-undo.
- [ ] Save/reopen after undo preserves the shortened history and remaining undo stack.
- [ ] Win advances routes; retry replays the same starting seed.
- [ ] Quit/reopen during a route restores board, moves and score.
- [ ] A completed saved route opens its win/loss dialog after restart.
- [ ] Malformed or old-config saves start a new session without data leakage.
- [ ] An unwritable save location shows feedback without breaking gameplay.
- [ ] Run all 40 EditMode specifications using Unity's Test Runner.
- [ ] Create a level catalog with changed dimensions/color counts; UI adapts.
- [ ] Build Windows player, launch it, and repeat a route outside the Editor.
- [ ] Capture a short actual gameplay clip and a screenshot; label tested platform.

Record evidence, errors and measurements here. Do not check an item without
running it. Native mobile packaging, WebGL, accessibility APIs, profiling and
production deployment are outside the current verified scope.

## Independently verified persistence work (2026-12-29)

The shared checkpoint/store code now runs ten persistence specifications in the
.NET headless runner, with real temporary-directory reads and replacements. The
codec used by those tests is test-only text, not Unity JSON. The shared total is
40 specifications. This evidence does not check any Unity acceptance box above.

When Editor access becomes available, specifically check an existing version-1
JSON save, a missing `version`, truncated JSON, save/reopen after undo, and an
unwritable persistentDataPath. Record Editor version, OS and player backend.

- [ ] Hint feedback shows predicted score and useful deliveries without clipping; compare it with the subsequent move.

- [ ] Accept a move, interrupt during its animation, reopen and verify the accepted state was saved; repeat on a real player target.

- [ ] Hint completion/last-move messages match the actual outcome and fit on small portrait screens.
