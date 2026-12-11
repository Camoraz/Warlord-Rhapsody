using System;
using System.Collections.Generic;
using System.Linq;
using WarlordRhapsody.Contracts;

namespace WarlordRhapsody.Lobbies.Domain
{
    /// <summary>
    /// Aggregate root of the lobby context: who is seated, on which team, with which settings, and
    /// whether the match may start. All invariants live here; application services only load,
    /// call a method, save, and publish <see cref="DequeueEvents"/>.
    ///
    /// Every operation returns a <see cref="Result"/>. A refused operation changes nothing and
    /// raises no events.
    ///
    /// Seats are taken by humans, or by bots that only the host can add and remove. A bot has its
    /// own synthetic account, is always ready, and can never be host: the lobby closes when the last
    /// human leaves.
    ///
    /// A lobby is either "new" (the host picks mode and map and players choose seats) or a
    /// "resume" lobby created from a saved match: settings and teams are locked, and each slot is
    /// reserved for one of the original accounts.
    /// </summary>
    public sealed class Lobby
    {
        private readonly List<LobbySlot> slots = new();
        private readonly List<ILobbyEvent> pendingEvents = new();

        public LobbyId Id { get; }
        public AccountId Host { get; private set; }
        public LobbyStatus Status { get; private set; }
        public LobbySettings Settings { get; private set; }

        /// <summary>Non-null when this lobby continues a saved match.</summary>
        public SavedMatchInfo Resume { get; }

        /// <summary>The match started from this lobby, once the Matches context confirmed it.</summary>
        public MatchId ActiveMatch { get; private set; }

        public IReadOnlyList<LobbySlot> Slots => slots;
        public bool IsResume => Resume != null;

        private Lobby(LobbyId id, AccountId host, LobbySettings settings, SavedMatchInfo resume)
        {
            Id = id;
            Host = host;
            Settings = settings;
            Resume = resume;
            Status = LobbyStatus.Open;
        }

        // ---------------------------------------------------------------- creation

        public static Result<Lobby> Create(
            LobbyId id, AccountId host, string hostName, LobbySettings settings, ModeDescriptor mode)
        {
            var check = ValidateSettings(settings, mode);
            if (!check.IsSuccess)
                return Result<Lobby>.Fail(check.Error);

            var lobby = new Lobby(id, host, settings, null);
            for (int i = 0; i < settings.MaxPlayers; i++)
                lobby.slots.Add(new LobbySlot(i));

            lobby.Occupy(lobby.slots[0], host, hostName);
            lobby.pendingEvents.Add(new LobbyCreated(id, host, settings));
            lobby.pendingEvents.Add(new PlayerJoined(id, host, 0));
            return Result<Lobby>.Ok(lobby);
        }

        /// <summary>
        /// Creates a lobby to continue a saved match. Slots are reserved for the original accounts
        /// and keep their original teams; mode, map and teams cannot be changed.
        /// </summary>
        public static Result<Lobby> CreateForResume(
            LobbyId id, AccountId host, string hostName, SavedMatchInfo saved)
        {
            if (saved.Seats.All(s => s.IsBot || !s.Account.Equals(host)))
                return Result<Lobby>.Fail(new NotReservedForResumeError(host));

            var settings = new LobbySettings(saved.ModeId, saved.MapId, saved.Seats.Count, 0, true);
            var lobby = new Lobby(id, host, settings, saved);

            for (int i = 0; i < saved.Seats.Count; i++)
            {
                var slot = new LobbySlot(i)
                {
                    ReservedFor = saved.Seats[i].Account,
                    TeamId = saved.Seats[i].TeamId
                };
                lobby.slots.Add(slot);
            }

            var hostSlot = lobby.slots.First(s => s.ReservedFor.Equals(host));
            lobby.Occupy(hostSlot, host, hostName);
            lobby.pendingEvents.Add(new LobbyCreated(id, host, settings));
            lobby.pendingEvents.Add(new PlayerJoined(id, host, hostSlot.Index));

            // Bots of the saved match have no one to wait for: they take their seats right away.
            for (int i = 0; i < saved.Seats.Count; i++)
            {
                var seat = saved.Seats[i];
                if (!seat.IsBot)
                    continue;

                lobby.OccupyWithBot(lobby.slots[i], seat.Account, seat.Bot, seat.DisplayName);
                lobby.pendingEvents.Add(new BotAdded(id, seat.Account, seat.Bot, i));
            }

            return Result<Lobby>.Ok(lobby);
        }

        // ---------------------------------------------------------------- seating

        public Result Join(AccountId who, string displayName)
        {
            if (Status != LobbyStatus.Open)
                return Result.Fail(new LobbyNotOpenError(Status));

            if (FindSlot(who) != null)
                return Result.Fail(new AlreadySeatedError(who));

            LobbySlot slot;
            if (IsResume)
            {
                slot = slots.FirstOrDefault(s => s.ReservedFor.Equals(who));
                if (slot == null)
                    return Result.Fail(new NotReservedForResumeError(who));
            }
            else
            {
                slot = slots.FirstOrDefault(s => !s.IsOccupied);
                if (slot == null)
                    return Result.Fail(new LobbyFullError(Settings.MaxPlayers));
            }

            Occupy(slot, who, displayName);
            pendingEvents.Add(new PlayerJoined(Id, who, slot.Index));
            return Result.Ok();
        }

        public Result Leave(AccountId who)
        {
            if (Status != LobbyStatus.Open)
                return Result.Fail(new LobbyNotOpenError(Status));

            var slot = FindHumanSlot(who);
            if (slot == null)
                return Result.Fail(new NotSeatedError(who));

            Vacate(slot, kicked: false);
            return Result.Ok();
        }

        public Result Kick(AccountId by, AccountId target)
        {
            if (!by.Equals(Host))
                return Result.Fail(new NotHostError(by));
            if (Status != LobbyStatus.Open)
                return Result.Fail(new LobbyNotOpenError(Status));
            if (target.Equals(Host))
                return Result.Fail(new CannotKickHostError());

            var slot = FindSlot(target);
            if (slot == null)
                return Result.Fail(new NotSeatedError(target));

            // Kicking a bot is removing it: nobody "left" a lobby they never joined.
            if (slot.IsBot)
                return RemoveBotFrom(slot);

            Vacate(slot, kicked: true);
            return Result.Ok();
        }

        public Result SetReady(AccountId who, bool ready)
        {
            if (Status != LobbyStatus.Open)
                return Result.Fail(new LobbyNotOpenError(Status));

            var slot = FindHumanSlot(who);
            if (slot == null)
                return Result.Fail(new NotSeatedError(who));

            if (slot.Ready == ready)
                return Result.Ok();

            slot.Ready = ready;
            pendingEvents.Add(new ReadyChanged(Id, who, ready));
            return Result.Ok();
        }

        public Result ChangeTeam(AccountId who, int teamId, ModeDescriptor mode)
        {
            if (Status != LobbyStatus.Open)
                return Result.Fail(new LobbyNotOpenError(Status));
            if (IsResume || !mode.AllowsCustomTeams)
                return Result.Fail(new TeamsLockedError());

            var slot = FindHumanSlot(who);
            if (slot == null)
                return Result.Fail(new NotSeatedError(who));
            if (teamId < 0 || teamId >= Settings.MaxPlayers)
                return Result.Fail(new InvalidTeamError(teamId, Settings.MaxPlayers));

            slot.TeamId = teamId;
            slot.ResetReady(); // the table changed under them, they must confirm again
            pendingEvents.Add(new TeamChanged(Id, who, teamId));
            return Result.Ok();
        }

        // ---------------------------------------------------------------- bots

        /// <summary>
        /// The host seats a bot in the first free slot. <paramref name="botAccount"/> is the bot's
        /// own synthetic account, generated by the caller so this aggregate stays deterministic.
        /// A resume lobby cannot take extra bots: its bots are the ones of the saved match.
        /// </summary>
        public Result AddBot(AccountId by, AccountId botAccount, BotDescriptor bot)
        {
            if (!by.Equals(Host))
                return Result.Fail(new NotHostError(by));
            if (Status != LobbyStatus.Open)
                return Result.Fail(new LobbyNotOpenError(Status));
            if (IsResume)
                return Result.Fail(new SettingsLockedError());
            if (FindSlot(botAccount) != null)
                return Result.Fail(new AlreadySeatedError(botAccount));

            var slot = slots.FirstOrDefault(s => !s.IsOccupied);
            if (slot == null)
                return Result.Fail(new LobbyFullError(Settings.MaxPlayers));

            OccupyWithBot(slot, botAccount, bot.Id, bot.DisplayName);
            pendingEvents.Add(new BotAdded(Id, botAccount, bot.Id, slot.Index));
            return Result.Ok();
        }

        public Result RemoveBot(AccountId by, AccountId botAccount)
        {
            if (!by.Equals(Host))
                return Result.Fail(new NotHostError(by));
            if (Status != LobbyStatus.Open)
                return Result.Fail(new LobbyNotOpenError(Status));
            if (IsResume)
                return Result.Fail(new SettingsLockedError());

            var slot = FindSlot(botAccount);
            if (slot == null)
                return Result.Fail(new NotSeatedError(botAccount));
            if (!slot.IsBot)
                return Result.Fail(new NotABotError(botAccount));

            return RemoveBotFrom(slot);
        }

        /// <summary>The host puts a bot on a team. Humans choose their own team with <see cref="ChangeTeam"/>.</summary>
        public Result ChangeBotTeam(AccountId by, AccountId botAccount, int teamId, ModeDescriptor mode)
        {
            if (!by.Equals(Host))
                return Result.Fail(new NotHostError(by));
            if (Status != LobbyStatus.Open)
                return Result.Fail(new LobbyNotOpenError(Status));
            if (IsResume || !mode.AllowsCustomTeams)
                return Result.Fail(new TeamsLockedError());

            var slot = FindSlot(botAccount);
            if (slot == null)
                return Result.Fail(new NotSeatedError(botAccount));
            if (!slot.IsBot)
                return Result.Fail(new NotABotError(botAccount));
            if (teamId < 0 || teamId >= Settings.MaxPlayers)
                return Result.Fail(new InvalidTeamError(teamId, Settings.MaxPlayers));

            slot.TeamId = teamId;
            pendingEvents.Add(new TeamChanged(Id, botAccount, teamId));
            return Result.Ok();
        }

        // ---------------------------------------------------------------- settings

        public Result ChangeSettings(AccountId by, LobbySettings newSettings, ModeDescriptor mode)
        {
            if (!by.Equals(Host))
                return Result.Fail(new NotHostError(by));
            if (Status != LobbyStatus.Open)
                return Result.Fail(new LobbyNotOpenError(Status));
            if (IsResume)
                return Result.Fail(new SettingsLockedError());

            var check = ValidateSettings(newSettings, mode);
            if (!check.IsSuccess)
                return check;

            var occupants = slots.Where(s => s.IsOccupied).ToList();
            if (newSettings.MaxPlayers < occupants.Count)
                return Result.Fail(new CapacityBelowOccupancyError(newSettings.MaxPlayers, occupants.Count));

            // Rebuild the slot table, compacting occupants into the lowest slots so shrinking
            // never strands a player in a slot that no longer exists.
            bool sameMode = newSettings.ModeId.Equals(Settings.ModeId);
            var rebuilt = new List<LobbySlot>();
            for (int i = 0; i < newSettings.MaxPlayers; i++)
                rebuilt.Add(new LobbySlot(i));

            for (int i = 0; i < occupants.Count; i++)
            {
                var old = occupants[i];
                var slot = rebuilt[i];
                slot.Occupant = old.Occupant;
                slot.Bot = old.Bot;
                slot.DisplayName = old.DisplayName;
                slot.TeamId = sameMode && old.TeamId < newSettings.MaxPlayers ? old.TeamId : slot.Index;
                slot.ResetReady(); // the match changed; every human confirms again
            }

            slots.Clear();
            slots.AddRange(rebuilt);
            Settings = newSettings;
            pendingEvents.Add(new SettingsChanged(Id, newSettings));
            return Result.Ok();
        }

        // ---------------------------------------------------------------- starting

        /// <summary>
        /// Validates that the lobby may start and raises <see cref="LobbyStarted"/> (new match) or
        /// <see cref="LobbyResumeRequested"/> (resume lobby). The lobby then waits in
        /// <see cref="LobbyStatus.Starting"/> until the Matches context calls back.
        /// </summary>
        public Result Start(AccountId by, ModeDescriptor mode, MatchId newMatchId, int seed)
        {
            if (!by.Equals(Host))
                return Result.Fail(new NotHostError(by));
            if (Status != LobbyStatus.Open)
                return Result.Fail(new LobbyNotOpenError(Status));
            if (mode == null || !mode.Id.Equals(Settings.ModeId))
                return Result.Fail(new InvalidSettingsError("Mode descriptor does not match the lobby's mode."));

            if (IsResume)
                return StartResume();

            var occupied = slots.Where(s => s.IsOccupied).ToList();

            if (occupied.Count < mode.MinPlayers)
                return Result.Fail(new TooFewPlayersError(mode.MinPlayers, occupied.Count));
            if (occupied.Count > mode.MaxPlayers)
                return Result.Fail(new TooManyPlayersError(mode.MaxPlayers, occupied.Count));

            int teams = occupied.Select(s => s.TeamId).Distinct().Count();
            if (teams < mode.MinTeams)
                return Result.Fail(new NotEnoughTeamsError(mode.MinTeams, teams));

            var notReady = NotReadyAccounts();
            if (notReady.Count > 0)
                return Result.Fail(new PlayersNotReadyError(notReady));

            // In-match player ids are 1-based slot positions; the kernel never sees account ids.
            var seats = occupied.Select(s => new SeatAssignment(s.Occupant, s.Index + 1, s.TeamId, s.DisplayName, s.Bot));
            var configuration = new MatchConfiguration(newMatchId, Settings.ModeId, Settings.MapId, seed, seats);

            Status = LobbyStatus.Starting;
            pendingEvents.Add(new LobbyStarted(Id, configuration));
            return Result.Ok();
        }

        private Result StartResume()
        {
            var missing = slots.Where(s => !s.IsOccupied).Select(s => s.ReservedFor).ToList();
            if (missing.Count > 0)
                return Result.Fail(new ResumeSeatsUnfilledError(missing));

            var notReady = NotReadyAccounts();
            if (notReady.Count > 0)
                return Result.Fail(new PlayersNotReadyError(notReady));

            Status = LobbyStatus.Starting;
            pendingEvents.Add(new LobbyResumeRequested(Id, Resume.MatchId));
            return Result.Ok();
        }

        // ---------------------------------------------------------------- match lifecycle callbacks

        /// <summary>The Matches context created (or resumed) the match.</summary>
        public Result MarkMatchCreated(MatchId matchId)
        {
            if (Status != LobbyStatus.Starting)
                return Result.Fail(new UnexpectedMatchStateError(Status));

            ActiveMatch = matchId;
            Status = LobbyStatus.InMatch;
            pendingEvents.Add(new MatchLinked(Id, matchId));
            return Result.Ok();
        }

        /// <summary>The Matches context could not create the match: back to the open lobby.</summary>
        public Result MarkMatchStartFailed()
        {
            if (Status != LobbyStatus.Starting)
                return Result.Fail(new UnexpectedMatchStateError(Status));

            Reopen();
            return Result.Ok();
        }

        /// <summary>
        /// The match finished. A normal lobby reopens for a rematch; a resume lobby closes, since
        /// the saved match it existed for is over.
        /// </summary>
        public Result MarkMatchEnded(MatchId matchId)
        {
            if (Status != LobbyStatus.InMatch || !matchId.Equals(ActiveMatch))
                return Result.Fail(new UnexpectedMatchStateError(Status));

            ActiveMatch = null;
            if (IsResume)
            {
                Status = LobbyStatus.Closed;
                pendingEvents.Add(new LobbyClosed(Id));
            }
            else
            {
                Reopen();
            }
            return Result.Ok();
        }

        // ---------------------------------------------------------------- events

        /// <summary>Returns the events raised since the last call and clears them.</summary>
        public IReadOnlyList<ILobbyEvent> DequeueEvents()
        {
            var events = pendingEvents.ToArray();
            pendingEvents.Clear();
            return events;
        }

        // ---------------------------------------------------------------- helpers

        private static Result ValidateSettings(LobbySettings settings, ModeDescriptor mode)
        {
            if (settings == null || mode == null)
                return Result.Fail(new InvalidSettingsError("Settings and mode are required."));
            if (!settings.ModeId.Equals(mode.Id))
                return Result.Fail(new InvalidSettingsError("Settings reference a different mode."));
            if (settings.MaxPlayers < mode.MinPlayers || settings.MaxPlayers > mode.MaxPlayers)
                return Result.Fail(new InvalidSettingsError(
                    $"Mode '{mode.Id}' supports {mode.MinPlayers}-{mode.MaxPlayers} players."));
            if (settings.TurnTimerSeconds < 0)
                return Result.Fail(new InvalidSettingsError("Turn timer cannot be negative."));
            return Result.Ok();
        }

        private LobbySlot FindSlot(AccountId who) =>
            slots.FirstOrDefault(s => s.IsOccupied && s.Occupant.Equals(who));

        /// <summary>
        /// The slot of a human player. Bots never act for themselves (only the host acts on their
        /// behalf), so an operation a player performs on their own seat does not see them.
        /// </summary>
        private LobbySlot FindHumanSlot(AccountId who)
        {
            var slot = FindSlot(who);
            return slot != null && !slot.IsBot ? slot : null;
        }

        private void Occupy(LobbySlot slot, AccountId who, string displayName)
        {
            slot.Occupant = who;
            slot.DisplayName = string.IsNullOrWhiteSpace(displayName) ? who.Value : displayName;
            slot.Ready = false;
        }

        private void OccupyWithBot(LobbySlot slot, AccountId botAccount, BotId bot, string displayName)
        {
            slot.Occupant = botAccount;
            slot.Bot = bot;
            slot.DisplayName = displayName;
            slot.ResetReady(); // a bot is always ready
        }

        private Result RemoveBotFrom(LobbySlot slot)
        {
            var account = slot.Occupant;
            slot.Occupant = null;
            slot.Bot = null;
            slot.DisplayName = null;
            slot.Ready = false;
            if (!IsResume)
                slot.TeamId = slot.Index;

            pendingEvents.Add(new BotRemoved(Id, account, slot.Index));
            return Result.Ok();
        }

        private void Vacate(LobbySlot slot, bool kicked)
        {
            var who = slot.Occupant;
            slot.Occupant = null;
            slot.DisplayName = null;
            slot.Ready = false;
            if (!IsResume)
                slot.TeamId = slot.Index;

            pendingEvents.Add(new PlayerLeft(Id, who, kicked));

            if (who.Equals(Host))
                MigrateHost();
        }

        private void MigrateHost()
        {
            // Only a human can host: with nobody but bots left, the lobby has no reason to exist.
            var next = slots.FirstOrDefault(s => s.IsOccupied && !s.IsBot);
            if (next == null)
            {
                Status = LobbyStatus.Closed;
                pendingEvents.Add(new LobbyClosed(Id));
                return;
            }

            Host = next.Occupant;
            pendingEvents.Add(new HostChanged(Id, Host));
        }

        private IReadOnlyList<AccountId> NotReadyAccounts() =>
            slots.Where(s => s.IsOccupied && !s.Occupant.Equals(Host) && !s.Ready)
                 .Select(s => s.Occupant)
                 .ToList();

        private void Reopen()
        {
            Status = LobbyStatus.Open;
            foreach (var slot in slots)
                slot.ResetReady();
            pendingEvents.Add(new LobbyReopened(Id));
        }
    }
}
