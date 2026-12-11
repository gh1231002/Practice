using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 플레이어의 무기 장착, 공격 입력/콤보, 공격 판정 및 무기 파티클 재생을 담당하는 컴포넌트
/// </summary>
public class PlayerCombat : MonoBehaviour
{
    [Header("InputAction")]
    [SerializeField] InputActionProperty IapLeftAttack;
    [SerializeField] InputActionProperty IapRightAttack;

    [Header("플레이어 무기 관련 설정")]
    [SerializeField] Transform TrsWeapons;
    [SerializeField] LayerMask TargetLayer;

    [Header("양클릭 입력 세팅")]
    [SerializeField, Tooltip("동시 입력 인정 시간")] float SimultaneousInputTime = 0.08f;
    float LastlmbTime = -999f;
    float LastRmbTime = -888f;
    float CurrentAtkRadius; // 도끼 4타 범위

    GameObject CurrentWeapon;
    InventoryItemInstance currentWeaponInstance;
    WeaponData currentWeaponData;
    Transform TrsAtkPoint;
    HitCheckType CurrentHitType = HitCheckType.none;
    float CurrentWeaponAtk;
    float CurrentMotionValue;
    Vector3 CurrentWeaponAtkHalfBox;
    List<ITakeDamage> HitTartgetList = new List<ITakeDamage>();
    Collider[] hitBuffer = new Collider[20];

    [SerializeField] bool CanCombo = false;

    Player_CC playerCC;
    Animator anim;
    EquipmentSystem equipSys;
    bool hasInitializedWeapon;

    public GameObject CurrentWeaponObject => CurrentWeapon;
    public InventoryItemInstance CurrentWeaponInstance => currentWeaponInstance;
    public WeaponData CurrentWeaponData => currentWeaponData;
    public float CurrentWeaponAtkValue => CurrentWeaponAtk;
    public bool HasWeapon => CurrentWeapon != null;

    private void Awake()
    {
        TryGetComponent(out playerCC);
        TryGetComponent(out anim);
        TryGetComponent(out equipSys);
    }

    private void OnEnable()
    {
        if (equipSys == null)
        {
            TryGetComponent(out equipSys);
        }

        if (equipSys != null)
        {
            equipSys.OnWeaponEquippedChanged -= WeaponEquipChanged;
            equipSys.OnWeaponEquippedChanged += WeaponEquipChanged;
        }
    }

    private void OnDisable()
    {
        if (equipSys != null)
        {
            equipSys.OnWeaponEquippedChanged -= WeaponEquipChanged;
        }
    }

    private void Start()
    {
        if (playerCC == null)
        {
            TryGetComponent(out playerCC);
        }
        if (anim == null)
        {
            TryGetComponent(out anim);
        }

        // Start 전에 저장 데이터 복원이 끝났을 수도 있으므로
        InitializeWeapon();
    }

    private void OnDestroy()
    {
        if (equipSys != null)
        {
            equipSys.OnWeaponEquippedChanged -= WeaponEquipChanged;
        }
    }

    /// <summary>
    /// EquipmentSystem의 현재 장착 무기 상태를 기준으로 무기 오브젝트와 스탯을 초기화한다.
    /// </summary>
    public void InitializeWeapon()
    {
        if (equipSys == null)
        {
            TryGetComponent(out equipSys);
        }

        if (equipSys == null) return;

        if (hasInitializedWeapon && currentWeaponInstance == equipSys.CurrentWeaponInstance)
        {
            return;
        }

        // 현재 EquipmentSystem의 장착 상태를 초기화한다
        WeaponEquipChanged(null, equipSys.CurrentWeaponInstance);
        hasInitializedWeapon = true;
    }

    /// <summary>
    /// 공격 입력 액션 활성화 여부를 설정한다.
    /// </summary>
    public void SetAttackInputEnabled(bool enabled)
    {
        if (enabled)
        {
            IapLeftAttack.action?.Enable();
            IapRightAttack.action?.Enable();
        }
        else
        {
            IapLeftAttack.action?.Disable();
            IapRightAttack.action?.Disable();
        }
    }

    /// <summary>
    /// 현재 장착된 무기 오브젝트의 활성화 여부를 설정한다.
    /// </summary>
    public void SetWeaponActive(bool isActive)
    {
        if (CurrentWeapon != null)
        {
            CurrentWeapon.SetActive(isActive);
        }
    }

    /// <summary>
    /// 무기 파티클을 재생한다.
    /// </summary>
    public void PlayWeaponParticles()
    {
        if (CurrentWeapon == null) return;

        ParticleSystem[] particles = CurrentWeapon.GetComponentsInChildren<ParticleSystem>();

        foreach (ParticleSystem ps in particles)
        {
            ps.Stop();
            ps.Play();
        }
    }

    /// <summary>
    /// 공격 입력을 처리한다.
    /// </summary>
    public void InputAttack()
    {
        bool isCombat = playerCC != null && playerCC.IsCombat;
        if (IapLeftAttack.action == null || isCombat == false || IapRightAttack.action == null || currentWeaponData == null) return;

        bool isLmbPressed = IapLeftAttack.action.WasPressedThisFrame();
        bool isRmbPressed = IapRightAttack.action.WasPressedThisFrame();

        // 입력 발생 시 타임스탬프 갱신
        if (isLmbPressed) LastlmbTime = Time.time;
        if (isRmbPressed) LastRmbTime = Time.time;

        // 양클릭 : 무기가 양클릭 공격을 지원하고 특정 초 이내에 모두 눌렸을 때
        if (currentWeaponData.canSpecialAttack && Mathf.Abs(LastlmbTime - LastRmbTime) <= SimultaneousInputTime)
        {
            SpecialAttackProcess();
            return;
        }

        // 우클릭
        if (isRmbPressed && currentWeaponData.canHeavyAttack)
        {
            HeavyAttackProcess();
            return;
        }

        // 좌클릭
        if (isLmbPressed)
        {
            AttackProcess();
        }
    }

    private void AttackProcess()
    {
        if (playerCC == null || anim == null) return;

        // 구르고있거나 앉은상태이거나 공중에 떠있으면 공격불가
        if (playerCC.IsRoll == true || playerCC.IsCrouch == true || playerCC.CheckGroundState() == false) return;

        bool isTransition = anim.IsInTransition(0);
        // 다른애니메이션으로 전환중이라면
        if (isTransition == true) return;

        // 첫공격
        // 콤보 입력일때 (이미 공격중이고, 애니메이션 이벤트에 의해 true가 되면 실행)
        if (playerCC.IsAttack == false || CanCombo == true)
        {
            Vector3 moveDir = playerCC.CurrentMoveDir;
            // 공격 시작전 입력중인 방향이 있다면 그방향으로 회전
            if (moveDir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(moveDir.normalized);
            }

            anim.SetTrigger("Attack");
            CanCombo = false;
        }
    }

    private void HeavyAttackProcess()
    {
        if (playerCC == null || anim == null) return;

        // 구르고있거나 앉은상태이거나 공중에 떠있으면 공격불가
        if (playerCC.IsRoll == true || playerCC.IsCrouch == true || playerCC.CheckGroundState() == false) return;

        bool isTransition = anim.IsInTransition(0);
        if (isTransition == true) return;

        if (playerCC.IsAttack == false || CanCombo == true)
        {
            Vector3 moveDir = playerCC.CurrentMoveDir;
            if (moveDir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(moveDir.normalized);
            }

            anim.SetTrigger("HeavyAttack");
            CanCombo = false; // 연계 시점 즉시 소모
        }
    }

    private void SpecialAttackProcess()
    {
        if (playerCC == null || anim == null) return;

        // 구르고있거나 앉은상태이거나 공중에 떠있으면 공격불가
        if (playerCC.IsRoll == true || playerCC.IsCrouch == true || playerCC.CheckGroundState() == false) return;

        AnimatorStateInfo stateInfo = anim.GetCurrentAnimatorStateInfo(0);

        // 현재 약/강공격이 막 시작된 극초반(15%)인지 체크
        bool isEarlyAttackCancel = playerCC.IsAttack && (stateInfo.normalizedTime < 0.15f);

        // Idle / 콤보 가능 시점 / 공격 극초반 캔슬일 때 진입
        if (playerCC.IsAttack == false || CanCombo == true || isEarlyAttackCancel)
        {
            Vector3 moveDir = playerCC.CurrentMoveDir;
            if (moveDir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(moveDir.normalized);
            }

            // 이전 프레임에 켜졌을 수 있는 약/강공격 트리거 제거
            anim.ResetTrigger("Attack");
            anim.ResetTrigger("HeavyAttack");
            anim.CrossFadeInFixedTime("2H_WhirlWind", 0.1f);
            CanCombo = false; // 연계 시점 즉시 소모

            // 동시 입력 타임스탬프 리셋
            LastlmbTime = -999f;
            LastRmbTime = -888f;
        }
    }

    public void BeginBoxAttack(float motionValue)
    {
        CurrentHitType = HitCheckType.Box;
        CurrentMotionValue = motionValue;
        HitTartgetList.Clear();
    }

    public void BeginSphereAttack(float motionValue)
    {
        CurrentHitType = HitCheckType.Sphere;
        CurrentMotionValue = motionValue;
        HitTartgetList.Clear();
    }

    public void EndAttackHitbox()
    {
        CurrentHitType = HitCheckType.none;
    }

    public void EnableComboWindow()
    {
        CanCombo = true;
    }

    public void DisableComboWindow()
    {
        CanCombo = false;
    }

    /// <summary>
    /// 현재 활성화된 공격 판정 타입에 따라 대상에게 피해를 적용한다.
    /// </summary>
    public void PlayerAttackCheck()
    {
        if (CurrentWeapon == null || CurrentHitType == HitCheckType.none) return;

        int hitCount = 0;

        // CurrentHitType에 따라 판정 분기 나눔
        switch (CurrentHitType)
        {
            case HitCheckType.Box:
                hitCount = Physics.OverlapBoxNonAlloc(
                    TrsAtkPoint.position,
                    CurrentWeaponAtkHalfBox,
                    hitBuffer,
                    CurrentWeapon.transform.rotation,
                    TargetLayer);
                break;
            case HitCheckType.Sphere:
                hitCount = Physics.OverlapSphereNonAlloc(
                    TrsAtkPoint.position,
                    CurrentAtkRadius,
                    hitBuffer,
                    TargetLayer);
                break;
        }

        // 버퍼 크기 자동 확장 안전장치
        if (hitCount >= hitBuffer.Length)
        {
            Array.Resize(ref hitBuffer, hitBuffer.Length * 2);
        }

        // 주변에 모든 몬스터에게 일괄 데미지 적용
        for (int i = 0; i < hitCount; i++)
        {
            if (hitBuffer[i].TryGetComponent<ITakeDamage>(out var obj))
            {
                // 리스트에 들어있는데 중복으로 데미지 주는 것 방지용
                if (HitTartgetList.Contains(obj)) continue;

                // 데미지 계산 공식
                // 기본 데미지 = 무기 공격력 + 플레이어 공격력
                // 최종 데미지 : 기본 데미지 * 타격 모션 계수 * (1 – 몬스터 데미지 감소율)
                // (구현예정)
                // 속성 폭발 시: 최종 데미지 + 속성 폭발 데미지
                // 속성 폭발 데미지 = 무기 속성값 * 4.0 (조건 만족 시 1회 발동)
                float atkPower = playerCC != null ? playerCC.PlayerAtkPower : 0f;
                float baseDamage = atkPower + CurrentWeaponAtk;
                float finalDamage = baseDamage * CurrentMotionValue;
                obj.TakeDamage(this.gameObject, finalDamage);
                HitTartgetList.Add(obj);
            }
        }
    }

    public void SetWeapon(WeaponData weapondata, GameObject weapon)
    {
        // 퀘스트로 얻은 무기라면
        if (weapon != null && CurrentWeapon == null)
        {
            weapon.SetActive(false);
        }
        else
        {
            weapon.SetActive(false);
        }

        // 스크립트용 변수 저장
        CurrentWeapon = weapon;
        currentWeaponData = weapondata;
        CurrentWeaponAtk = weapondata.weaponAtk;
        CurrentWeaponAtkHalfBox = weapondata.atkHalfbox;
    }

    /// <summary>
    /// 현재 장착 중인 무기의 강화 단계 변경 시 실시간으로 공격력을 재계산하여 반영합니다.
    /// </summary>
    public void RefreshEquippedWeaponStats()
    {
        if (currentWeaponInstance != null && currentWeaponData != null)
        {
            CurrentWeaponAtk = Player_CC.CalculateWeaponAtk(currentWeaponInstance);
        }
        else
        {
            CurrentWeaponAtk = 0f;
        }
    }

    /// <summary>
    /// 사망 시 진행 중인 공격 및 콤보 처리를 정리한다.
    /// 새로운 공격 입력이 들어올 수 없도록 콤보 가능 상태를 해제하고,
    /// 활성화된 공격 판정 타입을 none으로 변경해 추가 공격 판정이 실행되지 않도록 한다.
    /// </summary>
    public void HandleDeath()
    {
        // 콤보 입력 가능 상태를 해제해 사망 후 콤보 연계가 이어지지 않도록 한다.
        CanCombo = false;

        // 현재 활성화된 공격 판정 타입을 none으로 변경해
        // PlayerAttackCheck()에서 추가 공격 판정이 실행되지 않도록 한다.
        CurrentHitType = HitCheckType.none;
    }

    /// <summary>Retry 후 진행 중이던 공격 판정과 콤보 상태만 초기화합니다.</summary>
    public void ResetForRetry()
    {
        CanCombo = false;
        CurrentHitType = HitCheckType.none;
        CurrentMotionValue = 0f;
        HitTartgetList.Clear();
        LastlmbTime = -999f;
        LastRmbTime = -888f;
        SetAttackInputEnabled(true);
    }

    /// <summary>
    /// 무기 장착 상태 변경 시 실행되는 이벤트 함수 (개별 인스턴스 기준)
    /// </summary>
    private void WeaponEquipChanged(InventoryItemInstance oldWeapon, InventoryItemInstance newWeapon)
    {
        // 기존 생성된 무기 삭제
        if (CurrentWeapon != null)
        {
            Destroy(CurrentWeapon);
            CurrentWeapon = null;
        }

        currentWeaponInstance = newWeapon;
        hasInitializedWeapon = true;

        // 새로운 무기 장착 시 3D 무기 생성 및 정보 갱신
        if (newWeapon != null && newWeapon.ItemData is WeaponData newWeaponData)
        {
            currentWeaponData = newWeaponData;
            CurrentWeaponAtk = Player_CC.CalculateWeaponAtk(newWeapon);
            CurrentWeaponAtkHalfBox = newWeaponData.atkHalfbox;
            CurrentAtkRadius = newWeaponData.atkRadius;

            if (newWeaponData.objWeapon != null && TrsWeapons != null)
            {
                CurrentWeapon = Instantiate(newWeaponData.objWeapon, TrsWeapons);
                // 공격 판정 지점을 가져옴
                CurrentWeapon.TryGetComponent<WeaponController>(out var weaponCtrl);
                TrsAtkPoint = weaponCtrl != null ? weaponCtrl.atkPoint : CurrentWeapon.transform;

                CurrentWeapon.transform.localPosition = newWeaponData.trsWeapon;
                CurrentWeapon.transform.localRotation = Quaternion.Euler(newWeaponData.rotWeapon);
                CurrentWeapon.transform.localScale = Vector3.one;
                CurrentWeapon.SetActive(playerCC != null && playerCC.IsCombat);
            }
        }
        else
        {
            // 장착 해제 시 초기화
            currentWeaponData = null;
            CurrentWeaponAtk = 0f;
            CurrentWeaponAtkHalfBox = Vector3.zero;
            playerCC?.SetCombatState(false);
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (TrsAtkPoint != null)
        {
            // 박스 범위
            Gizmos.color = Color.red;
            Gizmos.matrix = TrsAtkPoint.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, CurrentWeaponAtkHalfBox * 2f);

            // 구체 범위
            Gizmos.matrix = Matrix4x4.identity;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(TrsAtkPoint.position, CurrentAtkRadius);
        }
    }
}
