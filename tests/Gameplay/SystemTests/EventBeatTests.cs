using System;
using System.Collections.Generic;
using NUnit.Framework;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

/// <summary>
/// An EventBeat is an immutable batch of events that happen at the same instant.
/// </summary>
public class EventBeatTests : TestBase
{
    private static readonly UnitDamagedEvent A = new(1, 2, 3);
    private static readonly UnitDamagedEvent B = new(1, 2, 4);

    [Test]
    public void Keeps_The_Events_In_Order()
    {
        var beat = new EventBeat(new GameEvent[] { A, B });

        CollectionAssert.AreEqual(new GameEvent[] { A, B }, beat.Events);
    }

    [Test]
    public void Takes_A_Snapshot_Of_The_Source_Collection()
    {
        var source = new List<GameEvent> { A };

        var beat = new EventBeat(source);
        source.Add(B);

        Assert.AreEqual(1, beat.Events.Count);
    }

    [Test]
    public void Null_Events_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new EventBeat(null));
    }

    [Test]
    public void Of_Builds_A_Beat_From_Params()
    {
        CollectionAssert.AreEqual(new GameEvent[] { A, B }, EventBeat.Of(A, B).Events);
    }

    [Test]
    public void IsEmpty_Only_For_A_Beat_Without_Events()
    {
        Assert.IsTrue(EventBeat.Of().IsEmpty);
        Assert.IsFalse(EventBeat.Of(A).IsEmpty);
    }

    [Test]
    public void WithAppended_Returns_A_New_Beat_And_Leaves_The_Original_Alone()
    {
        var original = EventBeat.Of(A);

        var extended = original.WithAppended(B);

        Assert.AreNotSame(original, extended);
        CollectionAssert.AreEqual(new GameEvent[] { A }, original.Events);
        CollectionAssert.AreEqual(new GameEvent[] { A, B }, extended.Events);
    }

    [Test]
    public void Applying_A_Beat_Applies_All_Its_Events()
    {
        var state = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .AddPlayer(1)
            .AddUnit("test", playerId: 1, position: new(0, 0), unitId: 1)
            .AddUnit("test", playerId: 1, position: new(1, 0), unitId: 2)
            .Build();

        GameEventApplier.Apply(state, EventBeat.Of(new UnitDamagedEvent(1, 2, 30), new UnitDamagedEvent(2, 1, 20)));

        Assert.AreEqual(70, state.GetEntity<UnitState>(2).Health);
        Assert.AreEqual(80, state.GetEntity<UnitState>(1).Health);
    }
}
