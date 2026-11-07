namespace Noddsay.Gameplay
{
    /// <summary>The collectible item order shared by random selection and the roulette.</summary>
    public static class RaceItems
    {
        public const int MaximumHeld = 3;
        private static readonly RaceItemType[] Collectible =
            { RaceItemType.Wings, RaceItemType.Siren, RaceItemType.LightningArrow };

        /// <summary>Mystery box odds in percent, by <see cref="Collectible"/> order: siren &lt; wings &lt; lightning arrow.</summary>
        private static readonly int[] DropWeights = { 35, 20, 45 };

        public static int Count => Collectible.Length;

        /// <summary>One mystery box draw, weighted by <see cref="DropWeights"/>.</summary>
        public static RaceItemType RollRandom()
        {
            int total = 0;
            foreach (int weight in DropWeights) total += weight;
            int roll = UnityEngine.Random.Range(0, total);
            for (int i = 0; i < Count; i++)
            {
                roll -= DropWeights[i];
                if (roll < 0) return Collectible[i];
            }
            return Collectible[Count - 1];
        }
        public static RaceItemType At(int index) => Collectible[(index % Count + Count) % Count];

        public static RaceItemType Offset(RaceItemType item, int offset)
        {
            for (int i = 0; i < Count; i++)
                if (Collectible[i] == item) return At(i + offset);
            return RaceItemType.None;
        }
    }
}
