using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Systems
{
    public interface IGameEventHandler
    {
        bool CanHandle(GameEvent e);
        void Apply(GameState state, GameEvent e);
    }
}
