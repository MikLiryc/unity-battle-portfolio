using System;

namespace BattleCommon
{
    public enum E_BATTLE_ENGINE_STATE
    {
        NONE = 0,
        INIT,
        DETERMINE_NEXT_SKILL,
        DETERMINE_NEXT_ACTION,
        DO_ACTION,
        GAME_OVER,
    }

    public class BattleEngine
    {
        public const int MAX_TURN = 30;

        private readonly XorShiftRandom _random;
        private readonly IBattleStateDelegate _stateDelegate;

        private CharacterInfo _allyInfo;
        private CharacterInfo _enemyInfo;

        private SkillData _currentSkillData;
        private AttackResult _currentAttackResult;
        private int _remainActionCount;

        public int RandomSeed { get; }
        public int TurnCount { get; private set; }
        public E_BATTLE_ENGINE_STATE CurrentState { get; private set; }

        public BattleEngine(int randomSeed, IBattleStateDelegate stateDelegate)
        {
            RandomSeed = randomSeed;
            _random = new XorShiftRandom(randomSeed);
            _stateDelegate = stateDelegate;
        }

        public void Run(CharacterInfo allyInfo, CharacterInfo enemyInfo)
        {
            CurrentState = E_BATTLE_ENGINE_STATE.INIT;

            _allyInfo = new CharacterInfo(allyInfo);
            _enemyInfo = new CharacterInfo(enemyInfo);
            TurnCount = 0;

            DetermineNextSkill();
        }

        #region States
        private void DetermineNextSkill()
        {
            CurrentState = E_BATTLE_ENGINE_STATE.DETERMINE_NEXT_SKILL;

            if (TurnCount >= MAX_TURN)
            {
                GameOver(E_BATTLE_RESULT.DRAW);
                return;
            }

            TurnCount++;

            // 아군 선공, 한 턴씩 번갈아 행동
            bool isAllyTurn = TurnCount % 2 == 1;
            var attacker = isAllyTurn ? _allyInfo : _enemyInfo;

            // 강스킬 발동(실패 시 일반 스킬)
            var isSuccessSkill = _random.CheckRate(attacker.StrongSkillRate);
            _currentSkillData = isSuccessSkill ? attacker.StrongSkill : attacker.NormalSkill;
            _remainActionCount = _currentSkillData.ActionCount;

            var skillInfo = new SkillInfo(_currentSkillData.SkillId, isAllyTurn, isSuccessSkill);
            _currentAttackResult = new AttackResult(skillInfo);

            _stateDelegate.AssignNextActionCallbackFromDetermineNextSkill(skillInfo, DoAction);
        }

        private void DetermineNextAction()
        {
            CurrentState = E_BATTLE_ENGINE_STATE.DETERMINE_NEXT_ACTION;

            if (_remainActionCount > 0)
            {
                _stateDelegate.AssignNextActionCallbackFromDetermineNextAction(DoAction);
                return;
            }

            _stateDelegate.AssignNextSkillCallback(_currentAttackResult, DetermineNextSkill);
        }

        private void DoAction()
        {
            CurrentState = E_BATTLE_ENGINE_STATE.DO_ACTION;

            var skillInfo = _currentAttackResult.SkillInfo;
            var attacker = skillInfo.IsAlly ? _allyInfo : _enemyInfo;
            var defender = skillInfo.IsAlly ? _enemyInfo : _allyInfo;

            int actionOrder = _currentSkillData.ActionCount - _remainActionCount;
            _remainActionCount--;

            var hitType = DetermineHitType(attacker, defender);
            var damage = CalculateDamage(attacker, defender, _currentSkillData, hitType);
            defender.UpdateCharacterHealthPoint(defender.CurrentHealthPoint - damage);

            var res = new ActionResultInfo
            {
                AttackerName = attacker.Name,
                IsAllyCharacter = skillInfo.IsAlly,
                ActionOrder = actionOrder,
                HitType = hitType,
                Damage = damage,
                DefenderHealthPoint = defender.CurrentHealthPoint,
            };
            _currentAttackResult.ActionInfoList.Add(res);
            _stateDelegate.ExitDoActionState(res);

            if (defender.IsDead)
            {
                GameOver(skillInfo.IsAlly ? E_BATTLE_RESULT.ALLY_WIN : E_BATTLE_RESULT.ENEMY_WIN);
                return;
            }

            DetermineNextAction();
        }

        private void GameOver(E_BATTLE_RESULT battleResult)
        {
            CurrentState = E_BATTLE_ENGINE_STATE.GAME_OVER;

            var battleReport = new BattleReport(RandomSeed, TurnCount, battleResult, _allyInfo, _enemyInfo);
            _stateDelegate.ExitGameOverState(battleReport);
        }
        #endregion

        #region Calculation
        private E_HIT_TYPE DetermineHitType(CharacterInfo attacker, CharacterInfo defender)
        {
            // 난수 꺼내는 순서가 서버와 같아야 하기 때문에 명중 -> 치명타 순서 바꾸지 않음
            if (!_random.CheckRate(attacker.HitRate - defender.Evasion))
            {
                return E_HIT_TYPE.MISS;
            }

            return _random.CheckRate(attacker.CriticalRate) ? E_HIT_TYPE.CRITICAL : E_HIT_TYPE.NORMAL;
        }

        private static int CalculateDamage(CharacterInfo attacker, CharacterInfo defender, SkillData skillData, E_HIT_TYPE hitType)
        {
            if (hitType == E_HIT_TYPE.MISS)
            {
                return 0;
            }

            int damage = MathUtils.MultiplyRateFloor(attacker.Attack, skillData.SkillPower);
            if (hitType == E_HIT_TYPE.CRITICAL)
            {
                damage = MathUtils.MultiplyRateFloor(damage, attacker.CriticalPower);
            }

            // 피해 감소가 100%를 넘어도 음수 배율이 되지 않게 막음
            var remainRate = Math.Max(MathUtils.RATE_ONE - defender.DamageReduction, 0);
            damage = MathUtils.MultiplyRateCeil(damage, remainRate);

            // 맞았으면 최소 1
            return Math.Max(damage, 1);
        }
        #endregion
    }
}
