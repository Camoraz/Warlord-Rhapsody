using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Systems
{
    /// <summary>
    /// Validates universal preconditions before an action executes (turn order, unit existence,
    /// and action-level restrictions like crowd control). Pure: only reads <see cref="IReadOnlyGameState"/>.
    /// </summary>
    public static class ActionValidator
    {
        /// <summary>
        /// Returns <c>null</c> if the action passes all universal checks; otherwise returns
        /// <see cref="GameError"/> explaining why it is rejected.
        /// </summary>
        public static GameError Validate(IReadOnlyGameState state, GameAction action)
        {
            if (action == null)
                return new UnexpectedError("Action is null");

            // Match and Player checks
            if (!state.HasPlayer(action.PlayerId))
                return new UnexpectedError("Unknown player");

            if (state.CurrentPlayerId != action.PlayerId)
                return new PlayerOutOfTurnError(action.PlayerId, state.CurrentPlayerId);

            // Unit-specific checks (shared by MoveUnitAction, CastAbilityAction, etc.)
            if (action is UnitAction unitAction)
                return ValidateUnitAction(state, unitAction);

            return null;
        }

        private static GameError ValidateUnitAction(IReadOnlyGameState state, UnitAction action)
        {
            if (state.UnitQueue.Count == 0)
                return new QueueIsEmptyError();

            int currentUnitId = state.CurrentUnitId;
            if (currentUnitId != action.UnitId)
                return new NotThisUnitsTurnError(action.UnitId, currentUnitId);

            if (!state.TryGetEntity<IReadOnlyUnitState>(action.UnitId, out var unit))
                return new UnexpectedError($"Unit {action.UnitId} does not exist");

            // Future place for cross-cutting restrictions (Stun, Root, Silence, AP):
            // if (unit.IsStunned) return new UnitStunnedError(unit.Id);
            // if (action is MoveUnitAction && unit.IsRooted) return new UnitRootedError(unit.Id);
            // if (action is CastAbilityAction && unit.IsSilenced) return new UnitSilencedError(unit.Id);

            return null;
        }
    }
}
