using System;
using System.IO;
using ParcelCascade.Core;
using UnityEngine;

namespace ParcelCascade.Unity
{
    public static class SessionSave
    {
        private sealed class UnityCheckpointCodec : ICheckpointCodec
        {
            public string Encode(ReplayCheckpoint checkpoint) => JsonUtility.ToJson(checkpoint);
            public ReplayCheckpoint Decode(string text)
            {
                try { return JsonUtility.FromJson<ReplayCheckpoint>(text); }
                catch (ArgumentException error) { throw new FormatException("Invalid save JSON.", error); }
            }
        }

        private static CheckpointStore Store => new CheckpointStore(
            Path.Combine(Application.persistentDataPath, "parcel-session.json"), new UnityCheckpointCodec());

        public static bool Write(int level, GameSession game) => Store.TrySave(level, game);
        public static bool TryRead(LevelCatalog catalog, out int level, out GameSession game) =>
            Store.TryLoad(catalog.levels.Length, index => catalog.levels[index].Rules(), out level, out game);
    }
}
