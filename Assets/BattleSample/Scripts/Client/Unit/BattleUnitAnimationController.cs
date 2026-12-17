using System.Collections.Generic;
using UnityEngine;

#region Enums & interfaces & sub-classes
#region Enums
// Animator 상태 이름과 같음
public enum E_BATTLE_ANIMATION_TYPE
{
    Idle,
    NormalSkill,
    Hit,
    Dead,
    Victory,
}
#endregion

#region Interfaces
public interface IBattleAnimationControllerDelegate
{
    void OnActionEventOccurs();
    void OnSkillAnimEnds();
}
#endregion
#endregion

[RequireComponent(typeof(Animator))]
public class BattleUnitAnimationController : MonoBehaviour
{
    private static readonly Dictionary<E_BATTLE_ANIMATION_TYPE, int> s_animationHashDict = new();

    public Animator Animator { get; private set; }

    private IBattleAnimationControllerDelegate _animationDelegate;

    private void Awake()
    {
        Animator = GetComponent<Animator>();
    }

    public void SetAnimationDelegate(IBattleAnimationControllerDelegate animationDelegate)
    {
        _animationDelegate = animationDelegate;
    }

    public void PlayAnimation(E_BATTLE_ANIMATION_TYPE animationType)
    {
        Animator.Play(GetAnimationHash(animationType), 0, 0f);
    }

    public void ResetAnimation()
    {
        Animator.Rebind();
        Animator.Update(0f);
    }

    private static int GetAnimationHash(E_BATTLE_ANIMATION_TYPE animationType)
    {
        if (!s_animationHashDict.TryGetValue(animationType, out var hash))
        {
            hash = Animator.StringToHash(animationType.ToString());
            s_animationHashDict.Add(animationType, hash);
        }

        return hash;
    }

    #region Animation event
    // Call by animation event (타격 시점)
    public void OnActionEventOccurs()
    {
        _animationDelegate?.OnActionEventOccurs();
    }

    // Call by animation event (스킬 애니메이션 끝)
    public void OnSkillAnimEnds()
    {
        _animationDelegate?.OnSkillAnimEnds();
    }
    #endregion
}
