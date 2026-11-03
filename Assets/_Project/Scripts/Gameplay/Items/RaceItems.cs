namespace Noddsay.Gameplay
{
    /// <summary>The collectible item order shared by random selection and the roulette.</summary>
    public static class RaceItems
    {
        public const int MaximumHeld = 3;
        private static readonly RaceItemType[] Collectible =
            { RaceItemType.Wings, RaceItemType.Siren, RaceItemType.LightningArrow };

        public static int Count => Collectible.Length;
        public static RaceItemType At(int index) => Collectible[(index % Count + Count) % Count];

        public static RaceItemType Offset(RaceItemType item, int offset)
        {
            for (int i = 0; i < Count; i++)
                if (Collectible[i] == item) return At(i + offset);
            return RaceItemType.None;
        }
    }
}
