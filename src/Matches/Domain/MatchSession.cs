using System;
using System.Collections.Generic;
using System.Linq;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

namespace WarlordRhapsody.Matches.Domain
{
    /// <summary>
    /// Aggregate root of the Matches context: one match from creation to its end. It owns the
    /// authoritative <see cref="GameState"/>, the participants (account <=> in-match player id),
    /// the lifecycle status and the append-only event log.
    ///
    /// <see cref="Handle"/> is the single entry point for gameplay: it runs the existing pure
    /// <c>GameSystem.Decide</c>, applies accepted events with <c>GameEventApplier.Apply</c>, and
    /// records them. Network, listeners and persistence live outside, in the application layer.
    ///
    /// An accepted action resolves as a timeline of <see cref="EventBeat"/>s. After each beat has been
    /// applied completely, the victory condition is evaluated against the resulting state, never
    /// in the middle of a beat, so simultaneous events cannot be ordered against each other. If
    /// the match is decided, a <see cref="MatchEndedEvent"/> is applied, recorded and returned as
    /// a beat of its own after the beat that decided it, the remaining beats of the action are
    /// dropped, and the status becomes <see cref="MatchStatus.Finished"/>.
    ///
    /// Every match goes through this class. What differs between a real match and a sandbox is
    /// only the <see cref="IVictoryCondition"/> it is given (see <see cref="NoVictory"/>).
    /// </summary>
    public sealed class MatchSession
    {
        private readonly GameState state;
        private readonly List<RecordedAction> actionLog = new();
        private readonly List<RecordedEvent> eventLog = new();
        private readonly Dictionary<int, AccountId> accountByPlayer = new();
        private readonly Dictionary<AccountId, int> playerByAccount = new();
        private readonly Func<DateTime> clock;
        private readonly IVictoryCondition victory;
        private int beatCount;

        public MatchId Id => Config.MatchId;
        public MatchConfiguration Config { get; }
        public MatchStatus Status { get; private set; }

        /// <summary>Number of recorded events; also the Seq of the last one.</summary>
        public int Version => eventLog.Count;

        public IReadOnlyList<RecordedAction> ActionLog => actionLog;
        public IReadOnlyList<RecordedEvent> EventLog => eventLog;

        /// <summary>Read-only view of the authoritative state.</summary>
        public IReadOnlyGameState State => state;

        public MatchSession(
            MatchConfiguration config,
            GameState initialState,
            Func<DateTime> clock = null,
            IVictoryCondition victory = null)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (initialState == null) throw new ArgumentNullException(nameof(initialState));

            foreach (var seat in config.Seats)
            {
                if (!initialState.HasPlayer(seat.PlayerId))
                    throw new ArgumentException(
                        $"Initial state has no player {seat.PlayerId} for account {seat.Account}.", nameof(initialState));

                accountByPlayer[seat.PlayerId] = seat.Account;
                playerByAccount[seat.Account] = seat.PlayerId;
            }

            Config = config;
            state = initialState;
            this.clock = clock ?? (() => DateTime.UtcNow);
            this.victory = victory ?? new LastTeamStanding();
            Status = MatchStatus.Created;
        }

        // ---------------------------------------------------------------- lifecycle

        public void Start()
        {
            if (Status != MatchStatus.Created && Status != MatchStatus.Paused)
                throw new InvalidOperationException($"Cannot start a match that is {Status}.");
            Status = MatchStatus.InProgress;
        }

        public void Pause()
        {
            if (Status != MatchStatus.InProgress)
                throw new InvalidOperationException($"Cannot pause a match that is {Status}.");
            Status = MatchStatus.Paused;
        }

        public void Abandon()
        {
            if (Status == MatchStatus.Finished || Status == MatchStatus.Abandoned)
                throw new InvalidOperationException($"Cannot abandon a match that is {Status}.");
            Status = MatchStatus.Abandoned;
        }

        // ---------------------------------------------------------------- gameplay

        /// <summary>
        /// Applies and records setup actions (such as starting unit spawns) while the match
        /// is still in Created status, without triggering victory evaluation.
        /// </summary>
        public GameResult HandleSetup(GameAction action)
        {
            if (Status != MatchStatus.Created)
                return GameResult.Fail(new UnexpectedError($"Setup actions are only allowed before match start (Status: {Status})."));

            var result = GameSystem.Decide(state, action);
            if (result is not GameResult.Accepted accepted)
                return result;

            int turn = state.CurrentTurn;
            int actionSeq = actionLog.Count + 1;
            int firstEventSeq = eventLog.Count + 1;
            var now = clock();

            foreach (var beat in accepted.Beats)
                ApplyAndRecord(beat, turn);

            actionLog.Add(new RecordedAction(actionSeq, action, turn, now, firstEventSeq, eventLog.Count - firstEventSeq + 1));
            return result;
        }

        /// <summary>
        /// Decides the action against the current state. If accepted, applies and records its
        /// beats one by one, evaluating victory after each; if rejected, nothing changes. The
        /// caller dispatches the beats of an accepted result to listeners.
        /// </summary>
        public GameResult Handle(GameAction action)
        {
            if (Status != MatchStatus.InProgress)
                return GameResult.Fail(new MatchNotInProgressError(Status));

            var result = GameSystem.Decide(state, action);
            if (result is not GameResult.Accepted accepted)
                return result;

            int actionSeq = actionLog.Count + 1;
            int firstEventSeq = eventLog.Count + 1;
            var now = clock();

            // The turn the action was taken in: a TurnEndedEvent inside it moves state.CurrentTurn on.
            int turn = state.CurrentTurn;

            var appliedBeats = new List<EventBeat>(accepted.Beats.Count + 1);
            bool decided = false;

            foreach (var beat in accepted.Beats)
            {
                ApplyAndRecord(beat, turn);
                appliedBeats.Add(beat);

                // The whole beat is in the state now, so the verdict cannot depend on the order of
                // the events inside it.
                if (victory.ShouldEvaluate(beat) && victory.TryEvaluate(state, out var ended))
                {
                    var endBeat = EventBeat.Of(ended);
                    ApplyAndRecord(endBeat, turn);
                    appliedBeats.Add(endBeat);
                    Status = MatchStatus.Finished;
                    decided = true;
                    break; // The match is decided: later beats of this action never happen.
                }
            }

            actionLog.Add(new RecordedAction(actionSeq, action, turn, now, firstEventSeq, eventLog.Count - firstEventSeq + 1));

            // When the match ended, the result also carries the end beat and misses the dropped ones.
            return decided ? GameResult.OkBeats(appliedBeats) : result;
        }

        private void ApplyAndRecord(EventBeat beat, int turn)
        {
            int beatSeq = ++beatCount;

            GameEventApplier.Apply(state, beat);

            foreach (var e in beat.Events)
                eventLog.Add(new RecordedEvent(eventLog.Count + 1, beatSeq, turn, e, clock()));
        }

        /// <summary>Events with Seq greater than <paramref name="seq"/>, for reconnecting clients and replays.</summary>
        public IReadOnlyList<RecordedEvent> EventsSince(int seq) =>
            eventLog.Where(r => r.Seq > seq).ToList();

        // ---------------------------------------------------------------- participants

        public bool TryGetAccount(int playerId, out AccountId account) =>
            accountByPlayer.TryGetValue(playerId, out account);

        public bool TryGetPlayerId(AccountId account, out int playerId) =>
            playerByAccount.TryGetValue(account, out playerId);
    }
}
