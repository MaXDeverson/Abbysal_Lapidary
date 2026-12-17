namespace Game.GameResources
{
    /// <summary>What happened to a resource: raised by <see cref="GameResource.Changed"/> and
    /// <see cref="IGameResources.Changed"/> only when the amount really moved.</summary>
    public readonly struct GameResourceChange
    {
        public GameResourceChange(GameResource resource, double oldAmount, double newAmount)
        {
            Resource = resource;
            OldAmount = oldAmount;
            NewAmount = newAmount;
        }

        public GameResource Resource { get; }

        public GameResourceId Id => Resource.Id;

        public double OldAmount { get; }

        public double NewAmount { get; }

        /// <summary>Positive when the resource was added, negative when it was spent.</summary>
        public double Delta => NewAmount - OldAmount;
    }
}
