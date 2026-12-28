# Parcel Cascade

A Unity/C# delivery puzzle prototype: tap a connected group of two or more
matching parcels, meet the delivery quotas, and finish before moves run out.
Letters identify the colors, so the board does not rely on color alone.

**Status:** source prototype. The engine-free C# rules compile and pass 18
automated specifications, including 200 seeded simulations. Unity Editor import,
Play Mode, save persistence and a Windows build still require an actual Unity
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
| `Runtime/SessionSave.cs` | Versioned local command journal and validated deterministic restore |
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
to run the same 18 specifications through NUnit. Unity's Test Framework is a
separate package dependency; it is not downloaded by the headless C# runner.

Coverage includes connectivity/no row wrapping, invalid-input immutability,
gravity, scoring/collection, final-move win, terminal loss, replay, malformed logs,
copy isolation, dead-board repair, hints, invalid rules, undo/replay/terminal-state
restoration and 200 seeded simulations. Undo/refill identity is also exercised
across 200 seeds.
CI runs the headless specifications and asset-metadata checks on Linux and Windows.

## Build and verification boundary

With Windows Build Support installed, use **Parcel Cascade > Build Windows
Prototype**. Output goes to `Builds/Windows` and is intentionally ignored by Git.
Unity activation and platform modules are prerequisites; no license or account
credentials belong in this repository.

Before presenting the game as a verified playable build, complete
[`docs/UNITY_ACCEPTANCE.md`](docs/UNITY_ACCEPTANCE.md). Unity execution is currently
pending. Local save uses a temporary file and replacement on supported file systems;
unsupported storage errors keep the game playable and show a warning. WebGL saving
is not a verified target. Saves are local convenience data, not tamper-proof scores.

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
