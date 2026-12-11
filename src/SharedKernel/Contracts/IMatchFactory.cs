using WarlordRhapsody.Contracts;

public interface IMatchFactory
{
    bool TryCreate(MatchConfiguration config, out MatchId matchId, out string error);
}