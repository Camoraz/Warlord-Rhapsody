
/// <summary>
/// Receives the outcome of submitted actions: the beats that happened, or the reason an action
/// was rejected. A rejection changes nothing, so it is deliberately not a <see cref="GameEvent"/>.
/// </summary>
using System.Collections.Generic;

namespace WarlordRhapsody.Gameplay.Systems
{
    public interface IGameEventSink
    {
        /// <summary>
        /// The beats of an accepted action, in the order they resolve. Events inside a beat are
        /// simultaneous; the next beat starts only after the previous one has played out.
        /// </summary>
        void OnBeats(IReadOnlyList<EventBeat> beats);

        void OnActionRejected(GameError error);
    }
}
