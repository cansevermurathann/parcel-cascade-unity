# Parcel Cascade

A Unity/C# delivery puzzle prototype: tap a connected group of two or more
matching parcels, meet the delivery quotas, and finish before moves run out.
Letters identify the colors, so the board does not rely on color alone.

**Status:** source prototype. The engine-free C# rules compile and pass 40
automated specifications, including 200 seeded simulations. Unity Editor import,
Play Mode, Unity save integration and a Windows build still require an actual Unity
run. A green headless CI job does **not** certify the Unity presentation layer.

## Open and play

1. In Unity Hub, add this repository directory as a project.
2. Open with **Unity 6.3 LTS**. The project baseline is `6000.3.0f1`; prefer an
   installed, supported 6.3 patch when Hub offers an upgrade. Allow package import.
3. Open `Assets/Scenes/ParcelCascade.unity`, then press **Play**.
4. Click/tap a group of adjacent parcels with the same letter. Diagonals do not
   connect. Invalid/singleton taps do not spend moves. Larger groups score more.
5. Deliver the shown A/B/C/D quotas. Use **Hint**, **Undo**, **Retry**, or **Pause**. Finish a
   route to advance through three levels. The game resumes a valid saved route.

The scene bootstraps the Canvas, tile buttons, camera and event system in C#.
There are no missing Asset Store imports or external art dependencies. Input uses
the legacy Input Manager with the included axes; UI buttons support pointer/touch.
Portrait is the intended layout; landscape/device behavior has not been profiled.

## Architecture

| Area | Responsibility |
| --- | --- |
| `Core/GameSession.cs` | Flood fill, moves, collection, score, gravity/refill, dead-board repair, terminal states, replay |
| `Runtime/ParcelGame.cs` | uGUI presentation, input gating during animation, safe-area scaling, hint/pause/outcome screens |
| `Runtime/LevelCatalog.cs` | ScriptableObject level data and validated rules |
| `Core/CheckpointStore.cs` | Versioned command journal, rule validation, bounded UTF-8 reads and staged file replacement |
| `Runtime/SessionSave.cs` | Thin JsonUtility/persistentDataPath adapter for the shared save store |
| `Editor/ProjectTools.cs` | Scene shortcut, editable level catalog and Windows development build menu |

The core has no Unity references. A specified xorshift32 generator makes seed +
accepted commands reproducible across runtimes. Refill only changes emptied
cells; surviving parcels retain vertical order. A dead board is shuffled with a
bounded inventory-preserving fallback and consumes no extra move. All completed
goals win even on the final move. Completed sessions reject further input.

Open **Parcel Cascade > Create Editable Level Catalog** to create
`Assets/Resources/LevelCatalog.asset`. Designers can edit dimensions (3..12),
2..5 colors, quotas, seeds and move limits without changing the model. Incompatible
old save files are ignored. The default levels are used when no catalog exists.

The visual layer reuses one button per cell. It shrinks a cleared group before
showing the resolved board; it does not yet animate individual falling trajectories.
No frame-rate, memory-budget or device-performance claim is made.

## Undo without rerolling the board

**Undo** restores the previous board, delivery counts, score, move budget and
random-generator state. It is also available on the win/loss dialog, so a last-move
mistake does not require a complete restart. Invalid taps do not create undo
entries. Repeated undo stops at the initial board.

The prototype intentionally makes undo free. Retapping the same group gives the
same refill; undo cannot reroll favorable parcels. The accepted-command save log
removes undone moves, and restoring a saved game reconstructs the undo stack.
Snapshots are bounded by the level's move limit (maximum 200), with at most 144
cells and five delivery counters per snapshot. Unity button/dialog playtesting
remains pending; the state/PRNG/replay invariants are verified in C# tests.

## Tests

Install the .NET 10 SDK, then run the same C# rule specifications without Unity:

```sh
dotnet run --project Tests/Headless/ParcelCascade.Headless.csproj --configuration Release
python3 tools/validate_project.py
```

On Windows use `python` in place of `python3`. No NuGet test framework is needed
for the headless runner. In Unity, open **Window > General > Test Runner > EditMode**
to run the same 40 specifications through NUnit. Unity's Test Framework is a
separate package dependency; it is not downloaded by the headless C# runner.

Coverage includes connectivity/no row wrapping, invalid-input immutability,
gravity, scoring/collection, final-move win, terminal loss, replay, malformed logs,
copy isolation, dead-board repair, hints, invalid rules, undo/replay/terminal-state
restoration and 200 seeded simulations. Undo/refill identity is also exercised
across 200 seeds. Ten persistence specifications cover replay restoration, undo
history, schema/rule mismatches, damaged journals, copy isolation, actual file
replacement, failed writes, staging cleanup, the exact 64 KiB read limit and
malformed UTF-8. The filesystem tests use temporary directories and a test-only
text codec: they do not execute Unity JsonUtility or persistentDataPath.
CI runs the headless specifications and asset-metadata checks on Linux and Windows.

## Build and verification boundary

With Windows Build Support installed, use **Parcel Cascade > Build Windows
Prototype**. Output goes to `Builds/Windows` and is intentionally ignored by Git.
Unity activation and platform modules are prerequisites; no license or account
credentials belong in this repository.

Before presenting the game as a verified playable build, complete
[`docs/UNITY_ACCEPTANCE.md`](docs/UNITY_ACCEPTANCE.md). Unity execution is currently
pending. The shared save store is tested using real temporary files; the Unity
JSON adapter and persistentDataPath still need Editor/player checks. Local save
uses a unique staging file and replacement on supported file systems;
unsupported storage errors keep the game playable and show a warning. WebGL saving
is not a verified target. Saves are local convenience data, not tamper-proof scores.

## Save reliability and compatibility

The version-1 JSON field names are unchanged. A checkpoint contains the level
index, complete rule signature and accepted tap journal, never a trusted score.
Loading compares dimensions, move limit, seed and every delivery quota with the
current catalog, then replays legal commands to reconstruct state and undo.
Malformed/incompatible saves return no session; the UI can start a fresh route.

`ICheckpointCodec` separates Unity serialization from the engine-free persistence
policy. Reading allocates at most 65,537 bytes and rejects files over 64 KiB or
invalid UTF-8 before calling the codec. It does not rely on a file-size check
followed by an unbounded read. Writing checks encoded size before touching disk,
flushes a uniquely named staging file in the same directory, and replaces the
previous file only after serialization and writing succeed. Expected storage
errors return failure and cleanup attempts remove the staging file. There is no
fallback that deletes the old save before promotion.

This is a single-process local convenience store. It does not promise concurrent
writer ordering, directory durability after power loss, cloud synchronization or
tamper resistance. File replacement support and Unity JSON compatibility must be
checked on each actual target platform. See [save design notes](docs/SAVE_DESIGN.md).

## Portfolio intent

This independent personal project demonstrates C# OOP, separation of rules and
presentation, reproducible bug reports, data-driven levels, tests and user feedback.
See [`docs/ROLE_ALIGNMENT.md`](docs/ROLE_ALIGNMENT.md) for the requirement mapping.
It is not a Dream Games product, official recruitment task, or a copy of its art,
branding, layouts or levels. All presentation uses original procedural shapes.
The prototype is silent; it contains no third-party music or asset packs.

Next steps: execute Unity acceptance tests, capture actual gameplay, tune route
difficulty, test save/resume on a device, and profile a player build before making
performance claims. Development used AI assistance; review and understand the code
and be ready to explain every design decision in an interview.

## Delivery-aware hints

Hint ranks legal groups by `min(group size, remaining quota for that color)`,
then by group size (immediate score), then by the first cell in row-major order.
It favors useful deliveries over already completed colors; when no goal color
has a legal group it still offers the largest legal group. Terminal sessions
return no hint. This is a deterministic one-move heuristic, not a solver or
a guarantee of winning. It does not simulate refill or spend moves. Three
additional shared specifications cover goal priority, surplus caps/tie breaks,
non-mutating queries and terminal sessions. Unity hint animation remains untested.

Persistence coverage also exercises real-file saves for untouched, won and lost
sessions, including terminal input rejection and undo after reopening. These
remain headless store tests with the test codec, not Unity player execution.

## Move previews

`GameSession.Preview(index)` returns an immutable summary of immediate clearing
effects: legality, color, group size, score gain and useful deliveries capped at
the remaining quota. Illegal/singleton/terminal queries return zero effects and
color -1. The query never spends a move, changes history or consumes PRNG state.
Hint feedback now displays the suggested group's score and quota contribution
in the Unity source; its layout still needs Play Mode review. Preview does not
predict refill, future groups, or the chance of winning.

Three specifications check exact effects, invalid/terminal boundaries and 100
seeds with repeated queries followed by comparison against an unqueried control.
The same score helper is used by preview and move execution.

## Inspect a save without Unity

Use the read-only .NET diagnostic to reproduce a report from a version-1 JSON
command journal (no external packages needed):

```sh
dotnet run --project Tests/Headless/ParcelCascade.Headless.csproj --configuration Release -- --inspect-save Tests/Headless/example-save.json
```

It prints JSON with the reconstructed board (row zero first), score, moves,
status and undo availability. Exit codes: 0 = replay succeeded, 1 = unreadable,
invalid or unreplayable checkpoint, 2 = incorrect command usage. The inspector
uses the shared 64 KiB/strict UTF-8 loader and does not rewrite the input file.

Rules come from the supplied checkpoint: success proves self-consistency, not
compatibility with the game's current level catalog. Do not treat saved metadata
or the diagnostic as trusted scores. System.Text.Json is restricted to the .NET
tool project; Unity continues using JsonUtility. The automated inspector scenarios
cover actual JSON roundtrip, read-only behavior, invalid versions/commands/rules,
malformed/oversized data, UTF-8 failures and exit codes. These run in addition to
the 40 shared specifications and do not certify Unity JSON serialization or play.

Accepted moves now attempt a save synchronously before the clear animation
yields its first frame. The animation receives that save result and retains the
existing failure warning. This removes the animation-delay window before the
save attempt; it does not promise survival of interrupted writes or power loss.
A maximum-size 12x12/five-color/200-move regression captures and restores every
accepted state, then undoes the full restored history. Unity lifecycle timing
and target filesystem behavior still require actual player testing.

Replay failures now expose a typed `ReplayMoveException` (still an
`ArgumentException`) with the zero-based command position, cell index and reason:
`OutOfBounds`, `Singleton`, or `SessionFinished`. Replay stops at the first bad
command and never mutates the supplied journal. The save inspector prints these
details to stderr when a syntactically valid checkpoint has an illegal command;
exit code remains 1 and stdout stays empty. Malformed files/metadata still return
a generic failure. Unity's save loader continues to reject failures silently so
the existing new-route fallback behavior is preserved.

## Independent connectivity oracle

A shared regression specification checks 1,200 generated boards: every width and
height from 3 through 12, every supported color count (2..5), and three seeds.
It compares every cell's flood-fill group against independently built union-find
components using right/up edges, checks the deterministic largest-group hint
when quotas are equal, and verifies query immutability. Diagnostics include
dimensions, color count, seed and cell for reproduction. Constructor dead-board
repair is allowed before the comparison; this test validates the resulting board,
not the repair algorithm. This is additional model coverage, not Unity gameplay
or exhaustive coverage of all possible board arrangements.

Local mutation checks on 2026-12-31 confirmed this oracle rejects intentional
row-wrapping and diagonal-adjacency defects. Both temporary mutations were
removed and the full suite rerun successfully; CI runs the normal regression,
not the mutation experiment.

Move previews also report `MovesLeftAfter` and `StatusAfter`. A legal clear that
meets every remaining quota predicts Won even on the last move; otherwise a
spent final move predicts Lost. Invalid/terminal input preserves the current
move budget and status. Hint feedback distinguishes route completion from
last-move failure and continuing play. These are exact immediate outcomes under
the current clear/quota rules, not predictions about future random refills or
long-term solvability. Edge cases and 100 seeded sequences compare predictions
with the executed move. Unity text layout and interaction remain pending.

## Run Unity EditMode acceptance with evidence

With a supported, activated Editor installed, run:

```sh
python tools/run_unity_tests.py --editor "/absolute/path/to/Unity"
```

The command records fresh XML/logs/report under ignored `Logs/UnityAcceptance`.
It rejects missing or incomplete results even if the Editor exits successfully.
See [Unity acceptance](docs/UNITY_ACCEPTANCE.md) for paths, timeout options, exit
codes and evidence scope. Python protocol tests run with
`python -m unittest discover -s tools/tests -v`; CI runs those ten tests on
Linux/Windows using simulated Editor responses. Those tests are separate from
the 40 C# specifications and do not execute Unity.

Unity acceptance now checks the exact expected case names and fixture, not only
a passing count. The tracked manifest is generated from `--list-tests` in the
headless C# runner; CI checks synchronization with
`python tools/check_unity_manifest.py`. After changing specifications, build
Release and use `python tools/check_unity_manifest.py --write` to regenerate.
Ten Python protocol tests reject incomplete, duplicate or unrelated passing XML.
These checks still do not replace a real Editor run.
