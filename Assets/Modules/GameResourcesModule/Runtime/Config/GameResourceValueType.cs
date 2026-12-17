namespace Game.GameResources
{
    /// <summary>What kind of number a resource is counted in.</summary>
    public enum GameResourceValueType
    {
        /// <summary>Whole units: coins, apples. Every amount is rounded to the nearest whole number.</summary>
        Int,

        /// <summary>Fractions allowed: litres of water, kilograms of peel.</summary>
        Float
    }
}
