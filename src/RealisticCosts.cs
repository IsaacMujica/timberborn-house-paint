using System;
using System.Collections.Generic;
using System.Globalization;
using Timberborn.BlueprintSystem;

namespace HousePaint
{
    /// <summary>
    /// Realistic mode: an object that shows a painted colour also needs paint of that colour to be built.
    /// The game asks for changes once for each blueprint of a loaded game, so the switch counts from the next load.
    /// </summary>
    internal sealed class RealisticCosts : IBlueprintModifierProvider
    {
        private readonly bool _wanted = PaintSettings.On && PaintSettings.Realistic;

        public string ModifierName => "House Paint, realistic mode";

        public IEnumerable<string> GetModifiers(string blueprintPath)
        {
            if (!_wanted || !RealisticTable.Costs.TryGetValue(NameOf(blueprintPath), out var cost)) yield break;
            Log.Write("realistic mode: " + NameOf(blueprintPath) + " needs " + cost.Barrels + " " + cost.Paint);
            yield return string.Format(CultureInfo.InvariantCulture,
                "{{\"BuildingSpec\":{{\"BuildingCost#append\":[{{\"Id\":\"{0}\",\"Amount\":{1}}}]}}}}", cost.Paint, cost.Barrels);
        }

        /// <summary>"buildings/fun/carousel/carousel.folktails.blueprint" gives "carousel.folktails".</summary>
        private static string NameOf(string path)
        {
            var name = path.Substring(path.LastIndexOfAny(new[] { '/', '\\' }) + 1).ToLowerInvariant();
            var end = name.IndexOf(".blueprint", StringComparison.Ordinal);
            return end < 0 ? name : name.Substring(0, end);
        }
    }
}
