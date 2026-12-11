using System;
using System.Collections.Generic;
using NUnit.Framework;
using WarlordRhapsody.Gameplay.Domain;

public class ReadOnlyCopyTests
{
    [Test]
    public void List_Is_Isolated_From_Source_Mutation()
    {
        var source = new List<int> { 1, 2, 3 };
        var copy = ReadOnlyCopy.List(source);

        source.Add(4);
        source[0] = 99;

        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, copy);
    }

    [Test]
    public void List_Cannot_Be_Mutated_Through_Cast()
    {
        var copy = ReadOnlyCopy.List(new[] { 1, 2 });

        Assert.Throws<NotSupportedException>(() => ((IList<int>)copy).Add(3));
    }

    [Test]
    public void List_Accepts_Lazy_Enumerable_And_Preserves_Order()
    {
        IEnumerable<int> Gen() { yield return 3; yield return 1; yield return 2; }

        CollectionAssert.AreEqual(new[] { 3, 1, 2 }, ReadOnlyCopy.List(Gen()));
    }

    [Test]
    public void List_Null_Source_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ReadOnlyCopy.List<int>(null));
    }

    [Test]
    public void Dictionary_Is_Isolated_From_Source_Mutation()
    {
        var source = new Dictionary<string, int> { ["a"] = 1 };
        var copy = ReadOnlyCopy.Dictionary(source);

        source["a"] = 2;
        source["b"] = 3;

        Assert.AreEqual(1, copy.Count);
        Assert.AreEqual(1, copy["a"]);
    }

    [Test]
    public void Dictionary_Duplicate_Keys_Last_Wins_Instead_Of_Throwing()
    {
        var pairs = new[]
        {
            new KeyValuePair<string, int>("a", 1),
            new KeyValuePair<string, int>("a", 2),
        };

        Assert.AreEqual(2, ReadOnlyCopy.Dictionary(pairs)["a"]);
    }

    [Test]
    public void Dictionary_Null_Source_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ReadOnlyCopy.Dictionary<string, int>(null));
    }
}
