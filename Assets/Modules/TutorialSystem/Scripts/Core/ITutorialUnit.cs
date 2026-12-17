using System;

namespace Game.TutorialSystem
{
    /// <summary>
    /// Shared contract for anything the tutorial system can play/stop and observe completion of.
    /// <see cref="TutorialAction"/> and <see cref="TutorialTask"/> implement it via <see cref="TutorialUnitBase"/>
    /// so the completion/state bookkeeping is written exactly once.
    /// </summary>
    public interface ITutorialUnit
    {
        /// <summary>Raised each time the unit's completion condition is (re)met. May be raised again after a
        /// <see cref="OnReverted"/> for a revertible unit whose condition is toggled back on.</summary>
        event Action OnCompleted;

        /// <summary>Raised when a previously completed unit is walked back to <see cref="TutorialUnitState.Active"/>
        /// because the condition that completed it was undone (e.g. a cube lifted back off a button).</summary>
        event Action OnReverted;

        /// <summary>Raised whenever the unit's internal progress changes (e.g. a counter ticks up) without yet completing, so listeners can refresh a progress label in real time.</summary>
        event Action OnProgressChanged;

        /// <summary>Current lifecycle state of the unit.</summary>
        TutorialUnitState State { get; }

        /// <summary>Starts the unit's behaviour using the facades exposed by <paramref name="context"/>.</summary>
        void Play(ITutorialContext context);

        /// <summary>Stops the unit and undoes any visual/subscription side effects. Must be safe to call even if not playing.</summary>
        void Stop(ITutorialContext ctx);
    }
}
