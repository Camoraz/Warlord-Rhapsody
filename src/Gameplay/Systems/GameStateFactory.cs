using System.Collections.Generic;
using System;
using UnityEngine;
using WarlordRhapsody.Gameplay.Domain;
using Object = UnityEngine.Object;

namespace WarlordRhapsody.Gameplay.Systems
{
    public static class GameStateFactory
    {
        private static readonly Dictionary<string, UnitDefinition> _registeredDefinitions = new();

        /// <summary>
        /// Creates a base GameState from a given MapDefinition.
        /// </summary>
    
        public static GameState CreateFromSetup(GameSetup setup, int startingPlayerId = -1)
        {
            var state = CreateFromMap(setup.Map);
            state.CurrentPlayerId = startingPlayerId;

            foreach (var p in setup.Players)
                state.Players[p.Id] = new PlayerState(p.Name, p.TeamId);

            return state;
        }
    
        public static GameState CreateFromMap(MapDefinition map)
        {
            var state = new GameState
            {
                CurrentTurn = 0,
                CurrentPlayerId = -1
            };

            int radius = map.Width;
            for (int q = -radius; q <= radius; q++)
            {
                int r1 = Mathf.Max(-radius, -q - radius);
                int r2 = Mathf.Min(radius, -q + radius);

                for (int r = r1; r <= r2; r++)
                {
                    var coords = new HexCoord(q, r);
                    state.Tiles[coords] = new TileState(coords, TerrainType.land);
                }
            }

            foreach (var kvp in state.Tiles)
            {
                var tile = kvp.Value;
                var pos = tile.Position;

                foreach (var dir in HexDirections.All)
                {
                    var neighborPos = pos + dir;
                    if (!state.TryGetTile(neighborPos, out var neighborTile))
                        continue;

                    tile.MutableOutgoing.Add(new Edge (neighborTile, 1));
                }
            }

            return state;
        }

        /// <summary>
        /// Entry point for fluent test scenario creation.
        /// Usage: GameStateFactory.CreateScenario().WithMapSize(5, 5).AddUnit(...).Build();
        /// </summary>
        public static ScenarioBuilder CreateScenario() => new();

        /// <summary>
        /// Destroys all dynamically created ScriptableObjects to prevent memory leaks.
        /// </summary>
        public static void Cleanup()
        {
            foreach (var def in _registeredDefinitions.Values)
            {
                if (def != null)
                {
                    Object.DestroyImmediate(def);
                }
            }
            _registeredDefinitions.Clear();
        }

        public class ScenarioBuilder
        {
            private int _mapWidth = 5;
            private int _mapHeight = 5;
            private int _currentTurn = 1;
            private Queue<int> _unitQueue;
        
            private readonly List<PlayerConfig> _lobbyPlayers = new();
            private readonly List<Action<GameState>> _setupActions = new();
            private int _nextUnitId = 1;

            public ScenarioBuilder WithMapSize(int width, int height)
            {
                _mapWidth = width;
                _mapHeight = height;
                return this;
            }

            public ScenarioBuilder WithTurn(int turn)
            {
                _currentTurn = turn;
                return this;
            }

            public ScenarioBuilder WithQueue(params int[] unitIds)
            {
                _unitQueue = new Queue<int>(unitIds);
                return this;
            }

            /// <summary>
            /// Adds a player as defined by the lobby configuration.
            /// </summary>
            public ScenarioBuilder AddPlayer(int playerId, string playerName = null, int teamId = 0)
            {
                _lobbyPlayers.Add(new PlayerConfig
                {
                    Id = playerId,
                    Name = playerName ?? $"Player {playerId}",
                    TeamId = teamId
                });
                return this;
            }

            public ScenarioBuilder AddUnit(string definitionId, int playerId, HexCoord position, int? unitId = null, int speed = 5)
            {
                int id = unitId ?? _nextUnitId++;
                EnsureDefinitionExists(definitionId, speed);

                _setupActions.Add(state => {
                    GameEventApplier.Apply(state, new UnitSpawnedEvent(
                        PlayerId: playerId,
                        UnitId: id,
                        DefinitionId: definitionId,
                        Position: position
                    ));
                });

                return this;
            }

            public GameState Build()
            {
                var state = CreateFromMap(new MapDefinition(_mapWidth, _mapHeight));
                state.CurrentTurn = _currentTurn;

                foreach (var playerConfig in _lobbyPlayers)
                {
                    state.Players[playerConfig.Id] = new PlayerState 
                    (
                        name : playerConfig.Name,
                        teamId : playerConfig.TeamId
                    );
                }

                foreach (var action in _setupActions)
                {
                    action(state);
                }

                if (_unitQueue != null)
                {
                    state.UnitQueue = _unitQueue;
                }

                return state;
            }

            private void EnsureDefinitionExists(string id, int speed)
            {
                if (!_registeredDefinitions.ContainsKey(id))
                {
                    var def = ScriptableObject.CreateInstance<UnitDefinition>();
                    def.id = id;
                    def.speed = speed;
                    def.totalHealth = 100;
                    def.totalStamina = 10;
                    def.staminaRecovery = 5;
                    def.moveCap = 5;
                
                    UnitDB.Register(id, def);
                    _registeredDefinitions[id] = def;
                }
            }
        }
    }
}
