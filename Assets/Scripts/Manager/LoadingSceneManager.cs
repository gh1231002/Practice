using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LoadingSceneManager : MonoBehaviour
{
    // 외부에서 씬 이름을 전달받아 저장하는 static 변수
    // static으로 선언하여 씬이 변경되어도 데이터가 메모리에 유지됩니다.
    private static string NextSceneName;

    static Vector3 targetPos;
    // 씬 전환 후 지정 좌표로 텔레포트할지 여부
    static bool shouldTeleport;
    static Quaternion targetRotation;
    static bool shouldApplyRotation;
    static bool loadBootstrapForEntry;
    static bool isNewGameEntry;
    // Retry 정보는 Loading 씬을 거쳐도 유지되어야 하므로 정적 상태로 전달합니다.
    private static string retrySceneName;
    private static string retryEntrySceneName;
    private static Vector3 retryEntryPosition;
    private static Quaternion retryEntryRotation = Quaternion.identity;
    private static bool hasRetryEntryPosition;

    private const string BootstrapSceneName = "Bootstrap";
    private bool isLoadingCoroutineRunning;

    // 이 인스턴스가 소유한 잠금 ID. 0이면 소유한 잠금이 없음을 의미합니다.
    // Start()에서 pendingLockId를 전달받아 설정하고,
    // OnDestroy()와 LoadSceneAsync()의 해제 지점에서 이 ID로만 잠금을 해제합니다.
    private int ownedLockId = 0;

    // 씬 전환 잠금 소유자 ID: null이면 잠금이 걸려 있지 않음을 의미합니다.
    // 각 씬 전환 요청마다 고유한 ID를 부여하여 이전 인스턴스가
    // 새로운 요청의 잠금을 실수로 해제하는 것을 방지합니다.
    private static int? lockOwnerId = null;
    private static int lockIdCounter = 0;

    // 현재 대기 중인 잠금 ID: LoadScene/PrepareTitleEntry에서 할당하여
    // LoadingSceneManager.Start()가 인스턴스에 전달할 때 사용합니다.
    private static int? pendingLockId = null;

    /// <summary>
    /// 현재 씬 전환 잠금이 활성화되어 있는지 반환합니다.
    /// </summary>
    public static bool IsTransitioning => lockOwnerId.HasValue;

    public static bool IsRetryEntryFor(string sceneName) => retrySceneName == sceneName;

    public static bool TryGetRetryEntry(string sceneName, out Vector3 position, out Quaternion rotation)
    {
        bool isValid = hasRetryEntryPosition && retryEntrySceneName == sceneName;
        position = retryEntryPosition;
        rotation = retryEntryRotation;
        return isValid;
    }

    public static void ClearRetryEntry() => retrySceneName = null;

    private static void ResetSessionTransferStateAfterTitleLoad()
    {
        // 타이틀 씬과 New Game/Continue 초기화가 전달 값을 모두 소비한 뒤 정리합니다.
        NextSceneName = null;
        targetPos = Vector3.zero;
        targetRotation = Quaternion.identity;
        shouldTeleport = false;
        shouldApplyRotation = false;
        loadBootstrapForEntry = false;
        isNewGameEntry = false;
        retrySceneName = null;
        retryEntrySceneName = null;
        retryEntryPosition = Vector3.zero;
        retryEntryRotation = Quaternion.identity;
        hasRetryEntryPosition = false;
        Player_CC.SetPendingExternalTeleport(false);
    }

    /// <summary>
    /// 씬 전환 잠금을 획득하려 시도합니다.
    /// 이미 잠금이 걸려 있으면 false를 반환하고 아무것도 변경하지 않습니다.
    /// 획득 시 고유 소유자 ID를 out 매개변수로 반환합니다.
    /// </summary>
    private static bool TryAcquireTransitionLock(out int ownerId)
    {
        if (lockOwnerId.HasValue)
        {
            ownerId = 0;
            return false;
        }

        lockIdCounter++;
        lockOwnerId = lockIdCounter;
        ownerId = lockIdCounter;
        return true;
    }

    /// <summary>
    /// 씬 전환 잠금을 해제합니다.
    /// ownerId가 현재 잠금 소유자와 일치하는 경우에만 해제하여,
    /// 이전 인스턴스나 다른 요청이 새로운 요청의 잠금을 해제하지 못하도록 합니다.
    /// </summary>
    private static void ReleaseTransitionLock(int ownerId)
    {
        if (ownerId != 0 && lockOwnerId.HasValue && lockOwnerId.Value == ownerId)
        {
            lockOwnerId = null;
        }
    }

    [Header("UI 연결")]
    [SerializeField] TextMeshProUGUI LoadingText;
    [SerializeField] Slider LoadingBar;
    [SerializeField] CanvasGroup loadingCavasGroup;

    [Header("설정")]
    [SerializeField, Tooltip("최소 로딩 대기 시간")] float minLoadingTime = 1.0f;
    [SerializeField, Tooltip("로딩바가 채워지는 속도")] float fillSpeed = 1.0f;


    private void Start()
    {
        // 진입 지점에서 할당한 잠금 ID를 이 인스턴스로 전달합니다.
        // 이 인스턴스가 실제 씬 전환 후처리와 잠금 해제를 담당합니다.
        if (pendingLockId.HasValue)
        {
            ownedLockId = pendingLockId.Value;
            pendingLockId = null;
        }

        // 정상적으로 목표 씬 이름이 입력되었는지 확인 후 코루틴 시작
        if(!string.IsNullOrEmpty(NextSceneName))
        {
            StartCoroutine(LoadSceneAsync());
        }
    }

    private void OnDestroy()
    {
        Player_CC.SetPendingExternalTeleport(false);
        if (isLoadingCoroutineRunning)
        {
            ResetTitleEntryState();
            isLoadingCoroutineRunning = false;
        }

        // 이 인스턴스가 실제로 소유한 잠금 ID로만 해제합니다.
        // 이미 다른 요청이 잠금을 획득했거나, 잠금이 이미 해제된 상태라면
        // lockOwnerId와 ownedLockId가 일치하지 않으므로 아무 영향도 주지 않습니다.
        ReleaseTransitionLock(ownedLockId);
        ownedLockId = 0;
    }

    private static void ResetTitleEntryState()
    {
        loadBootstrapForEntry = false;
        isNewGameEntry = false;
    }

    /// <summary>
    /// BGM 페이드 아웃 완료 후 로딩 씬을 로드하는 코루틴
    /// SoundManager가 없으면 즉시 로딩 씬을 로드합니다.
    /// 로딩 씬 로드에 실패하면 잠금을 해제합니다.
    /// </summary>
    private static IEnumerator LoadLoadingSceneAfterBGMFadeOut()
    {
        // SoundManager가 존재하면 BGM 페이드 아웃 완료까지 대기
        if (SoundManager.Instance != null)
        {
            bool fadeComplete = false;
            SoundManager.Instance.StopBGM(1f, () => fadeComplete = true);
            yield return new WaitUntil(() => fadeComplete);
        }

        // 페이드 아웃 완료 (또는 SoundManager 없음) 후 로딩 씬 로드
        AsyncOperation loadOp = null;
        bool loadFailed = false;
        try
        {
            loadOp = SceneManager.LoadSceneAsync("Loading");
        }
        catch (Exception ex)
        {
            Debug.LogError($"[LoadingSceneManager] 로딩 씬 로드 중 예외 발생: {ex}. 잠금을 해제합니다.");
            ReleaseTransitionLock(pendingLockId ?? 0);
            pendingLockId = null;
            loadFailed = true;
        }

        if (loadFailed)
        {
            yield break;
        }

        if (loadOp == null)
        {
            Debug.LogError("[LoadingSceneManager] 로딩 씬을 로드할 수 없습니다. 잠금을 해제합니다.");
            ReleaseTransitionLock(pendingLockId ?? 0);
            pendingLockId = null;
            yield break;
        }

        // 로딩 씬 로드 완료까지 대기 (LoadingSceneManager.Start()가 실행되도록)
        yield return loadOp;
    }

    /// <summary>
    /// 외부 스크립트에서 호출하여 로딩 씬을 시작하는 함수 (지정 좌표로 텔레포트)
    /// </summary>
    /// <param name="sceneName"></param>
    /// <param name="pos"></param>
    public static void LoadScene(string sceneName, Vector3 pos)
    {
        retrySceneName = null;
        // 잠금이 이미 걸려 있으면 추가 요청을 무시하고 기존 목적지 정보를 유지합니다.
        int lockId;
        if (!TryAcquireTransitionLock(out lockId))
        {
            return;
        }

        loadBootstrapForEntry = false;
        isNewGameEntry = false;
        NextSceneName = sceneName;
        targetPos = pos;
        shouldTeleport = true;
        shouldApplyRotation = false;

        // LoadingSceneManager 인스턴스가 이 잠금 ID를 소유하도록 pendingLockId에 저장합니다.
        pendingLockId = lockId;

        // BGM 페이드 아웃 완료 후 로딩 씬 로드
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.StartCoroutine(LoadLoadingSceneAfterBGMFadeOut());
        }
        else
        {
            AsyncOperation loadOp = null;
            try
            {
                loadOp = SceneManager.LoadSceneAsync("Loading");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LoadingSceneManager] 로딩 씬 로드 중 예외 발생: {ex}. 잠금을 해제합니다.");
                ReleaseTransitionLock(pendingLockId ?? 0);
                pendingLockId = null;
                return;
            }

            if (loadOp == null)
            {
                Debug.LogError("[LoadingSceneManager] 로딩 씬을 로드할 수 없습니다. 잠금을 해제합니다.");
                ReleaseTransitionLock(pendingLockId ?? 0);
                pendingLockId = null;
            }
        }
    }

    /// <summary>
    /// 저장 데이터를 이어할 때 대상 씬과 플레이어의 위치·회전을 지정해 씬을 전환한다.
    /// </summary>
    public static void LoadScene(string sceneName, Vector3 pos, Quaternion rotation)
    {
        LoadSceneWithRotation(sceneName, pos, rotation, false);
    }

    /// <summary>GameOver Retry를 기존 Loading 씬 전환 구조로 실행합니다.</summary>
    public static void LoadSceneForRetry(string sceneName, Vector3 pos, Quaternion rotation)
    {
        LoadSceneWithRotation(sceneName, pos, rotation, true);
    }

    private static void LoadSceneWithRotation(string sceneName, Vector3 pos, Quaternion rotation, bool isRetry)
    {
        // 잠금이 이미 걸려 있으면 추가 요청을 무시하고 기존 목적지 정보를 유지합니다.
        int lockId;
        if (!TryAcquireTransitionLock(out lockId))
        {
            return;
        }

        loadBootstrapForEntry = false;
        isNewGameEntry = false;
        retrySceneName = isRetry ? sceneName : null;
        NextSceneName = sceneName;
        targetPos = pos;
        targetRotation = rotation;
        shouldTeleport = true;
        shouldApplyRotation = true;

        // LoadingSceneManager 인스턴스가 이 잠금 ID를 소유하도록 pendingLockId에 저장합니다.
        pendingLockId = lockId;

        // BGM 페이드 아웃 완료 후 로딩 씬 로드
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.StartCoroutine(LoadLoadingSceneAfterBGMFadeOut());
        }
        else
        {
            AsyncOperation loadOp = null;
            try
            {
                loadOp = SceneManager.LoadSceneAsync("Loading");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LoadingSceneManager] 로딩 씬 로드 중 예외 발생: {ex}. 잠금을 해제합니다.");
                ReleaseTransitionLock(pendingLockId ?? 0);
                pendingLockId = null;
                return;
            }

            if (loadOp == null)
            {
                Debug.LogError("[LoadingSceneManager] 로딩 씬을 로드할 수 없습니다. 잠금을 해제합니다.");
                ReleaseTransitionLock(pendingLockId ?? 0);
                pendingLockId = null;
            }
        }
    }

    /// <summary>
    /// 외부 스크립트에서 호출하여 로딩 씬을 시작하는 함수 (텔레포트 없이 씬 기본 위치 사용)
    /// </summary>
    /// <param name="sceneName"></param>
    public static void LoadScene(string sceneName)
    {
        retrySceneName = null;
        // 잠금이 이미 걸려 있으면 추가 요청을 무시하고 기존 목적지 정보를 유지합니다.
        int lockId;
        if (!TryAcquireTransitionLock(out lockId))
        {
            return;
        }

        loadBootstrapForEntry = false;
        isNewGameEntry = false;
        NextSceneName = sceneName;
        targetPos = Vector3.zero;
        shouldTeleport = false;
        shouldApplyRotation = false;

        // LoadingSceneManager 인스턴스가 이 잠금 ID를 소유하도록 pendingLockId에 저장합니다.
        pendingLockId = lockId;

        // BGM 페이드 아웃 완료 후 로딩 씬 로드
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.StartCoroutine(LoadLoadingSceneAfterBGMFadeOut());
        }
        else
        {
            AsyncOperation loadOp = null;
            try
            {
                loadOp = SceneManager.LoadSceneAsync("Loading");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LoadingSceneManager] 로딩 씬 로드 중 예외 발생: {ex}. 잠금을 해제합니다.");
                ReleaseTransitionLock(pendingLockId ?? 0);
                pendingLockId = null;
                return;
            }

            if (loadOp == null)
            {
                Debug.LogError("[LoadingSceneManager] 로딩 씬을 로드할 수 없습니다. 잠금을 해제합니다.");
                ReleaseTransitionLock(pendingLockId ?? 0);
                pendingLockId = null;
            }
        }
    }

    /// <summary>
    /// SceneName 열거형으로 로딩 씬을 시작하는 함수 (텔레포트 없이 씬 기본 위치 사용)
    /// </summary>
    public static void LoadScene(SceneName sceneName)
    {
        LoadScene(sceneName.ToString());
    }

    /// <summary>
    /// 타이틀에서 새 게임을 시작할 때 공통 오브젝트가 든 Bootstrap을 먼저 준비합니다.
    /// </summary>
    public static void LoadSceneFromTitle(string sceneName)
    {
        PrepareTitleEntry(sceneName, Vector3.zero, Quaternion.identity, false, false, true);
    }

    /// <summary>
    /// 위치 데이터만 있는 구형 저장도 기존처럼 현재 회전을 유지해 복원합니다.
    /// </summary>
    public static void LoadSceneFromTitle(string sceneName, Vector3 pos)
    {
        PrepareTitleEntry(sceneName, pos, Quaternion.identity, true, false, false);
    }

    /// <summary>
    /// 타이틀에서 이어하기를 시작할 때 Bootstrap 초기화 뒤 저장 위치와 회전을 복원합니다.
    /// </summary>
    public static void LoadSceneFromTitle(string sceneName, Vector3 pos, Quaternion rotation)
    {
        PrepareTitleEntry(sceneName, pos, rotation, true, true, false);
    }

    /// <summary>
    /// 저장된 위치 정보가 없는 이어하기에서 Bootstrap을 거쳐 씬 기본 위치로 진입합니다.
    /// </summary>
    public static void LoadContinueSceneFromTitle(string sceneName)
    {
        PrepareTitleEntry(sceneName, Vector3.zero, Quaternion.identity, false, false, false);
    }

    private static void PrepareTitleEntry(string sceneName, Vector3 pos, Quaternion rotation,
        bool teleport, bool applyRotation, bool newGameEntry)
    {
        // 잠금이 이미 걸려 있으면 추가 요청을 무시하고 기존 목적지 정보를 유지합니다.
        int lockId;
        if (!TryAcquireTransitionLock(out lockId))
        {
            return;
        }

        NextSceneName = sceneName;
        retrySceneName = null;
        targetPos = pos;
        targetRotation = rotation;
        shouldTeleport = teleport;
        shouldApplyRotation = applyRotation;
        loadBootstrapForEntry = true;
        isNewGameEntry = newGameEntry;

        // LoadingSceneManager 인스턴스가 이 잠금 ID를 소유하도록 pendingLockId에 저장합니다.
        pendingLockId = lockId;

        // BGM 페이드 아웃 완료 후 로딩 씬 로드
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.StartCoroutine(LoadLoadingSceneAfterBGMFadeOut());
        }
        else
        {
            AsyncOperation loadOp = null;
            try
            {
                loadOp = SceneManager.LoadSceneAsync("Loading");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LoadingSceneManager] 로딩 씬 로드 중 예외 발생: {ex}. 잠금을 해제합니다.");
                ReleaseTransitionLock(pendingLockId ?? 0);
                pendingLockId = null;
                return;
            }

            if (loadOp == null)
            {
                Debug.LogError("[LoadingSceneManager] 로딩 씬을 로드할 수 없습니다. 잠금을 해제합니다.");
                ReleaseTransitionLock(pendingLockId ?? 0);
                pendingLockId = null;
            }
        }
    }

    /// <summary>
    /// 씬 전환
    /// </summary>
    /// <param name="targetScene"></param>
    /// <returns></returns>
    private IEnumerator LoadSceneAsync()
    {
        isLoadingCoroutineRunning = true;

        // UI를 가리고 있는 패널을 걷어 로딩 화면이 보이게 합니다.
        if(UiManager.Instance != null)
        {
            UiManager.Instance.ResetFade();
        }

        if(LoadingBar != null)
        {
            LoadingBar.value = 0f;
        }

        // 텍스트 초기화
        string baseText = "LOADING";
        int dotCount = 1;
        float textTimer = 0f;
        if(LoadingText != null)
        {
            LoadingText.text = baseText + ".";
        }

        // 무거운 씬 비동기 로딩을 시작하기 전
        // 0% 상태의 로딩 바 UI가 화면에 먼저 그려지도록 1프레임 대기
        yield return new WaitForEndOfFrame();
        yield return null;

        // Bootstrap 진입 시에 새게임과 이어하기 모두
        // 실제 목적지 씬이 로드될때까지 시작 위치 적용을 방지한다.
        Player_CC.SetPendingExternalTeleport(shouldTeleport || loadBootstrapForEntry);

        if (loadBootstrapForEntry)
        {
            // Bootstrap은 세션 공통 오브젝트를 DontDestroyOnLoad 영역에 올리는 최초 진입에만 사용합니다.
            AsyncOperation bootstrapOp = null;
            bool bootstrapLoadFailed = false;
            try
            {
                bootstrapOp = SceneManager.LoadSceneAsync(BootstrapSceneName, LoadSceneMode.Additive);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LoadingSceneManager] Bootstrap 씬 로드 중 예외 발생: {ex}. 잠금을 해제합니다.");
                ReleaseTransitionLock(ownedLockId);
                ownedLockId = 0;
                bootstrapLoadFailed = true;
            }

            if (bootstrapLoadFailed)
            {
                ResetTitleEntryState();
                Player_CC.SetPendingExternalTeleport(false);
                isLoadingCoroutineRunning = false;
                yield break;
            }

            if (bootstrapOp == null)
            {
                Debug.LogError($"Bootstrap 씬을 로드할 수 없습니다: {BootstrapSceneName}");
                ResetTitleEntryState();
                Player_CC.SetPendingExternalTeleport(false);
                isLoadingCoroutineRunning = false;
                ReleaseTransitionLock(ownedLockId);
                ownedLockId = 0;
                yield break;
            }
            while (!bootstrapOp.isDone) yield return null;

            // sceneLoaded 이후 각 공통 오브젝트의 Start까지 실행되도록 프레임을 양보합니다.
            yield return null;
            yield return null;

            // Player.Start 초기화 후 목적지 씬 로드 중 중력 낙하와 입력을 막습니다.
            GameObject bootstrapPlayerObject = GameObject.FindWithTag("Player");
            if (bootstrapPlayerObject != null)
            {
                Player_CC bootstrapPlayer = bootstrapPlayerObject.GetComponent<Player_CC>();
                if (bootstrapPlayer != null)
                {
                    bootstrapPlayer.SetInputState(false);
                }
            }
        }

        // 다음 씬을 Additive(중첩) 모드로 비동기 로드 시작
        // 로딩 씬을 파괴하지 않고 겹친 상태로 다음 씬을 불러옵니다.
        AsyncOperation op = null;
        bool destinationLoadFailed = false;
        try
        {
            op = SceneManager.LoadSceneAsync(NextSceneName, LoadSceneMode.Additive);
        }
        catch (Exception ex)
        {
            Debug.LogError($"[LoadingSceneManager] 목적지 씬 로드 중 예외 발생: {ex}. 잠금을 해제합니다.");
            ReleaseTransitionLock(ownedLockId);
            ownedLockId = 0;
            destinationLoadFailed = true;
        }

        if (destinationLoadFailed)
        {
            ResetTitleEntryState();
            Player_CC.SetPendingExternalTeleport(false);
            isLoadingCoroutineRunning = false;
            yield break;
        }

        if (op == null)
        {
            Debug.LogError($"목적지 씬을 로드할 수 없습니다: {NextSceneName}");
            ResetTitleEntryState();
            Player_CC.SetPendingExternalTeleport(false);
            isLoadingCoroutineRunning = false;
            ReleaseTransitionLock(ownedLockId);
            ownedLockId = 0;
            yield break;
        }

        // 씬 로딩이 100% 완료되어도 바로 화면이 전환되지 않도록 자동 활성화 차단
        op.allowSceneActivation = false;

        float timer = 0.0f;
        float displayProgress = 0.0f;

        // 최소 로딩 시간 및 비동기 진행률 대기 루프
        while(displayProgress < 1.0f || timer < minLoadingTime)
        {
            yield return null;
            // 일시정지 영향을 받지 않는 DeltaTime 사용
            // 프레임 드랍 발생 시 dt 수치가 튀어 게이지가 순간이동하는 것 방지
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.033f);
            float realDt = Time.unscaledDeltaTime;
            timer += realDt;

            // 텍스트 애니메이션 타이머
            textTimer += realDt;
            if (textTimer >= 0.3f)
            {
                textTimer = 0f;
                dotCount = (dotCount % 3) + 1;
                if (LoadingText != null)
                {
                    LoadingText.text = baseText + new string('.', dotCount);
                }
            }

            // allowSceneActivation이 false일 때 op.progress는 0.0 ~ 0.9 사이만 반환합니다.
            // 이를 0.0 ~ 1.0(100%) 범위의 값으로 정규화합니다.
            float realProgress = Mathf.Clamp01(op.progress / 0.9f);

            // 최소 시간에 비례한 가상 진행률
            float timerProgress = Mathf.Clamp01(timer / minLoadingTime);

            // 목표 진행률: 로딩 바는 타이머 진행률에 맞추되,
            // 실제 로딩이 느리면 실제 로딩 진행률에 맞춰서 대기하도록 처리
            float targetProgress = Mathf.Min(realProgress, timerProgress);

            // MoveTowards를 통해 프레임마다 목표 값까지 부드럽게 게이지 채우기
            displayProgress = Mathf.MoveTowards(displayProgress, targetProgress, dt * fillSpeed);

            if(LoadingBar != null)
            {
                LoadingBar.value = displayProgress;
            }

            // 실제 씬 로드 완료이고 최소 로딩 시간이 충족되면 루프 탈출
            if(op.progress >= 0.9f && timer >= minLoadingTime && displayProgress >= 0.99f)
            {
                if(LoadingBar != null)
                {
                    LoadingBar.value = 1.0f;
                }
                break;
            }
        }

        // 다음 씬 활성화
        op.allowSceneActivation = true;

        // 다음 씬의 메모리 로드가 완전히 끝날 때까지 대기
        while(!op.isDone)
        {
            yield return null;
        }
        
        bool isTitleScene = NextSceneName == SceneName.Title.ToString();

        // 타이틀 씬이 아닌 경우 플레이어 위치 이동 및 입력 제어를 위해 탐색
        GameObject playerobj = isTitleScene ? null : GameObject.FindWithTag("Player");
        Player_CC player = null;

        if(playerobj != null)
        {
            player = playerobj.GetComponent<Player_CC>();
            if (player != null)
            {
                if(shouldTeleport)
                {
                    // 저장 이어하기 요청일 때만 위치와 회전을 모두 복원한다.
                    if (shouldApplyRotation)
                    {
                        player.Teleport(targetPos, targetRotation);
                    }
                    else
                    {
                        player.Teleport(targetPos);
                    }
                }
                else if(loadBootstrapForEntry)
                {
                    // 새 게임
                    player.TeleportToStartPos();
                }
            }
        }

        // 위치 복원 처리가 끝났거나 예외적으로 플레이어를 찾지 못한 경우에도 상태를 즉시 해제한다.
        Player_CC.SetPendingExternalTeleport(false);
        
        // 불러온 씬을 유니티의 '활성 씬(Active Scene)'으로 설정합니다.
        // (조명, 스카이박스, 내비메시 설정이 해당 씬 기준으로 적용됩니다.)
        Scene nextScene = SceneManager.GetSceneByName(NextSceneName);
        if(nextScene.IsValid())
        {
            SceneManager.SetActiveScene(nextScene);
        }

        if (loadBootstrapForEntry)
        {
            // 목적지 씬이 활성화된 뒤 Bootstrap은 세션 오브젝트를 남기고 씬만 정리합니다.
            Scene bootstrapScene = SceneManager.GetSceneByName(BootstrapSceneName);
            if (bootstrapScene.IsValid() && bootstrapScene.isLoaded)
            {
                AsyncOperation unloadBootstrap = SceneManager.UnloadSceneAsync(bootstrapScene);
                if (unloadBootstrap != null)
                {
                    while (!unloadBootstrap.isDone) yield return null;
                }
            }
            loadBootstrapForEntry = false;
        }

        // 다음 씬의 첫 프레임 그래픽 렌더링 완료 대기
        // 다음 씬의 모든 스크립트 초기화가 완료되고,
        // 그래픽 요소가 안정적으로 화면에 그려질 때까지 대기합니다.
        yield return new WaitForEndOfFrame();
        yield return null;

        // 새 게임 최초 진입 시 모든 초기화와 위치 확정 후, 페이드 아웃 및 입력 활성화 전에 1회 자동 저장한다.
        // 씬 진입 위치 처리가 끝난 실제 Transform을 저장해 사망 위치가 Retry 기준이 되지 않게 합니다.
        if (player != null && !isTitleScene)
        {
            retryEntrySceneName = NextSceneName;
            retryEntryPosition = player.transform.position;
            retryEntryRotation = player.transform.rotation;
            hasRetryEntryPosition = true;
        }

        if (IsRetryEntryFor(NextSceneName) && player != null)
        {
            // 목적지 AI가 초기화될 때 사망 상태를 보고 잠기지 않도록 목적지 로드 후 복구합니다.
            player.ResetForRetry();
            if (UiManager.Instance != null) UiManager.Instance.CompleteRetry();

            if (NextSceneName != "Boss") ClearRetryEntry();
        }
        else if (IsRetryEntryFor(NextSceneName))
        {
            Debug.LogError($"[LoadingSceneManager] Retry 대상 씬 '{NextSceneName}'에서 Player를 찾지 못해 Retry 상태를 정리합니다.");
            ClearRetryEntry();
        }

        TryAutoSaveOnNewGameEntry(player, nextScene, isTitleScene);

        // 로딩 화면 페이드 아웃 후 로딩 씬 제거
        if(loadingCavasGroup != null)
        {
            float fadeDuration = 0.3f;
            float fadeTimer = 0f;

            while(fadeTimer < fadeDuration)
            {
                fadeTimer += Time.unscaledDeltaTime;
                loadingCavasGroup.alpha = Mathf.Lerp(1f, 0f, fadeTimer / fadeDuration);
                yield return null;
            }
        }
        if(player != null)
        {
            // 플레이어 입력 활성화
            player.SetInputState(true);
        }

        isLoadingCoroutineRunning = false;

        // 모든 씬 전환 후처리가 완료된 시점에 잠금을 해제합니다.
        ReleaseTransitionLock(ownedLockId);
        ownedLockId = 0;

        // Boss Retry 진입 시 Retry 진입 대기 상태를 설정한다.
// 실제 전투 시작은 플레이어가 보스 방에 진입할 때 BossCutsceneTrigger에서 처리한다.
        if (IsRetryEntryFor(NextSceneName) && NextSceneName == "Boss")
        {
            BossCutsceneManager bossManager = FindAnyObjectByType<BossCutsceneManager>(FindObjectsInactive.Include);
            if (bossManager != null) bossManager.StartRetryBattle();
            else ClearRetryEntry();
        }

        if (isTitleScene)
        {
            ResetSessionTransferStateAfterTitleLoad();
        }

        // 다음 씬으로 전환이 완료되었으므로 현재 로딩 씬 언로드
        SceneManager.UnloadSceneAsync("Loading");
    }

    private void TryAutoSaveOnNewGameEntry(Player_CC player, Scene nextScene, bool isTitleScene)
    {
        if (!isNewGameEntry)
        {
            return;
        }

        // 진입 1회당 최대 한 번만 시도되도록 상태 변수를 즉시 초기화한다.
        isNewGameEntry = false;

        if (isTitleScene)
        {
            return;
        }

        if (!CanAutoSaveNewGame(player, nextScene, out string failureReason))
        {
            Debug.LogWarning($"[LoadingSceneManager] 새 게임 자동 저장 조건이 충족되지 않아 저장을 건너뜁니다: {failureReason}");
            return;
        }

        if (!SaveManager.Instance.SaveCurrentData())
        {
            Debug.LogWarning("[LoadingSceneManager] 새 게임 최초 진입 자동 저장에 실패했습니다.");
        }
    }

    private bool CanAutoSaveNewGame(Player_CC player, Scene nextScene, out string failureReason)
    {
        if (SaveManager.Instance == null)
        {
            failureReason = "SaveManager.Instance가 존재하지 않습니다.";
            return false;
        }

        if (SaveManager.Instance.CurrentData == null)
        {
            failureReason = "SaveManager.Instance.CurrentData가 존재하지 않습니다.";
            return false;
        }

        if (!nextScene.IsValid() || !nextScene.isLoaded || SceneManager.GetActiveScene() != nextScene)
        {
            failureReason = $"목적지 씬({NextSceneName})이 Active Scene으로 준비되지 않았습니다.";
            return false;
        }

        if (player == null || player.gameObject == null)
        {
            failureReason = "Player 및 Player_CC가 초기화되지 않았습니다.";
            return false;
        }

        if (player.GetComponent<EquipmentSystem>() == null)
        {
            failureReason = "EquipmentSystem이 초기화되지 않았습니다.";
            return false;
        }

        if (PlayerInventory.Instance == null)
        {
            failureReason = "PlayerInventory가 초기화되지 않았습니다.";
            return false;
        }

        if (QuestManager.instance == null)
        {
            failureReason = "QuestManager가 준비되지 않았습니다.";
            return false;
        }

        failureReason = string.Empty;
        return true;
    }
}
