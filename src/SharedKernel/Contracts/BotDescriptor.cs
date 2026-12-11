using System;

namespace WarlordRhapsody.Contracts
{
    /// <summary>
    /// The lobby's read model of a bot: what the host can pick and how it is shown. The bot's logic
    /// itself (see the bot interface of the session runtime) is not known to the lobby.
    /// </summary>
    public sealed record BotDescriptor
    {
        public BotId Id { get; }
        public string DisplayName { get; }

        public BotDescriptor(BotId id, string displayName)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? id.Value : displayName;
        }
    }
}
