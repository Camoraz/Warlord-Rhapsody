using System.Collections.Generic;

/// <summary>
/// Receives the outcome of submitted actions: the events that happened, or the reason an action
/// was rejected. A rejection changes nothing, so it is deliberately not a <see cref="GameEvent"/>.
/// </summary>
public interface IGameEventSink
{
    void OnEvents(IReadOnlyList<GameEvent> events);

    void OnActionRejected(GameError error);
}
