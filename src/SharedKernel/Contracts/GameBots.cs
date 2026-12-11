using System.Collections.Generic;
using System.Linq;

namespace WarlordRhapsody.Contracts
{
    /// <summary>
    /// The bots the lobby can offer. Like <see cref="GameModes"/>, consumers receive
    /// <see cref="All"/> (or any dictionary, e.g. in tests) rather than reading this class directly.
    /// </summary>
    public static class GameBots
    {
        // Placeholder: ends its turn immediately.
        public static readonly BotDescriptor SkipTurn = new BotDescriptor(new BotId("skip-turn"), "Skip-turn bot");

        public static readonly IReadOnlyDictionary<BotId, BotDescriptor> All =
            new[] { SkipTurn }.ToDictionary(b => b.Id);
    }
}
