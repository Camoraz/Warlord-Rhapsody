using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using WarlordRhapsody.Gameplay.Domain;

public class UnitDBTests : TestBase
{
    private UnitDefinition _def;

    [SetUp]
    public void SetUp()
    {
        UnitDB.Reset();
        _def = ScriptableObject.CreateInstance<UnitDefinition>();
        _def.id = "knight";
    }

    public override void TearDown()
    {
        base.TearDown();
        Object.DestroyImmediate(_def);
        UnitDB.Reset();
    }

    [Test]
    public void Register_Then_TryGet_And_Get_Return_Definition()
    {
        UnitDB.Register("knight", _def);

        Assert.IsTrue(UnitDB.TryGet("knight", out var found));
        Assert.AreSame(_def, found);
        Assert.AreSame(_def, UnitDB.Get("knight"));
    }

    [Test]
    public void Register_Same_Id_Overwrites()
    {
        var other = ScriptableObject.CreateInstance<UnitDefinition>();
        try
        {
            UnitDB.Register("knight", _def);
            UnitDB.Register("knight", other);

            Assert.AreSame(other, UnitDB.Get("knight"));
        }
        finally { Object.DestroyImmediate(other); }
    }

    [Test]
    public void TryGet_Unknown_Id_Returns_False_Silently()
    {
        UnitDB.Register("knight", _def);

        Assert.IsFalse(UnitDB.TryGet("dragon", out var found));
        Assert.IsNull(found);
        // No LogAssert expectation: a miss must NOT log (Unity fails the test on unexpected errors).
    }

    [TestCase(null)]
    [TestCase("")]
    public void TryGet_Null_Or_Empty_Id_Returns_False(string id)
    {
        UnitDB.Register("knight", _def);

        Assert.IsFalse(UnitDB.TryGet(id, out var found));
        Assert.IsNull(found);
    }

    [Test]
    public void Get_Unknown_Id_Logs_Error_And_Returns_Null()
    {
        UnitDB.Register("knight", _def);
        LogAssert.Expect(LogType.Error, "Unit not found: dragon");

        Assert.IsNull(UnitDB.Get("dragon"));
    }

    [Test]
    public void Reset_Clears_Registered_Definitions()
    {
        UnitDB.Register("knight", _def);
        UnitDB.Reset();
        UnitDB.Register("other", _def); // lookup recreated empty by Register

        Assert.IsFalse(UnitDB.TryGet("knight", out _));
        Assert.IsTrue(UnitDB.TryGet("other", out _));
    }
}
