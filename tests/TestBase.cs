using NUnit.Framework;
using WarlordRhapsody.Gameplay.Systems;

public abstract class TestBase
{
    [TearDown]
    public virtual void TearDown()
    {
        // Cleans up dynamically created ScriptableObjects
        GameStateFactory.Cleanup();
    }
}
