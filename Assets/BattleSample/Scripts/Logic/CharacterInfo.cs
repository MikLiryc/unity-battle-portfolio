using System;

namespace BattleCommon
{
    public class CharacterInfo
    {
        public int UnitId { get; set; }
        public string Name { get; set; }

        public int CurrentMaxHealthPoint { get; set; }
        public int CurrentHealthPoint { get; set; }

        public int Attack { get; set; }

        // 확률, 보정값은 만분율 (10000 = 100%)
        public int HitRate { get; set; }            // 명중률
        public int Evasion { get; set; }            // 회피
        public int DamageReduction { get; set; }    // 피해 감소
        public int CriticalRate { get; set; }       // 치명타 확률
        public int CriticalPower { get; set; }      // 치명타 배율
        public int StrongSkillRate { get; set; }    // 강스킬 발동 확률

        public SkillData NormalSkill { get; set; }
        public SkillData StrongSkill { get; set; }

        public bool IsDead => CurrentHealthPoint <= 0;

        public CharacterInfo()
        {
        }

        // 엔진은 받은 정보를 직접 안 바꾸고 복사본으로 진행
        public CharacterInfo(CharacterInfo other)
        {
            UnitId = other.UnitId;
            Name = other.Name;
            CurrentMaxHealthPoint = other.CurrentMaxHealthPoint;
            CurrentHealthPoint = other.CurrentHealthPoint;
            Attack = other.Attack;
            HitRate = other.HitRate;
            Evasion = other.Evasion;
            DamageReduction = other.DamageReduction;
            CriticalRate = other.CriticalRate;
            CriticalPower = other.CriticalPower;
            StrongSkillRate = other.StrongSkillRate;
            NormalSkill = new SkillData(other.NormalSkill);
            StrongSkill = new SkillData(other.StrongSkill);
        }

        public void UpdateCharacterHealthPoint(int healthPoint)
        {
            CurrentHealthPoint = Math.Clamp(healthPoint, 0, CurrentMaxHealthPoint);
        }
    }

    public class SkillData
    {
        public int SkillId { get; set; }
        public int SkillPower { get; set; }     // 스킬 계수 (만분율, 12000 = 공격력의 120%)
        public int ActionCount { get; set; }    // 타격 횟수

        public SkillData()
        {
        }

        public SkillData(SkillData other)
        {
            SkillId = other.SkillId;
            SkillPower = other.SkillPower;
            ActionCount = other.ActionCount;
        }
    }
}
