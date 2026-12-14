using System;
using UnityEngine;
using UnityEngine.InputSystem;



public class Player_CC : MonoBehaviour, ITakeDamageWithReaction
{
    [Header("InputAction")]
    [SerializeField] InputActionProperty IapCombat;
    [SerializeField] InputActionProperty IapLook;
    [SerializeField] InputActionProperty IapInteract;

    [SerializeField] RuntimeAnimatorController NonCombatController;
    [SerializeField] RuntimeAnimatorController OneHandSwordController;
    [SerializeField] RuntimeAnimatorController TwoHandAxeController;


    PlayerCombat playerCombat;
    PlayerHealthController playerHealth;
    PlayerMovement playerMovement;
    PlayerAudioController playerAudio;
    GameObject CurrentWeapon => playerCombat != null ? playerCombat.CurrentWeaponObject : null;

    public InventoryItemInstance CurrentWeaponInstance => playerCombat != null ? playerCombat.CurrentWeaponInstance : null;
    public WeaponData CurrentWeaponData => playerCombat != null ? playerCombat.CurrentWeaponData : null;
    public bool IsCombat => isCombat;
    public bool IsRoll => playerMovement != null && playerMovement.IsRoll;
    public bool IsCrouch => playerMovement != null && playerMovement.IsCrouch;
    public bool IsAttack => isAttack;
    public Vector3 CurrentMoveDir => playerMovement != null ? playerMovement.CurrentMoveDir : Vector3.zero;
    public float PlayerAtkPower => AtkPower;
    internal bool IsDialogue => isDialogue;

    [Header("플레이어 세팅값")]
    [SerializeField] float AtkPower;
    Animator Anim;
    EquipmentSystem equipSys;
    float CombatValue;
    bool isCombat;
    [SerializeField] bool isHaveWeapon;
    [SerializeField] bool isAttack;
    bool isInteract;
    bool isDialogue;
    static bool pendingExternalTeleport;

    //이벤트 함수들
    public event Action<float,float> ChangeHp;
    public event Action OnDialogue;
    public event Action OffDialogue;
    public event Action OnHeal;

    // 사망 처리 중복 실행 방지 플래그
    bool hasHandledDeath;

    // 사망 애니메이션 종료 중복 실행 방지 플래그
    bool hasDeathAnimationFinished;

    // 사망 애니메이션이 정상적으로 종료되었을 때 외부 시스템에 알리는 이벤트
    // UiManager 또는 GameOver 시스템이 구독할 예정이다.
    public event Action DeathAnimationCompleted;

    // 사망 처리가 시작되었을 때 외부 시스템에 알리는 이벤트
    // 사망 애니메이션 길이에 관계없이 동일한 시점에 HUD 숨김, UI 정리 등이 수행된다.
    public event Action DeathStarted;

    // 대화창이 아닌 기능형 오브젝트(강화기 등) 상호작용 전용 액션
    public Action CustomInteractAction;

    public Transform IkFootRoot => playerMovement != null ? playerMovement.IkFootRoot : null;
    public void SetSuperArmor(bool state) => playerHealth?.SetSuperArmor(state);
    public void SetCombatState(bool state)
    {
        if (state)
        {
            isHaveWeapon = CheckWeapon();
            if (!isHaveWeapon) return;

            isCombat = true;
            CombatValue = 1f;
            playerCombat?.SetWeaponActive(true);
            return;
        }

        isCombat = false;
        CombatValue = 0f;
        playerCombat?.SetWeaponActive(false);
    }

    public bool CheckGroundState() => playerMovement != null && playerMovement.CheckGroundState();
    public void SetInteract(bool State)
    {
        isInteract = State;
    }
    public GameObject ReturnWeapon()
    {
        return playerCombat != null ? playerCombat.CurrentWeaponObject : null;
    }
    public (float atkPower, float weaponAtk, float maxHp, float playerDef) ReturnPlayerStats()
    {
        return (AtkPower, playerCombat != null ? playerCombat.CurrentWeaponAtkValue : 0f,
            playerHealth != null ? playerHealth.MaxHpValue : 0f,
            playerHealth != null ? playerHealth.Defense : 0f);
    }
    /// <summary>
    /// 현재 플레이어 스탯을 저장 데이터로 변환하여 반환한다.
    /// </summary>
    /// <returns></returns>
    public PlayerStatsSaveData GetPlayerStatsForSave()
    {
        return new PlayerStatsSaveData
        {
            maxHp = playerHealth != null ? playerHealth.MaxHpValue : 0f,
            currentHp = playerHealth != null ? playerHealth.CurrentHp : 0f,
            atkPower = AtkPower,
            playerDef = playerHealth != null ? playerHealth.Defense : 0f,
            moveSpeed = playerMovement != null ? playerMovement.MoveSpeedValue : 0f,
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
        playerHealth?.RestoreStats(savedStats.maxHp, savedStats.currentHp, savedStats.playerDef);

        AtkPower = savedStats.atkPower;
        if (playerMovement != null) playerMovement.MoveSpeedValue = savedStats.moveSpeed;
    }
    public float ReturnCurHp()
    {
        return playerHealth != null ? playerHealth.CurrentHp : 0f;
    }
    public float ReturnMaxHp()
    {
        return playerHealth != null ? playerHealth.MaxHpValue : 0f;
    }
    public bool ReturnWeaponUnlock()
    {
        return QuestManager.instance != null && QuestManager.instance.HasCompletedWeaponRewardQuest;
    }
    public void OnSlashAttack()
    {
        if (playerCombat == null) return;
        playerCombat.PlayWeaponParticles();
        playerAudio?.PlayWeaponSwing(playerCombat.CurrentWeaponData);
    }
    
    /// <summary>
    /// 걷기 및 달리기 애니메이션의 발소리 이벤트를 전달합니다.
    /// </summary>
    public void OnFootstep(AnimationEvent evt)
    {
        if(playerAudio == null) return;
        playerAudio.PlayFootstep(evt);
    }
    /// <summary>
    /// 점프 시작 애니메이션의 효과음을 재생합니다.
    /// </summary>
    public void OnJumpStart()
    {
        if(playerAudio == null) return;
        playerAudio.PlayJumpStart();
    }
    /// <summary>
    /// 착지 애니메이션의 효과음을 재생합니다.
    /// </summary>
    public void OnLand()
    {
        if(playerAudio == null) return;
        playerAudio.PlayLand();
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
        if (playerMovement != null)
            playerMovement.Teleport(pos, rotation);
        else
            transform.SetPositionAndRotation(pos, rotation);
    }

    /// <summary>
    /// 목적지 씬이 로드된 후 신규 게임의 시작 위치로 이동한다.
    /// </summary>
    public void TeleportToStartPos()
    {
        Teleport(playerMovement != null ? playerMovement.StartPosition : transform.position);
    }

    /// <summary>
    /// 플레이어 조작 가능 여부를 켜고 끄는 함수
    /// </summary>
    public void SetInputState(bool canMove)
    {
        // 애니메이션 파라미터 초기화
        ResetAni();
        // CharacterController 사용 시 물리가 튀는 것 방지
        playerMovement?.SetInputState(canMove);
    }

    /// <summary>
    /// Retry 이후 사망 동작과 비활성화했던 모든 Player 입력을 복원합니다.
    /// 무기, 전투 모드, 인벤토리 등 진행 데이터는 초기화하지 않습니다.
    /// </summary>
    public void ResetForRetry()
    {
        if (playerHealth == null) TryGetComponent(out playerHealth);
        if (playerMovement == null) TryGetComponent(out playerMovement);
        if (playerCombat == null) TryGetComponent(out playerCombat);
        if (Anim == null) Anim = GetComponent<Animator>();

        hasHandledDeath = false;
        hasDeathAnimationFinished = false;
        isAttack = false;
        isInteract = false;
        isDialogue = false;
        playerHealth?.ResetForRetry();
        playerMovement?.ResetForRetry();
        playerCombat?.ResetForRetry();

        if (Anim != null)
        {
            Anim.applyRootMotion = false;
            Anim.ResetTrigger("Die");
            Anim.Rebind();
            Anim.Update(0f);
        }

        // OffInputAction은 이동 외의 공격·상호작용·시점 입력도 끄므로 모두 다시 켭니다.
        OnInputAction();
        // Loading 화면이 사라지고 LoadingSceneManager가 승인할 때까지 실제 이동은 막아 둡니다.
        playerMovement?.SetInputState(false);
    }
    /// <summary>
    /// 체력 회복 함수
    /// </summary>
    public void Heal(float amount)
    {
        playerHealth?.Heal(amount);
    }

    private void Awake()
    {
        TryGetComponent(out playerCombat);
        TryGetComponent(out playerHealth);
        TryGetComponent(out playerMovement);
        TryGetComponent(out playerAudio);
        TryGetComponent(out equipSys);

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
            playerMovement?.SetInputState(false);
            if (TryGetComponent<CharacterController>(out var controller))
                controller.enabled = false;
        }
        // 최초 1회 생성된 플레이어만 파괴방지 처리
        DontDestroyOnLoad(gameObject);
    }

    private void OnEnable()
    {
        if (playerHealth == null) TryGetComponent(out playerHealth);
        if (playerHealth == null) return;

        playerHealth.ChangeHp -= HandleHealthChanged;
        playerHealth.ChangeHp += HandleHealthChanged;
        playerHealth.OnHeal -= HandleHeal;
        playerHealth.OnHeal += HandleHeal;
        playerHealth.OnDeath -= HandleDeath;
        playerHealth.OnDeath += HandleDeath;
        playerHealth.OnNormalHit -= HandleNormalHit;
        playerHealth.OnNormalHit += HandleNormalHit;
    }

    private void OnDisable()
    {
        if (playerHealth == null) return;

        playerHealth.ChangeHp -= HandleHealthChanged;
        playerHealth.OnHeal -= HandleHeal;
        playerHealth.OnDeath -= HandleDeath;
        playerHealth.OnNormalHit -= HandleNormalHit;
    }

    private void HandleHealthChanged(float currentHp, float maxHp)
    {
        ChangeHp?.Invoke(currentHp, maxHp);
    }

    private void HandleHeal()
    {
        OnHeal?.Invoke();
    }

    private void HandleDeath()
    {
        // 사망 처리가 이미 한 번 실행되었다면 중복 실행 방지를 위해 종료
        if (hasHandledDeath) return;
        hasHandledDeath = true;

        // 사망 처리가 시작되었음을 알림 (중복 실행 방지 플래그로 한 번만 발생)
        DeathStarted?.Invoke();

        // 사망 애니메이션 종료 플래그 리셋: 새로운 사망 시 애니메이션 종료 이벤트가 다시 발생할 수 있도록 함
        hasDeathAnimationFinished = false;

        if (Anim == null) Anim = GetComponent<Animator>();
        if (Anim == null) return;

        ResetAni();
        Anim.SetTrigger("Die");

        // 사망 후 루트모션이 잔류하여 캐릭터가 의도치 않게 이동하는 것을 방지
        Anim.applyRootMotion = false;

        // 모든 플레이어 입력 (이동, 점프, 구르기, 앉기, 공격, 상호작용 등) 비활성화
        OffInputAction();

        // 이동 관련 진행 중인 동작 (점프, 구르기, 앉기 등) 정리
        playerMovement?.HandleDeath();

        // 공격 입력 및 콤보 처리 정리
        playerCombat?.HandleDeath();
    }

    private void HandleNormalHit()
    {
        if (Anim == null) Anim = GetComponent<Animator>();
        Anim?.SetTrigger("Small Hit");
    }

    /// <summary>
    /// 사망 애니메이션의 마지막 프레임에서 Animation Event로 호출된다.
    /// 사망 애니메이션이 정상적으로 종료되었음을 기록하고 DeathAnimationCompleted 이벤트를 발생시킨다.
    /// 실제 사망 상태가 아니거나 이미 종료 이벤트가 발생했다면 중복 실행을 방지하기 위해 무시한다.
    /// </summary>
    public void OnDeathAnimationFinished()
    {
        // 실제 사망 상태가 아니라면 애니메이션 종료 이벤트를 처리하지 않음
        if (playerHealth == null || !playerHealth.IsDeath) return;

        // 이미 사망 애니메이션 종료 이벤트가 발생했다면 중복 실행 방지
        if (hasDeathAnimationFinished) return;
        hasDeathAnimationFinished = true;

        // 외부 시스템(UiManager, GameOver 시스템 등)에 사망 애니메이션 종료를 알림
        DeathAnimationCompleted?.Invoke();
    }

    void Start()
    {
        Anim = GetComponent<Animator>();
        if (playerCombat == null) TryGetComponent(out playerCombat);
        if (playerAudio == null) TryGetComponent(out playerAudio);
        if (playerMovement == null) TryGetComponent(out playerMovement);

        //인풋액션이 연결되있다면 활성화
        OnInputAction();
        Anim.applyRootMotion = false;

        //이벤트 설정
        playerHealth?.NotifyHpChanged();
        UiManager.Instance.OffTalk += UnlockMove;
        UiManager.Instance.OnUiStateChanged += UIStateChanged;

        // Start 전에 저장 데이터 복원이 끝났을 수도 있으므로
        
        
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
    private void OnDestroy()
    {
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
        playerMovement?.SetMoveInputEnabled(false);
        IapCombat.action?.Disable();
        playerCombat?.SetAttackInputEnabled(false);
        IapInteract.action?.Disable();
        IapLook.action?.Disable();
    }

    private void OnInputAction()
    {
        playerMovement?.SetMoveInputEnabled(true);
        IapCombat.action?.Enable();
        playerCombat?.SetAttackInputEnabled(true);
        IapInteract.action?.Enable();
        IapLook.action?.Enable();
    }

    void Update()
    {
        // 사망 상태이거나 텔레포트중이라면 입력 받지 않음
        if ((playerHealth != null && playerHealth.IsDeath) || playerMovement == null || !playerMovement.IsCanMove) return;

        isAttack = Anim.GetCurrentAnimatorStateInfo(0).IsTag("Attack");

        if (playerHealth != null && playerHealth.IsHit) { }
        else
        {
            if(!isDialogue)
            {
                playerMovement.ProcessMoveInput();
                playerMovement.ProcessJumpInput(isAttack, isCombat);
                playerMovement.ProcessRollInput();
                playerMovement.ProcessCrouchInput();
                InputCombat();
                playerMovement.ProcessWalkInput();
                playerCombat?.InputAttack();
            }
            InputInteract();
        }
        CheckAni();
        CheckRuntimeAnimator();
        playerCombat?.PlayerAttackCheck();
    }
    private void InputCombat()
    {
        if (IapCombat == null) return;

        if (IapCombat.action.WasPressedThisFrame() && isCombat == false)
        {
            if (CheckWeapon())
            {
                SetCombatState(true);
            }
            else
            {
                UiManager.Instance.StartNoticePanel("무기가 없습니다.");
            }
        }
        else if (IapCombat.action.WasPressedThisFrame() && isCombat == true)
        {
            SetCombatState(false);
        }
    }

    private bool CheckWeapon()
    {
        return playerCombat != null && playerCombat.HasWeapon;
    }
    /// <summary>
    /// 공격입력받는 함수
    /// </summary>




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

        Anim.SetFloat("MoveValue", playerMovement != null ? playerMovement.CurrentMoveValue : 0f,
            playerMovement != null ? playerMovement.DampTimeValue : 0f, Time.deltaTime);
        Anim.SetInteger("CrouchMove", playerMovement != null ? playerMovement.CurrentCrouchMove : 0);
        Anim.SetBool("Walk", playerMovement != null && playerMovement.IsWalk);
        Anim.SetBool("KnockBack Hit", playerHealth != null && playerHealth.IsKnockBack);
        Anim.SetBool("Crouch", playerMovement != null && playerMovement.IsCrouch);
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

        // 구르기 애니메이션이 끝나기 전에는 Animator Controller를 교체하지 않는다.
        if(playerMovement != null && playerMovement.IsRoll) return;
        
        // 현재 컨트롤러와 할당하려는 컨트롤러가 다를 때만 1회 변경
        if(Anim.runtimeAnimatorController != targetController && targetController != null)
            {
                Anim.runtimeAnimatorController = targetController;
            }
    }

    internal void TriggerJumpAnimation() => Anim?.SetTrigger("Jump");
    internal void TriggerRunningJumpAnimation() => Anim?.SetTrigger("RunningJump");
    internal void TriggerRollAnimation() => Anim?.SetTrigger("Roll");
    internal void ResetJumpAnimationTriggers()
    {
        Anim?.ResetTrigger("Jump");
        Anim?.ResetTrigger("RunningJump");
    }
    internal void ResetRollAnimationTrigger() => Anim?.ResetTrigger("Roll");

    public void StartAtkBox(float motionValue)
    {
        playerCombat?.BeginBoxAttack(motionValue);
    }
    public void StartAtkSphere(float motionValue)
    {
        playerCombat?.BeginSphereAttack(motionValue);
    }
    public void EndAtkBox()
    {
        playerCombat?.EndAttackHitbox();
    }



    /// <summary>
    /// 루트모션을 제어하기위한 함수
    /// </summary>
    private void OnAnimatorMove()
    {
        //구르기
        if(playerMovement != null && playerMovement.IsRoll && Anim != null)
        {
            //루트모션 키고 루트모션 이동량에 따라 컨트롤러에 값 전달
            Anim.applyRootMotion = true;
            playerMovement.ApplyRootMotion(Anim.deltaPosition);
        }
        //공격하고있을때
        else if(Anim != null && isAttack == true)
        {
            playerMovement?.ApplyRootMotion(Anim.deltaPosition);
        }

    }

    /// <summary>기존 피해 인터페이스를 유지하고 체력 처리는 PlayerHealthController에 위임한다.</summary>
    public void TakeDamage(GameObject attacker, float damage, HitReactionType reactionType)
    {
        // Existing combat behavior ignores hits during roll.
        if (IsRoll || playerHealth == null) return;
        playerHealth.TakeDamage(attacker, damage, reactionType);
    }

    public void SetWeapon(WeaponData weapondata, GameObject weapon)
    {
        playerCombat?.SetWeapon(weapondata, weapon);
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
        playerCombat?.RefreshEquippedWeaponStats();
    }

    /// <summary>
    /// 무기 장착 상태 변경 시 실행되는 이벤트 함수 (개별 인스턴스 기준)
    /// </summary>

    private void EndRoll()
    {
        playerMovement?.EndRoll();
        Anim.applyRootMotion = false;
    }

    public void EnableCombo()
    {
        playerCombat?.EnableComboWindow();
    }

    public void DisalbeCombo()
    {
        playerCombat?.DisableComboWindow();
    }

    private void EndAttack()
    {
        Anim.applyRootMotion = false;
    }

    private void UnlockMove()
    {
        isDialogue = false;
    }

}
