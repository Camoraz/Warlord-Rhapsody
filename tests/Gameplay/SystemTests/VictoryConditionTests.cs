using System.Collections.Generic;
using NUnit.Framework;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

/// <summary>
/// LastTeamStanding: the match is over when units of at most one team are left. Victory conditions
/// look at whole beats: the state they evaluate already contains every event of the beat.
/// </summary>
public class VictoryConditionTests : TestBase
{
    private GameState _state;
    private readonly LastTeamStanding _condition = new();

    [SetUp]
    public void SetUp()
    {
        // Team 0: P1. Team 1: P2 and P3. P4 is on team 2 and has no units.
        _state = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .AddPlayer(1, teamId: 0)
            .AddPlayer(2, teamId: 1)
            .AddPlayer(3, teamId: 1)
            .AddPlayer(4, teamId: 2)
            .AddUnit("test", playerId: 1, position: new(0, 0), unitId: 1)
            .AddUnit("test", playerId: 2, position: new(3, 0), unitId: 2)
            .AddUnit("test", playerId: 3, position: new(3, 1), unitId: 3)
            .Build();
    }

    private void Kill(int unitId)
    {
        var unit = _state.GetEntity<UnitState>(unitId);
        GameEventApplier.Apply(_state, new UnitDiedEvent(unitId, unit.OwnerId, unit.Position, 0));
    }

    [Test]
    public void Two_Teams_Alive_Is_Not_Over()
    {
        Assert.IsFalse(_condition.TryEvaluate(_state, out var ended));
        Assert.IsNull(ended);
    }

    [Test]
    public void A_Team_With_Units_Left_Keeps_The_Match_Going_Even_If_A_Teammate_Died()
    {
        Kill(2); // P3 still stands for team 1

        Assert.IsFalse(_condition.TryEvaluate(_state, out _));
    }

    [Test]
    public void A_Player_Without_Units_Does_Not_Count_As_A_Team_Alive()
    {
        // P4 (team 2) never had units; the match is still just team 0 vs team 1.
        Kill(2);
        Kill(3);

        Assert.IsTrue(_condition.TryEvaluate(_state, out var ended));
        Assert.AreEqual(0, ended.WinningTeamId);
    }

    [Test]
    public void Teammates_Win_Together()
    {
        // Both team 1 players still have units when team 0 is wiped out: one team, so it wins.
        Kill(1);

        Assert.IsTrue(_condition.TryEvaluate(_state, out var ended));
        Assert.AreEqual(1, ended.WinningTeamId);
        Assert.IsFalse(ended.IsDraw);
        Assert.IsTrue(_state.Entities.ContainsKey(2) && _state.Entities.ContainsKey(3));
    }

    [Test]
    public void Nobody_Left_Is_A_Draw()
    {
        Kill(1);
        Kill(2);
        Kill(3);

        Assert.IsTrue(_condition.TryEvaluate(_state, out var ended));
        Assert.IsTrue(ended.IsDraw);
        Assert.AreEqual(GameState.NeutralTeam, ended.WinningTeamId);
    }

    [Test]
    public void Units_Without_An_Owner_Do_Not_Count_As_A_Team()
    {
        var withNeutral = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .AddPlayer(1, teamId: 0)
            .AddUnit("test", playerId: 1, position: new(0, 0), unitId: 1)
            .AddUnit("test", playerId: GameState.NoOwner, position: new(3, 0), unitId: 2)
            .Build();

        Assert.IsTrue(_condition.TryEvaluate(withNeutral, out var ended));
        Assert.AreEqual(0, ended.WinningTeamId);
    }

    [Test]
    public void Evaluating_Does_Not_Mutate_The_State()
    {
        Kill(1);

        _condition.TryEvaluate(_state, out _);

        Assert.AreEqual(2, _state.Entities.Count);
    }

    // ---------- beats ----------

    [Test]
    public void A_Beat_With_A_Death_Is_Worth_Evaluating()
    {
        var beat = EventBeat.Of(
            new UnitDamagedEvent(1, 2, 100),
            new UnitDiedEvent(2, 2, new HexCoord(3, 0), 1));

        Assert.IsTrue(_condition.ShouldEvaluate(beat));
    }

    [Test]
    public void A_Beat_Without_A_Death_Is_Not_Worth_Evaluating()
    {
        Assert.IsFalse(_condition.ShouldEvaluate(EventBeat.Of(new UnitDamagedEvent(1, 2, 10))));
        Assert.IsFalse(_condition.ShouldEvaluate(EventBeat.Of()));
    }

    [Test]
    public void Everyone_Dying_In_The_Same_Beat_Is_A_Draw_Whatever_The_Order()
    {
        // Evaluated on the state after the whole beat, so who "died first" cannot matter.
        foreach (var order in new[] { new[] { 1, 2, 3 }, new[] { 3, 2, 1 } })
        {
            var state = GameStateFactory.CreateScenario()
                .WithMapSize(5, 5)
                .AddPlayer(1, teamId: 0)
                .AddPlayer(2, teamId: 1)
                .AddUnit("test", playerId: 1, position: new(0, 0), unitId: 1)
                .AddUnit("test", playerId: 2, position: new(3, 0), unitId: 2)
                .AddUnit("test", playerId: 2, position: new(3, 1), unitId: 3)
                .Build();

            var deaths = new List<GameEvent>();
            foreach (var id in order)
            {
                var unit = state.GetEntity<UnitState>(id);
                deaths.Add(new UnitDiedEvent(id, unit.OwnerId, unit.Position, 0));
            }
            GameEventApplier.Apply(state, new EventBeat(deaths));

            Assert.IsTrue(_condition.TryEvaluate(state, out var ended));
            Assert.IsTrue(ended.IsDraw);
        }
    }

    // ---------- NoVictory ----------

    [Test]
    public void NoVictory_Never_Asks_For_Evaluation_And_Never_Ends_The_Match()
    {
        var noVictory = new NoVictory();
        Kill(1);
        Kill(2);
        Kill(3);

        Assert.IsFalse(noVictory.ShouldEvaluate(EventBeat.Of(new UnitDiedEvent(1, 1, new HexCoord(0, 0), 0))));
        Assert.IsFalse(noVictory.TryEvaluate(_state, out var ended));
        Assert.IsNull(ended);
    }
}
