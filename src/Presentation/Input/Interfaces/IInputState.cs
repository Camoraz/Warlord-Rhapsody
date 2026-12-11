/// <summary>
/// State interface for the input state machine. (EG. idle, selecting unit, ...)
/// </summary>

using UnityEngine;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Presentation.Input
{
    public interface IInputState
    {
        void Enter();
        void Exit();

        void OnHoverTile(HexCoord? tile);
        void OnClickTile(HexCoord tile);
        void OnClickOut();
        void OnCancelClick(HexCoord? tile);
        void OnClickAbility(int id); // num refers to the position in the ability list from unitdef
    }
}
