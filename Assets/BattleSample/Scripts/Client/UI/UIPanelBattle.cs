using System.Collections;
using BattleCommon;
using UnityEngine;
using UnityEngine.UI;
using CharacterInfo = BattleCommon.CharacterInfo;

[DefaultExecutionOrder(200)]    // 시네머신 브레인(100)이 카메라 옮긴 뒤에 데미지 숫자 위치 맞추기 위함
public class UIPanelBattle : MonoBehaviour
{
    private const float DAMAGE_SHOW_TIME = 0.8f;
    private const float DAMAGE_TEXT_HEIGHT = 2.4f;     // 유닛 발밑에서 머리 위까지

    [Header("[ Ally ]")]
    [SerializeField] private Text _allyNameText;
    [SerializeField] private RectTransform _allyHealthPointFill;
    [SerializeField] private Text _allyHealthPointText;
    [SerializeField] private Text _allyDamageText;

    [Header("[ Enemy ]")]
    [SerializeField] private Text _enemyNameText;
    [SerializeField] private RectTransform _enemyHealthPointFill;
    [SerializeField] private Text _enemyHealthPointText;
    [SerializeField] private Text _enemyDamageText;

    [Header("[ Skill Info ]")]
    [SerializeField] private GameObject _skillInfoGO;
    [SerializeField] private Text _skillInfoText;

    private Canvas _canvas;
    private Transform _allyUnitTransform;
    private Transform _enemyUnitTransform;
    private Coroutine _allyDamageCoroutine;
    private Coroutine _enemyDamageCoroutine;

    private void Awake()
    {
        _canvas = GetComponentInParent<Canvas>();
    }

    private void LateUpdate()
    {
        // 카메라 바뀌어도 맞은 유닛 위에 보이게 매 프레임 위치 맞춤
        FollowUnit(_allyDamageText, _allyUnitTransform);
        FollowUnit(_enemyDamageText, _enemyUnitTransform);
    }

    public void SetUnitTransforms(Transform allyUnitTransform, Transform enemyUnitTransform)
    {
        _allyUnitTransform = allyUnitTransform;
        _enemyUnitTransform = enemyUnitTransform;
    }

    public void InitializePanel(CharacterInfo allyInfo, CharacterInfo enemyInfo)
    {
        _allyNameText.text = allyInfo.Name;
        _enemyNameText.text = enemyInfo.Name;
        UpdateHealthPoint(true, allyInfo.CurrentHealthPoint, allyInfo.CurrentMaxHealthPoint);
        UpdateHealthPoint(false, enemyInfo.CurrentHealthPoint, enemyInfo.CurrentMaxHealthPoint);

        HideDamage();
        HideSkillInfo();
    }

    #region [ Health Point ]
    public void UpdateHealthPoint(bool isAlly, int healthPoint, int maxHealthPoint)
    {
        var healthPointFill = isAlly ? _allyHealthPointFill : _enemyHealthPointFill;
        var healthPointText = isAlly ? _allyHealthPointText : _enemyHealthPointText;

        // 체력 바는 오른쪽 앵커 줄여서 길이 조절
        float ratio = maxHealthPoint > 0 ? (float)healthPoint / maxHealthPoint : 0f;
        healthPointFill.anchorMax = new Vector2(ratio, 1f);
        healthPointText.text = $"{healthPoint} / {maxHealthPoint}";
    }
    #endregion

    #region [ Skill Info ]
    public void ShowSkillInfo(string message)
    {
        _skillInfoText.text = message;
        _skillInfoGO.SetActive(true);
    }

    public void HideSkillInfo()
    {
        _skillInfoGO.SetActive(false);
    }
    #endregion

    #region [ Damage ]
    public void ShowDamage(bool isAllyDefender, E_HIT_TYPE hitType, int damage)
    {
        var message = GetDamageMessage(hitType, damage);
        if (isAllyDefender)
        {
            ShowDamageText(ref _allyDamageCoroutine, _allyDamageText, message);
        }
        else
        {
            ShowDamageText(ref _enemyDamageCoroutine, _enemyDamageText, message);
        }
    }

    public void HideDamage()
    {
        if (_allyDamageCoroutine != null)
        {
            StopCoroutine(_allyDamageCoroutine);
            _allyDamageCoroutine = null;
        }

        if (_enemyDamageCoroutine != null)
        {
            StopCoroutine(_enemyDamageCoroutine);
            _enemyDamageCoroutine = null;
        }

        _allyDamageText.gameObject.SetActive(false);
        _enemyDamageText.gameObject.SetActive(false);
    }

    private static string GetDamageMessage(E_HIT_TYPE hitType, int damage)
    {
        switch (hitType)
        {
            case E_HIT_TYPE.MISS:
                return "MISS";
            case E_HIT_TYPE.CRITICAL:
                return $"CRITICAL {damage}";
            default:
                return damage.ToString();
        }
    }

    private void ShowDamageText(ref Coroutine damageCoroutine, Text damageText, string message)
    {
        // 연속 타격이면 앞 숫자 지우고 새로 띄움
        if (damageCoroutine != null)
        {
            StopCoroutine(damageCoroutine);
        }

        damageText.text = message;
        damageText.gameObject.SetActive(true);
        damageCoroutine = StartCoroutine(HideDamageText(damageText));
    }

    private IEnumerator HideDamageText(Text damageText)
    {
        yield return new WaitForSeconds(DAMAGE_SHOW_TIME);
        damageText.gameObject.SetActive(false);
    }

    private void FollowUnit(Text damageText, Transform unitTransform)
    {
        if (!damageText.gameObject.activeSelf || unitTransform == null)
        {
            return;
        }

        var screenPoint = Camera.main.WorldToScreenPoint(unitTransform.position + Vector3.up * DAMAGE_TEXT_HEIGHT);

        // 카메라 뒤에 있으면 그대로 둠
        if (screenPoint.z < 0f)
        {
            return;
        }

        var uiCamera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
        var parentRectTransform = (RectTransform)damageText.rectTransform.parent;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRectTransform, screenPoint, uiCamera, out var localPoint))
        {
            damageText.rectTransform.localPosition = localPoint;
        }
    }
    #endregion
}
