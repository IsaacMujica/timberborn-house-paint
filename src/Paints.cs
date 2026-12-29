using System;
using System.Linq;
using UnityEngine;

namespace HousePaint
{
    public sealed class Paint
    {
        public readonly string Id;
        public readonly Color32 Color;

        /// <summary>The barrel that beavers make, carry and use up.</summary>
        public string GoodId => "Paint" + Id;

        /// <summary>The key of the colour's name in the player's language.</summary>
        public string NameKey => "HousePaint.Color." + Id;

        /// <summary>Null when every faction can make it.</summary>
        private readonly string _faction;

        private Paint(string id, string faction, byte r, byte g, byte b)
        {
            Id = id;
            _faction = faction;
            Color = new Color32(r, g, b, 255);
        }

        public static readonly Paint[] All =
        {
            new Paint("RustRed", null, 158, 58, 42), new Paint("EarthOchre", null, 190, 140, 70), new Paint("ChestnutBrown", "Folktails", 112, 68, 44),
            new Paint("DandelionYellow", "Folktails", 226, 186, 66), new Paint("CarrotOrange", "Folktails", 214, 120, 44), new Paint("BerryBlue", "Folktails", 72, 104, 158),
            new Paint("CoffeeBrown", "IronTeeth", 92, 62, 46), new Paint("CornYellow", "IronTeeth", 222, 192, 92), new Paint("EggplantPurple", "IronTeeth", 104, 62, 116),
            new Paint("AlgaeGreen", "IronTeeth", 78, 122, 76)
        };

        /// <summary>Null for no paint, and for a colour this version doesn't know.</summary>
        public static Paint Find(string id) => All.FirstOrDefault(paint => paint.Id == id);

        /// <summary>A random colour that the faction of this house can make.</summary>
        public static Paint Any(string house)
        {
            var known = All.Where(paint => paint._faction == null || house.EndsWith("." + paint._faction, StringComparison.Ordinal)).ToArray();
            return known[UnityEngine.Random.Range(0, known.Length)];
        }
    }

    internal static class Log
    {
        public const string Mark = "[HousePaint] ";

        /// <summary>Only in a test build.</summary>
        [System.Diagnostics.Conditional("TEST_BUTTONS")]
        public static void Write(string text) => UnityEngine.Debug.Log(Mark + text);

        /// <summary>Something looks different from what it should. Never stops the game.</summary>
        public static void Problem(string text) => UnityEngine.Debug.LogWarning(Mark + text);
    }
}
