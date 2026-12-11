using System;
using System.Collections.Generic;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Matches.Domain;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

namespace WarlordRhapsody.Matches.Application
{
    /// <summary>Resolves a published map id to the kernel's map definition.</summary>
    public interface IMapCatalog
    {
        bool TryGet(MapId id, out MapDefinition map);
    }

    public interface IMatchRepository
    {
        bool TryGet(MatchId id, out MatchSession session);
        void Save(MatchSession session);
    }

    public sealed class InMemoryMatchRepository : IMatchRepository
    {
        private readonly Dictionary<MatchId, MatchSession> store = new Dictionary<MatchId, MatchSession>();

        public bool TryGet(MatchId id, out MatchSession session) => store.TryGetValue(id, out session);

        public void Save(MatchSession session) => store[session.Id] = session;
    }

    /// <summary>Application service that turns a <see cref="MatchConfiguration"/> into a running match.</summary>
    public sealed class MatchService
    {
        private readonly IMapCatalog maps;
        private readonly IMatchRepository repository;

        public MatchService(IMapCatalog maps, IMatchRepository repository)
        {
            this.maps = maps;
            this.repository = repository;
        }

        public bool TryCreate(MatchConfiguration config, out MatchSession session, out string error)
        {
            session = null;

            if (!maps.TryGet(config.MapId, out var map))
            {
                error = $"Unknown map '{config.MapId}'.";
                return false;
            }

            var setup = MatchSetupMapper.ToGameSetup(config, map);

            // Placeholder until game modes exist: the first seat acts first. A mode's setup rule
            // (starting units, deployment, who opens) should replace this.
            var state = GameStateFactory.CreateFromSetup(setup, config.Seats[0].PlayerId);

            // Deployment goes through the session, not straight into the state, so the spawns are
            // recorded in the event log: a client that attaches later (or reconnects) replays them.
            IReadOnlyList<SpawnUnitAction> deployment;
            try
            {
                deployment = StartingDeployment.Plan(config, map);
            }
            catch (InvalidOperationException ex)
            {
                error = ex.Message;
                return false;
            }

            var created = new MatchSession(config, state);

            foreach (var spawn in deployment)
            {
                if (created.HandleSetup(spawn) is GameResult.Rejected rejected)
                {
                    error = $"Could not deploy starting units: {rejected.Error}";
                    return false;
                }
            }

            created.Start();

            repository.Save(created);
            session = created;

            error = null;
            return true;
        }

        public bool TryGet(MatchId id, out MatchSession session) => repository.TryGet(id, out session);
    }
}