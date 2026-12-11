using System.Collections.Generic;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Systems
{
    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public abstract record GameError;

    // Movement
    public record InvalidPathError() : GameError;
    public sealed record EmptyPathError() : InvalidPathError;
    public sealed record PathBlockedError(IReadOnlyList<HexCoord> Path, HexCoord BlockedAtTile) : InvalidPathError;
    public sealed record PathOutOfBoundsError(IReadOnlyList<HexCoord> Path) : InvalidPathError;
    public sealed record PathDoesNotStartAtUnitError(
        IReadOnlyList<HexCoord> Path,
        HexCoord UnitPosition,
        HexCoord PathStart
    ) : InvalidPathError;

    public sealed record UnconnectedPathError(IReadOnlyList<HexCoord> Path, HexCoord DisconnectedFrom, HexCoord DisconnectedTo) : InvalidPathError;

    public sealed record NoStaminaLeftError(int StaminaLeft) : GameError;

    public sealed record NotEnoughMovementError(int Required, int Available) : GameError;

    // Turn
    public sealed record NotThisUnitsTurnError(int AttemptedUnit, int CurrentTurnUnit) : GameError;

    public sealed record PlayerOutOfTurnError(int AttempterPlayerId, int CurrentPlayerId) : GameError;

    public sealed record NotYourUnitError(int AttempterPlayerId, int UnitOwnerId) : GameError;


    public sealed record QueueIsEmptyError() : GameError;

    // Lookup
    public sealed record TileNotFoundError(HexCoord TilePos) : GameError;

    public sealed record UnitNotFoundError(int UnitId) : GameError;

    // Spawning
    public sealed record TileOccupiedError(HexCoord TilePos) : GameError;

    public sealed record UnitDefinitionNotFoundError(string DefinitionId) : GameError;

    // Ability
    public sealed record AbilityNotFoundError(string AbilityId) : GameError;

    /// <summary>The action did not provide a target for a key the ability needs.</summary>
    public sealed record MissingAbilityTargetError(string Key) : GameError;

    public sealed record TargetOutOfRangeError(HexCoord Origin, HexCoord Target, int MinRange, int MaxRange) : GameError;

    public sealed record UnexpectedError(string Message) : GameError;
}
