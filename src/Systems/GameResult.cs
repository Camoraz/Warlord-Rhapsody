#nullable enable

using System.Collections.Generic;

/// <summary>
/// Outcome of deciding a <see cref="GameAction"/>: either it was accepted and produced events,
/// or it was rejected with an error.
/// </summary>
public abstract record GameResult
{
    private GameResult() { }

    public static GameResult Ok(IEnumerable<GameEvent> events) =>
        new Accepted(ReadOnlyCopy.List(events));

    public static GameResult Ok(params GameEvent[] events) =>
        new Accepted(ReadOnlyCopy.List(events));

    public static GameResult Fail(GameError error) =>
        new Rejected(error);

    public sealed record Accepted : GameResult
    {
        public IReadOnlyList<GameEvent> Events { get; }

        internal Accepted(IReadOnlyList<GameEvent> events) => Events = events;
    }

    public sealed record Rejected : GameResult
    {
        public GameError Error { get; }

        internal Rejected(GameError error) => Error = error;
    }
}
