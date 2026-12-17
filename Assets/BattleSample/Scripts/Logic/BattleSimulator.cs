using System;

namespace BattleCommon
{
    public class BattleSimulator : IBattleStateDelegate
    {
        private Action _nextCallback;

        public BattleReport BattleReport { get; private set; }

        public static BattleReport Simulate(int randomSeed, CharacterInfo allyInfo, CharacterInfo enemyInfo)
        {
            var simulator = new BattleSimulator();
            var engine = new BattleEngine(randomSeed, simulator);
            engine.Run(allyInfo, enemyInfo);

            // 콜백 안에서 바로 다음 콜백을 부르면 호출 스택이 계속 깊어지기 때문에 보관했다가 반복문에서 호출
            while (simulator._nextCallback != null)
            {
                var callback = simulator._nextCallback;
                simulator._nextCallback = null;
                callback.Invoke();
            }

            return simulator.BattleReport;
        }

        #region IBattleStateDelegate
        void IBattleStateDelegate.AssignNextActionCallbackFromDetermineNextSkill(SkillInfo skillInfo, Action callback)
        {
            _nextCallback = callback;
        }

        void IBattleStateDelegate.AssignNextActionCallbackFromDetermineNextAction(Action callback)
        {
            _nextCallback = callback;
        }

        void IBattleStateDelegate.AssignNextSkillCallback(AttackResult attackResult, Action callback)
        {
            _nextCallback = callback;
        }

        void IBattleStateDelegate.ExitDoActionState(ActionResultInfo res)
        {
        }

        void IBattleStateDelegate.ExitGameOverState(BattleReport battleReport)
        {
            _nextCallback = null;
            BattleReport = battleReport;
        }
        #endregion
    }
}
