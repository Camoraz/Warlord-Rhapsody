using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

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

        Assert.AreEqual(1, result.Beats.Count);
        Assert.AreEqual(1, result.Beats[0].Events.Count);
    }

    [Test]
    public void Ok_Puts_All_Events_In_One_Beat_In_Order()
    {
        var a = new UnitDamagedEvent(1, 2, 3);
        var b = new UnitDamagedEvent(1, 2, 4);

        var accepted = (GameResult.Accepted)GameResult.Ok(a, b);

        Assert.AreEqual(1, accepted.Beats.Count);
        CollectionAssert.AreEqual(new GameEvent[] { a, b }, accepted.Beats[0].Events);
    }

    [Test]
    public void Ok_With_No_Events_Is_Accepted_With_No_Beats()
    {
        Assert.IsEmpty(((GameResult.Accepted)GameResult.Ok()).Beats);
        Assert.IsEmpty(((GameResult.Accepted)GameResult.Ok(new List<GameEvent>())).Beats);
    }

    [Test]
    public void OkBeats_Keeps_Beat_Boundaries_And_Order()
    {
        var a = new UnitDamagedEvent(1, 2, 3);
        var b = new UnitDamagedEvent(1, 2, 4);
        var c = new UnitDamagedEvent(1, 2, 5);

        var accepted = (GameResult.Accepted)GameResult.OkBeats(EventBeat.Of(a, b), EventBeat.Of(c));

        Assert.AreEqual(2, accepted.Beats.Count);
        CollectionAssert.AreEqual(new GameEvent[] { a, b }, accepted.Beats[0].Events);
        CollectionAssert.AreEqual(new GameEvent[] { c }, accepted.Beats[1].Events);
    }

    [Test]
    public void OkBeats_Drops_Empty_Beats()
    {
        var a = new UnitDamagedEvent(1, 2, 3);

        var accepted = (GameResult.Accepted)GameResult.OkBeats(EventBeat.Of(), EventBeat.Of(a), EventBeat.Of());

        Assert.AreEqual(1, accepted.Beats.Count);
    }

    [Test]
    public void OkBeats_Takes_Snapshot_Of_The_Beat_List()
    {
        var beats = new List<EventBeat> { EventBeat.Of(new UnitDamagedEvent(1, 2, 3)) };

        var accepted = (GameResult.Accepted)GameResult.OkBeats(beats);
        beats.Add(EventBeat.Of(new UnitDamagedEvent(1, 2, 4)));

        Assert.AreEqual(1, accepted.Beats.Count);
    }

    [Test]
    public void AllEvents_Flattens_The_Beats_In_Order()
    {
        var a = new UnitDamagedEvent(1, 2, 3);
        var b = new UnitDamagedEvent(1, 2, 4);
        var c = new UnitDamagedEvent(1, 2, 5);

        var accepted = (GameResult.Accepted)GameResult.OkBeats(EventBeat.Of(a), EventBeat.Of(b, c));

        CollectionAssert.AreEqual(new GameEvent[] { a, b, c }, accepted.AllEvents().ToList());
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
        Assert.IsTrue(e.AnimationIsBlocking);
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
        Assert.IsFalse(e.AnimationIsBlocking);
    }

    // ---------- UnitDiedEvent / MatchEndedEvent ----------

    [Test]
    public void UnitDiedEvent_Carries_Owner_Position_And_Killer_And_Is_Not_Blocking()
    {
        var e = new UnitDiedEvent(UnitId: 2, OwnerId: 7, Position: new HexCoord(3, 1), KillerUnitId: 1);

        Assert.AreEqual(2, e.UnitId);
        Assert.AreEqual(7, e.OwnerId);
        Assert.AreEqual(new HexCoord(3, 1), e.Position);
        Assert.AreEqual(1, e.KillerUnitId);
        Assert.IsFalse(e.AnimationIsBlocking);
    }

    [Test]
    public void MatchEndedEvent_Reports_Winner_And_Is_Not_Blocking()
    {
        var e = new MatchEndedEvent(WinningTeamId: 1);

        Assert.AreEqual(1, e.WinningTeamId);
        Assert.IsFalse(e.IsDraw);
        Assert.IsFalse(e.AnimationIsBlocking);
    }

    [Test]
    public void MatchEndedEvent_Without_A_Winning_Team_Is_A_Draw()
    {
        Assert.IsTrue(new MatchEndedEvent(GameState.NeutralTeam).IsDraw);
    }
}
