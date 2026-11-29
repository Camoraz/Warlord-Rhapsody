using NUnit.Framework;

public abstract class TestBase
{
    [TearDown]
    public virtual void TearDown()
    {
        // Cleans up dynamically created ScriptableObjects
        GameStateFactory.Cleanup();
    }
}
