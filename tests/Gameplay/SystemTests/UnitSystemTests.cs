using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

public class UnitSystemTests : TestBase
{
    private GameState _state;

    [SetUp]
    public void SetUp()
    {
        _state = GameStateFactory.CreateScenario()
                    .WithMapSize(5, 5)
                    .AddPlayer(playerId: 1)
                    .Build();
    }

    [Test]
    public void SpawnUnit_Succeeds_On_Valid_Tile()
    {
        var result = UnitSystem.SpawnUnit(_state, new SpawnUnitAction(1, "infantry", new(1, 1)));

        Assert.IsInstanceOf<GameResult.Accepted>(result);
        var accepted = (GameResult.Accepted)result;
        Assert.AreEqual(new HexCoord(1, 1), accepted.AllEvents().OfType<UnitSpawnedEvent>().First().Position);
    }

    [Test]
    public void SpawnUnit_Fails_When_Tile_Missing()
    {
        var result = UnitSystem.SpawnUnit(_state, new SpawnUnitAction(1, "infantry", new(99, 99)));

        Assert.IsInstanceOf<GameResult.Rejected>(result);
        var rejected = (GameResult.Rejected)result;
        Assert.IsInstanceOf<TileNotFoundError>(rejected.Error);
    }

    [Test]
    public void UnitSpawnedEvent_Applies_State_Mutations()
    {
        var def = UnityEngine.ScriptableObject.CreateInstance<UnitDefinition>();
        def.id = "infantry";
        UnitDB.Register("infantry", def);

        UnitEventHandler.Apply(_state, new UnitSpawnedEvent(1, 42, "infantry", new(2, 2)));

        Assert.IsTrue(_state.Entities.ContainsKey(42));
        Assert.AreEqual(new HexCoord(2, 2), _state.GetEntity<UnitState>(42).Position);
        CollectionAssert.Contains(_state.Tiles[new(2, 2)].EntityOccupiersIDs, 42);
        CollectionAssert.Contains(_state.UnitQueue, 42);
    }
}