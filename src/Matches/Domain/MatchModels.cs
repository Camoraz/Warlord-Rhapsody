using System;
using WarlordRhapsody.Gameplay.Systems;

namespace WarlordRhapsody.Matches.Domain
{
    public enum MatchStatus
    {
        /// <summary>Built from a configuration, not yet accepting actions.</summary>
        Created,
        InProgress,
        /// <summary>Stopped (e.g. saved and exited). Can be started again.</summary>
        Paused,
        Finished,
        Abandoned
    }

    /// <summary>
    /// A record of an accepted action. Registers which game events it caused
    /// (from <see cref="FirstEventSeq"/>, the next <see cref="EventCount"/> events).
    /// Actor is recorded through <see cref="Action"/>.
    /// </summary>
    public sealed record RecordedAction(
        int Seq,
        GameAction Action,
        int Turn,
        DateTime AtUtc,
        int FirstEventSeq,
        int EventCount);

    /// <summary>
    /// One entry of the match's event log: a gameplay event plus who caused it and when. The log
    /// is append-only and ordered by <see cref="Seq"/> (1-based, gap-free), which makes it usable
    /// for replays, reconnecting clients ("events since N") and, later, save files.
    ///
    /// <see cref="BeatSeq"/> numbers the <see cref="EventBeat"/> the event belongs to (1-based,
    /// gap-free over the whole log). Events with the same BeatSeq happened at the same instant, so
    /// a replay can rebuild the exact beats by grouping on it.
    /// </summary>
    public sealed record RecordedEvent(
        int Seq,
        int BeatSeq,
        int Turn,
        GameEvent Event,
        DateTime OccurredAtUtc);

    /// <summary>
    /// Rejection reported through the normal <see cref="GameResult.Rejected"/> path when an action
    /// arrives while the match is not running (before start, paused, or already over).
    /// </summary>
    public sealed record MatchNotInProgressError(MatchStatus Status) : GameError;
}
