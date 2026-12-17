#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using BattleCommon;
using UnityEngine;
using CharacterInfo = BattleCommon.CharacterInfo;

public static class BattleResultVerifier
{
    // 다른 항목 수 반환
    public static int Verify(FinishBattleResponse serverResult, BattleReport clientReport)
    {
        var mismatchCount = 0;
        mismatchCount += LogComparison("전투 결과", serverResult.BattleResult, clientReport.BattleResult);
        mismatchCount += LogComparison("시드", serverResult.RandomSeed, clientReport.RandomSeed);
        mismatchCount += LogComparison("턴 수", serverResult.TurnCount, clientReport.TurnCount);
        mismatchCount += CompareCharacterInfo("아군", serverResult.AllyInfo, clientReport.AllyInfo);
        mismatchCount += CompareCharacterInfo("적군", serverResult.EnemyInfo, clientReport.EnemyInfo);

        Debug.Log($"===== BattleResultVerifier - Seed : [ {clientReport.RandomSeed} ] mismatch count : [ {mismatchCount} ]");
        return mismatchCount;
    }

    private static int CompareCharacterInfo(string side, CharacterInfo serverInfo, CharacterInfo clientInfo)
    {
        var mismatchCount = 0;
        mismatchCount += LogComparison($"{side} 최대 체력", serverInfo.CurrentMaxHealthPoint, clientInfo.CurrentMaxHealthPoint);
        mismatchCount += LogComparison($"{side} 현재 체력", serverInfo.CurrentHealthPoint, clientInfo.CurrentHealthPoint);
        mismatchCount += LogComparison($"{side} 공격력", serverInfo.Attack, clientInfo.Attack);
        mismatchCount += LogComparison($"{side} 회피", serverInfo.Evasion, clientInfo.Evasion);
        mismatchCount += LogComparison($"{side} 피해 감소", serverInfo.DamageReduction, clientInfo.DamageReduction);
        mismatchCount += LogComparison($"{side} 명중률", serverInfo.HitRate, clientInfo.HitRate);
        mismatchCount += LogComparison($"{side} 치명타 확률", serverInfo.CriticalRate, clientInfo.CriticalRate);
        return mismatchCount;
    }

    // 같으면 0, 다르면 오류 로그 남기고 1
    private static int LogComparison<T>(string label, T serverValue, T clientValue)
    {
        if (EqualityComparer<T>.Default.Equals(serverValue, clientValue))
        {
            return 0;
        }

        Debug.LogError($"서버 {label} : [ {serverValue} ] != 클라이언트 {label} : [ {clientValue} ]");
        return 1;
    }
}
#endif
