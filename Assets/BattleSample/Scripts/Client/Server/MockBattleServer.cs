using BattleCommon;
using Newtonsoft.Json;
using UnityEngine;
using CharacterInfo = BattleCommon.CharacterInfo;

public class StartBattleResponse
{
    public int RandomSeed { get; set; }
    public CharacterInfo AllyInfo { get; set; }
    public CharacterInfo EnemyInfo { get; set; }
}

public class FinishBattleResponse
{
    public int RandomSeed { get; set; }
    public int TurnCount { get; set; }
    public E_BATTLE_RESULT BattleResult { get; set; }
    public CharacterInfo AllyInfo { get; set; }
    public CharacterInfo EnemyInfo { get; set; }
}

public class MockBattleServer : MonoBehaviour
{
    // 서버 쪽 캐릭터 정보는 불일치 시연용 응답(battle_legacy_float.json)에만 있음
    // 서버가 소수 계수를 만분율로 바꿀 때 float 곱셈 결과를 잘라서 클라이언트와 다른 값으로 계산하는 상황
    private class ServerBattleData : StartBattleResponse
    {
        public CharacterInfo ServerAllyInfo { get; set; }
        public CharacterInfo ServerEnemyInfo { get; set; }
    }

    [Header("[ Mock Response ]")]
    [SerializeField] private TextAsset _startBattleResponseJson;

    private StartBattleResponse _lastStartBattleResponse;

    public StartBattleResponse RequestStartBattle()
    {
        _lastStartBattleResponse = JsonConvert.DeserializeObject<StartBattleResponse>(_startBattleResponseJson.text);
        Debug.Log($"===== MockBattleServer RequestStartBattle - Seed : [ {_lastStartBattleResponse.RandomSeed} ]");
        return _lastStartBattleResponse;
    }

    // 재경기: 같은 캐릭터에 시드만 변경
    public StartBattleResponse RequestRestartBattle()
    {
        var response = JsonConvert.DeserializeObject<StartBattleResponse>(_startBattleResponseJson.text);
        response.RandomSeed = _lastStartBattleResponse.RandomSeed + 1;
        _lastStartBattleResponse = response;

        Debug.Log($"===== MockBattleServer RequestRestartBattle - Seed : [ {response.RandomSeed} ]");
        return response;
    }

    // 전투 종료: 서버는 클라이언트 연출과 상관없이 같은 엔진으로 계산한 결과를 줌
    public FinishBattleResponse RequestFinishBattle()
    {
        // 엔진이 캐릭터 체력을 바꾸기 때문에 응답 새로 읽음
        var serverBattleData = JsonConvert.DeserializeObject<ServerBattleData>(_startBattleResponseJson.text);
        var allyInfo = serverBattleData.ServerAllyInfo ?? serverBattleData.AllyInfo;
        var enemyInfo = serverBattleData.ServerEnemyInfo ?? serverBattleData.EnemyInfo;

        var battleReport = BattleSimulator.Simulate(_lastStartBattleResponse.RandomSeed, allyInfo, enemyInfo);
        Debug.Log($"===== MockBattleServer RequestFinishBattle - Seed : [ {battleReport.RandomSeed} ] result : [ {battleReport.BattleResult} ] turn : [ {battleReport.TurnCount} ]");

        return new FinishBattleResponse
        {
            RandomSeed = battleReport.RandomSeed,
            TurnCount = battleReport.TurnCount,
            BattleResult = battleReport.BattleResult,
            AllyInfo = battleReport.AllyInfo,
            EnemyInfo = battleReport.EnemyInfo,
        };
    }
}
