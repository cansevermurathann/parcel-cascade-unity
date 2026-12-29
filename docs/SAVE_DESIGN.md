# Checkpoint persistence decision

Date: 2026-12-29

## Problem and decision

Save behavior was embedded in a Unity-only static class, making filesystem and
failure handling impossible to exercise in the existing headless runner. Its
file-size check preceded an unbounded read. Extract a serializable checkpoint,
codec interface and file store into the engine-free core. Keep the runtime entry
points and version-1 JSON field names so the presentation code does not change.
No third-party serialization/storage package is added.

## Boundaries

- `ReplayCheckpoint` captures rule metadata and copies the accepted journal.
  Restore validates the rule signature and delegates legal-command checking to
  `GameSession.Replay`, preserving undo and random-state behavior.
- `CheckpointStore` owns byte limits, strict UTF-8, staging/replacement and expected
  storage failures. A unique same-directory filename avoids reusing a stale
  fixed `.tmp` name. Unsupported replacement fails without deleting the old save.
- `SessionSave` provides only Unity JsonUtility and persistentDataPath integration.
- The test codec deliberately uses a different format, so tests prove store and
  replay policy without claiming execution of Unity serialization.

## Verification

Nine shared persistence specifications test copied snapshots, metadata/journal
rejection, restored undo/refill identity, first write and replacement, shortened
journals, serialization/size failures preserving the old file, exact-limit reads,
malformed UTF-8 rejection before codec invocation, missing/corrupt files and
cleanup when promotion targets a directory. The same cases are wired into the
Unity NUnit wrapper, but have not been run in Unity.

The previous 18 rule specifications remain in the suite. Linux local execution
is available; GitHub CI runs the combined suite on Linux and Windows. Actual
Unity Editor/Mono/IL2CPP, JsonUtility, target persistentDataPath behavior and player
save/restart remain acceptance work, not implied by .NET success.

## Tradeoffs

A 64 KiB byte cap comfortably exceeds at most 200 integer tap commands. The
loader reads at most cap+1 bytes even when a file changes size during reading.
The store allocates one bounded read buffer and closes it before decoding.
Expected errors return false so the existing UI can display its save warning.
This is not a multi-writer protocol or a guarantee against power loss; there is
no directory fsync, recovery journal, backup rotation or WebGL synchronization.

## Primary references reviewed

- [Unity 6 support](https://unity.com/releases/unity-6/support)
- [Unity 6.3 baseline release notes](https://unity.com/releases/editor/whats-new/6000.3.0f1)
- [JsonUtility.FromJson](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/JsonUtility.FromJson.html)
- [uGUI source and releases](https://github.com/Unity-Technologies/uGUI)
- [C# updates](https://devblogs.microsoft.com/dotnet/category/csharp/)

The current .NET/C# release does not change this project's Unity C# 9 syntax
boundary. Framework upgrades should follow an actual Editor compatibility check.
