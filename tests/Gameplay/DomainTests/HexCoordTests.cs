using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Gameplay.Domain;

public class HexCoordTests
{
    #region Cube coordinates

    [Test]
    public void S_Satisfies_Cube_Invariant()
    {
        var c = new HexCoord(3, -5);
        Assert.AreEqual(0, c.Q + c.R + c.S);
    }

    [Test]
    public void FromCube_Maps_To_Axial()
    {
        Assert.AreEqual(new HexCoord(2, -3), HexCoord.FromCube(2, -3, 1));
    }

    #endregion

    #region DistanceTo

    [TestCase(0, 0, 0, 0, 0)]
    [TestCase(0, 0, 1, 0, 1)]    // neighbour
    [TestCase(0, 0, 1, -1, 1)]   // neighbour
    [TestCase(0, 0, 1, 1, 2)]    // NOT a neighbour on a hex grid (would be 1 on a square grid)
    [TestCase(0, 0, 3, -3, 3)]   // straight line along an axis
    [TestCase(-2, 1, 2, -1, 4)]  // negative coordinates
    public void DistanceTo_Returns_Hex_Distance(int q1, int r1, int q2, int r2, int expected)
    {
        Assert.AreEqual(expected, new HexCoord(q1, r1).DistanceTo(new HexCoord(q2, r2)));
    }

    [Test]
    public void DistanceTo_Is_Symmetric()
    {
        var a = new HexCoord(-4, 2);
        var b = new HexCoord(3, -1);
        Assert.AreEqual(a.DistanceTo(b), b.DistanceTo(a));
    }

    #endregion

    #region Operators

    [Test]
    public void Operators_Add_Subtract_Negate()
    {
        var a = new HexCoord(2, -1);
        var b = new HexCoord(-3, 4);

        Assert.AreEqual(new HexCoord(-1, 3), a + b);
        Assert.AreEqual(new HexCoord(5, -5), a - b);
        Assert.AreEqual(new HexCoord(-2, 1), -a);
        Assert.AreEqual(a, (a + b) - b);
    }

    #endregion

    #region Equality (HexCoord is used as a Dictionary key for tiles)

    [Test]
    public void Equality_And_Hash_Are_Value_Based()
    {
        var a = new HexCoord(1, 2);
        var b = new HexCoord(1, 2);
        var c = new HexCoord(2, 1);

        Assert.IsTrue(a == b);
        Assert.IsTrue(a.Equals((object)b));
        Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
        Assert.IsTrue(a != c);
        Assert.IsFalse(a.Equals("not a coord"));
    }

    [Test]
    public void Works_As_Dictionary_Key()
    {
        var dict = new Dictionary<HexCoord, string> { [new HexCoord(1, 2)] = "tile" };

        Assert.IsTrue(dict.TryGetValue(new HexCoord(1, 2), out var v));
        Assert.AreEqual("tile", v);
        Assert.IsFalse(dict.ContainsKey(new HexCoord(2, 1)));
    }

    #endregion

    #region GetCoordsInRange

    [Test]
    public void GetCoordsInRange_Zero_Returns_Only_Self()
    {
        var origin = new HexCoord(2, -1);
        CollectionAssert.AreEqual(new[] { origin }, origin.GetCoordsInRange(0, 0));
    }

    [TestCase(1, 7)]
    [TestCase(2, 19)]
    [TestCase(3, 37)]
    public void GetCoordsInRange_Filled_Hexagon_Has_Expected_Size(int max, int expectedCount)
    {
        Assert.AreEqual(expectedCount, new HexCoord(0, 0).GetCoordsInRange(0, max).Count());
    }

    [Test]
    public void GetCoordsInRange_Min_Excludes_Inner_Cells()
    {
        // radius 3 (37 cells) minus radius 1 (7 cells) = 30
        var result = new HexCoord(0, 0).GetCoordsInRange(2, 3).ToList();

        Assert.AreEqual(30, result.Count);
        Assert.IsTrue(result.All(c => c.DistanceTo(new HexCoord(0, 0)) >= 2));
    }

    [Test]
    public void GetCoordsInRange_Ring_Of_One_Returns_The_Six_Neighbours()
    {
        var origin = new HexCoord(0, 0);
        var expected = new[]
        {
            new HexCoord(1, 0), new HexCoord(1, -1), new HexCoord(0, -1),
            new HexCoord(-1, 0), new HexCoord(-1, 1), new HexCoord(0, 1),
        };

        CollectionAssert.AreEquivalent(expected, origin.GetCoordsInRange(1, 1));
    }

    [Test]
    public void GetCoordsInRange_Is_Relative_To_Origin_And_Has_No_Duplicates()
    {
        var origin = new HexCoord(-3, 4);
        var result = origin.GetCoordsInRange(1, 2).ToList();

        Assert.AreEqual(result.Count, result.Distinct().Count());
        Assert.IsTrue(result.All(c =>
        {
            int d = origin.DistanceTo(c);
            return d >= 1 && d <= 2;
        }));
        Assert.AreEqual(18, result.Count); // 19 - 1 (origin)
    }

    [Test]
    public void GetCoordsInRange_Min_Greater_Than_Max_Is_Empty()
    {
        Assert.IsEmpty(new HexCoord(0, 0).GetCoordsInRange(3, 2));
    }

    [Test]
    public void GetCoordsInRange_Negative_Max_Is_Empty()
    {
        Assert.IsEmpty(new HexCoord(0, 0).GetCoordsInRange(0, -1));
    }

    #endregion
}
