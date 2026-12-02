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

    private const string BootstrapSceneName = "Bootstrap";

    [Header("UI 연결")]
    [SerializeField] TextMeshProUGUI LoadingText;
    [SerializeField] Slider LoadingBar;
    [SerializeField] CanvasGroup loadingCavasGroup;

    [Header("설정")]
    [SerializeField, Tooltip("최소 로딩 대기 시간")] float minLoadingTime = 1.0f;
    [SerializeField, Tooltip("로딩바가 채워지는 속도")] float fillSpeed = 1.0f;


    private void Start()
    {
        // 정상적으로 목표 씬 이름이 입력되었는지 확인 후 코루틴 시작
        if(!string.IsNullOrEmpty(NextSceneName))
        {
            StartCoroutine(LoadSceneAsync());
        }
    }

    private void OnDestroy()
    {
        Player_CC.SetPendingExternalTeleport(false);
    }
    /// <summary>
    /// 외부 스크립트에서 호출하여 로딩 씬을 시작하는 함수 (지정 좌표로 텔레포트)
    /// </summary>
    /// <param name="sceneName"></param>
    /// <param name="pos"></param>
    public static void LoadScene(string sceneName, Vector3 pos)
    {
        loadBootstrapForEntry = false;
        NextSceneName = sceneName;
        targetPos = pos;
        shouldTeleport = true;
        shouldApplyRotation = false;
        SceneManager.LoadSceneAsync("Loading");
    }

    /// <summary>
    /// 저장 데이터를 이어할 때 대상 씬과 플레이어의 위치·회전을 지정해 씬을 전환한다.
    /// </summary>
    public static void LoadScene(string sceneName, Vector3 pos, Quaternion rotation)
    {
        loadBootstrapForEntry = false;
        NextSceneName = sceneName;
        targetPos = pos;
        targetRotation = rotation;
        shouldTeleport = true;
        shouldApplyRotation = true;
        SceneManager.LoadSceneAsync("Loading");
    }

    /// <summary>
    /// 외부 스크립트에서 호출하여 로딩 씬을 시작하는 함수 (텔레포트 없이 씬 기본 위치 사용)
    /// </summary>
    /// <param name="sceneName"></param>
    public static void LoadScene(string sceneName)
    {
        loadBootstrapForEntry = false;
        NextSceneName = sceneName;
        targetPos = Vector3.zero;
        shouldTeleport = false;
        shouldApplyRotation = false;
        SceneManager.LoadSceneAsync("Loading");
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
        PrepareTitleEntry(sceneName, Vector3.zero, Quaternion.identity, false, false);
    }

    /// <summary>
    /// 위치 데이터만 있는 구형 저장도 기존처럼 현재 회전을 유지해 복원합니다.
    /// </summary>
    public static void LoadSceneFromTitle(string sceneName, Vector3 pos)
    {
        PrepareTitleEntry(sceneName, pos, Quaternion.identity, true, false);
    }

    /// <summary>
    /// 타이틀에서 이어하기를 시작할 때 Bootstrap 초기화 뒤 저장 위치와 회전을 복원합니다.
    /// </summary>
    public static void LoadSceneFromTitle(string sceneName, Vector3 pos, Quaternion rotation)
    {
        PrepareTitleEntry(sceneName, pos, rotation, true, true);
    }

    private static void PrepareTitleEntry(string sceneName, Vector3 pos, Quaternion rotation,
        bool teleport, bool applyRotation)
    {
        NextSceneName = sceneName;
        targetPos = pos;
        targetRotation = rotation;
        shouldTeleport = teleport;
        shouldApplyRotation = applyRotation;
        loadBootstrapForEntry = true;
        SceneManager.LoadSceneAsync("Loading");
    }

    /// <summary>
    /// 씬 전환
    /// </summary>
    /// <param name="targetScene"></param>
    /// <returns></returns>
    private IEnumerator LoadSceneAsync()
    {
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

        // Player.Start가 Bootstrap에서 실행되기 전에 이어하기 텔레포트 예약을 전달합니다.
        Player_CC.SetPendingExternalTeleport(shouldTeleport);

        if (loadBootstrapForEntry)
        {
            // Bootstrap은 세션 공통 오브젝트를 DontDestroyOnLoad 영역에 올리는 최초 진입에만 사용합니다.
            AsyncOperation bootstrapOp = SceneManager.LoadSceneAsync(BootstrapSceneName, LoadSceneMode.Additive);
            if (bootstrapOp == null)
            {
                Debug.LogError($"Bootstrap 씬을 로드할 수 없습니다: {BootstrapSceneName}");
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
        AsyncOperation op = SceneManager.LoadSceneAsync(NextSceneName, LoadSceneMode.Additive);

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
            if (player != null && shouldTeleport)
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

        // 다음 씬으로 전환이 완료되었으므로 현재 로딩 씬 언로드
        SceneManager.UnloadSceneAsync("Loading");
    }
}
