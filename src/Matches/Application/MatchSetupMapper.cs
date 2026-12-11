using System.Linq;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Matches.Application
{
    /// <summary>
    /// Anti-corruption layer between the published contract (<see cref="MatchConfiguration"/>) and
    /// the gameplay kernel's own setup model (<c>GameSetup</c>). The kernel never sees account ids,
    /// modes or lobbies; if either model changes, only this class has to follow.
    /// </summary>
    public static class MatchSetupMapper
    {
        public static GameSetup ToGameSetup(MatchConfiguration config, MapDefinition map)
        {
            return new GameSetup
            {
                Map = map,
                Players = config.Seats
                    .Select(seat => new PlayerConfig
                    {
                        Id = seat.PlayerId,
                        Name = seat.DisplayName,
                        TeamId = seat.TeamId
                    })
                    .ToList()
            };
        }
    }
}
