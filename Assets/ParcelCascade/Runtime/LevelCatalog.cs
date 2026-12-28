using System;
using ParcelCascade.Core;
using UnityEngine;

namespace ParcelCascade.Unity
{
    [Serializable]
    public class DeliveryLevel
    {
        public string title = "Morning Route";
        [Range(3, 12)] public int width = 7;
        [Range(3, 12)] public int height = 8;
        [Range(1, 200)] public int moves = 22;
        public int seed = 42;
        public int[] targets = { 22, 22, 0, 0 };
        public LevelRules Rules() => new LevelRules(width, height, moves, seed, targets);
    }

    [CreateAssetMenu(menuName = "Parcel Cascade/Level Catalog")]
    public class LevelCatalog : ScriptableObject
    {
        public DeliveryLevel[] levels = {
            new DeliveryLevel(),
            new DeliveryLevel { title = "Harbor Express", moves = 24, seed = 137, targets = new[] { 22, 18, 22, 0 } },
            new DeliveryLevel { title = "Night Delivery", moves = 26, seed = 2026, targets = new[] { 24, 24, 24, 24 } }
        };
    }
}
