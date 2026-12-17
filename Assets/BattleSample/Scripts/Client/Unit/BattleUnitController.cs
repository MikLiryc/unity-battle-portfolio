using UnityEngine;

public class BattleUnitController : MonoBehaviour, IBattleAnimationControllerDelegate
{
    [SerializeField] private BattleUnitAnimationController _animationController;

    public Animator Animator => _animationController.Animator;

    private BattleDirector _director;

    public void Initialize(BattleDirector director)
    {
        _director = director;
        _animationController.SetAnimationDelegate(this);
    }

    public void PlayAnimation(E_BATTLE_ANIMATION_TYPE animationType)
    {
        _animationController.PlayAnimation(animationType);
    }

    public void ResetToIdle()
    {
        _animationController.ResetAnimation();
    }

    #region IBattleAnimationControllerDelegate
    void IBattleAnimationControllerDelegate.OnActionEventOccurs() => _director.OnActionEventOccurs();
    void IBattleAnimationControllerDelegate.OnSkillAnimEnds() => _director.OnSkillAnimEnds();
    #endregion
}
