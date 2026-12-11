using System;
using WarlordRhapsody.Gameplay.Systems;

namespace WarlordRhapsody.Gameplay.Ability
{
    public interface IHasRangeConstraint
    {
        string OutputKey { get; }
        RangeDefinition Range { get; }
    }

    [Serializable]
    public abstract class AbilityStep
    {
        public string outputKey;
    }

    // Abstract class instead of interface to make it serializable
    [Serializable]
    public abstract class AbilityOutcome
    {
        /// <summary>
        /// Decides what this outcome does for the given cast.
        ///
        /// Must be pure: read the state through <paramref name="runtime"/>, never mutate it.
        /// - Valid cast: return <see cref="GameResult.Ok(GameEvent[])"/> with the resulting events
        ///   (none at all is fine). They form one beat, i.e. they happen at the same instant, and
        ///   they happen at the same instant as the events of the cast's other outcomes. Return
        ///   <see cref="GameResult.OkBeats(EventBeat[])"/> only for an effect with its own timeline.
        /// - Invalid cast (bad target, out of range...): return <see cref="GameResult.Fail"/>.
        ///   Do not throw for anything a player can cause; exceptions are reserved for bugs.
        /// </summary>
        public abstract GameResult Resolve(AbilityExecutionContext runtime);
    }
}
