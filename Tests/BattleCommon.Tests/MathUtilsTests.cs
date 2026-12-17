using System;
using BattleCommon;
using NUnit.Framework;

public class MathUtilsTests
{
    [TestCase(2.5, 3)]
    [TestCase(3.5, 4)]
    [TestCase(-2.5, -3)]
    [TestCase(2.4, 2)]
    public void Round_MidpointGoesAwayFromZero(double value, double expected)
    {
        Assert.AreEqual(expected, MathUtils.Round(value, 0));
    }

    [Test]
    public void Round_DiffersFromDefaultBankersRounding()
    {
        // .NET 기본 반올림은 2.5가 2가 되기 때문에 서버와 다른 함수를 쓰면 여기서 결과가 갈림
        Assert.AreEqual(2, Math.Round(2.5));
        Assert.AreEqual(3, MathUtils.Round(2.5, 0));
    }

    [TestCase(1.2, 12000)]
    [TestCase(0.15, 1500)]
    [TestCase(0.57, 5700)]
    [TestCase(0.0001, 1)]
    [TestCase(0, 0)]
    public void ToRate_ConvertsOnceToTenThousandths(double value, int expected)
    {
        Assert.AreEqual(expected, MathUtils.ToRate(value));
    }

    [TestCase(1234, 12000, 1480)]   // 1480.8 -> 1480
    [TestCase(100, 10000, 100)]
    [TestCase(1, 9999, 0)]
    public void MultiplyRateFloor_TruncatesFraction(int value, int rate, int expected)
    {
        Assert.AreEqual(expected, MathUtils.MultiplyRateFloor(value, rate));
    }

    [TestCase(1234, 7000, 864)]     // 863.8 -> 864
    [TestCase(100, 10000, 100)]
    [TestCase(1, 1, 1)]
    [TestCase(0, 5000, 0)]
    public void MultiplyRateCeil_RoundsFractionUp(int value, int rate, int expected)
    {
        Assert.AreEqual(expected, MathUtils.MultiplyRateCeil(value, rate));
    }

    [Test]
    public void MultiplyRate_DoesNotOverflowOnLargeValues()
    {
        // int끼리 곱하면 21억을 넘어서 오버플로가 나기 때문에 long으로 계산하는지 확인
        Assert.AreEqual(3000000, MathUtils.MultiplyRateFloor(1000000, 30000));
    }
}
