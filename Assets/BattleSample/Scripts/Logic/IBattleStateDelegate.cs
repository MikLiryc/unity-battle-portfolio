using System;

namespace BattleCommon
{
    /// <summary>
    /// 엔진 단계가 끝날 때마다 불리는 델리게이트
    /// </summary>
    public interface IBattleStateDelegate
    {
        // 스킬 정해짐 (callback 부르면 첫 타격 계산)
        void AssignNextActionCallbackFromDetermineNextSkill(SkillInfo skillInfo, Action callback);

        // 같은 스킬에 남은 타격 있음 (callback 부르면 다음 타격 계산)
        void AssignNextActionCallbackFromDetermineNextAction(Action callback);

        // 스킬의 모든 타격 끝남 (callback 부르면 다음 스킬 선정)
        void AssignNextSkillCallback(AttackResult attackResult, Action callback);

        // 타격 하나 계산함
        void ExitDoActionState(ActionResultInfo res);

        // 전투 끝남 (이후 콜백 없음)
        void ExitGameOverState(BattleReport battleReport);
    }
}
