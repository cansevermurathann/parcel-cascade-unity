using System;
using System.IO;
using ParcelCascade.Core;
using UnityEngine;

namespace ParcelCascade.Unity
{
    // Save only accepted commands; restore revalidates them against current rules.
    public static class SessionSave
    {
        [Serializable] private class SaveData
        {
            public int version = 1;
            public int level;
            public int width, height, moves, seed;
            public int[] targets;
            public int[] taps;
        }
        private static string PathName => Path.Combine(Application.persistentDataPath, "parcel-session.json");
        public static bool Write(int level, GameSession game)
        {
            string temp = PathName + ".tmp";
            try
            {
                var rules = game.Rules;
                int[] targets = new int[rules.ColorCount];
                for (int c = 0; c < targets.Length; c++) targets[c] = rules.Target(c);
                var data = new SaveData { level = level, width = rules.Width, height = rules.Height,
                    moves = rules.MoveLimit, seed = rules.Seed, targets = targets, taps = game.CopyHistory() };
                File.WriteAllText(temp, JsonUtility.ToJson(data));
                if (File.Exists(PathName)) File.Replace(temp, PathName, null);
                else File.Move(temp, PathName);
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is NotSupportedException)
            { return false; }
            finally { try { if (File.Exists(temp)) File.Delete(temp); } catch (IOException) { } }
        }

        public static bool TryRead(LevelCatalog catalog, out int level, out GameSession game)
        {
            level = 0; game = null;
            try
            {
                var file = new FileInfo(PathName);
                if (!file.Exists || file.Length > 65536) return false;
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(PathName));
                if (data == null || data.version != 1 || data.level < 0 || data.level >= catalog.levels.Length) return false;
                var rules = catalog.levels[data.level].Rules();
                if (data.width != rules.Width || data.height != rules.Height || data.moves != rules.MoveLimit ||
                    data.seed != rules.Seed || data.targets == null || data.targets.Length != rules.ColorCount) return false;
                for (int c = 0; c < data.targets.Length; c++) if (data.targets[c] != rules.Target(c)) return false;
                game = GameSession.Replay(rules, data.taps);
                level = data.level;
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            { return false; }
        }
    }
}
