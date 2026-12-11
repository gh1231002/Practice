using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Owns player input related to movement and applies movement through the CharacterController.
/// Player_CC remains the input-order coordinator and Animator message receiver.
/// </summary>
public class PlayerMovement : MonoBehaviour
{
    [Header("InputAction")]
    [SerializeField] InputActionProperty IapMove;
    [SerializeField] InputActionProperty IapJump;
    [SerializeField] InputActionProperty IapWalk;
    [SerializeField] InputActionProperty IapRoll;
    [SerializeField] InputActionProperty IapCrouch;

    [Header("이동 설정")]
    [SerializeField] Vector3 StartPos;
    [SerializeField] float MoveSpeed;
    [SerializeField] float JumpForce;
    [SerializeField] float BackJumpForce;
    [SerializeField] float BackJumpSpeed;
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

    Vector3 GroundNormal = Vector3.zero;

    // 현재 지면 판정 결과
    Collider currentGroundCollider;
    Vector3 currentGroundPoint;

    // 마지막으로 정상적인 지면에 접촉했던 정보
    // 점프 시작 효과음에서 사용한다.
    Collider lastGroundCollider;
    Vector3 lastGroundPoint;

    bool CheckSliding;
    CharacterController ContPlayer;
    Transform TrsMainCam;
    Player_CC playerCC;
    PlayerHealthController playerHealth;
    Vector3 MoveDir;

    [SerializeField] float VelocityY;
    float MoveValue;
    [Header("애니메이션 간 딜레이타임")]
    [SerializeField] float DelayTime;

    int CrouchMove;
    [SerializeField] bool isGround;
    bool isCrouch;
    bool isWalk;
    bool isRoll;
    bool isJump;
    bool isBackJump;
    bool isCanMove = true;

    public bool IsCrouch => isCrouch;
    public bool IsRoll => isRoll;
    public bool IsGround => isGround;
    public bool IsWalk => isWalk;
    public bool IsCanMove => isCanMove;
    public Vector3 CurrentMoveDir => MoveDir;
    public float CurrentMoveValue => MoveValue;
    public int CurrentCrouchMove => CrouchMove;
    public float MoveSpeedValue { get => MoveSpeed; set => MoveSpeed = value; }
    public Vector3 StartPosition => StartPos;
    public Transform IkFootRoot => ikFootRoot;
    public float DampTimeValue => DampTime;
    public Collider CurrentGroundCollider => currentGroundCollider;
    public Vector3 CurrentGroundPoint => currentGroundPoint;
    public Collider LastGroundCollider => lastGroundCollider;
    public Vector3 LastGroundPoint => lastGroundPoint;

    private void Awake()
    {
        playerCC = GetComponent<Player_CC>();
        playerHealth = GetComponent<PlayerHealthController>();
        ContPlayer = GetComponent<CharacterController>();
    }

    public void SetMoveInputEnabled(bool enabled)
    {
        if (enabled)
        {
            IapMove.action?.Enable();
            IapJump.action?.Enable();
            IapRoll.action?.Enable();
            IapCrouch.action?.Enable();
            IapWalk.action?.Enable();
        }
        else
        {
            IapMove.action?.Disable();
            IapJump.action?.Disable();
            IapRoll.action?.Disable();
            IapCrouch.action?.Disable();
            IapWalk.action?.Disable();
            MoveDir = Vector3.zero;
        }
    }

    public void SetInputState(bool canMove)
    {
        isCanMove = canMove;
        if (ContPlayer == null) ContPlayer = GetComponent<CharacterController>();
        if (ContPlayer != null) ContPlayer.enabled = canMove;
    }

    /// <summary>사망 시 중단된 이동 동작만 초기화하고 입력을 다시 허용합니다.</summary>
    public void ResetForRetry()
    {
        MoveDir = Vector3.zero;
        MoveValue = 0f;
        VelocityY = 0f;
        CrouchMove = 0;
        isGround = false;
        isCrouch = false;
        isWalk = false;
        isRoll = false;
        isJump = false;
        isBackJump = false;
        CheckSliding = false;
        SetMoveInputEnabled(true);
        SetInputState(true);
    }

    public void Teleport(Vector3 pos, Quaternion rotation)
    {
        // 텔레포트 전 기존 바닥 재질 정보 초기화
        currentGroundCollider = null;
        currentGroundPoint = Vector3.zero;
        lastGroundCollider = null;
        currentGroundPoint = Vector3.zero;

        if (ContPlayer == null) ContPlayer = GetComponent<CharacterController>();

        if (ContPlayer != null)
        {
            bool wasEnabled = ContPlayer.enabled;
            ContPlayer.enabled = false;
            transform.SetPositionAndRotation(pos, rotation);
            ContPlayer.enabled = wasEnabled;
        }
        else
        {
            transform.SetPositionAndRotation(pos, rotation);
        }
    }

    public bool CheckGroundState() => CheckGround();

    public void ProcessMoveInput()
    {
        if (TrsMainCam == null)
        {
            if (Camera.main != null)
                TrsMainCam = Camera.main.transform;
            else
                return;
        }

        Vector2 move = Vector2.zero;
        if (IapMove.action != null)
            move = IapMove.action.ReadValue<Vector2>();

        Vector3 CamForward = TrsMainCam.forward;
        Vector3 CamRight = TrsMainCam.right;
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

    public void ProcessJumpInput(bool isAttack, bool isCombat)
    {
        if (IapJump.action == null || isAttack) return;
        if (IapJump.action.WasPressedThisFrame() && isGround)
            StartCoroutine(JumpRoutine(isCombat));
    }

    private IEnumerator JumpRoutine(bool isCombat)
    {
        if (isJump) yield break;

        isJump = true;
        CurBackJumpSpeed = BackJumpSpeed;

        if (MoveValue == 0f)
        {
            playerCC?.TriggerJumpAnimation();
            if (isCombat)
            {
                isBackJump = true;
                VelocityY = BackJumpForce;
            }
            else
            {
                VelocityY = JumpForce;
            }
        }
        else
        {
            playerCC?.TriggerRunningJumpAnimation();
            VelocityY = JumpForce;
        }

        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();

        while (CheckGround() == false)
            yield return new WaitForFixedUpdate();

        isJump = false;
        isBackJump = false;
        playerCC?.ResetJumpAnimationTriggers();
    }

    public void ProcessRollInput()
    {
        if (IapRoll.action == null) return;
        if (IapRoll.action.WasPressedThisFrame() && isGround)
            StartCoroutine(RollRoutine());
    }

    private IEnumerator RollRoutine()
    {
        if (isRoll) yield break;
        isRoll = true;
        if (MoveDir.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.LookRotation(MoveDir);
        playerCC?.TriggerRollAnimation();
        yield return new WaitForSeconds(DelayTime);
        playerCC?.ResetRollAnimationTrigger();
    }

    public void EndRoll()
    {
        isRoll = false;
    }

    public void ProcessCrouchInput()
    {
        if (IapCrouch.action == null) return;
        if (IapCrouch.action.WasPressedThisFrame() && !isCrouch)
        {
            isCrouch = true;
            StartCoroutine(CrouchCoolTime());
        }
        else if (IapCrouch.action.WasPressedThisFrame() && isCrouch)
        {
            isCrouch = false;
            StartCoroutine(CrouchCoolTime());
        }
    }

    private IEnumerator CrouchCoolTime()
    {
        yield return new WaitForSeconds(DelayTime);
    }

    public void ProcessWalkInput()
    {
        if (IapWalk.action == null) return;
        if (IapWalk.action.WasPressedThisFrame() && !isWalk)
            isWalk = true;
        else if (IapWalk.action.WasPressedThisFrame() && isWalk)
            isWalk = false;
    }

    private void FixedUpdate()
    {
        if (playerCC == null || playerCC.IsDialogue || !isCanMove) return;

        if (playerHealth != null && playerHealth.IsDeath)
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

    private void PlayerRotation()
    {
        if (!isRoll && !playerCC.IsAttack &&
            (playerHealth == null || !playerHealth.IsHit) && MoveDir.sqrMagnitude > 0.01f)
        {
            Quaternion TargetRotation = Quaternion.LookRotation(MoveDir.normalized);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, TargetRotation,
                RotationSpeed * Time.fixedDeltaTime);
        }
    }

    private Vector3 VerticalVelocity()
    {
        CheckSliding = false;
        GroundNormal = Vector3.up;
        if (CheckGround() && !isJump)
        {
            isGround = true;
            VelocityY = -2f;
        }
        else
        {
            isGround = false;
            VelocityY += Gravity * Time.fixedDeltaTime;
        }

        VelocityY = Mathf.Max(VelocityY, MaxVelocityY);

        if (CheckSliding)
        {
            Vector3 SlideDir = new Vector3(GroundNormal.x, -GroundNormal.y, GroundNormal.z);
            Vector3 FinalSlideVelocity = SlideDir * SlideSpeed;
            FinalSlideVelocity.y = VelocityY;
            return FinalSlideVelocity;
        }

        return new Vector3(0f, VelocityY, 0f);
    }

    private Vector3 MovingVelocity()
    {
        if (isRoll || playerCC.IsAttack) return Vector3.zero;
        if (playerHealth != null && playerHealth.IsHit)
            return playerHealth.KnockBackVelocity;

        float CurSpeed = MoveSpeed;
        Vector3 BackJumpVelocity = Vector3.zero;
        if (isJump && playerCC.IsCombat && isBackJump)
        {
            BackJumpVelocity = -transform.forward * CurBackJumpSpeed;
            return BackJumpVelocity;
        }

        if (MoveDir.magnitude < 0.01f)
        {
            MoveValue = 0f;
            CrouchMove = 0;
            return Vector3.zero;
        }
        else if (!isCrouch)
        {
            switch (isWalk)
            {
                case false:
                    MoveValue = 1f;
                    break;
                case true:
                    CurSpeed *= 0.5f;
                    MoveValue = 0.5f;
                    break;
            }
        }
        else
        {
            CurSpeed *= 0.3f;
            CrouchMove = 1;
        }

        return (MoveDir * CurSpeed) + BackJumpVelocity;
    }

    private bool CheckGround()
    {
        // 현재 지면 정보를 초기화한다.
        currentGroundCollider = null;
        currentGroundPoint = Vector3.zero;

        if (ContPlayer == null) ContPlayer = GetComponent<CharacterController>();
        if (ContPlayer == null) return false;

        float Radius = ContPlayer.radius;
        Vector3 Origin = transform.position + Vector3.up * Radius;

        if (Physics.SphereCast(Origin, Radius, Vector3.down,
            out RaycastHit Hit, RayDistance, GroundLayer))
        {
            // 현재 충돌한 바닥 정보 저장
            currentGroundCollider = Hit.collider;
            currentGroundPoint = Hit.point;

            GroundNormal = Hit.normal;
            float SlopeAngle = Vector3.Angle(Vector3.up, GroundNormal);

            if (SlopeAngle > SlopeLimitAngle)
            {
                CheckSliding = true;
                return false;
            }
            CheckSliding = false;
            // 정상적으로 걸을 수 있는 지면이라면 마지막 지면 정보 갱신
            lastGroundCollider = Hit.collider;
            lastGroundPoint = Hit.point;
            return true;
        }

        CheckSliding = false;
        GroundNormal = Vector3.up;
        return false;
    }

    public void ApplyRootMotion(Vector3 deltaPosition)
    {
        if (ContPlayer != null)
            ContPlayer.Move(deltaPosition);
    }

    /// <summary>
    /// 사망 시 진행 중인 이동 관련 동작을 정리한다.
    /// 점프, 구르기, 앉기 상태 플래그를 해제하고 이동 방향과 속도를 초기화한다.
    /// StopAllCoroutines는 사용하지 않으며, 각 코루틴이 내부 플래그로 자연스럽게 종료되도록 한다.
    /// </summary>
    public void HandleDeath()
    {
        // 점프 중이었다면 점프 상태를 해제해 점프 애니메이션 트리거가 잔류하지 않도록 한다.
        isJump = false;
        isBackJump = false;

        // 구르기 중이었다면 구르기 상태를 해제한다.
        isRoll = false;

        // 앉기 중이었다면 앉기 상태를 해제한다.
        isCrouch = false;

        // 이동 방향을 0으로 설정해 사망 후 입력에 의한 수평 이동이 발생하지 않도록 한다.
        MoveDir = Vector3.zero;
        MoveValue = 0f;
        CrouchMove = 0;
    }
}
