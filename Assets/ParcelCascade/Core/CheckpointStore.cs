using System;
using System.IO;
using System.Text;

namespace ParcelCascade.Core
{
    // Public fields preserve the existing version-1 Unity JSON schema.
    [Serializable]
    public sealed class ReplayCheckpoint
    {
        public int version, level, width, height, moves, seed;
        public int[] targets;
        public int[] taps;

        public static ReplayCheckpoint Capture(int level, GameSession game)
        {
            if (level < 0) throw new ArgumentOutOfRangeException(nameof(level));
            if (game == null) throw new ArgumentNullException(nameof(game));
            var rules = game.Rules;
            var targets = new int[rules.ColorCount];
            for (int c = 0; c < targets.Length; c++) targets[c] = rules.Target(c);
            return new ReplayCheckpoint { version = 1, level = level, width = rules.Width,
                height = rules.Height, moves = rules.MoveLimit, seed = rules.Seed,
                targets = targets, taps = game.CopyHistory() };
        }

        public GameSession Restore(LevelRules rules)
        {
            if (rules == null || version != 1 || width != rules.Width || height != rules.Height ||
                moves != rules.MoveLimit || seed != rules.Seed || targets == null ||
                targets.Length != rules.ColorCount)
                throw new ArgumentException("Checkpoint does not match the current level.");
            for (int c = 0; c < targets.Length; c++)
                if (targets[c] != rules.Target(c)) throw new ArgumentException("Delivery targets changed.");
            return GameSession.Replay(rules, taps);
        }
    }

    // A codec must throw FormatException for malformed serialized data.
    public interface ICheckpointCodec
    {
        string Encode(ReplayCheckpoint checkpoint);
        ReplayCheckpoint Decode(string text);
    }

    public sealed class CheckpointStore
    {
        public const int MaximumBytes = 65536;
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        private readonly string path;
        private readonly ICheckpointCodec codec;

        public CheckpointStore(string path, ICheckpointCodec codec)
        {
            this.path = Path.GetFullPath(path ?? throw new ArgumentNullException(nameof(path)));
            this.codec = codec ?? throw new ArgumentNullException(nameof(codec));
        }

        public bool TrySave(int level, GameSession game)
        {
            string staging = null;
            try
            {
                string text = codec.Encode(ReplayCheckpoint.Capture(level, game));
                if (text == null || Utf8.GetByteCount(text) > MaximumBytes) return false;
                byte[] bytes = Utf8.GetBytes(text);
                staging = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                using (var stream = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                // Never delete the old save to make replacement succeed.
                if (File.Exists(path)) File.Replace(staging, path, null);
                else File.Move(staging, path);
                return true;
            }
            catch (Exception error) when (Expected(error)) { return false; }
            finally
            {
                if (staging != null)
                    try { File.Delete(staging); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
            }
        }

        public bool TryLoad(int levelCount, Func<int, LevelRules> getRules, out int level, out GameSession game)
        {
            if (levelCount < 1) throw new ArgumentOutOfRangeException(nameof(levelCount));
            if (getRules == null) throw new ArgumentNullException(nameof(getRules));
            level = 0; game = null;
            try
            {
                // Read at most limit+1 bytes, even if a file grows while it is read.
                var buffer = new byte[MaximumBytes + 1];
                int count = 0;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    while (count < buffer.Length)
                    {
                        int read = stream.Read(buffer, count, buffer.Length - count);
                        if (read == 0) break;
                        count += read;
                    }
                }
                if (count > MaximumBytes) return false;
                var checkpoint = codec.Decode(Utf8.GetString(buffer, 0, count));
                if (checkpoint == null || checkpoint.level < 0 || checkpoint.level >= levelCount) return false;
                var restored = checkpoint.Restore(getRules(checkpoint.level));
                level = checkpoint.level; game = restored;
                return true;
            }
            catch (Exception error) when (Expected(error)) { return false; }
        }

        private static bool Expected(Exception error) => error is IOException ||
            error is UnauthorizedAccessException || error is NotSupportedException ||
            error is ArgumentException || error is FormatException;
    }
}
