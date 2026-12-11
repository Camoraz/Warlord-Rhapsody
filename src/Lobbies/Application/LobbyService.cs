using System;
using System.Collections.Generic;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Domain;

namespace WarlordRhapsody.Lobbies.Application
{
    /// <summary>
    /// Application service: one method per use case. Each one loads the aggregate, calls it, and
    /// only if the aggregate accepted, saves it and publishes its events. Business rules stay in
    /// <see cref="Lobby"/>; this class has none.
    /// </summary>
    public sealed class LobbyService
    {
        private readonly ILobbyRepository lobbies;
        private readonly IReadOnlyDictionary<ModeId, ModeDescriptor> modes;
        private readonly ISavedMatchCatalog savedMatches;
        private readonly IIdSource ids;
        private readonly ILobbyEventPublisher publisher;
        private readonly IReadOnlyDictionary<BotId, BotDescriptor> bots;

        /// <param name="bots">The bots a host may add. Omitted or null: none, so no bot can be seated.</param>
        public LobbyService(
            ILobbyRepository lobbies,
            IReadOnlyDictionary<ModeId, ModeDescriptor> modes,
            ISavedMatchCatalog savedMatches,
            IIdSource ids,
            ILobbyEventPublisher publisher,
            IReadOnlyDictionary<BotId, BotDescriptor> bots = null)
        {
            this.lobbies = lobbies;
            this.modes = modes;
            this.savedMatches = savedMatches;
            this.ids = ids;
            this.publisher = publisher;
            this.bots = bots ?? new Dictionary<BotId, BotDescriptor>();
        }

        // ---------------------------------------------------------------- creation

        public Result<LobbyId> CreateLobby(AccountId host, string hostName, LobbySettings settings)
        {
            if (!modes.TryGetValue(settings.ModeId, out var mode))
                return Result<LobbyId>.Fail(new ModeNotFoundError(settings.ModeId));

            var created = Lobby.Create(ids.NewLobbyId(), host, hostName, settings, mode);
            if (!created.IsSuccess)
                return Result<LobbyId>.Fail(created.Error);

            Persist(created.Value);
            return Result<LobbyId>.Ok(created.Value.Id);
        }

        /// <summary>Opens a lobby that continues a saved match with its original players.</summary>
        public Result<LobbyId> CreateResumeLobby(AccountId host, string hostName, MatchId savedMatchId)
        {
            if (!savedMatches.TryGet(savedMatchId, out var saved))
                return Result<LobbyId>.Fail(new SavedMatchNotFoundError(savedMatchId));

            var created = Lobby.CreateForResume(ids.NewLobbyId(), host, hostName, saved);
            if (!created.IsSuccess)
                return Result<LobbyId>.Fail(created.Error);

            Persist(created.Value);
            return Result<LobbyId>.Ok(created.Value.Id);
        }

        // ---------------------------------------------------------------- use cases

        public Result Join(LobbyId id, AccountId who, string displayName) =>
            Mutate(id, lobby => lobby.Join(who, displayName));

        public Result Leave(LobbyId id, AccountId who) =>
            Mutate(id, lobby => lobby.Leave(who));

        public Result Kick(LobbyId id, AccountId by, AccountId target) =>
            Mutate(id, lobby => lobby.Kick(by, target));

        public Result SetReady(LobbyId id, AccountId who, bool ready) =>
            Mutate(id, lobby => lobby.SetReady(who, ready));

        public Result ChangeTeam(LobbyId id, AccountId who, int teamId) =>
            Mutate(id, lobby => WithMode(lobby, mode => lobby.ChangeTeam(who, teamId, mode)));

        // ---------------------------------------------------------------- bots (host only)

        /// <summary>Seats a bot of the given kind. Returns the bot's synthetic account, the handle for the calls below.</summary>
        public Result<AccountId> AddBot(LobbyId id, AccountId by, BotId botId)
        {
            if (!bots.TryGetValue(botId, out var bot))
                return Result<AccountId>.Fail(new BotNotFoundError(botId));

            var account = ids.NewBotAccount();
            var result = Mutate(id, lobby => lobby.AddBot(by, account, bot));
            return result.IsSuccess
                ? Result<AccountId>.Ok(account)
                : Result<AccountId>.Fail(result.Error);
        }

        public Result RemoveBot(LobbyId id, AccountId by, AccountId botAccount) =>
            Mutate(id, lobby => lobby.RemoveBot(by, botAccount));

        public Result ChangeBotTeam(LobbyId id, AccountId by, AccountId botAccount, int teamId) =>
            Mutate(id, lobby => WithMode(lobby, mode => lobby.ChangeBotTeam(by, botAccount, teamId, mode)));

        public Result ChangeSettings(LobbyId id, AccountId by, LobbySettings settings) =>
            Mutate(id, lobby =>
            {
                // Validate against the *new* mode, which may differ from the lobby's current one.
                if (!modes.TryGetValue(settings.ModeId, out var mode))
                    return Result.Fail(new ModeNotFoundError(settings.ModeId));
                return lobby.ChangeSettings(by, settings, mode);
            });

        /// <summary>
        /// Host presses Start. On success the lobby publishes LobbyStarted (or LobbyResumeRequested)
        /// and waits for <see cref="OnMatchCreated"/> / <see cref="OnMatchStartFailed"/>.
        /// </summary>
        public Result StartMatch(LobbyId id, AccountId by) =>
            Mutate(id, lobby => WithMode(lobby, mode => lobby.Start(by, mode, ids.NewMatchId(), ids.NewSeed())));

        // ---------------------------------------------------------------- callbacks from the Matches context

        public Result OnMatchCreated(LobbyId id, MatchId matchId) =>
            Mutate(id, lobby => lobby.MarkMatchCreated(matchId));

        public Result OnMatchStartFailed(LobbyId id) =>
            Mutate(id, lobby => lobby.MarkMatchStartFailed());

        public Result OnMatchEnded(LobbyId id, MatchId matchId) =>
            Mutate(id, lobby => lobby.MarkMatchEnded(matchId));

        // ---------------------------------------------------------------- plumbing

        private Result Mutate(LobbyId id, Func<Lobby, Result> operation)
        {
            if (!lobbies.TryGet(id, out var lobby))
                return Result.Fail(new LobbyNotFoundError(id));

            var result = operation(lobby);
            if (!result.IsSuccess)
                return result; // refused: nothing saved, nothing published

            Persist(lobby);
            return result;
        }

        private Result WithMode(Lobby lobby, Func<ModeDescriptor, Result> operation)
        {
            if (!modes.TryGetValue(lobby.Settings.ModeId, out var mode))
                return Result.Fail(new ModeNotFoundError(lobby.Settings.ModeId));
            return operation(mode);
        }

        private void Persist(Lobby lobby)
        {
            lobbies.Save(lobby);
            publisher.Publish(lobby.DequeueEvents());
        }
    }
}
