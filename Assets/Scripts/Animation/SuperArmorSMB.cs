using UnityEngine;

public class SuperArmorSMB : StateMachineBehaviour
{
    // ?• ?‹ˆë©”ì´?…˜ ?…¸?“œ ì§„ì… ?‹œ ?‹¤?–‰
    public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if(animator.TryGetComponent<Player_CC>(out var player))
        {
            player.SetSuperArmor(true);
        }
    }

    // ?• ?‹ˆë©”ì´?…˜ ?…¸?“œê°? ??‚˜ê±°ë‚˜ ìº”ìŠ¬?˜?–´ ?‚˜ê°? ?•Œ ?‹¤?–‰
    public override void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (animator.TryGetComponent<Player_CC>(out var player))
        {
            player.SetSuperArmor(false);
        }
    }
}
