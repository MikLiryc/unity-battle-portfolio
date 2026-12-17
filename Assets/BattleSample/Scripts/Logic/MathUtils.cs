using System;

namespace BattleCommon
{
    public static class MathUtils
    {
        // 만분율 100%
        public const int RATE_ONE = 10000;

        // 소수 보정값 1.2를 12000으로 변환 (데이터 읽을 때 한 번만 호출)
        public static int ToRate(double value)
        {
            // 0.57 * 10000 = 5699.999999999999 처럼 오차가 생기기 때문에 반올림 후 정수화
            return (int)Round(value * RATE_ONE, 0);
        }

        // value * rate / 10000 버림 (음수는 안 들어온다고 가정)
        public static int MultiplyRateFloor(int value, int rate)
        {
            return (int)((long)value * rate / RATE_ONE);
        }

        // value * rate / 10000 올림 (음수는 안 들어온다고 가정)
        public static int MultiplyRateCeil(int value, int rate)
        {
            var product = (long)value * rate;
            return (int)((product + RATE_ONE - 1) / RATE_ONE);
        }

        // .NET 기본 반올림은 ToEven이라 2.5가 2가 되기 때문에 서버와 같은 AwayFromZero 사용
        public static double Round(double value, int digits)
        {
            return Math.Round(value, digits, MidpointRounding.AwayFromZero);
        }
    }
}
