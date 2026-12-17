using System;
using System.Collections;
using System.Collections.Generic;
using BattleCommon;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

#region Enums & interfaces & sub-classes
#region Enums
public enum E_BATTLE_DIRECTION_STATE
{
    BATTLE_DIRECTION_START = 0,
    ENTER_BATTLE_FIELD,
    INTRO_END,

    CONFRONTATION,
    POSTURE,
    SKILL_ONGOING,
    SKILL_ENDED,
    HEALTH_CHECK,

    RESULT,
    REMATCH,
}

public enum E_BATTLE_CAMERA_VIEW_TYPE
{
    FIELD_VIEW,
    ALLY_SHOULDER_VIEW,
    ENEMY_SHOULDER_VIEW,
}
#endregion

#region Sub-classes
public class BattleDirectionInfo
{
    public E_BATTLE_DIRECTION_STATE DirectionState;
    public PlayableDirector Timeline;               // 생성한 Timeline 프리팹

    public BattleDirectionInfo(E_BATTLE_DIRECTION_STATE directionState)
    {
        DirectionState = directionState;
    }

    public void ReleaseGO()
    {
        if (Timeline != null)
        {
            // Destroy 전에 Stop (프레임 끝까지 시그널이 올 수 있음)
            Timeline.Stop();
            UnityEngine.Object.Destroy(Timeline.gameObject);
        }

        Timeline = null;
    }
}

public class SkillDirectionInfo
{
    public BattleUnitController AttackerUnit;
    public BattleUnitController DefenderUnit;
    public bool IsAlly;                             // 아군이 공격하는가
    public bool IsSuccessSkill;                     // 강스킬 발동 성공 여부 (실패면 실패 자세 후 일반 스킬)

    public void Initialize(BattleUnitController allyUnit, BattleUnitController enemyUnit, SkillInfo skillInfo)
    {
        IsAlly = skillInfo.IsAlly;
        IsSuccessSkill = skillInfo.IsSuccessSkill;
        AttackerUnit = IsAlly ? allyUnit : enemyUnit;
        DefenderUnit = IsAlly ? enemyUnit : allyUnit;
    }
}
#endregion
#endregion

public class BattleDirector : MonoBehaviour
{
    // Timeline 프리팹의 Animation 트랙 이름 (생성 후 이 이름으로 유닛 Animator 연결)
    private const string ALLY_TRACK_NAME = "Ally";
    private const string ENEMY_TRACK_NAME = "Enemy";
    private const string ATTACKER_TRACK_NAME = "Attacker";

    [Header("[ Timeline Prefabs ]")]
    [SerializeField] private GameObject _enterBattleFieldTimelinePrefab;
    [SerializeField] private GameObject _confrontationTimelinePrefab;
    [SerializeField] private GameObject _skillReadyTimelinePrefab;
    [SerializeField] private GameObject _skillFailTimelinePrefab;
    [SerializeField] private GameObject _strongSkillTimelinePrefab;
    [SerializeField] private GameObject _healthCheckTimelinePrefab;
    [SerializeField] private GameObject _resultTimelinePrefab;

    [Header("[ Timeline ]")]
    [SerializeField] private Transform _timelineParent;
    [SerializeField] private SignalReceiver _signalReceiver;

    [Header("[ Virtual Cameras ]")]
    [SerializeField] private CinemachineCamera _fieldViewVCam;
    [SerializeField] private CinemachineCamera _allyShoulderViewVCam;
    [SerializeField] private CinemachineCamera _enemyShoulderViewVCam;

    public E_BATTLE_DIRECTION_STATE CurrentDirectionState { get; private set; } = E_BATTLE_DIRECTION_STATE.BATTLE_DIRECTION_START;

    private IBattleDirectionHandler _handler;
    private BattleUnitController _allyUnit;
    private BattleUnitController _enemyUnit;

    // 인트로, 대치, 결과 연출 데이터
    private Dictionary<E_BATTLE_DIRECTION_STATE, BattleDirectionInfo> _battleDirectionInfoDict = new();

    // Skill (스킬마다 새로 생성)
    private SkillDirectionInfo _currentSkillDirectionInfo;
    private PlayableDirector _skillReadyTimeline;
    private PlayableDirector _skillFailTimeline;
    private PlayableDirector _strongSkillTimeline;
    private PlayableDirector _healthCheckTimeline;

    public void SetHandler(IBattleDirectionHandler handler)
    {
        _handler = handler;
    }

    public void InitializeDirectionObjects(BattleUnitController allyUnit, BattleUnitController enemyUnit)
    {
        _allyUnit = allyUnit;
        _enemyUnit = enemyUnit;
        _allyUnit.Initialize(this);
        _enemyUnit.Initialize(this);

        CurrentDirectionState = E_BATTLE_DIRECTION_STATE.BATTLE_DIRECTION_START;
        SetCameraView(E_BATTLE_CAMERA_VIEW_TYPE.FIELD_VIEW);
    }

    #region Battle Direction Info Management
    private void TryAddBattleDirectionInfo(BattleDirectionInfo directionInfo)
    {
        if (_battleDirectionInfoDict.TryAdd(directionInfo.DirectionState, directionInfo))
        {
            return;
        }

        // 해제되지 않은 이전 데이터가 남아 있으면 해제하고 교체
        Debug.LogError($"BattleDirector ==== BattleDirectionInfo of state [ {directionInfo.DirectionState} ] already exists.");
        _battleDirectionInfoDict[directionInfo.DirectionState].ReleaseGO();
        _battleDirectionInfoDict[directionInfo.DirectionState] = directionInfo;
        Debug.Log($"BattleDirector ==== BattleDirectionInfo of state [ {directionInfo.DirectionState} ] replaced with new info.");
    }

    private BattleDirectionInfo TryGetBattleDirectionInfo(E_BATTLE_DIRECTION_STATE directionState)
    {
        if (!_battleDirectionInfoDict.TryGetValue(directionState, out var directionInfo))
        {
            throw new KeyNotFoundException($"BattleDirector ==== BattleDirectionInfo of state [ {directionState} ] not exist.");
        }

        if (directionInfo == null)
        {
            throw new InvalidOperationException($"BattleDirector ==== BattleDirectionInfo of state [ {directionState} ] is null.");
        }

        return directionInfo;
    }

    private void TryReleaseBattleDirectionInfo(E_BATTLE_DIRECTION_STATE directionState)
    {
        if (!_battleDirectionInfoDict.TryGetValue(directionState, out var directionInfo))
        {
            return;
        }

        directionInfo?.ReleaseGO();
        _battleDirectionInfoDict.Remove(directionState);
    }
    #endregion

    #region Direction State Check
    // 단계가 다를 때 온 이벤트는 무시 (잘못 놓인 이벤트, 두 번 온 시그널)
    private bool IsCurrentDirectionState(E_BATTLE_DIRECTION_STATE expectedState, string eventName)
    {
        if (CurrentDirectionState == expectedState)
        {
            return true;
        }

        Debug.LogWarning($"Direction state mismatch. Event ignored : [ {eventName} ] current state : [ {CurrentDirectionState} ] expected state : [ {expectedState} ]");
        return false;
    }
    #endregion

    #region Intro (전장 입장)
    public void StartIntroDirection()
    {
        // 인트로와 첫 대치 장면은 미리 생성
        InitializeEnterBattleFieldDirection();
        InitializeConfrontationDirection();

        CurrentDirectionState = E_BATTLE_DIRECTION_STATE.ENTER_BATTLE_FIELD;
        var directionInfo = TryGetBattleDirectionInfo(E_BATTLE_DIRECTION_STATE.ENTER_BATTLE_FIELD);
        directionInfo.Timeline.gameObject.SetActive(true);
        StartBattleDirectionTransition(() =>
        {
            // 한 프레임 기다리는 사이에 인트로를 건너뛰었으면 이미 해제됨
            if (directionInfo.Timeline == null)
            {
                return;
            }

            directionInfo.Timeline.Play();
        });
    }

    private void InitializeEnterBattleFieldDirection()
    {
        var directionInfo = new BattleDirectionInfo(E_BATTLE_DIRECTION_STATE.ENTER_BATTLE_FIELD);
        directionInfo.Timeline = SpawnTimeline(_enterBattleFieldTimelinePrefab, _timelineParent);
        directionInfo.Timeline.BindAnimator(ALLY_TRACK_NAME, _allyUnit.Animator);
        directionInfo.Timeline.BindAnimator(ENEMY_TRACK_NAME, _enemyUnit.Animator);
        TryAddBattleDirectionInfo(directionInfo);
    }

    // Call by timeline signal
    public void OnEnterBattleFieldEnd()
    {
        if (!IsCurrentDirectionState(E_BATTLE_DIRECTION_STATE.ENTER_BATTLE_FIELD, nameof(OnEnterBattleFieldEnd)))
        {
            return;
        }

        CurrentDirectionState = E_BATTLE_DIRECTION_STATE.INTRO_END;
        _handler.NextIntroDirection();
    }

    // 인트로를 건너뛰고 대치 장면부터 (에디터 Esc)
    public void SkipToConfrontation()
    {
        TryReleaseBattleDirectionInfo(E_BATTLE_DIRECTION_STATE.ENTER_BATTLE_FIELD);
        CurrentDirectionState = E_BATTLE_DIRECTION_STATE.INTRO_END;
    }
    #endregion

    #region Confrontation (첫 스킬 전에 두 유닛이 마주 보는 장면)
    private void InitializeConfrontationDirection()
    {
        var directionInfo = new BattleDirectionInfo(E_BATTLE_DIRECTION_STATE.CONFRONTATION);
        directionInfo.Timeline = SpawnTimeline(_confrontationTimelinePrefab, _timelineParent);
        TryAddBattleDirectionInfo(directionInfo);
    }

    public void StartConfrontationDirection()
    {
        CurrentDirectionState = E_BATTLE_DIRECTION_STATE.CONFRONTATION;

        var directionInfo = TryGetBattleDirectionInfo(E_BATTLE_DIRECTION_STATE.CONFRONTATION);
        directionInfo.Timeline.gameObject.SetActive(true);
        StartBattleDirectionTransition(() =>
        {
            // 인트로 프리팹은 대치 카메라 잡힌 뒤에 정리
            TryReleaseBattleDirectionInfo(E_BATTLE_DIRECTION_STATE.ENTER_BATTLE_FIELD);
            directionInfo.Timeline.Play();
        });
    }

    // Call by timeline signal
    public void OnConfrontationEnd()
    {
        if (!IsCurrentDirectionState(E_BATTLE_DIRECTION_STATE.CONFRONTATION, nameof(OnConfrontationEnd)))
        {
            return;
        }

        StartPostureDirection();
    }
    #endregion

    #region Posture (강스킬 준비 자세)
    public void StartPostureDirection()
    {
        CurrentDirectionState = E_BATTLE_DIRECTION_STATE.POSTURE;

        _currentSkillDirectionInfo = new SkillDirectionInfo();
        _currentSkillDirectionInfo.Initialize(_allyUnit, _enemyUnit, _handler.CurrentSkillInfo);

        StartPosture();
    }

    private void StartPosture()
    {
        var attackerUnit = _currentSkillDirectionInfo.AttackerUnit;
        _skillReadyTimeline = SpawnTimeline(_skillReadyTimelinePrefab, attackerUnit.transform);
        _skillReadyTimeline.BindAnimator(ATTACKER_TRACK_NAME, attackerUnit.Animator);
        _skillReadyTimeline.gameObject.SetActive(true);
        StartBattleDirectionTransition(StartSkillReady);
    }

    private void StartSkillReady()
    {
        // 앞 장면(대치, 이전 스킬 HealthCheck)은 준비 자세 카메라 잡힌 뒤에 정리
        TryReleaseBattleDirectionInfo(E_BATTLE_DIRECTION_STATE.CONFRONTATION);
        ReleaseTimeline(ref _healthCheckTimeline);

        _handler.ShowSkillInfo();
        _skillReadyTimeline.Play();
    }

    // Call by timeline signal
    public void OnSkillReadyEnd()
    {
        if (!IsCurrentDirectionState(E_BATTLE_DIRECTION_STATE.POSTURE, nameof(OnSkillReadyEnd)))
        {
            return;
        }

        // 실패 자세도 POSTURE 단계라서 실패 Timeline이 이미 있으면 무시
        if (_skillFailTimeline != null)
        {
            Debug.LogWarning($"Skill fail direction already started. Event ignored : [ {nameof(OnSkillReadyEnd)} ]");
            return;
        }

        // 강스킬 발동에 실패했으면 실패 자세부터
        if (!_currentSkillDirectionInfo.IsSuccessSkill)
        {
            StartSkillFail();
            return;
        }

        StartSkillDirection();
    }
    #endregion

    #region Skill Fail (강스킬 발동 실패 -> 일반 스킬)
    private void StartSkillFail()
    {
        var attackerUnit = _currentSkillDirectionInfo.AttackerUnit;
        _skillFailTimeline = SpawnTimeline(_skillFailTimelinePrefab, attackerUnit.transform);
        _skillFailTimeline.BindAnimator(ATTACKER_TRACK_NAME, attackerUnit.Animator);
        _skillFailTimeline.gameObject.SetActive(true);
        StartBattleDirectionTransition(() =>
        {
            _handler.ShowSkillFailedDirection();
            _skillFailTimeline.Play();
        });
    }

    // Call by timeline signal
    public void OnSkillFailEnd()
    {
        // 실패 자세도 POSTURE 단계에서 보여줌
        if (!IsCurrentDirectionState(E_BATTLE_DIRECTION_STATE.POSTURE, nameof(OnSkillFailEnd)))
        {
            return;
        }

        if (_skillFailTimeline == null)
        {
            Debug.LogWarning($"Skill fail direction not started. Event ignored : [ {nameof(OnSkillFailEnd)} ]");
            return;
        }

        StartSkillDirection();
    }
    #endregion

    #region Skill (강스킬은 Timeline, 일반 스킬은 애니메이션)
    private void StartSkillDirection()
    {
        CurrentDirectionState = E_BATTLE_DIRECTION_STATE.SKILL_ONGOING;

        if (_currentSkillDirectionInfo.IsSuccessSkill)
        {
            StartStrongSkill();
        }
        else
        {
            StartCommonSkill();
        }
    }

    private void StartStrongSkill()
    {
        var attackerUnit = _currentSkillDirectionInfo.AttackerUnit;
        _strongSkillTimeline = SpawnTimeline(_strongSkillTimelinePrefab, attackerUnit.transform);
        _strongSkillTimeline.BindAnimator(ATTACKER_TRACK_NAME, attackerUnit.Animator);
        _strongSkillTimeline.gameObject.SetActive(true);
        StartBattleDirectionTransition(() =>
        {
            // 앞 단계(준비, 실패) 프리팹은 강스킬 카메라 잡힌 뒤에 한꺼번에 정리
            ReleaseTimeline(ref _skillReadyTimeline);
            ReleaseTimeline(ref _skillFailTimeline);
            _strongSkillTimeline.Play();
        });
    }

    private void StartCommonSkill()
    {
        SetCameraView(_currentSkillDirectionInfo.IsAlly ? E_BATTLE_CAMERA_VIEW_TYPE.ALLY_SHOULDER_VIEW : E_BATTLE_CAMERA_VIEW_TYPE.ENEMY_SHOULDER_VIEW);
        StartBattleDirectionTransition(() =>
        {
            ReleaseTimeline(ref _skillReadyTimeline);
            ReleaseTimeline(ref _skillFailTimeline);
            _currentSkillDirectionInfo.AttackerUnit.PlayAnimation(E_BATTLE_ANIMATION_TYPE.NormalSkill);
        });
    }

    // Call by timeline signal
    public void OnStrongSkillEnd()
    {
        if (!IsCurrentDirectionState(E_BATTLE_DIRECTION_STATE.SKILL_ONGOING, nameof(OnStrongSkillEnd)))
        {
            return;
        }

        CurrentDirectionState = E_BATTLE_DIRECTION_STATE.SKILL_ENDED;
        StartHealthCheck();
    }
    #endregion

    #region Health Check (강스킬을 맞은 쪽의 체력 확인)
    private void StartHealthCheck()
    {
        CurrentDirectionState = E_BATTLE_DIRECTION_STATE.HEALTH_CHECK;

        var defenderUnit = _currentSkillDirectionInfo.DefenderUnit;
        _healthCheckTimeline = SpawnTimeline(_healthCheckTimelinePrefab, defenderUnit.transform);
        _healthCheckTimeline.gameObject.SetActive(true);
        StartBattleDirectionTransition(() =>
        {
            ReleaseTimeline(ref _strongSkillTimeline);

            // 이번 강스킬로 전투가 끝났으면 쓰러지고 아니면 버팀
            defenderUnit.PlayAnimation(_handler.IsGameOver ? E_BATTLE_ANIMATION_TYPE.Dead : E_BATTLE_ANIMATION_TYPE.Idle);
            _healthCheckTimeline.Play();
        });
    }

    // Call by timeline signal
    public void OnHealthCheckEnd()
    {
        if (!IsCurrentDirectionState(E_BATTLE_DIRECTION_STATE.HEALTH_CHECK, nameof(OnHealthCheckEnd)))
        {
            return;
        }

        _handler.OnSkillEnds();
    }
    #endregion

    #region Unit animation event
    // Call by unit animation event (일반 스킬 타격), timeline signal (강스킬 타격)
    public void OnActionEventOccurs()
    {
        // 스킬 연출 중에만 받음 (다른 단계에서 받으면 다음 타격이 연출보다 먼저 계산됨)
        if (!IsCurrentDirectionState(E_BATTLE_DIRECTION_STATE.SKILL_ONGOING, nameof(OnActionEventOccurs)))
        {
            return;
        }

        _handler.OnActionEventOccurs();
    }

    // Call by unit animation event (일반 스킬 애니메이션 끝)
    public void OnSkillAnimEnds()
    {
        if (!IsCurrentDirectionState(E_BATTLE_DIRECTION_STATE.SKILL_ONGOING, nameof(OnSkillAnimEnds)))
        {
            return;
        }

        CurrentDirectionState = E_BATTLE_DIRECTION_STATE.SKILL_ENDED;
        _handler.OnSkillEnds();
    }
    #endregion

    #region Result
    public void StartResultDirection(E_BATTLE_RESULT battleResult)
    {
        CurrentDirectionState = E_BATTLE_DIRECTION_STATE.RESULT;

        InitializeResultDirection();
        var directionInfo = TryGetBattleDirectionInfo(E_BATTLE_DIRECTION_STATE.RESULT);
        directionInfo.Timeline.gameObject.SetActive(true);
        StartBattleDirectionTransition(() =>
        {
            ReleaseSkillTimelines();
            SetCameraView(E_BATTLE_CAMERA_VIEW_TYPE.FIELD_VIEW);

            // 이긴 쪽만 승리 모션 (무승부면 둘 다 그대로)
            if (battleResult == E_BATTLE_RESULT.ALLY_WIN)
            {
                _allyUnit.PlayAnimation(E_BATTLE_ANIMATION_TYPE.Victory);
            }
            else if (battleResult == E_BATTLE_RESULT.ENEMY_WIN)
            {
                _enemyUnit.PlayAnimation(E_BATTLE_ANIMATION_TYPE.Victory);
            }

            directionInfo.Timeline.Play();
        });
    }

    private void InitializeResultDirection()
    {
        var directionInfo = new BattleDirectionInfo(E_BATTLE_DIRECTION_STATE.RESULT);
        directionInfo.Timeline = SpawnTimeline(_resultTimelinePrefab, _timelineParent);
        TryAddBattleDirectionInfo(directionInfo);
    }

    private void ReleaseSkillTimelines()
    {
        ReleaseTimeline(ref _skillReadyTimeline);
        ReleaseTimeline(ref _skillFailTimeline);
        ReleaseTimeline(ref _strongSkillTimeline);
        ReleaseTimeline(ref _healthCheckTimeline);
    }

    // Call by timeline signal
    public void OnResultEnd()
    {
        if (!IsCurrentDirectionState(E_BATTLE_DIRECTION_STATE.RESULT, nameof(OnResultEnd)))
        {
            return;
        }

        _handler.ShowResultUI();
    }
    #endregion

    #region Rematch
    public void StartRematchDirection()
    {
        CurrentDirectionState = E_BATTLE_DIRECTION_STATE.REMATCH;

        // 쓰러진 유닛 일으키고 재경기 대치 장면 미리 생성
        _allyUnit.ResetToIdle();
        _enemyUnit.ResetToIdle();
        InitializeConfrontationDirection();
        SetCameraView(E_BATTLE_CAMERA_VIEW_TYPE.FIELD_VIEW);

        StartBattleDirectionTransition(() =>
        {
            TryReleaseBattleDirectionInfo(E_BATTLE_DIRECTION_STATE.RESULT);
            _handler.OnRematchDirectionEnds();
        });
    }
    #endregion

    #region Skip (전투 스킵)
    public void StopBattleDirection()
    {
        // 화면 전환 대기 중인 다음 단계도 시작 안 되게 멈춤
        StopAllCoroutines();

        // 전환 대기 안에서 정리하던 프리팹도 여기서 정리
        TryReleaseBattleDirectionInfo(E_BATTLE_DIRECTION_STATE.ENTER_BATTLE_FIELD);
        TryReleaseBattleDirectionInfo(E_BATTLE_DIRECTION_STATE.CONFRONTATION);
        ReleaseSkillTimelines();
        _currentSkillDirectionInfo = null;

        // 스킬 애니메이션 이벤트가 뒤늦게 들어오지 않게 처음 자세로
        _allyUnit.ResetToIdle();
        _enemyUnit.ResetToIdle();
        SetCameraView(E_BATTLE_CAMERA_VIEW_TYPE.FIELD_VIEW);

        CurrentDirectionState = E_BATTLE_DIRECTION_STATE.SKILL_ENDED;
    }
    #endregion

    #region Camera
    private void SetCameraView(E_BATTLE_CAMERA_VIEW_TYPE viewType)
    {
        // 기본 시점은 하나만 켬 (Timeline 프리팹 가상 카메라가 우선순위가 더 높음)
        _fieldViewVCam.gameObject.SetActive(viewType == E_BATTLE_CAMERA_VIEW_TYPE.FIELD_VIEW);
        _allyShoulderViewVCam.gameObject.SetActive(viewType == E_BATTLE_CAMERA_VIEW_TYPE.ALLY_SHOULDER_VIEW);
        _enemyShoulderViewVCam.gameObject.SetActive(viewType == E_BATTLE_CAMERA_VIEW_TYPE.ENEMY_SHOULDER_VIEW);
    }
    #endregion

    #region Timeline
    private PlayableDirector SpawnTimeline(GameObject timelinePrefab, Transform parent)
    {
        var timelineGO = Instantiate(timelinePrefab, parent);
        timelineGO.SetActive(false);

        var timeline = timelineGO.GetComponent<PlayableDirector>();
        timeline.BindSignalReceiver(_signalReceiver);
        return timeline;
    }

    private void ReleaseTimeline(ref PlayableDirector timeline)
    {
        if (timeline == null)
        {
            return;
        }

        timeline.Stop();
        Destroy(timeline.gameObject);
        timeline = null;
    }

    private void StartBattleDirectionTransition(Action endCallback)
    {
        StartCoroutine(WaitForDetectVCam(endCallback));
    }

    private IEnumerator WaitForDetectVCam(Action endCallback)
    {
        yield return null;
        endCallback?.Invoke();
    }
    #endregion
}
