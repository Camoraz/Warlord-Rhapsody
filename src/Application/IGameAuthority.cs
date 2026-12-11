using WarlordRhapsody.Gameplay.Systems;

namespace WarlordRhapsody.Application
{
    public interface IGameAuthority
    {
        /// <summary>
        /// Submits an action. The outcome is reported to the submitting player's listener:
        /// <see cref="IGameEventSink.OnBeats"/> if it was accepted, or
        /// <see cref="IGameEventSink.OnActionRejected"/> if it was not.
        /// </summary>
        void SubmitAction(GameAction action);

        void RegisterListener(int playerId, IGameEventSink listener);
    }
}
