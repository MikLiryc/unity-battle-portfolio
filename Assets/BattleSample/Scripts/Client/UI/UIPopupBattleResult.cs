using BattleCommon;
using UnityEngine;
using UnityEngine.UI;

public class UIPopupBattleResult : MonoBehaviour
{
    [SerializeField] private Text _titleText;
    [SerializeField] private Text _descriptionText;
    [SerializeField] private Button _rematchButton;
    [SerializeField] private Button _exitButton;

    private IBattleResultPopupHandler _handler;

    private void Awake()
    {
        _rematchButton.onClick.AddListener(OnClickRematchButton);
        _exitButton.onClick.AddListener(OnClickExitButton);
    }

    public void SetHandler(IBattleResultPopupHandler handler)
    {
        _handler = handler;
    }

    public void SetData(BattleReport battleReport)
    {
        var allyInfo = battleReport.AllyInfo;
        var enemyInfo = battleReport.EnemyInfo;

        _titleText.text = GetResultTitle(battleReport.BattleResult);
        _descriptionText.text = $"Turn {battleReport.TurnCount}   Seed {battleReport.RandomSeed}\n"
            + $"{allyInfo.Name}  HP {allyInfo.CurrentHealthPoint} / {allyInfo.CurrentMaxHealthPoint}\n"
            + $"{enemyInfo.Name}  HP {enemyInfo.CurrentHealthPoint} / {enemyInfo.CurrentMaxHealthPoint}";
    }

    public void Open()
    {
        gameObject.SetActive(true);
    }

    public void Close()
    {
        gameObject.SetActive(false);
    }

    private static string GetResultTitle(E_BATTLE_RESULT battleResult)
    {
        switch (battleResult)
        {
            case E_BATTLE_RESULT.ALLY_WIN:
                return "VICTORY";
            case E_BATTLE_RESULT.ENEMY_WIN:
                return "DEFEAT";
            default:
                return "DRAW";
        }
    }

    private void OnClickRematchButton()
    {
        _handler?.RequestRestartBattle();
    }

    private void OnClickExitButton()
    {
        _handler?.RequestExitBattle();
    }
}
