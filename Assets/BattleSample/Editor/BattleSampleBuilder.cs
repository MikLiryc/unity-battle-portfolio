using System;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class BattleSampleBuilder
{
    #region Constants
    private const string ROOT_PATH = "Assets/BattleSample";
    private const string GENERATED_PATH = ROOT_PATH + "/Generated";
    private const string ANIMATION_PATH = GENERATED_PATH + "/Animations";
    private const string TIMELINE_PATH = GENERATED_PATH + "/Timelines";
    private const string PREFAB_PATH = GENERATED_PATH + "/Prefabs";
    private const string MATERIAL_PATH = GENERATED_PATH + "/Materials";
    private const string SCENE_FOLDER_PATH = ROOT_PATH + "/Scenes";
    private const string SCENE_PATH = SCENE_FOLDER_PATH + "/BattleSample.unity";
    private const string MOCK_RESPONSE_PATH = ROOT_PATH + "/MockResponses/battle_normal.json";

    // BattleDirector가 Timeline 생성 후 이 이름으로 트랙 찾아서 유닛 Animator 연결
    private const string ALLY_TRACK_NAME = "Ally";
    private const string ENEMY_TRACK_NAME = "Enemy";
    private const string ATTACKER_TRACK_NAME = "Attacker";
    private const string SIGNAL_TRACK_NAME = "Signals";

    // 유닛 애니메이션은 Animator(Model) 아래 Body만 움직임
    private const string BODY_PATH = "Body";
    private const float BODY_HEIGHT = 1f;                   // 캡슐 중심 높이
    private const float UNIT_POSITION_X = 2.5f;             // 아군은 -x, 적은 +x에서 서로 마주 봄

    // Timeline 프리팹 가상 카메라가 기본 시점보다 우선
    private const int BASE_VCAM_PRIORITY = 10;
    private const int TIMELINE_VCAM_PRIORITY = 20;
    private const float CAMERA_BLEND_TIME = 0.5f;

    // 끝 프레임에 두면 재생이 먼저 멈춰서 시그널이 빠질 수 있기 때문에 끝 시그널은 조금 앞에 둠
    private const double END_SIGNAL_OFFSET = 0.05;
    #endregion

    // 클립마다 Body 위치, 회전 모두 키로 잡음
    private static readonly string[] s_bodyPropertyNames =
    {
        "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z",
        "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w",
    };

    #region Sub-classes
    // 위치와 회전을 매번 같이 잡아서 어떤 클립이 끝나도 중간 자세가 안 남게 함
    private struct BodyKey
    {
        public float Time;
        public Vector3 Position;
        public Vector3 EulerAngles;

        public BodyKey(float time, float y, float z, float rotationX = 0f, float rotationZ = 0f)
        {
            Time = time;
            Position = new Vector3(0f, y, z);
            EulerAngles = new Vector3(rotationX, 0f, rotationZ);
        }
    }

    private class SampleMaterials
    {
        public Material Ally;
        public Material Enemy;
        public Material Visor;
        public Material Ground;
    }

    // BattleDirector 시그널 메서드와 하나씩 짝
    private class SignalAssets
    {
        public SignalAsset EnterBattleFieldEnd;
        public SignalAsset ConfrontationEnd;
        public SignalAsset SkillReadyEnd;
        public SignalAsset SkillFailEnd;
        public SignalAsset ActionEvent;
        public SignalAsset StrongSkillEnd;
        public SignalAsset HealthCheckEnd;
        public SignalAsset ResultEnd;
    }

    // BattleDirector Timeline 프리팹 필드와 같은 구성
    private class TimelinePrefabs
    {
        public GameObject EnterBattleField;
        public GameObject Confrontation;
        public GameObject SkillReady;
        public GameObject SkillFail;
        public GameObject StrongSkill;
        public GameObject HealthCheck;
        public GameObject Result;
    }

    private class BaseVirtualCameras
    {
        public CinemachineCamera FieldView;
        public CinemachineCamera AllyShoulderView;
        public CinemachineCamera EnemyShoulderView;
    }
    #endregion

    [MenuItem("Tools/Battle Sample/Build Sample Scene")]
    public static void BuildSampleScene()
    {
        // 열린 씬 수정 사항 저장할지 먼저 물어봄 (배치 모드는 안 물어봄)
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        Debug.Log("=========================== Build Battle Sample ===========================");

        ResetFolders();

        var materials = CreateMaterials();
        var unitAnimatorController = CreateUnitAnimatorController();
        var signals = CreateSignals();
        var timelinePrefabs = CreateTimelinePrefabs(signals);
        CreateScene(materials, unitAnimatorController, signals, timelinePrefabs);

        AssetDatabase.SaveAssets();
        Debug.Log($"=========================== Build Battle Sample Done - Scene : [ {SCENE_PATH} ] ===========================");
    }

    #region Folders
    private static void ResetFolders()
    {
        AssetDatabase.DeleteAsset(GENERATED_PATH);
        AssetDatabase.DeleteAsset(SCENE_PATH);

        AssetDatabase.CreateFolder(ROOT_PATH, "Generated");
        AssetDatabase.CreateFolder(GENERATED_PATH, "Animations");
        AssetDatabase.CreateFolder(GENERATED_PATH, "Timelines");
        AssetDatabase.CreateFolder(GENERATED_PATH, "Prefabs");
        AssetDatabase.CreateFolder(GENERATED_PATH, "Materials");

        if (!AssetDatabase.IsValidFolder(SCENE_FOLDER_PATH))
        {
            AssetDatabase.CreateFolder(ROOT_PATH, "Scenes");
        }
    }
    #endregion

    #region Materials
    private static SampleMaterials CreateMaterials()
    {
        return new SampleMaterials
        {
            Ally = CreateMaterial("Ally", new Color(0.25f, 0.55f, 1f)),
            Enemy = CreateMaterial("Enemy", new Color(1f, 0.35f, 0.3f)),
            Visor = CreateMaterial("Visor", new Color(0.1f, 0.1f, 0.12f)),
            Ground = CreateMaterial("Ground", new Color(0.32f, 0.34f, 0.38f)),
        };
    }

    private static Material CreateMaterial(string materialName, Color color)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            throw new InvalidOperationException("URP Lit shader not found.");
        }

        var material = new Material(shader);
        material.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(material, $"{MATERIAL_PATH}/{materialName}.mat");
        return material;
    }
    #endregion

    #region Unit Animation
    private static AnimatorController CreateUnitAnimatorController()
    {
        // 제자리 호흡 (Timeline 끝나고 Idle로 돌아오면 Body가 기본 자세로 맞춰짐)
        var idleClip = CreateBodyClip("Idle", true,
            new BodyKey(0f, BODY_HEIGHT, 0f),
            new BodyKey(0.8f, BODY_HEIGHT + 0.06f, 0f),
            new BodyKey(1.6f, BODY_HEIGHT, 0f));

        // 뒤로 젖혔다가 앞으로 찌름 (찌르는 순간 타격, 끝나기 직전 스킬 종료)
        var normalSkillClip = CreateBodyClip("NormalSkill", false,
            new BodyKey(0f, BODY_HEIGHT, 0f),
            new BodyKey(0.15f, BODY_HEIGHT, -0.3f, -12f),
            new BodyKey(0.3f, BODY_HEIGHT, 1.4f, 18f),
            new BodyKey(0.6f, BODY_HEIGHT, 0.5f, 6f),
            new BodyKey(0.9f, BODY_HEIGHT, 0f));
        SetAnimationEvents(normalSkillClip,
            new AnimationEvent { time = 0.3f, functionName = nameof(BattleUnitAnimationController.OnActionEventOccurs) },
            new AnimationEvent { time = 0.85f, functionName = nameof(BattleUnitAnimationController.OnSkillAnimEnds) });

        var hitClip = CreateBodyClip("Hit", false,
            new BodyKey(0f, BODY_HEIGHT, 0f),
            new BodyKey(0.1f, BODY_HEIGHT, -0.35f, -15f),
            new BodyKey(0.45f, BODY_HEIGHT, 0f));

        // 뒤로 쓰러진 뒤 마지막 자세를 유지
        var deadClip = CreateBodyClip("Dead", false,
            new BodyKey(0f, BODY_HEIGHT, 0f),
            new BodyKey(0.2f, BODY_HEIGHT + 0.1f, -0.3f, -25f),
            new BodyKey(0.7f, 0.4f, -0.8f, -90f));

        var victoryClip = CreateBodyClip("Victory", true,
            new BodyKey(0f, BODY_HEIGHT, 0f),
            new BodyKey(0.25f, BODY_HEIGHT + 0.7f, 0f, -8f),
            new BodyKey(0.5f, BODY_HEIGHT, 0f),
            new BodyKey(1f, BODY_HEIGHT, 0f));

        var controller = AnimatorController.CreateAnimatorControllerAtPath($"{ANIMATION_PATH}/BattleUnit.controller");
        var stateMachine = controller.layers[0].stateMachine;

        var idleState = AddState(stateMachine, E_BATTLE_ANIMATION_TYPE.Idle, idleClip);
        stateMachine.defaultState = idleState;

        // 일반 스킬, 피격은 끝나면 Idle로 (사망, 승리는 그대로 유지)
        AddExitToIdle(AddState(stateMachine, E_BATTLE_ANIMATION_TYPE.NormalSkill, normalSkillClip), idleState);
        AddExitToIdle(AddState(stateMachine, E_BATTLE_ANIMATION_TYPE.Hit, hitClip), idleState);
        AddState(stateMachine, E_BATTLE_ANIMATION_TYPE.Dead, deadClip);
        AddState(stateMachine, E_BATTLE_ANIMATION_TYPE.Victory, victoryClip);

        return controller;
    }

    private static AnimatorState AddState(AnimatorStateMachine stateMachine, E_BATTLE_ANIMATION_TYPE animationType, Motion clip)
    {
        var state = stateMachine.AddState(animationType.ToString());
        state.motion = clip;
        return state;
    }

    private static void AddExitToIdle(AnimatorState state, AnimatorState idleState)
    {
        var transition = state.AddTransition(idleState);
        transition.hasExitTime = true;
        transition.exitTime = 1f;
        transition.hasFixedDuration = true;
        transition.duration = 0.1f;
    }

    private static AnimationClip CreateBodyClip(string clipName, bool isLoop, params BodyKey[] keys)
    {
        var curves = new AnimationCurve[s_bodyPropertyNames.Length];
        for (int i = 0; i < curves.Length; i++)
        {
            curves[i] = new AnimationCurve();
        }

        foreach (var key in keys)
        {
            var rotation = Quaternion.Euler(key.EulerAngles);
            var values = new[] { key.Position.x, key.Position.y, key.Position.z, rotation.x, rotation.y, rotation.z, rotation.w };
            for (int i = 0; i < values.Length; i++)
            {
                curves[i].AddKey(key.Time, values[i]);
            }
        }

        var clip = new AnimationClip { name = clipName };
        for (int i = 0; i < curves.Length; i++)
        {
            var binding = EditorCurveBinding.FloatCurve(BODY_PATH, typeof(Transform), s_bodyPropertyNames[i]);
            AnimationUtility.SetEditorCurve(clip, binding, curves[i]);
        }

        if (isLoop)
        {
            var clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
            clipSettings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, clipSettings);
        }

        AssetDatabase.CreateAsset(clip, $"{ANIMATION_PATH}/{clipName}.anim");
        return clip;
    }

    private static void SetAnimationEvents(AnimationClip clip, params AnimationEvent[] animationEvents)
    {
        AnimationUtility.SetAnimationEvents(clip, animationEvents);
        EditorUtility.SetDirty(clip);
    }
    #endregion

    #region Signals
    private static SignalAssets CreateSignals()
    {
        return new SignalAssets
        {
            EnterBattleFieldEnd = CreateSignal("EnterBattleFieldEnd"),
            ConfrontationEnd = CreateSignal("ConfrontationEnd"),
            SkillReadyEnd = CreateSignal("SkillReadyEnd"),
            SkillFailEnd = CreateSignal("SkillFailEnd"),
            ActionEvent = CreateSignal("ActionEvent"),
            StrongSkillEnd = CreateSignal("StrongSkillEnd"),
            HealthCheckEnd = CreateSignal("HealthCheckEnd"),
            ResultEnd = CreateSignal("ResultEnd"),
        };
    }

    private static SignalAsset CreateSignal(string signalName)
    {
        var signal = ScriptableObject.CreateInstance<SignalAsset>();
        AssetDatabase.CreateAsset(signal, $"{TIMELINE_PATH}/{signalName}.signal");
        return signal;
    }
    #endregion

    #region Timeline
    // 카메라 위치는 프리팹이 생성되는 부모 기준 (스킬 단계는 유닛 아래에 생성되고 +z가 상대 쪽)
    private static TimelinePrefabs CreateTimelinePrefabs(SignalAssets signals)
    {
        var timelinePrefabs = new TimelinePrefabs();

        // Timeline에서 재생해도 클립 애니메이션 이벤트가 불리기 때문에 Timeline용 클립은 이벤트 없이 따로 만듦

        // 전장 입장: 두 유닛이 뒤에서 걸어 들어옴
        var enterBattleFieldClip = CreateBodyClip("TL_EnterBattleField", false,
            new BodyKey(0f, BODY_HEIGHT, -4f),
            new BodyKey(0.25f, BODY_HEIGHT + 0.12f, -3.33f),
            new BodyKey(0.5f, BODY_HEIGHT, -2.67f),
            new BodyKey(0.75f, BODY_HEIGHT + 0.12f, -2f),
            new BodyKey(1f, BODY_HEIGHT, -1.33f),
            new BodyKey(1.25f, BODY_HEIGHT + 0.12f, -0.67f),
            new BodyKey(1.5f, BODY_HEIGHT, 0f));
        var enterBattleFieldTimeline = CreateTimeline("EnterBattleField", 2.0);
        AddAnimationTrack(enterBattleFieldTimeline, ALLY_TRACK_NAME, enterBattleFieldClip);
        AddAnimationTrack(enterBattleFieldTimeline, ENEMY_TRACK_NAME, enterBattleFieldClip);
        AddEndSignal(enterBattleFieldTimeline, signals.EnterBattleFieldEnd);
        timelinePrefabs.EnterBattleField = CreateTimelinePrefab("EnterBattleField", enterBattleFieldTimeline, new Vector3(0f, 2.4f, -10.5f), new Vector3(0f, 1.1f, 0f), 45f);

        // 대치: 두 유닛을 낮은 시점에서 잡음
        var confrontationTimeline = CreateTimeline("Confrontation", 1.5);
        AddEndSignal(confrontationTimeline, signals.ConfrontationEnd);
        timelinePrefabs.Confrontation = CreateTimelinePrefab("Confrontation", confrontationTimeline, new Vector3(0f, 1.1f, -6.5f), new Vector3(0f, 1.3f, 0f), 42f);

        // 강스킬 준비 자세: 웅크려 힘을 모았다가 일어섬
        var skillReadyClip = CreateBodyClip("TL_SkillReady", false,
            new BodyKey(0f, BODY_HEIGHT, 0f),
            new BodyKey(0.25f, 0.8f, -0.2f, -12f),
            new BodyKey(0.4f, 0.8f, -0.2f, -12f, 6f),
            new BodyKey(0.55f, 0.8f, -0.2f, -12f, -6f),
            new BodyKey(0.7f, 0.8f, -0.2f, -12f),
            new BodyKey(0.95f, 1.3f, 0f),
            new BodyKey(1.2f, 1.3f, 0f));
        var skillReadyTimeline = CreateTimeline("SkillReady", 1.2);
        AddAnimationTrack(skillReadyTimeline, ATTACKER_TRACK_NAME, skillReadyClip);
        AddEndSignal(skillReadyTimeline, signals.SkillReadyEnd);
        timelinePrefabs.SkillReady = CreateTimelinePrefab("SkillReady", skillReadyTimeline, new Vector3(1.5f, 1.6f, 2.8f), new Vector3(0f, 1.1f, 0f), 35f);

        // 강스킬 발동 실패: 비틀거리다 기본 자세로 (이어서 일반 스킬)
        var skillFailClip = CreateBodyClip("TL_SkillFail", false,
            new BodyKey(0f, 1.3f, 0f),
            new BodyKey(0.2f, 0.9f, 0f, 0f, 18f),
            new BodyKey(0.4f, BODY_HEIGHT, 0f, 0f, -14f),
            new BodyKey(0.6f, BODY_HEIGHT, 0f, 0f, 8f),
            new BodyKey(0.8f, BODY_HEIGHT, 0f),
            new BodyKey(1f, BODY_HEIGHT, 0f));
        var skillFailTimeline = CreateTimeline("SkillFail", 1.0);
        AddAnimationTrack(skillFailTimeline, ATTACKER_TRACK_NAME, skillFailClip);
        AddEndSignal(skillFailTimeline, signals.SkillFailEnd);
        timelinePrefabs.SkillFail = CreateTimelinePrefab("SkillFail", skillFailTimeline, new Vector3(-1.5f, 1.5f, 2.6f), new Vector3(0f, 1f, 0f), 38f);

        // 강스킬: 뛰어올라 두 번 내려찍고 돌아옴 (내려찍는 순간마다 타격 시그널)
        var strongSkillClip = CreateBodyClip("TL_StrongSkill", false,
            new BodyKey(0f, 1.3f, 0f),
            new BodyKey(0.3f, 2.5f, 1.5f, -20f),
            new BodyKey(0.55f, BODY_HEIGHT, 3.2f, 30f),
            new BodyKey(0.8f, 1.4f, 2.7f, -10f),
            new BodyKey(1.05f, BODY_HEIGHT, 3.4f, 35f),
            new BodyKey(1.45f, 1.6f, 1.5f),
            new BodyKey(1.8f, BODY_HEIGHT, 0f),
            new BodyKey(2f, BODY_HEIGHT, 0f));
        var strongSkillTimeline = CreateTimeline("StrongSkill", 2.0);
        AddAnimationTrack(strongSkillTimeline, ATTACKER_TRACK_NAME, strongSkillClip);
        AddSignal(strongSkillTimeline, signals.ActionEvent, 0.55);
        AddSignal(strongSkillTimeline, signals.ActionEvent, 1.05);
        AddEndSignal(strongSkillTimeline, signals.StrongSkillEnd);
        timelinePrefabs.StrongSkill = CreateTimelinePrefab("StrongSkill", strongSkillTimeline, new Vector3(5.2f, 2.4f, 2.5f), new Vector3(0f, 1.2f, 2.5f), 50f);

        // 체력 확인: 방어자를 앞에서 잡음 (쓰러지거나 버티는 애니메이션은 BattleDirector가 재생)
        var healthCheckTimeline = CreateTimeline("HealthCheck", 1.2);
        AddEndSignal(healthCheckTimeline, signals.HealthCheckEnd);
        timelinePrefabs.HealthCheck = CreateTimelinePrefab("HealthCheck", healthCheckTimeline, new Vector3(1.3f, 1.6f, 3f), new Vector3(0f, 1f, 0f), 38f);

        // 결과: 두 유닛을 정면에서 잡음
        var resultTimeline = CreateTimeline("Result", 1.5);
        AddEndSignal(resultTimeline, signals.ResultEnd);
        timelinePrefabs.Result = CreateTimelinePrefab("Result", resultTimeline, new Vector3(0f, 1.8f, -7f), new Vector3(0f, 1.1f, 0f), 40f);

        return timelinePrefabs;
    }

    private static TimelineAsset CreateTimeline(string timelineName, double duration)
    {
        var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
        AssetDatabase.CreateAsset(timeline, $"{TIMELINE_PATH}/{timelineName}.playable");

        // 끝 시그널을 길이 기준으로 놓기 때문에 길이 고정
        timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
        timeline.fixedDuration = duration;
        return timeline;
    }

    private static void AddAnimationTrack(TimelineAsset timeline, string trackName, AnimationClip clip)
    {
        var track = timeline.CreateTrack<AnimationTrack>(trackName);
        track.CreateClip(clip);
    }

    private static void AddEndSignal(TimelineAsset timeline, SignalAsset signal)
    {
        AddSignal(timeline, signal, timeline.fixedDuration - END_SIGNAL_OFFSET);
    }

    private static void AddSignal(TimelineAsset timeline, SignalAsset signal, double time)
    {
        SignalTrack signalTrack = null;
        foreach (var track in timeline.GetOutputTracks())
        {
            if (track is SignalTrack existSignalTrack)
            {
                signalTrack = existSignalTrack;
                break;
            }
        }

        if (signalTrack == null)
        {
            signalTrack = timeline.CreateTrack<SignalTrack>(SIGNAL_TRACK_NAME);
        }

        var signalEmitter = signalTrack.CreateMarker<SignalEmitter>(time);
        signalEmitter.asset = signal;
        signalEmitter.retroactive = false;
    }

    private static GameObject CreateTimelinePrefab(string prefabName, TimelineAsset timeline, Vector3 cameraPosition, Vector3 cameraTarget, float fieldOfView)
    {
        var timelineGO = new GameObject(prefabName);
        var playableDirector = timelineGO.AddComponent<PlayableDirector>();
        playableDirector.playableAsset = timeline;
        playableDirector.playOnAwake = false;       // 켜져있으면 카메라 잡히기 전에 재생되어버림
        playableDirector.extrapolationMode = DirectorWrapMode.None;

        // 프리팹 살아있는 동안 이 카메라가 화면 잡음
        CreateVirtualCamera("VCam", timelineGO.transform, cameraPosition, cameraTarget, fieldOfView, TIMELINE_VCAM_PRIORITY);

        timelineGO.SetActive(false);
        var prefab = PrefabUtility.SaveAsPrefabAsset(timelineGO, $"{PREFAB_PATH}/{prefabName}.prefab");
        Object.DestroyImmediate(timelineGO);
        return prefab;
    }
    #endregion

    #region Scene
    private static void CreateScene(SampleMaterials materials, AnimatorController unitAnimatorController, SignalAssets signals, TimelinePrefabs timelinePrefabs)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        CreateEnvironment(materials);
        var baseVirtualCameras = CreateCameras();
        var allyUnit = CreateUnit("AllyUnit", -UNIT_POSITION_X, 90f, materials.Ally, materials.Visor, unitAnimatorController);
        var enemyUnit = CreateUnit("EnemyUnit", UNIT_POSITION_X, -90f, materials.Enemy, materials.Visor, unitAnimatorController);
        var battleDirector = CreateBattleDirector(baseVirtualCameras, signals, timelinePrefabs);

        var canvasTransform = CreateCanvas();
        var uiPanel = CreateUIPanel(canvasTransform);
        var uiResultPopup = CreateUIResultPopup(canvasTransform);
        CreateEventSystem();

        CreateSceneController(battleDirector, allyUnit, enemyUnit, uiPanel, uiResultPopup);

        EditorSceneManager.SaveScene(scene, SCENE_PATH);

        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(SCENE_PATH, true) };
    }

    private static void CreateEnvironment(SampleMaterials materials)
    {
        var lightGO = new GameObject("Directional Light");
        lightGO.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
        var directionalLight = lightGO.AddComponent<Light>();
        directionalLight.type = LightType.Directional;
        directionalLight.intensity = 1.2f;
        directionalLight.shadows = LightShadows.Soft;

        CreatePrimitive(PrimitiveType.Plane, "Ground", null, Vector3.zero, new Vector3(2.4f, 1f, 1.4f), materials.Ground);
    }

    private static BaseVirtualCameras CreateCameras()
    {
        var camerasGO = new GameObject("Cameras");

        var mainCameraGO = new GameObject("Main Camera");
        mainCameraGO.tag = "MainCamera";
        mainCameraGO.transform.SetParent(camerasGO.transform, false);
        var mainCamera = mainCameraGO.AddComponent<Camera>();
        mainCamera.clearFlags = CameraClearFlags.SolidColor;
        mainCamera.backgroundColor = new Color(0.11f, 0.12f, 0.15f);
        mainCameraGO.AddComponent<AudioListener>();

        // 가상 카메라 바뀔 때 짧게 블렌드
        var cinemachineBrain = mainCameraGO.AddComponent<CinemachineBrain>();
        cinemachineBrain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, CAMERA_BLEND_TIME);

        // 기본 시점: 전체, 아군 어깨 너머, 적 어깨 너머
        var baseVirtualCameras = new BaseVirtualCameras
        {
            FieldView = CreateVirtualCamera("FieldViewVCam", camerasGO.transform, new Vector3(0f, 3f, -9.5f), new Vector3(0f, 1f, 0f), 40f, BASE_VCAM_PRIORITY),
            AllyShoulderView = CreateVirtualCamera("AllyShoulderViewVCam", camerasGO.transform, new Vector3(-4.7f, 2.3f, -1.2f), new Vector3(1f, 1.1f, 0f), 45f, BASE_VCAM_PRIORITY),
            EnemyShoulderView = CreateVirtualCamera("EnemyShoulderViewVCam", camerasGO.transform, new Vector3(4.7f, 2.3f, 1.2f), new Vector3(-1f, 1.1f, 0f), 45f, BASE_VCAM_PRIORITY),
        };

        // 처음에는 전체 시점만 켜둠 (BattleDirector.SetCameraView와 같은 규칙)
        baseVirtualCameras.AllyShoulderView.gameObject.SetActive(false);
        baseVirtualCameras.EnemyShoulderView.gameObject.SetActive(false);
        return baseVirtualCameras;
    }

    private static CinemachineCamera CreateVirtualCamera(string cameraName, Transform parent, Vector3 position, Vector3 target, float fieldOfView, int priority)
    {
        var cameraGO = new GameObject(cameraName);
        cameraGO.transform.SetParent(parent, false);
        cameraGO.transform.localPosition = position;
        cameraGO.transform.localRotation = Quaternion.LookRotation(target - position);

        var virtualCamera = cameraGO.AddComponent<CinemachineCamera>();
        virtualCamera.Priority = priority;
        virtualCamera.Lens.FieldOfView = fieldOfView;
        return virtualCamera;
    }

    private static BattleUnitController CreateUnit(string unitName, float positionX, float rotationY, Material bodyMaterial, Material visorMaterial, RuntimeAnimatorController animatorController)
    {
        var unitGO = new GameObject(unitName);
        unitGO.transform.SetPositionAndRotation(new Vector3(positionX, 0f, 0f), Quaternion.Euler(0f, rotationY, 0f));

        var modelGO = new GameObject("Model");
        modelGO.transform.SetParent(unitGO.transform, false);

        var bodyGO = CreatePrimitive(PrimitiveType.Capsule, BODY_PATH, modelGO.transform, new Vector3(0f, BODY_HEIGHT, 0f), new Vector3(0.8f, 1f, 0.8f), bodyMaterial);
        CreatePrimitive(PrimitiveType.Cube, "Visor", bodyGO.transform, new Vector3(0f, 0.45f, 0.42f), new Vector3(0.7f, 0.15f, 0.25f), visorMaterial);

        // RequireComponent로 Animator 같이 붙음
        var animationController = modelGO.AddComponent<BattleUnitAnimationController>();
        var animator = modelGO.GetComponent<Animator>();
        animator.runtimeAnimatorController = animatorController;
        animator.applyRootMotion = false;

        var unitController = unitGO.AddComponent<BattleUnitController>();
        SetField(unitController, "_animationController", animationController);
        return unitController;
    }

    private static GameObject CreatePrimitive(PrimitiveType primitiveType, string objectName, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
    {
        var primitiveGO = GameObject.CreatePrimitive(primitiveType);
        primitiveGO.name = objectName;
        primitiveGO.transform.SetParent(parent, false);
        primitiveGO.transform.localPosition = localPosition;
        primitiveGO.transform.localScale = localScale;
        primitiveGO.GetComponent<Renderer>().sharedMaterial = material;

        // 충돌은 안 씀
        Object.DestroyImmediate(primitiveGO.GetComponent<Collider>());
        return primitiveGO;
    }

    private static BattleDirector CreateBattleDirector(BaseVirtualCameras baseVirtualCameras, SignalAssets signals, TimelinePrefabs timelinePrefabs)
    {
        var directorGO = new GameObject("BattleDirector");
        var battleDirector = directorGO.AddComponent<BattleDirector>();
        var signalReceiver = directorGO.AddComponent<SignalReceiver>();

        var timelineParentGO = new GameObject("Timelines");
        timelineParentGO.transform.SetParent(directorGO.transform, false);

        SetField(battleDirector, "_enterBattleFieldTimelinePrefab", timelinePrefabs.EnterBattleField);
        SetField(battleDirector, "_confrontationTimelinePrefab", timelinePrefabs.Confrontation);
        SetField(battleDirector, "_skillReadyTimelinePrefab", timelinePrefabs.SkillReady);
        SetField(battleDirector, "_skillFailTimelinePrefab", timelinePrefabs.SkillFail);
        SetField(battleDirector, "_strongSkillTimelinePrefab", timelinePrefabs.StrongSkill);
        SetField(battleDirector, "_healthCheckTimelinePrefab", timelinePrefabs.HealthCheck);
        SetField(battleDirector, "_resultTimelinePrefab", timelinePrefabs.Result);
        SetField(battleDirector, "_timelineParent", timelineParentGO.transform);
        SetField(battleDirector, "_signalReceiver", signalReceiver);
        SetField(battleDirector, "_fieldViewVCam", baseVirtualCameras.FieldView);
        SetField(battleDirector, "_allyShoulderViewVCam", baseVirtualCameras.AllyShoulderView);
        SetField(battleDirector, "_enemyShoulderViewVCam", baseVirtualCameras.EnemyShoulderView);

        // 생성된 Timeline의 Signal 트랙은 BattleDirector가 이 리시버에 연결
        AddSignalReaction(signalReceiver, signals.EnterBattleFieldEnd, battleDirector.OnEnterBattleFieldEnd);
        AddSignalReaction(signalReceiver, signals.ConfrontationEnd, battleDirector.OnConfrontationEnd);
        AddSignalReaction(signalReceiver, signals.SkillReadyEnd, battleDirector.OnSkillReadyEnd);
        AddSignalReaction(signalReceiver, signals.SkillFailEnd, battleDirector.OnSkillFailEnd);
        AddSignalReaction(signalReceiver, signals.ActionEvent, battleDirector.OnActionEventOccurs);
        AddSignalReaction(signalReceiver, signals.StrongSkillEnd, battleDirector.OnStrongSkillEnd);
        AddSignalReaction(signalReceiver, signals.HealthCheckEnd, battleDirector.OnHealthCheckEnd);
        AddSignalReaction(signalReceiver, signals.ResultEnd, battleDirector.OnResultEnd);

        return battleDirector;
    }

    private static void AddSignalReaction(SignalReceiver signalReceiver, SignalAsset signal, UnityAction call)
    {
        var reaction = new UnityEvent();
        UnityEventTools.AddVoidPersistentListener(reaction, call);
        signalReceiver.AddReaction(signal, reaction);
    }

    private static void CreateEventSystem()
    {
        var eventSystemGO = new GameObject("EventSystem");
        eventSystemGO.AddComponent<EventSystem>();

        // 새 Input System만 켜져있기 때문에 InputSystemUIInputModule 사용
        var inputModule = eventSystemGO.AddComponent<InputSystemUIInputModule>();
        inputModule.AssignDefaultActions();
    }

    private static void CreateSceneController(BattleDirector battleDirector, BattleUnitController allyUnit, BattleUnitController enemyUnit, UIPanelBattle uiPanel, UIPopupBattleResult uiResultPopup)
    {
        var startBattleResponseJson = AssetDatabase.LoadAssetAtPath<TextAsset>(MOCK_RESPONSE_PATH);
        if (startBattleResponseJson == null)
        {
            throw new InvalidOperationException($"Mock response not found. Path : [ {MOCK_RESPONSE_PATH} ]");
        }

        var serverGO = new GameObject("MockBattleServer");
        var mockBattleServer = serverGO.AddComponent<MockBattleServer>();
        SetField(mockBattleServer, "_startBattleResponseJson", startBattleResponseJson);

        var controllerGO = new GameObject("BattleSceneController");
        var sceneController = controllerGO.AddComponent<BattleSceneController>();
        SetField(sceneController, "_battleDirector", battleDirector);
        SetField(sceneController, "_mockBattleServer", mockBattleServer);
        SetField(sceneController, "_allyUnitController", allyUnit);
        SetField(sceneController, "_enemyUnitController", enemyUnit);
        SetField(sceneController, "_uiPanel", uiPanel);
        SetField(sceneController, "_uiResultPopup", uiResultPopup);
    }

    private static void SetField(Object target, string fieldName, Object value)
    {
        var serializedObject = new SerializedObject(target);
        var property = serializedObject.FindProperty(fieldName);
        if (property == null)
        {
            throw new ArgumentException($"Serialized field not found. Field : [ {fieldName} ] target : [ {target.GetType().Name} ]");
        }

        property.objectReferenceValue = value;
        serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }
    #endregion

    #region UI
    private static Transform CreateCanvas()
    {
        var canvasGO = new GameObject("UI");
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        var canvasScaler = canvasGO.AddComponent<CanvasScaler>();
        canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
        canvasScaler.matchWidthOrHeight = 0.5f;

        canvasGO.AddComponent<GraphicRaycaster>();
        return canvasGO.transform;
    }

    private static UIPanelBattle CreateUIPanel(Transform canvasTransform)
    {
        var panelRect = CreateStretchRect("UIPanelBattle", canvasTransform);
        var uiPanel = panelRect.gameObject.AddComponent<UIPanelBattle>();

        CreateHealthPointHUD(panelRect, true, new Color(0.3f, 0.6f, 1f), out var allyNameText, out var allyHealthPointFill, out var allyHealthPointText);
        CreateHealthPointHUD(panelRect, false, new Color(1f, 0.4f, 0.35f), out var enemyNameText, out var enemyHealthPointFill, out var enemyHealthPointText);

        // 피격 숫자는 맞은 쪽 위치에 띄움
        var allyDamageText = CreateDamageText("AllyDamage", panelRect, new Vector2(0.27f, 0.64f));
        var enemyDamageText = CreateDamageText("EnemyDamage", panelRect, new Vector2(0.73f, 0.64f));

        var skillInfoRect = CreateRect("SkillInfo", panelRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(980f, 76f));
        AddImage(skillInfoRect, new Color(0f, 0f, 0f, 0.6f));
        var skillInfoText = AddText(CreateStretchRect("Text", skillInfoRect), string.Empty, 34, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);

        SetField(uiPanel, "_allyNameText", allyNameText);
        SetField(uiPanel, "_allyHealthPointFill", allyHealthPointFill);
        SetField(uiPanel, "_allyHealthPointText", allyHealthPointText);
        SetField(uiPanel, "_allyDamageText", allyDamageText);
        SetField(uiPanel, "_enemyNameText", enemyNameText);
        SetField(uiPanel, "_enemyHealthPointFill", enemyHealthPointFill);
        SetField(uiPanel, "_enemyHealthPointText", enemyHealthPointText);
        SetField(uiPanel, "_enemyDamageText", enemyDamageText);
        SetField(uiPanel, "_skillInfoGO", skillInfoRect.gameObject);
        SetField(uiPanel, "_skillInfoText", skillInfoText);
        return uiPanel;
    }

    private static void CreateHealthPointHUD(Transform parent, bool isAlly, Color fillColor, out Text nameText, out RectTransform healthPointFill, out Text healthPointText)
    {
        var prefix = isAlly ? "Ally" : "Enemy";
        var anchor = isAlly ? new Vector2(0f, 1f) : new Vector2(1f, 1f);
        var offsetX = isAlly ? 40f : -40f;
        var alignment = isAlly ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;

        var nameRect = CreateRect($"{prefix}Name", parent, anchor, anchor, anchor, new Vector2(offsetX, -36f), new Vector2(620f, 50f));
        nameText = AddText(nameRect, string.Empty, 38, alignment, Color.white, FontStyle.Bold);

        var barRect = CreateRect($"{prefix}HealthPointBar", parent, anchor, anchor, anchor, new Vector2(offsetX, -96f), new Vector2(620f, 38f));
        AddImage(barRect, new Color(0.08f, 0.08f, 0.1f, 0.85f));

        // 길이는 UIPanelBattle이 오른쪽 앵커(anchorMax.x) 바꿔서 줄임
        healthPointFill = CreateStretchRect("Fill", barRect);
        AddImage(healthPointFill, fillColor);

        healthPointText = AddText(CreateStretchRect("HealthPointText", barRect), string.Empty, 26, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
    }

    private static Text CreateDamageText(string objectName, Transform parent, Vector2 anchor)
    {
        var damageRect = CreateRect(objectName, parent, anchor, anchor, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 90f));
        var damageText = AddText(damageRect, string.Empty, 60, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.3f), FontStyle.Bold);
        damageRect.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        return damageText;
    }

    private static UIPopupBattleResult CreateUIResultPopup(Transform canvasTransform)
    {
        // 뒤 화면 어둡게 덮고 입력도 막음
        var popupRect = CreateStretchRect("UIPopupBattleResult", canvasTransform);
        AddImage(popupRect, new Color(0f, 0f, 0f, 0.55f));
        var uiResultPopup = popupRect.gameObject.AddComponent<UIPopupBattleResult>();

        var center = new Vector2(0.5f, 0.5f);
        var windowRect = CreateRect("Window", popupRect, center, center, center, Vector2.zero, new Vector2(780f, 480f));
        AddImage(windowRect, new Color(0.12f, 0.13f, 0.17f, 0.96f));

        var top = new Vector2(0.5f, 1f);
        var titleText = AddText(CreateRect("Title", windowRect, top, top, top, new Vector2(0f, -36f), new Vector2(700f, 90f)), string.Empty, 68, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
        var descriptionText = AddText(CreateRect("Description", windowRect, center, center, center, new Vector2(0f, 10f), new Vector2(700f, 150f)), string.Empty, 30, TextAnchor.MiddleCenter, new Color(0.85f, 0.86f, 0.9f));
        var rematchButton = CreateButton("RematchButton", windowRect, new Vector2(-150f, 40f), "REMATCH", new Color(0.25f, 0.5f, 0.95f));
        var exitButton = CreateButton("ExitButton", windowRect, new Vector2(150f, 40f), "EXIT", new Color(0.35f, 0.36f, 0.42f));

        SetField(uiResultPopup, "_titleText", titleText);
        SetField(uiResultPopup, "_descriptionText", descriptionText);
        SetField(uiResultPopup, "_rematchButton", rematchButton);
        SetField(uiResultPopup, "_exitButton", exitButton);

        // 처음에는 닫아둠 (버튼 리스너는 처음 열릴 때 Awake에서 등록)
        popupRect.gameObject.SetActive(false);
        return uiResultPopup;
    }

    private static Button CreateButton(string buttonName, Transform parent, Vector2 anchoredPosition, string label, Color color)
    {
        var bottom = new Vector2(0.5f, 0f);
        var buttonRect = CreateRect(buttonName, parent, bottom, bottom, bottom, anchoredPosition, new Vector2(260f, 80f));
        var buttonImage = AddImage(buttonRect, color);

        var button = buttonRect.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;

        AddText(CreateStretchRect("Label", buttonRect), label, 32, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
        return button;
    }

    private static RectTransform CreateRect(string objectName, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        var rectGO = new GameObject(objectName, typeof(RectTransform));
        var rectTransform = (RectTransform)rectGO.transform;
        rectTransform.SetParent(parent, false);
        rectTransform.anchorMin = anchorMin;
        rectTransform.anchorMax = anchorMax;
        rectTransform.pivot = pivot;
        rectTransform.anchoredPosition = anchoredPosition;
        rectTransform.sizeDelta = sizeDelta;
        return rectTransform;
    }

    private static RectTransform CreateStretchRect(string objectName, Transform parent)
    {
        return CreateRect(objectName, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
    }

    private static Image AddImage(RectTransform rectTransform, Color color)
    {
        var image = rectTransform.gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private static Text AddText(RectTransform rectTransform, string message, int fontSize, TextAnchor alignment, Color color, FontStyle fontStyle = FontStyle.Normal)
    {
        var text = rectTransform.gameObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = message;
        text.fontSize = fontSize;
        text.fontStyle = fontStyle;
        text.alignment = alignment;
        text.color = color;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }
    #endregion
}
