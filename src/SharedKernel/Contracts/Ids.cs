using System;

namespace WarlordRhapsody.Contracts
{
    // Strongly typed identifiers shared by the Lobby and Matches contexts.

    /// <summary>Identity of a player across contexts (platform account). Not the in-match int player id.</summary>
    public sealed record AccountId
    {
        public string Value { get; }

        public AccountId(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Account id cannot be empty.", nameof(value));
            Value = value;
        }

        public override string ToString() => Value;
    }

    public sealed record LobbyId
    {
        public Guid Value { get; }

        public LobbyId(Guid value)
        {
            if (value == Guid.Empty)
                throw new ArgumentException("Lobby id cannot be empty.", nameof(value));
            Value = value;
        }

        public static LobbyId New() => new LobbyId(Guid.NewGuid());
        public override string ToString() => Value.ToString();
    }

    public sealed record MatchId
    {
        public Guid Value { get; }

        public MatchId(Guid value)
        {
            if (value == Guid.Empty)
                throw new ArgumentException("Match id cannot be empty.", nameof(value));
            Value = value;
        }

        public static MatchId New() => new MatchId(Guid.NewGuid());
        public override string ToString() => Value.ToString();
    }

    /// <summary>Identifies a game mode (ruleset + victory conditions) in the mode catalog.</summary>
    public sealed record ModeId
    {
        public string Value { get; }

        public ModeId(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Mode id cannot be empty.", nameof(value));
            Value = value;
        }

        public override string ToString() => Value;
    }

    public sealed record MapId
    {
        public string Value { get; }

        public MapId(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Map id cannot be empty.", nameof(value));
            Value = value;
        }

        public override string ToString() => Value;
    }

    /// <summary>
    /// Identifies a kind of bot (its "brain") in the bot catalog. It says what plays, not where: the
    /// seat a bot occupies is identified by its own synthetic <see cref="AccountId"/>.
    /// </summary>
    public sealed record BotId
    {
        public string Value { get; }

        public BotId(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Bot id cannot be empty.", nameof(value));
            Value = value;
        }

        public override string ToString() => Value;
    }
}
