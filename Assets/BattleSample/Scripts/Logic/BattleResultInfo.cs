using System.Collections.Generic;

namespace BattleCommon
{
    #region Enums
    public enum E_BATTLE_RESULT
    {
        NONE = 0,
        ALLY_WIN,
        ENEMY_WIN,
        DRAW,
    }

    public enum E_HIT_TYPE
    {
        NONE = 0,
        MISS,
        NORMAL,
        CRITICAL,
    }
    #endregion

    public class SkillInfo
    {
        public int SkillId { get; set; }
        public bool IsAlly { get; set; }
        public bool IsSuccessSkill { get; set; }    // 강스킬 발동 성공 여부 (실패면 일반 스킬)

        public SkillInfo()
        {
        }

        public SkillInfo(int skillId, bool isAlly, bool isSuccessSkill)
        {
            SkillId = skillId;
            IsAlly = isAlly;
            IsSuccessSkill = isSuccessSkill;
        }
    }

    public class ActionResultInfo
    {
        public string AttackerName { get; set; }
        public bool IsAllyCharacter { get; set; }
        public int ActionOrder { get; set; }
        public E_HIT_TYPE HitType { get; set; }
        public int Damage { get; set; }
        public int DefenderHealthPoint { get; set; }    // 타격 후 남은 체력
    }

    public class AttackResult
    {
        public SkillInfo SkillInfo { get; set; }
        public List<ActionResultInfo> ActionInfoList { get; set; } = new();

        public AttackResult()
        {
        }

        public AttackResult(SkillInfo skillInfo)
        {
            SkillInfo = skillInfo;
        }
    }

    public class BattleReport
    {
        public int RandomSeed { get; set; }
        public int TurnCount { get; set; }
        public E_BATTLE_RESULT BattleResult { get; set; }
        public CharacterInfo AllyInfo { get; set; }
        public CharacterInfo EnemyInfo { get; set; }

        public BattleReport()
        {
        }

        public BattleReport(int randomSeed, int turnCount, E_BATTLE_RESULT battleResult, CharacterInfo allyInfo, CharacterInfo enemyInfo)
        {
            RandomSeed = randomSeed;
            TurnCount = turnCount;
            BattleResult = battleResult;
            AllyInfo = new CharacterInfo(allyInfo);
            EnemyInfo = new CharacterInfo(enemyInfo);
        }
    }
}
