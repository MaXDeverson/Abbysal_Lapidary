using System;
using System.Collections.Generic;

namespace Game.GameResources
{
    /// <summary>
    /// The player's resources: counting, adding, spending. Injected — <c>[Inject] private IGameResources _resources;</c>
    /// — and saved by itself. Ids come from <c>GameResourceIds</c>, the constants the config generates.
    /// <para>
    /// An unknown id throws <see cref="KeyNotFoundException"/>: a typo in an id is a bug, not something to skip quietly.
    /// </para>
    /// </summary>
    public interface IGameResources
    {
        /// <summary>Raised after any resource's amount really moved.</summary>
        event Action<GameResourceChange> Changed;

        /// <summary>Every resource of the config, in its order.</summary>
        IReadOnlyList<GameResource> All { get; }

        /// <summary>The resource itself: to read it every frame or to listen to its <see cref="GameResource.Changed"/>.</summary>
        GameResource Get(GameResourceId id);

        bool TryGet(GameResourceId id, out GameResource resource);

        double GetAmount(GameResourceId id);

        int GetInt(GameResourceId id);

        float GetFloat(GameResourceId id);

        bool Has(GameResourceId id, double amount);

        /// <returns>How much was really added: less than asked when the resource hit its max.</returns>
        double Add(GameResourceId id, double amount);

        /// <summary>Takes the amount if there is enough of it; otherwise takes nothing.</summary>
        bool TrySpend(GameResourceId id, double amount);

        void Set(GameResourceId id, double amount);

        /// <summary>Whether every part of a price is there. The same resource may appear in it more than once.</summary>
        bool Has(IEnumerable<GameResourceAmount> cost);

        /// <summary>Adds every part of a reward.</summary>
        void Add(IEnumerable<GameResourceAmount> reward);

        /// <summary>Pays the whole price or nothing of it: never one resource without the others.</summary>
        bool TrySpend(IEnumerable<GameResourceAmount> cost);

        /// <summary>Writes the amounts now. Changes are saved by themselves; call this before a moment that must not
        /// lose them (a purchase for real money).</summary>
        void Save();

        /// <summary>Gives every resource its starting amount back and saves.</summary>
        void ResetAll();
    }
}
