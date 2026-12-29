namespace HousePaint
{
    /// <summary>The Mod Settings page writes these. Without Mod Settings the defaults stay.</summary>
    public static class PaintSettings
    {
        /// <summary>Off: houses look as the game made them and painters rest. All choices and colours stay in the save.</summary>
        public static bool On { get; set; } = true;

        /// <summary>The resident who has lived longest in a house chooses its paint, unless the player did.</summary>
        public static bool ResidentsChoose { get; set; } = true;

        /// <summary>Painting leaves paint on hands and tails.</summary>
        public static bool BodyPaint { get; set; } = true;

        /// <summary>A painted home gives its residents wellbeing.</summary>
        public static bool PaintedHomeBonus { get; set; } = true;

        /// <summary>Painted objects need paint to be built. Read when a game loads.</summary>
        public static bool Realistic { get; set; }
    }
}
