public static class GameSystem
{
    /// <summary>
    /// Decides what an action would do to the current state. Pure: it reads <paramref name="state"/>
    /// but never mutates it. Accepted results carry the events to apply (see
    /// <see cref="GameEventApplier"/>); rejected results carry the reason.
    /// </summary>
    public static GameResult Decide(IReadOnlyGameState state, GameAction action)
    {
        if (!state.HasPlayer(action.PlayerId))
            return GameResult.Fail(new UnexpectedError("Unknown player"));

        if (state.CurrentPlayerId != action.PlayerId)
            return GameResult.Fail(new PlayerOutOfTurnError(action.PlayerId, state.CurrentPlayerId));
        
        // Enforce turn order
        if (action is UnitAction unitAction)
        {
            if (state.UnitQueue.Count == 0)
                return GameResult.Fail(new QueueIsEmptyError());

            int currentUnitId = state.CurrentUnitId;
            if (currentUnitId != unitAction.UnitId)
                return GameResult.Fail(new NotThisUnitsTurnError(unitAction.UnitId, currentUnitId));
        }

        return action.Execute(state);
    }
}
