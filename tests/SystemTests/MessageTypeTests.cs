using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

/// <summary>
/// Actions, events and results are immutable messages: they must own their data.
/// </summary>
public class MessageTypeTests
{
    // ---------- GameResult ----------

    [Test]
    public void Ok_Takes_Snapshot_Of_Events()
    {
        var events = new List<GameEvent> { new UnitDamagedEvent(1, 2, 3) };

        var result = (GameResult.Accepted)GameResult.Ok(events);
        events.Add(new UnitDamagedEvent(1, 2, 4));

        Assert.AreEqual(1, result.Events.Count);
    }

    [Test]
    public void Ok_Params_Overload_Keeps_Order_And_Zero_Events_Is_Valid()
    {
        var a = new UnitDamagedEvent(1, 2, 3);
        var b = new UnitDamagedEvent(1, 2, 4);

        CollectionAssert.AreEqual(new GameEvent[] { a, b }, ((GameResult.Accepted)GameResult.Ok(a, b)).Events);
        Assert.IsEmpty(((GameResult.Accepted)GameResult.Ok()).Events);
    }

    [Test]
    public void Fail_Carries_The_Error()
    {
        var error = new UnitNotFoundError(5);

        var rejected = (GameResult.Rejected)GameResult.Fail(error);

        Assert.AreSame(error, rejected.Error);
    }

    // ---------- MoveUnitAction ----------

    [Test]
    public void MoveUnitAction_Copies_Path()
    {
        var path = new List<HexCoord> { new(0, 0), new(1, 0) };
        var action = new MoveUnitAction(1, 1, path);

        path.Add(new HexCoord(2, 0));

        Assert.AreEqual(2, action.Path.Count);
    }

    [Test]
    public void MoveUnitAction_Null_Path_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new MoveUnitAction(1, 1, null));
    }

    // ---------- UnitMovedEvent ----------

    [Test]
    public void UnitMovedEvent_Exposes_Steps_And_Destination()
    {
        var e = new UnitMovedEvent(1, new[] { new HexCoord(0, 0), new HexCoord(1, 0), new HexCoord(2, 0) }, 2);

        Assert.AreEqual(2, e.Steps);
        Assert.AreEqual(new HexCoord(2, 0), e.Destination);
        Assert.IsTrue(e.IsBlocking);
    }

    [Test]
    public void UnitMovedEvent_Single_Tile_Path_Is_Zero_Steps()
    {
        var e = new UnitMovedEvent(1, new[] { new HexCoord(4, 4) }, 0);

        Assert.AreEqual(0, e.Steps);
        Assert.AreEqual(new HexCoord(4, 4), e.Destination);
    }

    [Test]
    public void UnitMovedEvent_Empty_Path_Throws()
    {
        Assert.Throws<ArgumentException>(() => new UnitMovedEvent(1, Array.Empty<HexCoord>(), 0));
    }

    [Test]
    public void UnitMovedEvent_Copies_Path()
    {
        var path = new List<HexCoord> { new(0, 0), new(1, 0) };
        var e = new UnitMovedEvent(1, path, 1);

        path.Clear();

        Assert.AreEqual(new HexCoord(1, 0), e.Destination);
    }

    // ---------- TurnEndedEvent ----------

    [Test]
    public void TurnEndedEvent_Copies_Queue_And_Is_Not_Blocking()
    {
        var queue = new Queue<int>(new[] { 3, 1, 2 });
        var e = new TurnEndedEvent(1, 2, queue, false, 5, 4);

        queue.Dequeue();

        CollectionAssert.AreEqual(new[] { 3, 1, 2 }, e.UnitQueue);
        Assert.IsFalse(e.IsBlocking);
    }
}
