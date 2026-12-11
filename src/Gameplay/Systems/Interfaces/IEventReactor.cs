using System.Collections.Generic;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Systems
{
    public interface IEventReactor
    {
        /// <summary>
        /// Inspects the event that was just applied to workingState,
        /// and returns 0..N follow-up events to enqueue in the SAME beat.
        /// </summary>
        IReadOnlyList<GameEvent> React(IReadOnlyGameState workingState, GameEvent appliedEvent);
    }
}
