using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Systems
{
    /// <summary>
    /// A rule that decides whether the match is over. Pure: it only reads the state. A game mode
    /// will eventually choose which condition its matches use.
    /// </summary>
    public interface IVictoryCondition
    {
        /// <summary>
        /// Fast filter: returns true if anything in this beat could satisfy or change the
        /// victory state (e.g., UnitDiedEvent, TurnEndedEvent, FlagCapturedEvent).
        /// </summary>
        bool ShouldEvaluate(EventBeat beat);

        /// <summary>
        /// Evaluates the authoritative state, which already contains the whole beat. Returns true
        /// and outputs a MatchEndedEvent when the match has reached a terminal outcome. Because
        /// it only ever sees complete beats, the outcome never depends on the order of
        /// simultaneous events (an AoE that kills both sides is a draw, whoever dies "first").
        /// </summary>
        bool TryEvaluate(IReadOnlyGameState state, out MatchEndedEvent ended);
    }

    /// <summary>
    /// The match ends when units of at most one team are left. That team wins; if nobody is left
    /// (everyone died to the same action) it is a draw. Units without a team do not count.
    /// </summary>
    public sealed class LastTeamStanding : IVictoryCondition
    {
        public bool ShouldEvaluate(EventBeat beat)
        {
            foreach (var e in beat.Events)
                if (e is UnitDiedEvent)
                    return true;
            return false;
        }

        public bool TryEvaluate(IReadOnlyGameState state, out MatchEndedEvent ended)
        {
            int survivingTeam = GameState.NeutralTeam;
            int teamCount = 0;
            var seen = new System.Collections.Generic.HashSet<int>();

            foreach (var entity in state.Entities)
            {
                if (entity is not IReadOnlyUnitState unit)
                    continue;

                int team = state.GetTeam(unit.OwnerId);
                if (team == GameState.NeutralTeam || !seen.Add(team))
                    continue;

                survivingTeam = team;
                teamCount++;

                if (teamCount > 1)
                {
                    ended = null;
                    return false;
                }
            }

            ended = new MatchEndedEvent(teamCount == 1 ? survivingTeam : GameState.NeutralTeam);
            return true;
        }
    }

    /// <summary>
    /// The match never ends by itself. For sandbox and test setups that need to run alone, where
    /// killing the other side must not finish the match. It is a victory condition like any other,
    /// so such a setup still goes through the same <c>MatchSession</c> as a real match.
    /// </summary>
    public sealed class NoVictory : IVictoryCondition
    {
        public bool ShouldEvaluate(EventBeat beat) => false;

        public bool TryEvaluate(IReadOnlyGameState state, out MatchEndedEvent ended)
        {
            ended = null;
            return false;
        }
    }
}
