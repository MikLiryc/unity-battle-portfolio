using System;
using BattleCommon;
using Stateless;
using UnityEngine;
#if UNITY_EDITOR
using System.IO;
using Newtonsoft.Json;
using UnityEngine.InputSystem;
#endif
using CharacterInfo = BattleCommon.CharacterInfo;

#region Enums & interfaces & sub-classes
#region Enums
public enum E_BATTLE_STATE_MACHINE_STATE
{
    None,
    Initialize,
    Intro,
    Battle,
    Result,
    Rematch,
    Exit,
}

public enum E_BATTLE_TRIGGER
{
    Initialize,
    EnterIntro,
    EnterBattle,
    EnterResult,
    EnterRestart,
    StartRestart,
    ExitBattle,
    ForceEnterBattle,
}
#endregion

#region Interfaces
// 연출 클래스 -> 씬 컨트롤러
public interface IBattleDirectionHandler
{
    SkillInfo CurrentSkillInfo { get; }
    bool IsGameOver { get; }

    void NextIntroDirection();
    void OnActionEventOccurs();
    void OnSkillEnds();
    void ShowSkillInfo();
    void ShowSkillFailedDirection();
    void ShowResultUI();
    void OnRematchDirectionEnds();
}

// 결과 팝업 -> 씬 컨트롤러
public interface IBattleResultPopupHandler
{
    void RequestRestartBattle();
    void RequestExitBattle();
}
#endregion
#endregion

public class BattleSceneController : MonoBehaviour, IBattleStateDelegate, IBattleDirectionHandler, IBattleResultPopupHandler
{
    [Header("[ Controllers ]")]
    [SerializeField] private BattleDirector _battleDirector;
    [SerializeField] private MockBattleServer _mockBattleServer;

    [Header("[ Units ]")]
    [SerializeField] private BattleUnitController _allyUnitController;
    [SerializeField] private BattleUnitController _enemyUnitController;

    [Header("[ UI ]")]
    [SerializeField] private UIPanelBattle _uiPanel;
    [SerializeField] private UIPopupBattleResult _uiResultPopup;

#if UNITY_EDITOR
    [Header("[ Debug ]")]
    [SerializeField] private bool _isSaveBattleLog = false;     // 전투 끝날 때 서버, 클라이언트 결과 파일로 저장
#endif

    // State machine
    private E_BATTLE_STATE_MACHINE_STATE _currentBattleSceneState = E_BATTLE_STATE_MACHINE_STATE.None;
    private StateMachine<E_BATTLE_STATE_MACHINE_STATE, E_BATTLE_TRIGGER> _stateMachine;

    // Battle
    private StartBattleResponse _startBattleResponse;
    private BattleEngine _battleEngine;
    private BattleReport _battleReport;
    private Action _nextActionCallback;         // 다음 타격 계산 (타격 결과에 따라 전투가 끝날 수도 있음)
    private Action _nextSkillCallback;          // 다음 스킬 선정
    private bool _isShowConfrontation = true;   // 전투 시작 후 첫 스킬 전에만 대치 장면 연출
    private bool _isSkipBattle = false;         // 스킵 중이면 연출 없이 콜백만 연달아 실행

    private int RandomSeed => _startBattleResponse.RandomSeed;
    private CharacterInfo AllyInfo => _startBattleResponse.AllyInfo;
    private CharacterInfo EnemyInfo => _startBattleResponse.EnemyInfo;

    #region IBattleDirectionHandler
    public SkillInfo CurrentSkillInfo { get; private set; }     // 연출 중인 스킬 (스킬 연출 끝나면 비움)
    public bool IsGameOver { get; private set; } = false;
    #endregion

    private void Start()
    {
        InitializeStateMachine();
        _stateMachine.Fire(E_BATTLE_TRIGGER.Initialize);
    }

#if UNITY_EDITOR
    private void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            return;
        }

        // 에디터 테스트용: 인트로 중에는 대치 장면부터 시작, 전투 중에는 결과까지 스킵
        switch (_currentBattleSceneState)
        {
            case E_BATTLE_STATE_MACHINE_STATE.Intro:
                _battleDirector.SkipToConfrontation();
                _stateMachine.Fire(E_BATTLE_TRIGGER.ForceEnterBattle);
                break;
            case E_BATTLE_STATE_MACHINE_STATE.Battle:
                SkipToResult();
                break;
        }
    }
#endif

    #region Battle state machine
    private void InitializeStateMachine()
    {
        _stateMachine = new StateMachine<E_BATTLE_STATE_MACHINE_STATE, E_BATTLE_TRIGGER>(() => _currentBattleSceneState, state => _currentBattleSceneState = state);

        _stateMachine.Configure(E_BATTLE_STATE_MACHINE_STATE.None)
            .Permit(E_BATTLE_TRIGGER.Initialize, E_BATTLE_STATE_MACHINE_STATE.Initialize);

        _stateMachine.Configure(E_BATTLE_STATE_MACHINE_STATE.Initialize)
            .OnEntryFrom(E_BATTLE_TRIGGER.Initialize, () => EnterInitialize())
            .Permit(E_BATTLE_TRIGGER.EnterIntro, E_BATTLE_STATE_MACHINE_STATE.Intro);

        _stateMachine.Configure(E_BATTLE_STATE_MACHINE_STATE.Intro)
            .OnEntryFrom(E_BATTLE_TRIGGER.EnterIntro, () => EnterIntro())
            .Permit(E_BATTLE_TRIGGER.EnterBattle, E_BATTLE_STATE_MACHINE_STATE.Battle)
            .Permit(E_BATTLE_TRIGGER.ForceEnterBattle, E_BATTLE_STATE_MACHINE_STATE.Battle);

        // 같은 Battle 상태라도 들어온 트리거에 따라 진입 동작 다름
        _stateMachine.Configure(E_BATTLE_STATE_MACHINE_STATE.Battle)
            .OnEntryFrom(E_BATTLE_TRIGGER.EnterBattle, () => EnterBattle())
            .OnEntryFrom(E_BATTLE_TRIGGER.ForceEnterBattle, () => EnterBattle())
            .OnEntryFrom(E_BATTLE_TRIGGER.StartRestart, () => EnterRestartBattle())
            .Permit(E_BATTLE_TRIGGER.EnterResult, E_BATTLE_STATE_MACHINE_STATE.Result);

        _stateMachine.Configure(E_BATTLE_STATE_MACHINE_STATE.Result)
            .OnEntryFrom(E_BATTLE_TRIGGER.EnterResult, () => EnterResult())
            .Permit(E_BATTLE_TRIGGER.EnterRestart, E_BATTLE_STATE_MACHINE_STATE.Rematch)
            .Permit(E_BATTLE_TRIGGER.ExitBattle, E_BATTLE_STATE_MACHINE_STATE.Exit);

        _stateMachine.Configure(E_BATTLE_STATE_MACHINE_STATE.Rematch)
            .OnEntryFrom(E_BATTLE_TRIGGER.EnterRestart, () => EnterRematch())
            .Permit(E_BATTLE_TRIGGER.StartRestart, E_BATTLE_STATE_MACHINE_STATE.Battle);

        // 종료 중에 결과 팝업 요청이 또 와도 예외 없이 무시
        _stateMachine.Configure(E_BATTLE_STATE_MACHINE_STATE.Exit)
            .OnEntryFrom(E_BATTLE_TRIGGER.ExitBattle, () => EnterExit())
            .Ignore(E_BATTLE_TRIGGER.EnterRestart)
            .Ignore(E_BATTLE_TRIGGER.ExitBattle);
    }

    #region Initialize
    private void EnterInitialize()
    {
        Debug.Log($"================ EnterInitialize - Current state : [ {_battleDirector.CurrentDirectionState} ] ================");

        // 서버(목업)에서 시드와 양쪽 캐릭터 정보 받음
        _startBattleResponse = _mockBattleServer.RequestStartBattle();

        _battleDirector.SetHandler(this);
        _battleDirector.InitializeDirectionObjects(_allyUnitController, _enemyUnitController);
        _uiPanel.SetUnitTransforms(_allyUnitController.transform, _enemyUnitController.transform);
        _uiPanel.InitializePanel(AllyInfo, EnemyInfo);
        _uiResultPopup.SetHandler(this);
        _uiResultPopup.Close();

        _stateMachine.Fire(E_BATTLE_TRIGGER.EnterIntro);
    }
    #endregion

    #region Intro
    private void EnterIntro()
    {
        Debug.Log($"================ EnterIntro - Current state : [ {_battleDirector.CurrentDirectionState} ] ================");
        _battleDirector.StartIntroDirection();
    }

    private void UpdateIntroState()
    {
        if (_currentBattleSceneState != E_BATTLE_STATE_MACHINE_STATE.Intro)
        {
            return;
        }

        if (_battleDirector.CurrentDirectionState < E_BATTLE_DIRECTION_STATE.INTRO_END)
        {
            return;
        }

        _stateMachine.Fire(E_BATTLE_TRIGGER.EnterBattle);
    }
    #endregion

    #region Battle
    private void EnterBattle()
    {
        Debug.Log($"================ EnterBattle - Current state : [ {_battleDirector.CurrentDirectionState} ] ================");
        StartBattle();
    }

    private void EnterRestartBattle()
    {
        Debug.Log($"================ EnterRestartBattle - Current state : [ {_battleDirector.CurrentDirectionState} ] ================");
        _isShowConfrontation = true;
        StartBattle();
    }

    private void StartBattle()
    {
        Debug.Log($"=========================== Start Battle - Seed : [ {RandomSeed} ] ===========================");

        IsGameOver = false;
        _isSkipBattle = false;
        CurrentSkillInfo = null;
        _battleReport = null;
        _nextActionCallback = null;
        _nextSkillCallback = null;

        // 서버와 같은 시드, 같은 입력으로 엔진 다시 돌리면서 연출
        _battleEngine = new BattleEngine(RandomSeed, this);
        _battleEngine.Run(AllyInfo, EnemyInfo);
    }

    public void SkipToResult()
    {
        if (_currentBattleSceneState != E_BATTLE_STATE_MACHINE_STATE.Battle)
        {
            return;
        }

        Debug.Log($"================ SkipToResult - Current state : [ {_battleDirector.CurrentDirectionState} ] isGameOver : [ {IsGameOver} ] ================");

        _isSkipBattle = true;
        _battleDirector.StopBattleDirection();
        _uiPanel.HideSkillInfo();
        _uiPanel.HideDamage();

        // 남은 타격을 먼저 실행하고, 타격이 끝나면 다음 스킬로
        while (!IsGameOver)
        {
            if (_nextActionCallback != null)
            {
                InvokeNextActionCallback();
            }
            else if (_nextSkillCallback != null)
            {
                // OnSkillEnds와 같은 순서
                CurrentSkillInfo = null;
                InvokeNextSkillCallback();
            }
            else
            {
                Debug.LogError("No callback left before game over. Skip stopped.");
                _isSkipBattle = false;
                return;
            }
        }

        _isSkipBattle = false;
        CurrentSkillInfo = null;

        // 연출 멈추면서 처음 자세로 돌아갔기 때문에 쓰러진 쪽은 다시 Dead 재생
        if (_battleReport.AllyInfo.IsDead)
        {
            _allyUnitController.PlayAnimation(E_BATTLE_ANIMATION_TYPE.Dead);
        }

        if (_battleReport.EnemyInfo.IsDead)
        {
            _enemyUnitController.PlayAnimation(E_BATTLE_ANIMATION_TYPE.Dead);
        }

        _stateMachine.Fire(E_BATTLE_TRIGGER.EnterResult);
    }
    #endregion

    #region Result
    private void EnterResult()
    {
        Debug.Log($"================ EnterResult - Current state : [ {_battleDirector.CurrentDirectionState} ] ================");
        _uiPanel.HideSkillInfo();
        _battleDirector.StartResultDirection(_battleReport.BattleResult);
    }
    #endregion

    #region Rematch
    private void EnterRematch()
    {
        Debug.Log("=========================== Start Rematch ===========================");
        _uiResultPopup.Close();

        // 목업 서버는 같은 캐릭터에 시드만 바꿔서 줌
        _startBattleResponse = _mockBattleServer.RequestRestartBattle();
        _uiPanel.InitializePanel(AllyInfo, EnemyInfo);
        _battleDirector.StartRematchDirection();
    }
    #endregion

    #region Exit
    private void EnterExit()
    {
        Debug.Log($"================ EnterExit - Current state : [ {_battleDirector.CurrentDirectionState} ] ================");
        _uiResultPopup.Close();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
    #endregion
    #endregion Battle state machine

    #region Next callbacks
    private void InvokeNextActionCallback()
    {
        Debug.Log($"===== InvokeNextActionCallback method name : [ {_nextActionCallback?.Method.Name} ]");

        // 콜백 안에서 엔진이 다음 타격 콜백을 바로 등록하기 때문에 실행 전에 먼저 비움
        var nextActionCallback = _nextActionCallback;
        _nextActionCallback = null;
        nextActionCallback?.Invoke();
    }

    private void InvokeNextSkillCallback()
    {
        Debug.Log($"===== InvokeNextSkillCallback method name : [ {_nextSkillCallback?.Method.Name} ]");

        var nextSkillCallback = _nextSkillCallback;
        _nextSkillCallback = null;
        nextSkillCallback?.Invoke();
    }

    private void InvokeRemainActionCallbacks()
    {
        while (_nextActionCallback != null)
        {
            InvokeNextActionCallback();
        }
    }
    #endregion

    #region IBattleStateDelegate
    void IBattleStateDelegate.AssignNextActionCallbackFromDetermineNextSkill(SkillInfo skillInfo, Action callback)
    {
        Debug.Log($"===== AssignNextActionCallbackFromDetermineNextSkill : [ {callback.Method.Name} ] isAlly : [ {skillInfo.IsAlly} ] isSuccessSkill : [ {skillInfo.IsSuccessSkill} ]");

        // 바로 실행 안 하고 타격 시점(애니메이션 이벤트, Timeline 시그널)에 실행
        _nextActionCallback = callback;
        CurrentSkillInfo = skillInfo;

        // 스킵 중이면 연출 없이 콜백만 보관
        if (_isSkipBattle)
        {
            return;
        }

        if (_isShowConfrontation)
        {
            _isShowConfrontation = false;
            _battleDirector.StartConfrontationDirection();
        }
        else
        {
            _battleDirector.StartPostureDirection();
        }
    }

    void IBattleStateDelegate.AssignNextActionCallbackFromDetermineNextAction(Action callback)
    {
        Debug.Log($"===== AssignNextActionCallbackFromDetermineNextAction : [ {callback.Method.Name} ]");
        _nextActionCallback = callback;
    }

    void IBattleStateDelegate.AssignNextSkillCallback(AttackResult attackResult, Action callback)
    {
        Debug.Log($"===== AssignNextSkillCallback : [ {callback.Method.Name} ] action count : [ {attackResult.ActionInfoList.Count} ]");

        // 스킬 연출이 끝나면 실행
        _nextSkillCallback = callback;
    }

    void IBattleStateDelegate.ExitDoActionState(ActionResultInfo res)
    {
        Debug.Log($"===== ExitDoActionState : [ {res.AttackerName} ] order : [ {res.ActionOrder} ] hitType : [ {res.HitType} ] damage : [ {res.Damage} ] defender HP : [ {res.DefenderHealthPoint} ]");

        bool isAllyDefender = !res.IsAllyCharacter;
        var defenderInfo = isAllyDefender ? AllyInfo : EnemyInfo;
        _uiPanel.UpdateHealthPoint(isAllyDefender, res.DefenderHealthPoint, defenderInfo.CurrentMaxHealthPoint);

        // 스킵 중에는 체력만 갱신
        if (_isSkipBattle)
        {
            return;
        }

        _uiPanel.ShowDamage(isAllyDefender, res.HitType, res.Damage);

        if (res.HitType == E_HIT_TYPE.MISS)
        {
            return;
        }

        // 일반 스킬은 맞는 순간 쓰러지고 강스킬은 HealthCheck 연출에서 쓰러짐
        var defenderUnit = isAllyDefender ? _allyUnitController : _enemyUnitController;
        var isDeadByCommonSkill = res.DefenderHealthPoint <= 0 && !CurrentSkillInfo.IsSuccessSkill;
        defenderUnit.PlayAnimation(isDeadByCommonSkill ? E_BATTLE_ANIMATION_TYPE.Dead : E_BATTLE_ANIMATION_TYPE.Hit);
    }

    void IBattleStateDelegate.ExitGameOverState(BattleReport battleReport)
    {
        Debug.Log($"=== Battle End === result : [ {battleReport.BattleResult} ] turn : [ {battleReport.TurnCount} ]");

        // 엔진은 여기서 끝나기 때문에 남은 콜백 비우고 보고서 보관
        IsGameOver = true;
        _nextActionCallback = null;
        _nextSkillCallback = null;
        _battleReport = battleReport;

        // 서버 종료 요청 (서버는 같은 시드로 따로 계산한 결과를 줌)
        var finishBattleResponse = _mockBattleServer.RequestFinishBattle();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        BattleResultVerifier.Verify(finishBattleResponse, battleReport);
#endif
#if UNITY_EDITOR
        if (_isSaveBattleLog)
        {
            SaveBattleLog(finishBattleResponse, battleReport);
        }
#endif

        // 스킬 연출 중이면 그 연출이 끝날 때(OnSkillEnds), 스킵 중이면 스킵이 끝날 때(SkipToResult) Result로 넘어감
        if (CurrentSkillInfo != null || _isSkipBattle)
        {
            return;
        }

        _stateMachine.Fire(E_BATTLE_TRIGGER.EnterResult);
    }
    #endregion

    #region IBattleDirectionHandler callback
    void IBattleDirectionHandler.NextIntroDirection()
    {
        UpdateIntroState();
    }

    void IBattleDirectionHandler.OnActionEventOccurs()
    {
        InvokeNextActionCallback();
    }

    void IBattleDirectionHandler.OnSkillEnds()
    {
        _uiPanel.HideSkillInfo();

        // 연출 타격 시점이 스킬 타격 수보다 적은 경우 (남은 타격을 계산해야 다음 스킬 콜백이 등록됨)
        // ExitDoActionState에서 현재 스킬 정보를 쓰기 때문에 비우기 전에 실행
        if (_nextActionCallback != null)
        {
            Debug.LogError($"Skill direction ended with remain action. Callback : [ {_nextActionCallback.Method.Name} ]");
            InvokeRemainActionCallbacks();
        }

        // 다음 스킬 콜백 안에서 새 스킬 정보가 들어오기 때문에 먼저 비움
        CurrentSkillInfo = null;

        if (IsGameOver)
        {
            _stateMachine.Fire(E_BATTLE_TRIGGER.EnterResult);
            return;
        }

        InvokeNextSkillCallback();
    }

    void IBattleDirectionHandler.ShowSkillInfo()
    {
        // 새 스킬 시작되면 앞 스킬 데미지 숫자 지움
        _uiPanel.HideDamage();

        var attackerInfo = CurrentSkillInfo.IsAlly ? AllyInfo : EnemyInfo;
        _uiPanel.ShowSkillInfo($"{attackerInfo.Name} : Strong Skill!");
    }

    void IBattleDirectionHandler.ShowSkillFailedDirection()
    {
        var attackerInfo = CurrentSkillInfo.IsAlly ? AllyInfo : EnemyInfo;
        _uiPanel.ShowSkillInfo($"{attackerInfo.Name} : Strong Skill Failed... Normal Attack");
    }

    void IBattleDirectionHandler.ShowResultUI()
    {
        _uiResultPopup.SetData(_battleReport);
        _uiResultPopup.Open();
    }

    void IBattleDirectionHandler.OnRematchDirectionEnds()
    {
        _stateMachine.Fire(E_BATTLE_TRIGGER.StartRestart);
    }
    #endregion

    #region IBattleResultPopupHandler
    void IBattleResultPopupHandler.RequestRestartBattle()
    {
        _stateMachine.Fire(E_BATTLE_TRIGGER.EnterRestart);
    }

    void IBattleResultPopupHandler.RequestExitBattle()
    {
        _stateMachine.Fire(E_BATTLE_TRIGGER.ExitBattle);
    }
    #endregion

#if UNITY_EDITOR
    #region Debug (전투 결과 로그)
    private const string BATTLE_LOG_FOLDER_NAME = "BattleResultLogs";     // 프로젝트 폴더 아래, git에서 제외

    private class BattleResultLog
    {
        public FinishBattleResponse ServerResult { get; set; }
        public BattleReport ClientResult { get; set; }
    }

    private void SaveBattleLog(FinishBattleResponse serverResult, BattleReport clientResult)
    {
        var battleResultLog = new BattleResultLog
        {
            ServerResult = serverResult,
            ClientResult = clientResult,
        };

        var folderPath = Path.Combine(Path.GetDirectoryName(Application.dataPath), BATTLE_LOG_FOLDER_NAME);
        Directory.CreateDirectory(folderPath);

        var filePath = Path.Combine(folderPath, $"BattleResult_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}_{clientResult.RandomSeed}.json");
        using (var streamWriter = File.CreateText(filePath))
        {
            streamWriter.Write(JsonConvert.SerializeObject(battleResultLog, Formatting.Indented));
        }

        Debug.Log($"===== SaveBattleLog : [ {filePath} ]");
    }
    #endregion
#endif
}
