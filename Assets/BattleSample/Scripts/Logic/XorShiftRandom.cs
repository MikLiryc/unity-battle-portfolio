using System;

namespace BattleCommon
{
    // System.Random은 런타임마다 구현이 다를 수 있기 때문에 xorshift32 직접 구현
    public class XorShiftRandom
    {
        // xorshift는 상태가 0이면 계속 0만 나오기 때문에 시드 0 대신 쓰는 값
        private const uint ZERO_SEED_REPLACEMENT = 1;

        private uint _state;

        public XorShiftRandom(int seed)
        {
            _state = seed == 0 ? ZERO_SEED_REPLACEMENT : (uint)seed;
        }

        public uint NextUInt()
        {
            var x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        public int Next(int max)
        {
            if (max <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(max), $"max [ {max} ] must be positive.");
            }

            return (int)(NextUInt() % (uint)max);
        }

        // 만분율 확률 판정 (10000 이상이면 항상 성공, 0 이하면 항상 실패)
        public bool CheckRate(int rate)
        {
            return Next(MathUtils.RATE_ONE) < rate;
        }
    }
}
