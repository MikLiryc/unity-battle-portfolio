using System;
using BattleCommon;
using NUnit.Framework;

public class XorShiftRandomTests
{
    [Test]
    public void SameSeed_ProducesSameSequence()
    {
        var a = new XorShiftRandom(12345);
        var b = new XorShiftRandom(12345);

        for (int i = 0; i < 1000; i++)
        {
            Assert.AreEqual(b.NextUInt(), a.NextUInt(), $"index [ {i} ]");
        }
    }

    [Test]
    public void KnownSequence_IsStableAcrossRuntimes()
    {
        // xorshift32 (13, 17, 5)에서 시드 1의 첫 값은 270369
        // 런타임이 바뀌어도 이 값이 같아야 서버, 클라이언트 전투가 같게 흘러감
        var random = new XorShiftRandom(1);
        Assert.AreEqual(270369u, random.NextUInt());
    }

    [Test]
    public void ZeroSeed_DoesNotGetStuck()
    {
        var random = new XorShiftRandom(0);
        Assert.AreNotEqual(0u, random.NextUInt());
    }

    [Test]
    public void Next_StaysInRange()
    {
        var random = new XorShiftRandom(7);
        for (int i = 0; i < 10000; i++)
        {
            int value = random.Next(10);
            Assert.GreaterOrEqual(value, 0);
            Assert.Less(value, 10);
        }
    }

    [Test]
    public void Next_ThrowsOnNonPositiveMax()
    {
        var random = new XorShiftRandom(7);
        Assert.Throws<ArgumentOutOfRangeException>(() => random.Next(0));
    }

    [TestCase(10000, true)]
    [TestCase(0, false)]
    public void CheckRate_AlwaysOrNever(int rate, bool expected)
    {
        var random = new XorShiftRandom(3);
        for (int i = 0; i < 1000; i++)
        {
            Assert.AreEqual(expected, random.CheckRate(rate));
        }
    }
}
