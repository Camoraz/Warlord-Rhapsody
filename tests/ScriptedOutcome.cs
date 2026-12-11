using WarlordRhapsody.Gameplay.Ability;
using WarlordRhapsody.Gameplay.Systems;

/// <summary>
/// Test double for an ability outcome with its own timeline: it ignores the cast and always
/// returns the beats it was built with.
/// </summary>
public sealed class ScriptedOutcome : AbilityOutcome
{
    private readonly EventBeat[] _beats;

    public ScriptedOutcome(params EventBeat[] beats) => _beats = beats;

    public override GameResult Resolve(AbilityExecutionContext runtime) => GameResult.OkBeats(_beats);
}
