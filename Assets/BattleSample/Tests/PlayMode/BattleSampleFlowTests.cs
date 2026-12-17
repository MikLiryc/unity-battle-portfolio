using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BattleCommon;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using CharacterInfo = BattleCommon.CharacterInfo;

public class BattleSampleFlowTests
{
    private const string SCENE_NAME = "BattleSample";
    private const string MOCK_RESPONSE_PATH = "BattleSample/MockResponses/battle_normal.json";     // Application.dataPath 기준
    private const string LEGACY_MOCK_RESPONSE_PATH = "BattleSample/MockResponses/battle_legacy_float.json";
    private const float TIME_SCALE = 4f;
    private const float RESULT_WAIT_SECONDS = 90f;          // 실제 시간 기준

    // 목업 서버 응답과 같은 모양 (StartBattleResponse는 Assembly-CSharp에 있어서 테스트 어셈블리에서 참조 못함)
    private class StartBattleResponseData
    {
        public int RandomSeed { get; set; }
        public CharacterInfo AllyInfo { get; set; }
        public CharacterInfo EnemyInfo { get; set; }
        public CharacterInfo ServerEnemyInfo { get; set; }     // 불일치 시연용 응답에만 있음
    }

    // 저장된 결과 로그 모양 (서버 결과도 BattleReport와 항목이 같음)
    private class BattleResultLogData
    {
        public BattleReport ServerResult { get; set; }
        public BattleReport ClientResult { get; set; }
    }

    private readonly List<string> _ignoredEventLogs = new();
    private float _originTimeScale;

    [SetUp]
    public void SetUp()
    {
        _ignoredEventLogs.Clear();
        _originTimeScale = Time.timeScale;
        Application.logMessageReceived += OnLogMessageReceived;
    }

    [TearDown]
    public void TearDown()
    {
        Application.logMessageReceived -= OnLogMessageReceived;
        Time.timeScale = _originTimeScale;
    }

    [UnityTest]
    [Timeout(240000)]
    public IEnumerator BattleAndRematch_ReachResultPopup_SameAsSimulator()
    {
        SceneManager.LoadScene(SCENE_NAME);
        yield return null;
        Time.timeScale = TIME_SCALE;

        var resultPopupGO = GameObject.Find("UI").transform.Find("UIPopupBattleResult").gameObject;
        var randomSeed = LoadMockResponse().RandomSeed;

        yield return WaitUntilResultPopupOpens(resultPopupGO);
        AssertResultDescription(resultPopupGO, randomSeed);

        // 재경기: 목업 서버는 같은 캐릭터에 시드만 +1 해서 줌
        ClickRematchButton(resultPopupGO);

        yield return WaitUntilResultPopupOpens(resultPopupGO);
        AssertResultDescription(resultPopupGO, randomSeed + 1);

        Assert.IsEmpty(_ignoredEventLogs, string.Join("\n", _ignoredEventLogs));
    }

    [UnityTest]
    [Timeout(300000)]
    public IEnumerator SkipBattle_ReachResultPopup_SameAsSimulator()
    {
        SceneManager.LoadScene(SCENE_NAME);
        yield return null;
        Time.timeScale = TIME_SCALE;

        var uiTransform = GameObject.Find("UI").transform;
        var resultPopupGO = uiTransform.Find("UIPopupBattleResult").gameObject;
        var panelTransform = uiTransform.Find("UIPanelBattle");
        var skillInfoGO = panelTransform.Find("SkillInfo").gameObject;
        var skillInfoText = panelTransform.Find("SkillInfo/Text").GetComponent<Text>();
        var allyHealthPointText = panelTransform.Find("AllyHealthPointBar/HealthPointText").GetComponent<Text>();
        var enemyHealthPointText = panelTransform.Find("EnemyHealthPointBar/HealthPointText").GetComponent<Text>();
        var allyDamageGO = panelTransform.Find("AllyDamage").gameObject;
        var enemyDamageGO = panelTransform.Find("EnemyDamage").gameObject;
        var battleSceneController = GameObject.Find("BattleSceneController").GetComponent("BattleSceneController");
        var response = LoadMockResponse();
        var randomSeed = response.RandomSeed;

        // 1. 두 번째 스킬(적 턴) 준비 자세, 첫 타격 콜백 남아있음
        yield return WaitForCondition(() => skillInfoGO.activeSelf && skillInfoText.text.StartsWith(response.EnemyInfo.Name), "enemy skill ready");
        yield return SkipAndAssertResult(battleSceneController, panelTransform, resultPopupGO, randomSeed);

        // 2. 재경기 첫 타격 직후, 남은 타격이나 다음 스킬 콜백 남아있음
        ClickRematchButton(resultPopupGO);
        yield return WaitForCondition(() => allyDamageGO.activeSelf || enemyDamageGO.activeSelf, "first damage");
        yield return SkipAndAssertResult(battleSceneController, panelTransform, resultPopupGO, randomSeed + 1);

        // 3. 재경기가 전투 상태로 들어간 직후 (대치 장면)
        ClickRematchButton(resultPopupGO);
        yield return WaitForCondition(() => GetBattleSceneState(battleSceneController) == "Battle", "battle state");
        yield return SkipAndAssertResult(battleSceneController, panelTransform, resultPopupGO, randomSeed + 2);

        // 4. 마지막 타격 직후, 전투는 끝났고 스킬 연출만 남아있음
        ClickRematchButton(resultPopupGO);
        yield return WaitForCondition(() => allyHealthPointText.text.StartsWith("0 /") || enemyHealthPointText.text.StartsWith("0 /"), "last hit");
        yield return SkipAndAssertResult(battleSceneController, panelTransform, resultPopupGO, randomSeed + 3);

        Assert.IsEmpty(_ignoredEventLogs, string.Join("\n", _ignoredEventLogs));
    }

    [UnityTest]
    [Timeout(240000)]
    public IEnumerator LegacyFloatResponse_VerifierLogsMismatch()
    {
        var legacyResponseJson = new TextAsset(File.ReadAllText(Path.Combine(Application.dataPath, LEGACY_MOCK_RESPONSE_PATH)));

        // sceneLoaded는 Awake 다음, Start 전에 불리기 때문에 여기서 전투 시작 요청 전에 목업 응답 교체
        UnityAction<Scene, LoadSceneMode> onSceneLoaded = (scene, mode) =>
        {
            var mockBattleServer = GameObject.Find("MockBattleServer").GetComponent("MockBattleServer");
            mockBattleServer.GetType().GetField("_startBattleResponseJson", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(mockBattleServer, legacyResponseJson);
        };
        SceneManager.sceneLoaded += onSceneLoaded;
        SceneManager.LoadScene(SCENE_NAME);
        yield return null;
        SceneManager.sceneLoaded -= onSceneLoaded;
        Time.timeScale = TIME_SCALE;

        var resultPopupGO = GameObject.Find("UI").transform.Find("UIPopupBattleResult").gameObject;
        var battleSceneController = GameObject.Find("BattleSceneController").GetComponent("BattleSceneController");

        // 결과 로그 저장도 켜서 두 결과가 파일에 남는지 같이 확인
        battleSceneController.GetType().GetField("_isSaveBattleLog", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(battleSceneController, true);
        var logFolderPath = Path.Combine(Path.GetDirectoryName(Application.dataPath), "BattleResultLogs");
        var oldLogFilePaths = Directory.Exists(logFolderPath) ? Directory.GetFiles(logFolderPath) : new string[0];

        // 시뮬레이터가 캐릭터 체력을 바꾸기 때문에 서버, 클라이언트 계산마다 응답 새로 읽음
        var clientResponse = LoadMockResponse(LEGACY_MOCK_RESPONSE_PATH);
        var clientReport = BattleSimulator.Simulate(clientResponse.RandomSeed, clientResponse.AllyInfo, clientResponse.EnemyInfo);
        var serverResponse = LoadMockResponse(LEGACY_MOCK_RESPONSE_PATH);
        var serverReport = BattleSimulator.Simulate(serverResponse.RandomSeed, serverResponse.AllyInfo, serverResponse.ServerEnemyInfo);

        // 이 시드에서는 아군 남은 체력만 1 차이
        LogAssert.Expect(LogType.Error, $"서버 아군 현재 체력 : [ {serverReport.AllyInfo.CurrentHealthPoint} ] != 클라이언트 아군 현재 체력 : [ {clientReport.AllyInfo.CurrentHealthPoint} ]");

        yield return WaitForCondition(() => GetBattleSceneState(battleSceneController) == "Battle", "battle state");
        battleSceneController.SendMessage("SkipToResult");
        yield return WaitUntilResultPopupOpens(resultPopupGO);

        var newLogFilePaths = Directory.GetFiles(logFolderPath).Except(oldLogFilePaths).ToArray();
        Assert.AreEqual(1, newLogFilePaths.Length, "One battle result log should be saved.");
        var battleResultLog = JsonConvert.DeserializeObject<BattleResultLogData>(File.ReadAllText(newLogFilePaths[0]));
        Assert.AreEqual(serverReport.AllyInfo.CurrentHealthPoint, battleResultLog.ServerResult.AllyInfo.CurrentHealthPoint);
        Assert.AreEqual(clientReport.AllyInfo.CurrentHealthPoint, battleResultLog.ClientResult.AllyInfo.CurrentHealthPoint);
        File.Delete(newLogFilePaths[0]);
    }

    private void OnLogMessageReceived(string condition, string stackTrace, LogType type)
    {
        if (type == LogType.Warning && condition.Contains("ignored"))
        {
            _ignoredEventLogs.Add(condition);
        }
    }

    private static IEnumerator SkipAndAssertResult(Component battleSceneController, Transform panelTransform, GameObject resultPopupGO, int randomSeed)
    {
        Assert.AreEqual("Battle", GetBattleSceneState(battleSceneController), "Skip should start in battle state.");
        battleSceneController.SendMessage("SkipToResult");
        Assert.AreEqual("Result", GetBattleSceneState(battleSceneController));

        var battleReport = SimulateMockResponse(randomSeed);
        Assert.AreEqual(GetHealthPointMessage(battleReport.AllyInfo), panelTransform.Find("AllyHealthPointBar/HealthPointText").GetComponent<Text>().text);
        Assert.AreEqual(GetHealthPointMessage(battleReport.EnemyInfo), panelTransform.Find("EnemyHealthPointBar/HealthPointText").GetComponent<Text>().text);
        Assert.IsFalse(panelTransform.Find("SkillInfo").gameObject.activeSelf, "Skill info should be hidden after skip.");
        Assert.IsFalse(panelTransform.Find("AllyDamage").gameObject.activeSelf, "Ally damage should be hidden after skip.");
        Assert.IsFalse(panelTransform.Find("EnemyDamage").gameObject.activeSelf, "Enemy damage should be hidden after skip.");

        yield return WaitUntilResultPopupOpens(resultPopupGO);
        AssertResultDescription(resultPopupGO, randomSeed);
    }

    private static void ClickRematchButton(GameObject resultPopupGO)
    {
        resultPopupGO.transform.Find("Window/RematchButton").GetComponent<Button>().onClick.Invoke();
        Assert.IsFalse(resultPopupGO.activeSelf, "Result popup should close on rematch.");
    }

    private static string GetBattleSceneState(Component battleSceneController)
    {
        var stateField = battleSceneController.GetType().GetField("_currentBattleSceneState", BindingFlags.Instance | BindingFlags.NonPublic);
        return stateField.GetValue(battleSceneController).ToString();
    }

    private static IEnumerator WaitUntilResultPopupOpens(GameObject resultPopupGO)
    {
        yield return WaitForCondition(() => resultPopupGO.activeSelf, "result popup");
    }

    private static IEnumerator WaitForCondition(Func<bool> condition, string description)
    {
        var limitTime = Time.realtimeSinceStartup + RESULT_WAIT_SECONDS;
        while (!condition())
        {
            if (Time.realtimeSinceStartup > limitTime)
            {
                Assert.Fail($"[ {description} ] did not happen in {RESULT_WAIT_SECONDS} seconds.");
            }

            yield return null;
        }
    }

    private static void AssertResultDescription(GameObject resultPopupGO, int randomSeed)
    {
        var battleReport = SimulateMockResponse(randomSeed);
        var allyInfo = battleReport.AllyInfo;
        var enemyInfo = battleReport.EnemyInfo;

        var description = resultPopupGO.transform.Find("Window/Description").GetComponent<Text>().text;
        StringAssert.StartsWith($"Turn {battleReport.TurnCount}   Seed {randomSeed}", description);
        StringAssert.Contains($"{allyInfo.Name}  HP {GetHealthPointMessage(allyInfo)}", description);
        StringAssert.Contains($"{enemyInfo.Name}  HP {GetHealthPointMessage(enemyInfo)}", description);

        Debug.Log($"===== Result checked - Seed : [ {randomSeed} ] result : [ {battleReport.BattleResult} ] turn : [ {battleReport.TurnCount} ]");
    }

    private static BattleReport SimulateMockResponse(int randomSeed)
    {
        // 시뮬레이터가 캐릭터 체력을 바꾸기 때문에 응답 매번 새로 읽음
        var response = LoadMockResponse();
        return BattleSimulator.Simulate(randomSeed, response.AllyInfo, response.EnemyInfo);
    }

    private static string GetHealthPointMessage(CharacterInfo characterInfo)
    {
        return $"{characterInfo.CurrentHealthPoint} / {characterInfo.CurrentMaxHealthPoint}";
    }

    private static StartBattleResponseData LoadMockResponse(string mockResponsePath = MOCK_RESPONSE_PATH)
    {
        var json = File.ReadAllText(Path.Combine(Application.dataPath, mockResponsePath));
        return JsonConvert.DeserializeObject<StartBattleResponseData>(json);
    }
}
