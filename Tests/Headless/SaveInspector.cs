using System;
using System.IO;
using System.Text.Json;
using ParcelCascade.Core;

namespace ParcelCascade.Diagnostics
{
    // .NET tooling only: no System.Text.Json dependency enters Unity assemblies.
    public static class SaveInspector
    {
        public static int Run(string[] args, TextWriter output, TextWriter error)
        {
            if (args.Length != 2 || args[0] != "--inspect-save")
            { error.WriteLine("Usage: --inspect-save <checkpoint.json>"); return 2; }
            try
            {
                var codec = new JsonCheckpointCodec();
                var store = new CheckpointStore(args[1], codec);
                if (!store.TryLoad(int.MaxValue, _ => codec.SavedRules(), out int level, out var game))
                { var failure = codec.ReplayFailure();
                    error.WriteLine(failure == null ? "Checkpoint could not be read or replayed." :
                        "Replay failed at command " + failure.CommandIndex + " (zero-based), cell " +
                        failure.CellIndex + ": " + failure.Reason + ".");
                    return 1; }
                output.WriteLine(JsonSerializer.Serialize(new {
                    diagnostic = "self-consistent replay; not catalog or Unity validation",
                    level, status = game.Status.ToString(), score = game.Score, movesLeft = game.MovesLeft,
                    acceptedMoves = game.CopyHistory().Length, canUndo = game.CanUndo,
                    width = game.Rules.Width, height = game.Rules.Height,
                    board = game.CopyBoard()
                }));
                return 0;
            }
            catch (Exception e) when (e is ArgumentException || e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)
            { error.WriteLine("Checkpoint path is invalid or unavailable."); return 1; }
        }

        internal sealed class JsonCheckpointCodec : ICheckpointCodec
        {
            private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { IncludeFields = true };
            private ReplayCheckpoint decoded;
            public string Encode(ReplayCheckpoint checkpoint) => JsonSerializer.Serialize(checkpoint, Options);
            public ReplayCheckpoint Decode(string text)
            {
                try { decoded = JsonSerializer.Deserialize<ReplayCheckpoint>(text, Options); return decoded; }
                catch (JsonException e) { throw new FormatException("Invalid checkpoint JSON.", e); }
            }
            public ReplayMoveException ReplayFailure()
            {
                if (decoded == null || decoded.level < 0 || decoded.level == int.MaxValue) return null;
                try { decoded.Restore(SavedRules()); }
                catch (ReplayMoveException failure) { return failure; }
                catch (ArgumentException) { }
                return null;
            }
            public LevelRules SavedRules() => new LevelRules(decoded.width, decoded.height,
                decoded.moves, decoded.seed, decoded.targets);
        }
    }
}
