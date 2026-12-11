using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 플레이어의 체력, 방어력, 피격/무적/넉백 및 사망 상태를 관리하는 컴포넌트
/// </summary>
public class PlayerHealthController : MonoBehaviour
{
    [Header("체력 및 피격 세팅값")]
    [SerializeField] float MaxHp;
    [SerializeField] float CurHp;
    [SerializeField] float PlayerDef;
    [SerializeField] float InvincibleTime;
    [SerializeField] float KnockBackSpeed;

    [Header("피격 상태")]
    [SerializeField] bool isHit;
    bool isDeath;
    bool isKnockBack;
    bool isSuperArmor;
    Vector3 knockBackVelocity = Vector3.zero;

    public float MaxHpValue => MaxHp;
    public float CurrentHp => CurHp;
    public float Defense => PlayerDef;
    public bool IsHit => isHit;
    public bool IsDeath => isDeath;
    public bool IsKnockBack => isKnockBack;
    public bool IsSuperArmor => isSuperArmor;
    public Vector3 KnockBackVelocity => knockBackVelocity;

    public event Action<float, float> ChangeHp;
    public event Action OnHeal;
    public event Action OnDeath;
    public event Action OnNormalHit;
    public event Action OnDamageApplied;

    private void Awake()
    {
        CurHp = MaxHp;
    }

    public void SetSuperArmor(bool state) => isSuperArmor = state;

    public void NotifyHpChanged()
    {
        ChangeHp?.Invoke(CurHp, MaxHp);
    }

    /// <summary>
    /// Retry에서만 사망·피격 상태를 지우고 최대 체력으로 복구합니다.
    /// 기존 런타임 능력치와 방어력은 그대로 두고 체력 UI 이벤트도 갱신합니다.
    /// </summary>
    public void ResetForRetry()
    {
        StopAllCoroutines();
        isDeath = false;
        isHit = false;
        isKnockBack = false;
        knockBackVelocity = Vector3.zero;
        CurHp = MaxHp;
        ChangeHp?.Invoke(CurHp, MaxHp);
    }

    /// <summary>
    /// 저장된 체력 및 방어력 스탯을 복원하고 체력 UI 갱신 이벤트를 발생시킨다.
    /// </summary>
    public void RestoreStats(float maxHp, float currentHp, float playerDef)
    {
        MaxHp = maxHp;
        // 현재 체력이 최대 체력을 초과하거나 0보다 낮아지지 않도록 제한한다.
        CurHp = Mathf.Clamp(currentHp, 0f, MaxHp);
        PlayerDef = playerDef;

        // 변경된 체력 정보를 UI에 전달한다.
        ChangeHp?.Invoke(CurHp, MaxHp);
    }

    /// <summary>
    /// 체력 회복 함수
    /// </summary>
    public void Heal(float amount)
    {
        if (isDeath) return;

        // 체력 회복이 최대 체력을 넘지 않도록 제한
        CurHp = MathF.Min(CurHp + amount, MaxHp);

        // ui 체력바 갱신 이벤트 호출
        ChangeHp?.Invoke(CurHp, MaxHp);
        // 힐 받았는 사실을 이벤트로 알림
        OnHeal?.Invoke();
    }

    /// <summary>
    /// 피격 반응 종류를 전달받아 플레이어의 피해와 피격 반응을 처리한다.
    /// </summary>
    public void TakeDamage(GameObject attacker, float damage, HitReactionType reactionType)
    {
        // 경직중, 죽으면 실행 금지
        if (isHit == true || isDeath == true) return;

        // 플레이어 데미지 감소율
        // 플레이어 방어력 / (플레이어 방어력 + 300)
        // 최종 데미지 = 몬스터 공격력 * 몬스터 모션 계수 * (1 - 플레이어 데미지 감소율)
        // 최소 데미지 보장 = 최종 데미지가 1미만이면 1의 데미지 보장
        float damageReduction = PlayerDef / (PlayerDef + 300f);
        float finalDamage = damage * (1f - damageReduction);
        finalDamage = MathF.Max(1f, finalDamage);

        CurHp -= finalDamage;
        // 실제 체력이 감소했음을 외부에 알림
        OnDamageApplied?.Invoke();

        if (CurHp <= 0) // 0이 되면 사망처리
        {
            CurHp = 0f;
            isDeath = true;
            OnDeath?.Invoke();
        }

        ChangeHp?.Invoke(CurHp, MaxHp);

        // 사망했거나 슈퍼아머 상태라면 데미지만 입고 피격 실행안함
        if (isSuperArmor || isDeath) return;

        // 공격 쪽에서 전달한 피격 반응에 따라 처리 방식을 구분한다.
        switch (reactionType)
        {
            case HitReactionType.Normal:
                OnNormalHit?.Invoke();
                StartCoroutine(NormalHitReaction(InvincibleTime));
                break;

            case HitReactionType.Knockback:
                // 공격자의 위치를 기준으로 넉백을 실행한다.
                // 공격자 참조가 없다면 플레이어의 정면 반대 방향으로 밀려나게 한다.
                Vector3 attackerPos = attacker != null ?
                    attacker.transform.position : transform.position + transform.forward;
                StartCoroutine(Invincible(attackerPos, InvincibleTime));
                break;
        }
    }

    /// <summary>
    /// 넉백 없이 피격 상태만 유지하는 코루틴
    /// 이동 입력 제한과 추가 피격 방지 기능을 유지하기 위해 사용한다.
    /// </summary>
    private IEnumerator NormalHitReaction(float timer)
    {
        // 피격 상태를 활성화해 이동 입력과 추가 피해를 제한한다.
        isHit = true;
        isKnockBack = false;
        knockBackVelocity = Vector3.zero;
        float elapsedTime = 0f;
        // 기존 InvincibleTime 설정값 동안 피격 상태를 유지한다.
        while (elapsedTime < timer)
        {
            // 이동처리와 시간을 맞추기 위해 다음 물리프레임까지 기다린다.
            yield return new WaitForFixedUpdate();
            elapsedTime += Time.fixedDeltaTime;
        }
        // 피격 상태를 해제해 다시 이동하고 피해를 받을 수 있도록 한다.
        isHit = false;
    }

    private IEnumerator Invincible(Vector3 pos, float timer)
    {
        isHit = true;
        isKnockBack = true;
        // 넉백 방향 계산
        Vector3 dir = transform.position - pos;
        dir.y = 0f;
        dir.Normalize();
        float knockBackTimer = 0f;
        // 전달받은 무적시간 동안 뒤로 밀려남
        while (knockBackTimer < timer)
        {
            // 유니티 물리사이클에 맞춰 한프레임 기다린다.
            yield return new WaitForFixedUpdate();
            knockBackTimer += Time.fixedDeltaTime;
            knockBackVelocity = dir * KnockBackSpeed;
        }
        knockBackVelocity = Vector3.zero;
        isKnockBack = false;
        isHit = false;
    }
}
