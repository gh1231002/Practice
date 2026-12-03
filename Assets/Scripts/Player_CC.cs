using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;



public class Player_CC : MonoBehaviour, ITakeDamageWithReaction
{
    [Header("InputAction")]
    [SerializeField] InputActionProperty IapMove;
    [SerializeField] InputActionProperty IapJump;
    [SerializeField] InputActionProperty IapWalk;
    [SerializeField] InputActionProperty IapRoll;
    [SerializeField] InputActionProperty IapCrouch;
    [SerializeField] InputActionProperty IapCombat;
    [SerializeField] InputActionProperty IapLeftAttack;
    [SerializeField] InputActionProperty IapRightAttack;
    [SerializeField] InputActionProperty IapLook;
    [SerializeField] InputActionProperty IapInteract;

    [Header("무기별 애니메이터")]
    [SerializeField] RuntimeAnimatorController NonCombatController;
    [SerializeField] RuntimeAnimatorController OneHandSwordController;
    [SerializeField] RuntimeAnimatorController TwoHandAxeController;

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

    public InventoryItemInstance CurrentWeaponInstance => currentWeaponInstance;
    public WeaponData CurrentWeaponData => currentWeaponData;

    [Header("플레이어 세팅값")]
    [SerializeField] Vector3 StartPos;
    [SerializeField] float MaxHp;
    [SerializeField] float CurHp;
    [SerializeField] float AtkPower;
    [SerializeField] float PlayerDef;
    [SerializeField] float InvincibleTime;
    [SerializeField] float MoveSpeed;
    [SerializeField] float JumpForce;
    [SerializeField] float BackJumpForce;
    [SerializeField] float BackJumpSpeed;
    [SerializeField] float KnockBackSpeed;
    [SerializeField] Transform ikFootRoot;

    [Header("블렌드 트리 보간 속도")]
    [Tooltip("값이 작을수록 즉각 반응하고, 크면 부드럽지만 느리게 전환됩니다.")]
    [SerializeField] float DampTime;
    float CurBackJumpSpeed;

    [Header("회전속도")]
    [SerializeField] float RotationSpeed = 360f;

    [Header("중력관련")]
    [SerializeField] float Gravity = -9.81f;
    [SerializeField, Tooltip("최대 하강 속도")] float MaxVelocityY;
    [SerializeField] float RayDistance = 0.3f;
    [SerializeField] LayerMask GroundLayer;

    [Header("경사면 미끄러짐 설정(캐릭터 컨트롤러와 동일)")]
    [SerializeField] float SlopeLimitAngle;
    [SerializeField] float SlideSpeed;
    //isground()에서 계산할 벡터
    Vector3 GroundNormal = Vector3.zero;
    //미끄러지는중인지 체크
    bool CheckSliding;

    CharacterController ContPlayer;
    Animator Anim;
    Transform TrsMainCam;
    EquipmentSystem equipSys;

    Vector3 MoveDir;
    Vector3 KnockBackVelocity = Vector3.zero;


    [SerializeField] float VelocityY;
    float MoveValue;
    float CombatValue;
    [Header("애니메이션 간 딜레이타임")]
    [SerializeField] float DelayTime;

    int CrouchMove;

    [SerializeField] bool isGround;
    bool isCrouch;
    bool isWalk;
    bool isRoll;
    bool isCombat;
    bool isJump;
    [SerializeField] bool CanCombo = false;
    [SerializeField] bool isHit;
    [SerializeField] bool isHaveWeapon;
    bool isBackJump;
    bool isDeath;
    bool isKnockBack;
    [SerializeField] bool isAttack;
    bool isInteract;
    bool isDialogue;
    bool isCanMove = true;
    bool isSuperArmor;
    bool hasTeleportedBeforeStart;
    static bool pendingExternalTeleport;

    //이벤트 함수들
    public event Action<float,float> ChangeHp;
    public event Action OnDialogue;
    public event Action OffDialogue;
    public event Action OnHeal;

    // 대화창이 아닌 기능형 오브젝트(강화기 등) 상호작용 전용 액션
    public Action CustomInteractAction;

    public Transform IkFootRoot => ikFootRoot;
    public void SetSuperArmor(bool state) => isSuperArmor = state;
    public void SetInteract(bool State)
    {
        isInteract = State;
    }
    public GameObject ReturnWeapon()
    {
        if (CurrentWeapon == null) return null;
        return CurrentWeapon;
    }
    public (float atkPower, float weaponAtk, float maxHp, float playerDef) ReturnPlayerStats()
    {
        return (AtkPower, CurrentWeaponAtk, MaxHp, PlayerDef);
    }
    /// <summary>
    /// 현재 플레이어 스탯을 저장 데이터로 변환하여 반환한다.
    /// </summary>
    /// <returns></returns>
    public PlayerStatsSaveData GetPlayerStatsForSave()
    {
        return new PlayerStatsSaveData
        {
            maxHp = MaxHp,
            currentHp = CurHp,
            atkPower = AtkPower,
            playerDef = PlayerDef,
            moveSpeed = MoveSpeed,
        };
    }
    /// <summary>
    /// 저장된 플레이어 스탯을 현재 플레이어에게 적용한다.
    /// </summary>
    /// <param name="savedStats"></param>
    public void RestorePlayerStats(PlayerStatsSaveData savedStats)
    {
        // 저장된 스탯 데이터가 없으면 Inspector 초기값을 유지한다.
        if(savedStats == null) return;
        MaxHp = savedStats.maxHp;

        // 현재 체력이 최대 체력을 초과하거나 0보다 낮아지지 않도록 제한한다.
        CurHp = Mathf.Clamp(savedStats.currentHp, 0f, MaxHp);

        AtkPower = savedStats.atkPower;
        PlayerDef = savedStats.playerDef;
        MoveSpeed = savedStats.moveSpeed;

        // 변경된 체력 정보를 UI에 전달한다.
        ChangeHp?.Invoke(CurHp, MaxHp);
    }
    public float ReturnCurHp()
    {
        return CurHp;
    }
    public float ReturnMaxHp()
    {
        return MaxHp;
    }
    public bool ReturnWeaponUnlock()
    {
        if(equipSys != null)
        {
            return equipSys.IsWeaponUnlocked;
        }
        return false;
    }
    public void OnSlashAttack()
    {
        if(CurrentWeapon == null) return;

         ParticleSystem[] particles = CurrentWeapon.GetComponentsInChildren<ParticleSystem>();

        foreach(ParticleSystem ps in particles)
        {
            ps.Stop();
            ps.Play();
        }
    }

    /// <summary>
    /// 씬 전환 직후 외부에서 플레이어 위치를 복원할 예정인지 설정한다.
    /// </summary>
    public static void SetPendingExternalTeleport(bool pending)
    {
        pendingExternalTeleport = pending;
    }

    /// <summary>
    /// 플레이어를 지정한 위치로 이동하고 현재 회전은 유지한다.
    /// </summary>
    public void Teleport(Vector3 pos)
    {
        Teleport(pos, transform.rotation);
    }

    /// <summary>
    /// 플레이어를 지정한 위치와 회전으로 이동하고 시작 위치 덮어쓰기를 방지한다.
    /// </summary>
    public void Teleport(Vector3 pos, Quaternion rotation)
    {
        hasTeleportedBeforeStart = true;

        // CharacterController를 잠시 비활성화해 위치와 회전을 함께 적용한다.
        if (TryGetComponent<CharacterController>(out var cc))
        {
            bool wasEnabled = cc.enabled;
            cc.enabled = false;
            transform.SetPositionAndRotation(pos, rotation);
            cc.enabled = wasEnabled;
        }
        else
        {
            transform.SetPositionAndRotation(pos, rotation);
        }
    }

    /// <summary>
    /// 목적지 씬이 로드된 후 신규 게임의 시작 위치로 이동한다.
    /// </summary>
    public void TeleportToStartPos()
    {
        Teleport(StartPos);
    }

    /// <summary>
    /// 플레이어 조작 가능 여부를 켜고 끄는 함수
    /// </summary>
    public void SetInputState(bool canMove)
    {
        isCanMove = canMove;

        // 애니메이션 파라미터 초기화
        ResetAni();
        // CharacterController 사용 시 물리가 튀는 것 방지
        if(TryGetComponent<CharacterController>(out var cc))
        {
            cc.enabled = canMove;
        }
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

    private void Awake()
    {
        CurHp = MaxHp;
        if (ContPlayer == null)
        {
            TryGetComponent(out ContPlayer);

            if (ContPlayer == null)
            {
                Debug.LogError("캐릭터 컨트롤러를 찾을수 없습니다.", this);
            }
        }

        // 씬 내에 태그 가진 오브젝트 검색
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        // 이미 이전 씬에서 넘어온 플레이어가 존재한다면 (자신 포함 2개이상)
        if(players.Length > 1)
        {
            // 새로 로드된 씬의 플레이어를 파괴하고 이전 플레이어 유지
            Destroy(gameObject);
            return;
        }
        // Bootstrap 진입 시 목적지 씬 로드 전까지 플레이어 이동과 물리 처리를 차단한다.
        if(pendingExternalTeleport)
        {
            isCanMove = false;
            if(ContPlayer != null)
            {
                ContPlayer.enabled = false;
            }
        }
        // 최초 1회 생성된 플레이어만 파괴방지 처리
        DontDestroyOnLoad(gameObject);
    }

    void Start()
    {
        ContPlayer = GetComponent<CharacterController>();
        Anim = GetComponent<Animator>();

        //인풋액션이 연결되있다면 활성화
        OnInputAction();
        Anim.applyRootMotion = false;

        if (Camera.main != null)
        {
            TrsMainCam = Camera.main.transform;
        }

        //이벤트 설정
        ChangeHp?.Invoke(CurHp, MaxHp);
        UiManager.Instance.OffTalk += UnlockMove;
        UiManager.Instance.OnUiStateChanged += UIStateChanged;
        equipSys = GetComponent<EquipmentSystem>();
        equipSys.OnWeaponEquippedChanged += WeaponEquipChanged;

        // Start 전에 저장 데이터 복원이 끝났을 수도 있으므로
        InitializeWeapon();
        
        
        //시작할때 무기를 들고있는지 확인하고 맞는 애니메이터로 교체
        if (Anim.runtimeAnimatorController == null)
        {
            switch (CurrentWeapon)
            {
                case null:
                    Anim.runtimeAnimatorController = NonCombatController;
                    break;
                default:
                    //무기의 레이어가 검이고, 전투모드일때
                    if (CurrentWeapon.layer == LayerMask.NameToLayer("Sword") && isCombat == true)
                    {
                        Anim.runtimeAnimatorController = OneHandSwordController;
                    }
                    //무기의 레이어가 도끼이고, 전투모드일때
                    if (CurrentWeapon.layer == LayerMask.NameToLayer("WarAxe") && isCombat == true)
                    {
                        Anim.runtimeAnimatorController = TwoHandAxeController;
                    }
                    break;
            }
        }
    }
    private void InitializeWeapon()
    {
        // 현재 EquipmentSystem의 장착 상태를 초기화한다
        WeaponEquipChanged(null, equipSys.CurrentWeaponInstance);
    }
    private void OnDestroy()
    {
        if(equipSys != null)
        {
            equipSys.OnWeaponEquippedChanged -= WeaponEquipChanged;
        }
        if(UiManager.Instance != null)
        {
            UiManager.Instance.OffTalk -= UnlockMove;
            UiManager.Instance.OnUiStateChanged -= UIStateChanged;
        }
    }
    /// <summary>
    /// UI 열림/닫힘 상태에 따라 플레이어 입력을 활성화/비활성화
    /// </summary>
    private void UIStateChanged(bool isUiopen)
    {
        if(isUiopen)
        {
            OffInputAction();
            ResetAni();
        }
        else
        {
            OnInputAction();
        }
    }

    private void OffInputAction()
    {
        IapMove.action?.Disable();
        IapJump.action?.Disable();
        IapRoll.action?.Disable();
        IapCrouch.action?.Disable();
        IapCombat.action?.Disable();
        IapWalk.action?.Disable();
        IapLeftAttack.action?.Disable();
        IapRightAttack.action?.Disable();
        IapInteract.action?.Disable();
        IapLook.action?.Disable();

        MoveDir = Vector3.zero;
    }

    private void OnInputAction()
    {
        IapMove.action?.Enable();
        IapJump.action?.Enable();
        IapRoll.action?.Enable();
        IapCrouch.action?.Enable();
        IapCombat.action?.Enable();
        IapWalk.action?.Enable();
        IapLeftAttack.action?.Enable();
        IapRightAttack.action?.Enable();
        IapInteract.action?.Enable();
        IapLook.action?.Enable();
    }

    void Update()
    {
        // 사망 상태이거나 텔레포트중이라면 입력 받지 않음
        if (isDeath == true || isCanMove == false) return;

        isAttack = Anim.GetCurrentAnimatorStateInfo(0).IsTag("Attack");

        if (isHit == true) { }
        else
        {
            if(!isDialogue)
            {
                InputMove();
                InputJump();
                InputRoll();
                InputCrouch();
                InputCombat();
                InputWalk();
                InputAttack();
            }
            InputInteract();
        }
        CheckAni();
        CheckRuntimeAnimator();
        PlayerAttackCheck();
    }
    /// <summary>
    /// 이동갑입력받아서 MoveDir값에 저장
    /// </summary>
    private void InputMove()
    {
        // 카메라 참조가 없거나 파괴되었으면 새 씬의 메인 카메라 재할당
        if(TrsMainCam == null)
        {
            if (Camera.main != null)
            {
                TrsMainCam = Camera.main.transform;
            }
            else
                return; // 카메라 없으면 이번 프레임 연산 건너뜀
        }

        Vector2 move = Vector2.zero;

        if (IapMove.action != null)
        {
            move = IapMove.action.ReadValue<Vector2>();
        }

        //시네머신 메인 카메라 기준 벡터값 추출
        Vector3 CamForward = TrsMainCam.forward;
        Vector3 CamRight = TrsMainCam.right;
        //커서가 보이고있는 상태라면 카메라 회전만 금지
        if (UiManager.Instance != null && UiManager.Instance.CurrentCursorState())
        {
            MoveDir = new Vector3(move.x, 0f, move.y).normalized;
        }
        else
        {
            CamForward.y = 0f;
            CamRight.y = 0f;
            CamForward.Normalize();
            CamRight.Normalize();

            MoveDir = (CamForward * move.y + CamRight * move.x).normalized;
        }
    }

    /// <summary>
    /// 점프입력받았는지 체크하고, 점프실행
    /// </summary>
    private void InputJump()
    {
        if (IapJump.action == null || isAttack == true) return;
        //점프키가 눌리고 캐릭터가 땅에 닿아있다면 점프실행
        if (IapJump.action.WasPressedThisFrame() && isGround == true)
        {
            StartCoroutine(JumpRoutine());
        }
    }
    /// <summary>
    /// 점프 코루틴
    /// </summary>
    /// <returns></returns>
    IEnumerator JumpRoutine()
    {
        if (isJump == true) yield break;

        isJump = true;
        CurBackJumpSpeed = BackJumpSpeed;

        if(MoveValue == 0f)//제자리일때
        {
            Anim.SetTrigger("Jump");
            if(isCombat == true)//캐릭터가 보는 방향 뒷방향으로 점프
            {
                isBackJump = true;
                VelocityY = BackJumpForce;
            }
            if(isCombat == false)
            {
                VelocityY = JumpForce;
            }
        }
        else
        {
            Anim.SetTrigger("RunningJump");
            VelocityY = JumpForce;
        }

        //점프가 되기위해 1프레임 기다려줌
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();

        while(CheckGround() == false)//공중에 떠있는동안 기다림
        {
            yield return new WaitForFixedUpdate();
        }

        isJump = false;
        isBackJump = false;
        Anim.ResetTrigger("Jump");
        Anim.ResetTrigger("RunningJump");
    }
    /// <summary>
    /// 구르기 입력시 조건체크하고, 애니메이션 실행
    /// </summary>
    private void InputRoll()
    {
        if (IapRoll.action == null) return;

        if (IapRoll.action.WasPressedThisFrame() && isGround == true)
        {
            StartCoroutine(RollRoutine());
        }
    }

    IEnumerator RollRoutine()
    {
        //중복실행방지
        if(isRoll == true) yield break;
        isRoll = true;
        //이동입력이 있다면 그 방향으로 회전
        if(MoveDir.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(MoveDir);
        }
        Anim.SetTrigger("Roll");
        yield return new WaitForSeconds(DelayTime);
        Anim.ResetTrigger("Roll");
    }
    /// <summary>
    /// 앉기 키 누르면 앉고, 그상태로 움직이면 앉은자세로 이동
    /// </summary>
    private void InputCrouch()
    {
        if(IapCrouch.action == null) return;

        if(IapCrouch.action.WasPressedThisFrame() && isCrouch == false)
        {
            isCrouch = true;
            StartCoroutine(CrouchCoolTime());
        }
        else if(IapCrouch.action.WasPressedThisFrame() && isCrouch == true)
        {
            isCrouch = false;
            StartCoroutine(CrouchCoolTime());
        }
    }
    IEnumerator CrouchCoolTime()
    {
        yield return new WaitForSeconds(DelayTime);
    }

    private void InputCombat()
    {
        if(IapCombat == null) return;

        if(IapCombat.action.WasPressedThisFrame() && isCombat == false)
        {
            //무기를 들고 있는지 확인
            isHaveWeapon = CheckWeapon();
            if(isHaveWeapon == true)
            {
                isCombat = true;
                CombatValue = 1f;
                CurrentWeapon.SetActive(true);
            }
            else
            {
                UiManager.Instance.StartNoticePanel("무기가 없습니다.");
            }
        }
        else if(IapCombat.action.WasPressedThisFrame() && isCombat == true)
        {
            isCombat = false;
            CombatValue = 0f;
            CurrentWeapon.SetActive(false);
        }
    }

    private bool CheckWeapon()
    {
        return CurrentWeapon != null;
    }
    /// <summary>
    /// 걷기 상태인지 체크하고, bool값 변경
    /// </summary>
    private void InputWalk()
    {
        if (IapWalk.action == null) return;

        if (IapWalk.action.WasPressedThisFrame() && isWalk == false)
        {
            isWalk = true;
        }
        else if (IapWalk.action.WasPressedThisFrame() && isWalk == true)
        {
            isWalk = false;
        }
    }
    /// <summary>
    /// 공격입력받는 함수
    /// </summary>
    private void InputAttack()
    {
        if (IapLeftAttack.action == null || isCombat == false || IapRightAttack.action == null || currentWeaponData == null) return;
        
        bool isLmbPressed = IapLeftAttack.action.WasPressedThisFrame();
        bool isRmbPressed = IapRightAttack.action.WasPressedThisFrame();

        // 입력 발생 시 타임스탬프 갱신
        if(isLmbPressed) LastlmbTime = Time.time;
        if(isRmbPressed) LastRmbTime = Time.time;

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
        //구르고있거나 앉은상태이거나 공중에 떠있으면 공격불가
        if (isRoll == true || isCrouch == true || CheckGround() == false) return;

        bool isTransition = Anim.IsInTransition(0);
        //다른애니메이션으로 전환중이라면
        if (isTransition == true) return;
        
        //첫공격
        //콤보 입력일때 (이미 공격중이고, 애니메이션 이벤트에 의해 true가 되면 실행)
        if (isAttack == false || CanCombo == true)
        {
            //공격 시작전 입력중인 방향이 있다면 그방향으로 회전
            if (MoveDir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(MoveDir.normalized);
            }

            Anim.SetTrigger("Attack");
            CanCombo = false;
        }
    }

    private void HeavyAttackProcess()
    {
        //구르고있거나 앉은상태이거나 공중에 떠있으면 공격불가
        if (isRoll == true || isCrouch == true || CheckGround() == false) return;

        bool isTransition = Anim.IsInTransition(0);
        if(isTransition == true) return;
        
        if(isAttack == false || CanCombo == true)
        {
            if (MoveDir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(MoveDir.normalized);
            }

            Anim.SetTrigger("HeavyAttack");
            CanCombo = false; // 연계 시점 즉시 소모
        }
    }

    private void SpecialAttackProcess()
    {
        //구르고있거나 앉은상태이거나 공중에 떠있으면 공격불가
        if (isRoll == true || isCrouch == true || CheckGround() == false) return;

        AnimatorStateInfo stateInfo = Anim.GetCurrentAnimatorStateInfo(0);

        // 현재 약/강공격이 막 시작된 극초반(15%)인지 체크
        bool isEarlyAttackCancel = isAttack && (stateInfo.normalizedTime < 0.15f);

        // Idle / 콤보 가능 시점 / 공격 극초반 캔슬일 때 진입
        if (isAttack == false || CanCombo == true || isEarlyAttackCancel)
        {
            if (MoveDir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(MoveDir.normalized);
            }

            // 이전 프레임에 켜졌을 수 있는 약/강공격 트리거 제거
            Anim.ResetTrigger("Attack");
            Anim.ResetTrigger("HeavyAttack");
            Anim.CrossFadeInFixedTime("2H_WhirlWind", 0.1f);
            CanCombo = false; // 연계 시점 즉시 소모

            // 동시 입력 타임스탬프 리셋
            LastlmbTime = -999f;
            LastRmbTime = -888f;
        }
    }

    private void InputInteract()
    {
        if (isInteract == false)
        {
            isDialogue = false;
            OffDialogue?.Invoke();
        }
        //플레이어가 상호작용 트리거에 닿아있고 상호작용키를 누른다면
        if(isInteract == true && isDialogue == false && IapInteract.action.WasPressedThisFrame())
        {
            // 기능형 오브젝트(강화기 등) 상호작용인 경우 대화 모드에 진입하지 않고 커스텀 액션만 단독 실행
            if (CustomInteractAction != null)
            {
                CustomInteractAction.Invoke();
                return;
            }

            // 일반 NPC 상호작용인 경우 대화 모드 진입
            isDialogue = true;
            ResetAni();
            OnDialogue?.Invoke();
        }
        //현재 대화상태중이고 이동불가상태이며 상호작용키 입력이 들어왔을때
        else if(isDialogue == true && IapInteract.action.WasPressedThisFrame())
        {
            //다음대사로 넘어가라고 talkmanager에게 전달
            UiManager.Instance.NextDialogueText();
        }
    }

    private void ResetAni()
    {
        Anim.SetFloat("MoveValue", 0f);
        Anim.SetFloat("CombatValue", 0f);
        Anim.SetInteger("CrouchMove", 0);
        Anim.ResetTrigger("Jump");
        Anim.ResetTrigger("RunningJump");
        Anim.ResetTrigger("Attack");
        Anim.ResetTrigger("Roll");
        Anim.ResetTrigger("Small Hit");
        Anim.SetBool("Big Hit", false);
        Anim.SetBool("Crouch", false);
        Anim.SetBool("Walk", false);
        Anim.SetBool("Combat", false);
    }

    /// <summary>
    /// 애니메이터에게 변수값 전달하는 함수
    /// </summary>
    private void CheckAni()
    {
        if (isDialogue == true) return;

        Anim.SetFloat("MoveValue", MoveValue, DampTime, Time.deltaTime);
        Anim.SetInteger("CrouchMove", CrouchMove);
        Anim.SetBool("Walk", isWalk);
        Anim.SetBool("KnockBack Hit", isKnockBack);
        Anim.SetBool("Crouch", isCrouch);
        if(isCombat)
        {
            Anim.SetBool("Combat", isCombat);
            Anim.SetFloat("CombatValue", CombatValue);
        }
    }
    /// <summary>
    /// 현재 들고 있는 무기 확인 후 맞는 애니메이터로 변경
    /// </summary>
    private void CheckRuntimeAnimator()
    {
        RuntimeAnimatorController targetController = NonCombatController;

        //전투 모드상태라면
       if(isCombat && CurrentWeapon != null)
        {
            if(CurrentWeapon.layer == LayerMask.NameToLayer("Sword"))
            {
                targetController = OneHandSwordController;
            }
            else if(CurrentWeapon.layer == LayerMask.NameToLayer("WarAxe"))
            {
                targetController = TwoHandAxeController;
            }
        }
        
       // 현재 컨트롤러와 할당하려는 컨트롤러가 다를 때만 1회 변경
       if(Anim.runtimeAnimatorController != targetController && targetController != null)
        {
            Anim.runtimeAnimatorController = targetController;
        }
    }

    private void StartAtkBox(float motionValue)
    {
        CurrentHitType = HitCheckType.Box;
        CurrentMotionValue = motionValue;
        HitTartgetList.Clear();
    }
    private void StartAtkSphere(float motionValue)
    {
        CurrentHitType = HitCheckType.Sphere;
        CurrentMotionValue = motionValue;
        HitTartgetList.Clear();
    }
    private void EndAtkBox()
    {
        CurrentHitType = HitCheckType.none;
    }

    private void PlayerAttackCheck()
    {
        if (CurrentWeapon == null || CurrentHitType == HitCheckType.none) return;

        int hitCount = 0;

        // CurrentHitType에 따라 판정 분기 나눔
        switch(CurrentHitType)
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
        if(hitCount >= hitBuffer.Length)
        {
            Array.Resize(ref hitBuffer, hitBuffer.Length * 2);
        }

        // 주변에 모든 몬스터에게 일괄 데미지 적용
        for(int i = 0; i < hitCount; i++)
        {
            if (hitBuffer[i].TryGetComponent<ITakeDamage>(out var obj))
            {
                //리스트에 들어있는데 중복으로 데미지 주는 것 방지용
                if (HitTartgetList.Contains(obj)) continue;

                // 데미지 계산 공식
                // 기본 데미지 = 무기 공격력 + 플레이어 공격력
                // 최종 데미지 : 기본 데미지 * 타격 모션 계수 * (1 – 몬스터 데미지 감소율) 
                //(구현예정)
                // 속성 폭발 시: 최종 데미지 + 속성 폭발 데미지
                // 속성 폭발 데미지 = 무기 속성값 * 4.0 (조건 만족 시 1회 발동)
                float baseDamage = AtkPower + CurrentWeaponAtk;
                float finalDamage = baseDamage * CurrentMotionValue;
                obj.TakeDamage(this.gameObject, finalDamage);
                HitTartgetList.Add(obj);
            }
        }
    }


    private void FixedUpdate()
    {
        // 대화 중이거나 조작 불가 상태일 때는 연산 중단
        if (isDialogue == true || isCanMove == false) return;

        // 사망 상태일 때는 이동/회전을 막되, 바닥에 착지할 때까지 중력만 적용
        if(isDeath)
        {
            Vector3 verti = VerticalVelocity();
            ContPlayer.Move(verti * Time.fixedDeltaTime);
            return;
        }

        PlayerRotation();
        Vector3 MoveVelocity = MovingVelocity();
        Vector3 Vertivelocity = VerticalVelocity();
        Vector3 FinalVelocity = MoveVelocity + Vertivelocity;

        ContPlayer.Move(FinalVelocity * Time.fixedDeltaTime);
    }
    /// <summary>
    /// 플레이어 회전
    /// </summary>
    private void PlayerRotation()
    {
        if(isRoll == false && isAttack == false &&
            isHit == false && MoveDir.sqrMagnitude >0.01f)
        {
            Quaternion TargetRotation = Quaternion.LookRotation(MoveDir.normalized);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, TargetRotation,
                                                          RotationSpeed * Time.fixedDeltaTime);
        }
    }

    /// <summary>
    /// 중력관리
    /// </summary>
    private Vector3 VerticalVelocity()
    {
        //땅인지 아닌지 체크
        if (CheckGround() == true && isJump == false)
        {
            isGround = true;
            VelocityY = -2f;
        }
        //땅이 아니거나 경사가 가파르면
        else
        {
            isGround = false;
            VelocityY += Gravity * Time.fixedDeltaTime;
        }

        //최대 하강 속도 제한
        VelocityY = Mathf.Max(VelocityY, MaxVelocityY);

        if (CheckSliding == true)
        {
            //경사면 경사방향계산(하방벡터 추출)
            Vector3 SlideDir = new Vector3(GroundNormal.x, -GroundNormal.y, GroundNormal.z);
            //중력낙하값에 미끄러지는속도 결합, 최종 반환
            Vector3 FinalSlideVelocity = SlideDir * SlideSpeed;
            //기존 중력은 유지
            FinalSlideVelocity.y = VelocityY;
            return FinalSlideVelocity;
        }

        return new Vector3(0f, VelocityY, 0f);
    }

    /// <summary>
    /// 움직임 담당하는 함수
    /// </summary>
    private Vector3 MovingVelocity()
    {
        //구르는 중이거나 공격애니메이션 진행중이면 이동입력 안받음 
        if (isRoll == true || isAttack == true) return Vector3.zero;

        //넉백일때
        if(isHit == true)
        {
            return KnockBackVelocity;
        }

        float CurSpeed = MoveSpeed;//캐릭터 이동속도

        Vector3 BackJumpVelocity = Vector3.zero;

        //전투모드이고 입력값없이 점프할때
        if (isJump == true && isCombat == true && isBackJump == true)
        {
            //뒤로 얼마나 밀려날건지
            BackJumpVelocity = -transform.forward * CurBackJumpSpeed;
            return BackJumpVelocity;
        }

        //입력값이 없을때
        if (MoveDir.magnitude < 0.01f)
        {
            MoveValue = 0f;
            CrouchMove = 0;
            return Vector3.zero;
        }
        else
        {
            //앉기인지 아닌지
            if (isCrouch == false)
            {
                //걷기일땐 이동속도 변화
                switch (isWalk)
                {
                    case false:
                        //애니메이션value값
                        MoveValue = 1f;
                        break;

                    case true:
                        //이동속도 0.5배
                        CurSpeed *= 0.5f;
                        //애니메이션value값
                        MoveValue = 0.5f;
                        break;
                }
            }
            else
            {
                //이동속도 0.3배
                CurSpeed *= 0.3f;
                //애니메이션value값
                CrouchMove = 1;
            }
        }
        return (MoveDir * CurSpeed) + BackJumpVelocity;
    }

    private bool CheckGround()
    {
        float Radius = ContPlayer.radius;
        Vector3 Origin = transform.position + Vector3.up * Radius;

        if(Physics.SphereCast(Origin, Radius, Vector3.down,
                              out RaycastHit Hit, RayDistance, GroundLayer))
        {
            //부딫힌 경사방향을 저장
            GroundNormal = Hit.normal;
            //지면과 수직벡터사이 각도구함
            float SlopeAngle = Vector3.Angle(Vector3.up, GroundNormal);
            //한계값보다 경가사 크면 미끄러짐
            if(SlopeAngle > SlopeLimitAngle)
            {
                CheckSliding = true;
                return false;
            }
            CheckSliding = false;
            return true;
        }
        //공중에 떠있다면 초기화
        CheckSliding = false;
        GroundNormal = Vector3.up;
        return false;

        //return Physics.SphereCast(Origin, Radius, Vector3.down, out RaycastHit Hit, RayDistance, GroundLayer);
    }

    /// <summary>
    /// 루트모션을 제어하기위한 함수
    /// </summary>
    private void OnAnimatorMove()
    {
        //구르기
        if(isRoll == true && Anim != null)
        {
            //루트모션 키고 루트모션 이동량에 따라 컨트롤러에 값 전달
            Anim.applyRootMotion = true;
            Vector3 DeltaPosition = Anim.deltaPosition;
            ContPlayer.Move(DeltaPosition);
        }
        //공격하고있을때
        else if(Anim != null && isAttack == true)
        {
            Vector3 DeltaPosition = Anim.deltaPosition;
            ContPlayer.Move(DeltaPosition);
        }

        //나머지 애니메이션에서 루트모션이 켜질때
        //else if(Anim != null && Anim.applyRootMotion == true)
        //{
        //    Vector3 DeltaPosition = Anim.deltaPosition;
        //    ContPlayer.Move(DeltaPosition);
        //}
    }

    /// <summary>
    /// 피격 반응 종류를 전달받아 플레이어의 피해와 피격 반응을 처리한다.
    /// </summary>
    public void TakeDamage(GameObject attacker, float damage, HitReactionType reactionType)
    {
        // 구르기, 경직중, 죽으면 실행 금지
        if (isHit == true || isDeath == true || isRoll == true) return;

        // 플레이어 데미지 감소율
        // 플레이어 방어력 / (플레이어 방어력 + 300)
        // 최종 데미지 = 몬스터 공격력 * 몬스터 모션 계수 * (1 - 플레이어 데미지 감소율)
        // 최소 데미지 보장 = 최종 데미지가 1미만이면 1의 데미지 보장
        float damageReduction = PlayerDef / (PlayerDef + 300f);
        float finalDamage = damage * (1f - damageReduction);
        finalDamage = MathF.Max(1f, finalDamage);

        CurHp -= finalDamage;

        if (CurHp <= 0)//0이 되면 사망처리
        {
            // 진행중이던 애니메이션 초기화
            ResetAni();
            CurHp = 0f;
            isDeath = true;
            Anim.SetTrigger("Die");
        }

        ChangeHp?.Invoke(CurHp, MaxHp);

        // 사망했거나 슈퍼아머 상태라면 데미지만 입고 피격 실행안함
        if (isSuperArmor || isDeath) return;

        // 공격 쪽에서 전달한 피격 반응에 따라 처리 방식을 구분한다.
        switch(reactionType)
        {
            case HitReactionType.Normal:
                Anim.SetTrigger("Small Hit");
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
        KnockBackVelocity = Vector3.zero;
        float elapsedTime = 0f;
        // 기존 InvincibleTime 설정값 동안 피격 상태를 유지한다.
        while(elapsedTime < timer)
        {
            // 이동처리와 시간을 맞추기 위해 다음 물리프레임까지 기다린다.
            yield return new WaitForFixedUpdate();
            elapsedTime += Time.fixedDeltaTime;
        }
        // 피격 상태를 해제해 다시 이동하고 피해를 받을 수 있도록 한다.
        isHit = false;
    }

    IEnumerator Invincible(Vector3 Pos, float Timer)
    {
        isHit = true;
        isKnockBack = true;
        //넉백 방향 계산
        Vector3 dir = transform.position - Pos;
        dir.y = 0f;
        dir.Normalize();
        float KnockBackTimer = 0f;
        //전달받은 무적시간 동안 뒤로 밀려남
        while(KnockBackTimer < Timer)
        {
            //유니티 물리사이클에 맞춰 한프레임 기다린다.
            yield return new WaitForFixedUpdate();
            KnockBackTimer += Time.fixedDeltaTime;
            KnockBackVelocity = dir * KnockBackSpeed;
        }
        KnockBackVelocity = Vector3.zero;
        isKnockBack = false;
        isHit = false;
    }

    public void SetWeapon(WeaponData weapondata, GameObject weapon)
    {
        //퀘스트로 얻은 무기라면
        if (weapon != null && CurrentWeapon == null)
        {
            weapon.SetActive(false);
        }
        else
        {
            weapon.SetActive(false);
        }

        //스크립트용 변수 저장
        CurrentWeapon = weapon;
        currentWeaponData = weapondata;
        CurrentWeaponAtk = weapondata.weaponAtk;
        CurrentWeaponAtkHalfBox = weapondata.atkHalfbox;
    }

    /// <summary>
    /// 무기 인스턴스의 강화 수치가 반영된 최종 무기 공격력을 계산합니다.
    /// 계산식: 기본 무기 공격력 * (1 + 강화 단계 * 0.1)
    /// </summary>
    public static float CalculateWeaponAtk(InventoryItemInstance weaponInstance)
    {
        if (weaponInstance == null || !(weaponInstance.ItemData is WeaponData weaponData))
        {
            return 0f;
        }

        return weaponData.weaponAtk * (1f + weaponInstance.EnhanceLevel * 0.1f);
    }

    /// <summary>
    /// 현재 장착 중인 무기의 강화 단계 변경 시 실시간으로 공격력을 재계산하여 반영합니다.
    /// </summary>
    public void RefreshEquippedWeaponStats()
    {
        if (currentWeaponInstance != null && currentWeaponData != null)
        {
            CurrentWeaponAtk = CalculateWeaponAtk(currentWeaponInstance);
        }
        else
        {
            CurrentWeaponAtk = 0f;
        }
    }

    /// <summary>
    /// 무기 장착 상태 변경 시 실행되는 이벤트 함수 (개별 인스턴스 기준)
    /// </summary>
    private void WeaponEquipChanged(InventoryItemInstance oldWeapon, InventoryItemInstance newWeapon)
    {
        // 기존 생성된 무기 삭제
        if(CurrentWeapon != null)
        {
            Destroy(CurrentWeapon);
            CurrentWeapon = null;
        }

        currentWeaponInstance = newWeapon;

        //새로운 무기 장착 시 3D 무기 생성 및 정보 갱신
        if(newWeapon != null && newWeapon.ItemData is WeaponData newWeaponData)
        {
            currentWeaponData = newWeaponData;
            CurrentWeaponAtk = CalculateWeaponAtk(newWeapon);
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
                CurrentWeapon.SetActive(isCombat);
            }
        }
        else
        {
            //장착 해제 시 초기화
            currentWeaponData = null;
            CurrentWeaponAtk = 0f;
            CurrentWeaponAtkHalfBox = Vector3.zero;
            isCombat = false;
        }
    }

    private void EndRoll()
    {
        isRoll = false;
        Anim.applyRootMotion = false;
    }

    private void EnableCombo()
    {
        CanCombo = true;
    }

    private void DisalbeCombo()
    {
        CanCombo = false;
    }

    private void EndAttack()
    {
        Anim.applyRootMotion = false;
    }

    private void UnlockMove()
    {
        isDialogue = false;
    }

    private void OnDrawGizmosSelected()
    {
        if(TrsAtkPoint != null)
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
