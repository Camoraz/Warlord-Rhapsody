public interface IGameEventHandler
{
    bool CanHandle(GameEvent e);
    void Apply(GameState state, GameEvent e);
}
