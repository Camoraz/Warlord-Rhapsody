using NUnit.Framework;
using UnityEngine;
using WarlordRhapsody.Gameplay.Domain;

public class PlayerStateTests
{
    [Test]
    public void Constructor_Sets_Identity_And_Starts_With_No_Visibility()
    {
        var p = new PlayerState("Alice", teamId: 2);

        Assert.AreEqual("Alice", p.Name);
        Assert.AreEqual(2, p.TeamId);
        Assert.AreEqual(0, p.Money);
        Assert.IsEmpty(p.VisibleTiles);
    }

    [Test]
    public void IsTileVisible_Reflects_Mutable_Set()
    {
        var p = new PlayerState("Alice", 0);
        var tile = new Vector3Int(1, 2, 0);

        Assert.IsFalse(p.IsTileVisible(tile));

        p.MutableVisibleTiles.Add(tile);

        Assert.IsTrue(p.IsTileVisible(tile));
        CollectionAssert.Contains(p.VisibleTiles, tile);
    }
}
