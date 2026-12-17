using System;
using System.Collections.Generic;
using BattleCommon;
using NUnit.Framework;

public class BattleEngineTests
{
    private const int NORMAL_SKILL_ID = 1;
    private const int STRONG_SKILL_ID = 2;

    private static CharacterInfo CreateCharacter(string name, int healthPoint = 3000, int strongSkillRate = 3000)
    {
        return new CharacterInfo
        {
            UnitId = name == "Ally" ? 1 : 2,
            Name = name,
            CurrentMaxHealthPoint = healthPoint,
            CurrentHealthPoint = healthPoint,
            Attack = 300,
            HitRate = 9500,
            Evasion = 1000,
            DamageReduction = 2000,
            CriticalRate = 2000,
            CriticalPower = 15000,
            StrongSkillRate = strongSkillRate,
            NormalSkill = new SkillData { SkillId = NORMAL_SKILL_ID, SkillPower = 10000, ActionCount = 1 },
            StrongSkill = new SkillData { SkillId = STRONG_SKILL_ID, SkillPower = 12000, ActionCount = 2 },
        };
    }

    private class RecordingDelegate : IBattleStateDelegate
    {
        public readonly List<string> Calls = new();
        public readonly List<SkillInfo> Skills = new();
        public readonly List<ActionResultInfo> Actions = new();
        public BattleReport Report;
        private Action _next;

        public void RunToEnd(BattleEngine engine, CharacterInfo ally, CharacterInfo enemy)
        {
            engine.Run(ally, enemy);
            while (_next != null)
            {
                var callback = _next;
                _next = null;
                callback.Invoke();
            }
        }

        void IBattleStateDelegate.AssignNextActionCallbackFromDetermineNextSkill(SkillInfo skillInfo, Action callback)
        {
            Calls.Add("FromDetermineNextSkill");
            Skills.Add(skillInfo);
            _next = callback;
        }

        void IBattleStateDelegate.AssignNextActionCallbackFromDetermineNextAction(Action callback)
        {
            Calls.Add("FromDetermineNextAction");
            _next = callback;
        }

        void IBattleStateDelegate.AssignNextSkillCallback(AttackResult attackResult, Action callback)
        {
            Calls.Add("NextSkill");
            _next = callback;
        }

        void IBattleStateDelegate.ExitDoActionState(ActionResultInfo res)
        {
            Calls.Add("DoAction");
            Actions.Add(res);
        }

        void IBattleStateDelegate.ExitGameOverState(BattleReport battleReport)
        {
            Calls.Add("GameOver");
            Report = battleReport;
            _next = null;
        }
    }

    [Test]
    public void SameSeed_GivesSameReport()
    {
        var first = BattleSimulator.Simulate(12345, CreateCharacter("Ally"), CreateCharacter("Enemy"));
        var second = BattleSimulator.Simulate(12345, CreateCharacter("Ally"), CreateCharacter("Enemy"));

        Assert.AreEqual(first.BattleResult, second.BattleResult);
        Assert.AreEqual(first.TurnCount, second.TurnCount);
        Assert.AreEqual(first.AllyInfo.CurrentHealthPoint, second.AllyInfo.CurrentHealthPoint);
        Assert.AreEqual(first.EnemyInfo.CurrentHealthPoint, second.EnemyInfo.CurrentHealthPoint);
    }

    [Test]
    public void Run_DoesNotChangeGivenCharacterInfo()
    {
        var ally = CreateCharacter("Ally");
        var enemy = CreateCharacter("Enemy");

        BattleSimulator.Simulate(1, ally, enemy);

        Assert.AreEqual(3000, ally.CurrentHealthPoint);
        Assert.AreEqual(3000, enemy.CurrentHealthPoint);
    }

    [Test]
    public void StrongSkillFails_UsesNormalSkill()
    {
        var recorder = new RecordingDelegate();
        recorder.RunToEnd(new BattleEngine(7, recorder), CreateCharacter("Ally", strongSkillRate: 0), CreateCharacter("Enemy", strongSkillRate: 0));

        for (int i = 0; i < recorder.Skills.Count; i++)
        {
            Assert.IsFalse(recorder.Skills[i].IsSuccessSkill);
            Assert.AreEqual(NORMAL_SKILL_ID, recorder.Skills[i].SkillId);
        }
    }

    [Test]
    public void StrongSkillSucceeds_HitsTwice()
    {
        var recorder = new RecordingDelegate();
        recorder.RunToEnd(new BattleEngine(7, recorder), CreateCharacter("Ally", strongSkillRate: 10000), CreateCharacter("Enemy", strongSkillRate: 10000));

        for (int i = 0; i < recorder.Skills.Count; i++)
        {
            Assert.IsTrue(recorder.Skills[i].IsSuccessSkill);
            Assert.AreEqual(STRONG_SKILL_ID, recorder.Skills[i].SkillId);
        }
        Assert.AreEqual(new[] { "FromDetermineNextSkill", "DoAction", "FromDetermineNextAction", "DoAction" }, recorder.Calls.GetRange(0, 4));
    }

    [Test]
    public void DefenderDies_EndsWithoutNextSkillCallback()
    {
        var recorder = new RecordingDelegate();
        var ally = CreateCharacter("Ally", strongSkillRate: 0);
        ally.HitRate = 20000;   // 회피를 빼도 항상 명중
        recorder.RunToEnd(new BattleEngine(7, recorder), ally, CreateCharacter("Enemy", healthPoint: 1));

        Assert.AreEqual(new[] { "FromDetermineNextSkill", "DoAction", "GameOver" }, recorder.Calls);
        Assert.AreEqual(E_BATTLE_RESULT.ALLY_WIN, recorder.Report.BattleResult);
        Assert.AreEqual(1, recorder.Report.TurnCount);
    }

    [Test]
    public void NobodyHits_EndsInDrawAtMaxTurn()
    {
        var ally = CreateCharacter("Ally");
        var enemy = CreateCharacter("Enemy");
        ally.HitRate = 0;
        enemy.HitRate = 0;

        var report = BattleSimulator.Simulate(99, ally, enemy);

        Assert.AreEqual(E_BATTLE_RESULT.DRAW, report.BattleResult);
        Assert.AreEqual(BattleEngine.MAX_TURN, report.TurnCount);
    }

    [Test]
    public void Damage_UsesRateIntegerFormula()
    {
        // 공격력 300 * 계수 100% = 300, 피해 감소 20% -> 300 * 0.8 = 240 (치명타 없음)
        var recorder = new RecordingDelegate();
        var ally = CreateCharacter("Ally", strongSkillRate: 0);
        ally.HitRate = 20000;
        ally.CriticalRate = 0;
        recorder.RunToEnd(new BattleEngine(5, recorder), ally, CreateCharacter("Enemy", healthPoint: 240));

        Assert.AreEqual(E_HIT_TYPE.NORMAL, recorder.Actions[0].HitType);
        Assert.AreEqual(240, recorder.Actions[0].Damage);
        Assert.AreEqual(0, recorder.Report.EnemyInfo.CurrentHealthPoint);
    }
}
