using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ParcelCascade.Core;

namespace ParcelCascade.Specifications
{
    public static class PersistenceSpecifications
    {
        public static KeyValuePair<string, Action>[] Cases => new[]
        {
            Case("checkpoint roundtrip preserves board, score, deliveries and undo", Roundtrip),
            Case("checkpoint rejects missing version and changed level rules", InvalidMetadata),
            Case("checkpoint rejects null, oversized and illegal replay journals", InvalidJournal),
            Case("checkpoint capture isolates accepted command history", Isolation),
            Case("file store replaces a save and restores shortened undo history", FileRoundtrip),
            Case("failed serialization preserves previous save and leaves no staging files", FailedWrite),
            Case("file reads reject oversized data and malformed UTF-8 before decoding", ReadBounds),
            Case("missing and malformed saves return empty load results", InvalidFiles),
            Case("failed promotion cleans its unique staging file", FailedPromotion),
            Case("file saves restore fresh, won and lost sessions with correct undo", LifecycleFiles)
        };
        private static KeyValuePair<string, Action> Case(string name, Action test) => new KeyValuePair<string, Action>(name, test);
        private static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
        private static LevelRules Rules(int seed = 42) => new LevelRules(3, 3, 10, seed, 100, 100, 100);
        private static GameSession Played()
        {
            var game = new GameSession(Rules());
            for (int i = 0; i < 3; i++) game.Tap(game.Hint()[0]);
            return game;
        }
        private static void Reject(Action action)
        {
            try { action(); } catch (ArgumentException) { return; }
            throw new Exception("invalid checkpoint accepted");
        }
        private static void Equal(GameSession first, GameSession second)
        {
            Check(first.CopyBoard().SequenceEqual(second.CopyBoard()), "board differs");
            Check(first.Score == second.Score && first.MovesLeft == second.MovesLeft && first.Status == second.Status, "state differs");
            for (int c = 0; c < first.Rules.ColorCount; c++) Check(first.Collected(c) == second.Collected(c), "deliveries differ");
            Check(first.CopyHistory().SequenceEqual(second.CopyHistory()), "journal differs");
        }
        private static void Roundtrip()
        {
            var game = Played();
            var restored = ReplayCheckpoint.Capture(0, game).Restore(Rules());
            Equal(game, restored);
            Check(game.TryUndo() && restored.TryUndo(), "undo lost");
            Equal(game, restored);
            game.Tap(game.Hint()[0]); restored.Tap(restored.Hint()[0]); Equal(game, restored);
        }
        private static void InvalidMetadata()
        {
            Action<ReplayCheckpoint>[] changes = {
                c => c.version = 0, c => c.version = 2, c => c.width++, c => c.height++,
                c => c.moves++, c => c.seed++, c => c.targets = null,
                c => c.targets = new[] { 100, 100 }, c => c.targets[0]++ };
            foreach (var change in changes)
            {
                var checkpoint = ReplayCheckpoint.Capture(0, Played()); change(checkpoint);
                Reject(() => checkpoint.Restore(Rules()));
            }
        }
        private static void InvalidJournal()
        {
            foreach (int[] taps in new[] { null, new[] { -1 }, new[] { 9 }, new int[11] })
            {
                var checkpoint = ReplayCheckpoint.Capture(0, Played()); checkpoint.taps = taps;
                Reject(() => checkpoint.Restore(Rules()));
            }
        }
        private static void Isolation()
        {
            var game = Played(); var checkpoint = ReplayCheckpoint.Capture(0, game);
            checkpoint.targets[0] = 0; checkpoint.taps[0] = -1;
            Check(game.Rules.Target(0) == 100 && game.CopyHistory()[0] >= 0, "capture leaked mutable model state");
        }
        private static void InFolder(Action<string, TextCodec, CheckpointStore> test)
        {
            string folder = Path.Combine(Path.GetTempPath(), "parcel-spec-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try { var codec = new TextCodec(); string path = Path.Combine(folder, "save.json"); test(path, codec, new CheckpointStore(path, codec)); }
            finally { Directory.Delete(folder, true); }
        }
        private static void FileRoundtrip() => InFolder((path, codec, store) =>
        {
            var game = Played();
            Check(store.TrySave(1, game), "first write failed"); game.TryUndo();
            Check(store.TrySave(1, game), "replacement failed");
            Check(store.TryLoad(2, _ => Rules(), out int level, out var restored) && level == 1, "load failed");
            Equal(game, restored); Check(restored.TryUndo(), "saved undo missing");
            Check(Directory.GetFiles(Path.GetDirectoryName(path)).Length == 1, "staging file leaked");
            Check(!store.TryLoad(1, _ => Rules(), out level, out restored) && level == 0 && restored == null, "invalid level accepted");
            Check(!store.TryLoad(2, _ => Rules(43), out level, out restored), "stale seed accepted");
        });
        private static void LifecycleFiles() => InFolder((path, codec, store) =>
        {
            var fresh = new GameSession(Rules());
            Check(store.TrySave(0, fresh), "fresh write failed");
            Check(store.TryLoad(1, _ => Rules(), out _, out var loaded), "fresh load failed");
            Equal(fresh, loaded); Check(!loaded.CanUndo, "fresh save gained undo history");
            foreach (bool shouldWin in new[] { false, true })
            {
                var rules = shouldWin ? new LevelRules(3, 3, 200, 42, 1, 1) : new LevelRules(3, 3, 1, 42, 100, 100);
                var game = new GameSession(rules);
                while (game.Status == SessionStatus.Playing) game.Tap(game.Hint()[0]);
                Check(game.Status == (shouldWin ? SessionStatus.Won : SessionStatus.Lost), "fixture did not reach expected outcome");
                Check(store.TrySave(0, game), "terminal write failed");
                Check(store.TryLoad(1, _ => rules, out _, out loaded), "terminal load failed");
                Equal(game, loaded);
                Check(!loaded.Tap(loaded.CopyHistory()[0]).Accepted, "restored terminal session accepted input");
                Check(game.TryUndo() && loaded.TryUndo(), "restored terminal undo missing");
                Equal(game, loaded); Check(loaded.Status == SessionStatus.Playing, "undo did not reopen session");
            }
        });
        private static void FailedWrite() => InFolder((path, codec, store) =>
        {
            Check(store.TrySave(0, Played()), "initial save failed"); string before = File.ReadAllText(path);
            codec.EncodeFailure = true; Check(!store.TrySave(0, Played()), "codec failure accepted");
            codec.EncodeFailure = false; codec.Padding = CheckpointStore.MaximumBytes;
            Check(!store.TrySave(0, Played()), "oversized output accepted");
            Check(File.ReadAllText(path) == before && Directory.GetFiles(Path.GetDirectoryName(path)).Length == 1, "old save changed");
        });
        private static void ReadBounds() => InFolder((path, codec, store) =>
        {
            string text = codec.Encode(ReplayCheckpoint.Capture(0, Played()));
            File.WriteAllText(path, text.PadRight(CheckpointStore.MaximumBytes, ' '));
            Check(store.TryLoad(1, _ => Rules(), out _, out _), "exact limit rejected");
            int calls = codec.DecodeCalls;
            File.AppendAllText(path, " "); Check(!store.TryLoad(1, _ => Rules(), out _, out _), "overflow accepted");
            File.WriteAllBytes(path, new byte[] { 0xc3, 0x28 });
            Check(!store.TryLoad(1, _ => Rules(), out _, out _) && codec.DecodeCalls == calls, "invalid bytes reached decoder");
        });
        private static void InvalidFiles() => InFolder((path, codec, store) =>
        {
            Check(!store.TryLoad(1, _ => Rules(), out int level, out var game) && level == 0 && game == null, "missing file accepted");
            File.WriteAllText(path, "broken");
            Check(!store.TryLoad(1, _ => Rules(), out level, out game) && level == 0 && game == null, "bad data accepted");
        });
        private static void FailedPromotion() => InFolder((path, codec, store) =>
        {
            Directory.CreateDirectory(path);
            Check(!store.TrySave(0, Played()), "directory destination accepted");
            Check(Directory.Exists(path) && Directory.GetFiles(Path.GetDirectoryName(path)).Length == 0, "failed staging leaked");
        });

        // Deliberately not Unity JSON: verifies the shared store without claiming JsonUtility execution.
        private sealed class TextCodec : ICheckpointCodec
        {
            public bool EncodeFailure;
            public int Padding, DecodeCalls;
            public string Encode(ReplayCheckpoint c)
            {
                if (EncodeFailure) throw new FormatException("injected encoding failure");
                return string.Join(";", new[] { c.version, c.level, c.width, c.height, c.moves, c.seed }.Select(i => i.ToString(CultureInfo.InvariantCulture)))
                    + ";" + string.Join(",", c.targets) + ";" + string.Join(",", c.taps) + new string(' ', Padding);
            }
            public ReplayCheckpoint Decode(string text)
            {
                DecodeCalls++;
                var parts = text.Trim().Split(';');
                if (parts.Length != 8) throw new FormatException("bad checkpoint");
                int Parse(string s) => int.Parse(s, CultureInfo.InvariantCulture);
                return new ReplayCheckpoint { version = Parse(parts[0]), level = Parse(parts[1]), width = Parse(parts[2]),
                    height = Parse(parts[3]), moves = Parse(parts[4]), seed = Parse(parts[5]),
                    targets = parts[6].Split(',').Select(Parse).ToArray(),
                    taps = parts[7].Length == 0 ? new int[0] : parts[7].Split(',').Select(Parse).ToArray() };
            }
        }
    }
}
