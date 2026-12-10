using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 몬스터가 실제로 피해를 입었을 때 재질별 피격 타격음을 재생하는 컴포넌트
/// </summary>
public class MonsterAudioController : MonoBehaviour
{
    [Header("피격 사운드 데이터")]
    [SerializeField] MonsterHitAudioData hitAudioData;

    [Header("공격 사운드")]
    [SerializeField] AudioClip attackClip;
    [SerializeField, Range(0f, 1f)] float attackVolume = 1f;

    [Header("이동 발소리")]
    [SerializeField] AudioClip footstepClip;
    [SerializeField, Range(0f, 1f)] float footstepVolume = 1f;

    [Header("발소리 중복 재생 방지")]
    [SerializeField, Range(0f, 1f)] float minimumFootstepClipWeight = 0.5f;
    [SerializeField, Min(0f)] float footstepEventInterval = 0.08f;

    [Header("포효 사운드")]
    [SerializeField] AudioClip roarClip;
    [SerializeField, Range(0f, 1f)] float roarVolume = 1f;

    [Header("다중 타격 중첩 완화")]
    [SerializeField, Min(0f), Tooltip("동일 프레임 다수 몬스터 동시 피격 시 사운드 과중첩을 막기 위한 최소 재생 간격(초)")]
    float minGlobalPlayInterval = 0.04f;

    // 몬스터 피격음 전역 마지막 재생 시각 (플레이어 스윙음과는 독립 관리)
    static float lastGlobalHitSfxTime = -999f;

    // 발소리 마지막 재생 시각
    float lastFootstepTime = float.NegativeInfinity;

    MonsterStats monsterStats;

    private void Awake()
    {
        TryGetComponent(out monsterStats);
    }

    private void OnEnable()
    {
        if (monsterStats == null)
        {
            TryGetComponent(out monsterStats);
        }

        if (monsterStats != null)
        {
            // 중복 구독 방지를 위해 먼저 해제 후 구독
            monsterStats.OnTakeDamage -= HandleTakeDamage;
            monsterStats.OnTakeDamage += HandleTakeDamage;
        }
    }

    private void OnDisable()
    {
        if (monsterStats != null)
        {
            monsterStats.OnTakeDamage -= HandleTakeDamage;
        }
    }

    /// <summary>
    /// 공격 애니메이션 타격 프레임에서 호출합니다.
    /// </summary>
    public void PlayAttackClip()
    {
        if(attackClip == null || SoundManager.Instance == null) return;
        SoundManager.Instance.PlaySFXAtPosition(attackClip, transform.position, attackVolume);
    }

    /// <summary>
    /// 이동 애니메이션에서 발이 지면에 닿는 프레임에 호출합니다.
    /// </summary>
    public void PlayFootstepClip(AnimationEvent evt)
    {
        if(footstepClip == null || SoundManager.Instance == null) return;

        // Blend Tree에서 가중치가 낮은 클립의 이벤트는 무시합니다.
        if(evt != null && evt.animatorClipInfo.weight < minimumFootstepClipWeight) return;

        // 여러 애니메이션 이벤트가 거의 동시에 발생하는 경우 중복 재생 방지
        if(Time.unscaledTime - lastFootstepTime < footstepEventInterval) return;

        lastFootstepTime = Time.unscaledTime;

        SoundManager.Instance.PlaySFXAtPosition(footstepClip, transform.position, footstepVolume);
    }

    /// <summary>
    /// 포효 애니메이션의 Animation Event에서 호출합니다.
    /// </summary>
    public void PlayRoarClip()
    {
        if(roarClip == null || SoundManager.Instance == null) return;

        SoundManager.Instance.PlaySFXAtPosition(roarClip, transform.position, roarVolume);
    }

    /// <summary>
    /// 몬스터가 실제로 피해를 입었을 때 피격음을 재생합니다.
    /// </summary>
    private void HandleTakeDamage(GameObject attacker, float damage)
    {
        // SO 참조 또는 SoundManager가 없으면 오류 없이 종료
        if (hitAudioData == null || SoundManager.Instance == null) return;

        // 동일 프레임 다수 피격으로 인한 과도한 음량 중첩만 최소 간격으로 완화
        if (minGlobalPlayInterval > 0f && Time.unscaledTime - lastGlobalHitSfxTime < minGlobalPlayInterval)
        {
            return;
        }

        AudioClip clip = hitAudioData.HitClip;
        if (clip == null) return;

        lastGlobalHitSfxTime = Time.unscaledTime;
        SoundManager.Instance.PlaySFXAtPosition(clip, transform.position, hitAudioData.Volume);
    }
}
